"""Stage identity-distinct, original effect Mesh streams for Unity.

Consumes the existing ZMD_unpack EndfieldMeshStreams manifest; no FBX, welding,
normal/tangent regeneration, axis conversion or UV flip occurs here. The local
effect importer explicitly adapts missing COLOR to white and records that this
does not prove the original runtime stride-zero vertex value.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
from pathlib import Path
import struct


def sha(data):
    return hashlib.sha256(data).hexdigest().upper()


def verified(record):
    raw = Path(record["path"]).read_bytes()
    if len(raw) != record["bytes"] or sha(raw) != record["sha256"].upper():
        raise ValueError("Original mesh payload/proof mismatch: " + record["path"])
    return raw


def values(record, scalar, components, count):
    raw = verified(record)
    if record["scalarType"] != scalar or record["components"] != components or record["count"] != count:
        raise ValueError("Unexpected original mesh channel layout: " + record["path"])
    if len(raw) != count * components * 4:
        raise ValueError("Truncated original mesh channel: " + record["path"])
    result = list(struct.unpack("<" + ("f" if scalar == "float32-le" else "I") * (len(raw) // 4), raw))
    if scalar == "float32-le" and not all(math.isfinite(x) for x in result):
        raise ValueError("Non-finite original mesh data.")
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--meshes", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--preserve-surface-streams", action="store_true",
                        help="Write v2 with original normals/tangents and UV dimensions (required for vertex-offset/Fresnel effects).")
    args = parser.parse_args()
    allowed = (Path(__file__).resolve().parents[2] / "Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal").resolve()
    for ancestor in [args.output, *args.output.parents]:
        if ancestor.exists() and (ancestor.is_symlink() or ancestor.is_junction()):
            parser.error("Refuse linked output ancestor.")
    output = args.output.resolve()
    if output == allowed or not output.is_relative_to(allowed):
        parser.error("Require output under the sole ignored project's local assets.")
    original = args.meshes.read_bytes()
    source = json.loads(original)
    if source["schema"] != "endfield-original-mesh-streams-v1":
        parser.error("Require the original EndfieldMeshStreams manifest.")
    verified(source["input"])
    verified(source["decoder"])
    meshes, identities = [], set()
    for item in source["meshes"]:
        identity = item["cab"] + ":" + item["pathId"]
        if identity in identities:
            raise ValueError("Duplicate original mesh identity: " + identity)
        identities.add(identity)
        verified(item["sourceBundle"])
        count = item["vertexCount"]
        colors = item["colors"]
        uv = []
        for channel in item["uv"]:
            dimension = channel["payload"]["components"]
            if dimension not in ((1, 2, 3, 4) if args.preserve_surface_streams else (2,)):
                raise ValueError("Unported original effect UV dimension.")
            uv.append({"index": channel["index"], "components": dimension,
                       "values": values(channel["payload"], "float32-le", dimension, count)})
        indices = values(item["indices"], "uint32-le", 1, item["indices"]["count"])
        if any(index >= count for index in indices) or len(item["submeshes"]) != 1:
            raise ValueError("Unported original effect mesh index/submesh layout.")
        submesh = item["submeshes"][0]
        if submesh["topology"] != "Triangles" or submesh["baseVertex"] != 0 or submesh["indexCount"] != len(indices):
            raise ValueError("Unported original effect topology/baseVertex.")
        meshes.append({"identity": identity, "name": item["name"], "vertexCount": count,
                       "positions": values(item["positions"], "float32-le", 3, count),
                       "colors": values(colors, "float32-le", colors["components"], count),
                       "uv": uv, "indices": indices, "submeshes": item["submeshes"]})
        if args.preserve_surface_streams:
            if item.get("packed") is not None:
                raise ValueError("Packed original surface streams need an explicit decoder; no reconstruction is allowed.")
            for field, dimension in (("normals", 3), ("tangents", 4)):
                payload = item.get(field)
                if payload is None:
                    raise ValueError("Missing original surface channel record: " + field)
                actual = payload["components"]
                if actual not in (0, dimension):
                    raise ValueError("Unexpected original surface channel layout: " + field)
                meshes[-1][field] = values(payload, "float32-le", actual, count)
            meshes[-1]["channels"] = item["channels"]
    document = {"schema": "endfield-original-effect-meshes-v2" if args.preserve_surface_streams else "endfield-original-effect-meshes-v1",
                "sourceManifest": {"path": str(args.meshes.resolve()), "sha256": sha(original)},
                "coordinateSpace": "Unmodified source Mesh positions, UVs, colors and triangle winding. No FBX conversion.",
                "meshes": meshes}
    raw = (json.dumps(document, ensure_ascii=False, indent=2, allow_nan=False) + "\n").encode("utf-8")
    if output.exists():
        existing = output.read_bytes()
        # Earlier staging used the Windows text writer. Preserve its original
        # byte hash when only the native newline convention differs.
        if existing.replace(b"\r\n", b"\n") != raw:
            raise FileExistsError("Preserve differing existing original mesh evidence: " + str(output))
        raw = existing
    else:
        output.parent.mkdir(parents=True, exist_ok=True)
        output.write_bytes(raw)
    print(json.dumps({"output": str(output), "sha256": sha(raw), "meshes": len(meshes),
                      "missingColorMeshes": sum(not mesh["colors"] for mesh in meshes)}))


if __name__ == "__main__":
    main()
