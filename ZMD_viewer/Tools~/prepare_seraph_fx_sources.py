"""Stage original effect evidence for a read-back-only Unity reconstruction probe.

This does not certify effect rendering. Native HGRP materials, missing clip paths,
post-process components and particle version differences remain explicit gates.
Game payloads are written only beneath the sole ignored Unity project's local
character asset directory; this script never creates a project or overwrites
different content.
"""
from __future__ import annotations

import argparse
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path
import re
import zlib


def read(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def sha(path: Path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def crc(text: str):
    return zlib.crc32(text.encode("utf-8")) & 0xffffffff


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--effect-evidence", required=True, type=Path)
    parser.add_argument("--model-evidence", required=True, type=Path)
    parser.add_argument("--motion-export", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    a = parser.parse_args()
    repo = Path(__file__).resolve().parents[2]
    allowed = (repo / "Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal").resolve()
    for ancestor in [a.output, *a.output.parents]:
        if ancestor.exists() and (ancestor.is_symlink() or ancestor.is_junction()):
            parser.error("Refusing symlink/junction output ancestor.")
    output = a.output.resolve()
    if not output.is_relative_to(allowed) or output == allowed:
        parser.error("Output must be below the sole ignored project's local assets.")
    sources = [(a.effect_evidence / "prefab-evidence.json"),
               (a.model_evidence / "prefab-evidence.json"),
               (a.motion_export / "export_report.json")]
    fx, model, motions = [read(p) for p in sources]
    if fx["failures"] or model["failures"] or motions["failures"]:
        raise ValueError("Source evidence/export contains failures.")
    roots = fx["roots"]
    if sorted(r["name"] for r in roots) != [f"P_fxui_seraph_overview_start_0{i}" for i in range(1, 5)]:
        raise ValueError("Require exactly the four original Seraph overview effect roots.")
    records = {o["identity"]["key"]: o for o in fx["objects"]}
    bodies = {key: read(a.effect_evidence / o["tree"]) for key, o in records.items() if o["tree"]}
    root_names = {r["key"]: r["name"] for r in roots}
    outputs = {}

    def write(name: str, data):
        content = data.encode("utf-8") if isinstance(data, str) else (json.dumps(data, ensure_ascii=False, indent=2, allow_nan=False) + "\n").encode("utf-8")
        path = output / name
        if not path.resolve().is_relative_to(output):
            raise ValueError("Output escaped local source root.")
        if path.exists() and path.read_bytes() != content:
            raise FileExistsError("Differing existing source is preserved: " + str(path))
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(content)
        outputs[name] = {"bytes": len(content), "sha256": hashlib.sha256(content).hexdigest()}

    properties = defaultdict(set)
    materials = []
    for key, o in records.items():
        if o["identity"]["type"] != "Material":
            continue
        d = bodies[key]
        for values in d["m_SavedProperties"].values():
            for value in values:
                properties[crc(value["Key"]) & 0x0fffffff].add(value["Key"])
        for value in d["m_SavedProperties"]["m_TexEnvs"]:
            for name in [value["Key"] + "_ST", value["Key"] + "_TexelSize"]:
                properties[crc(name) & 0x0fffffff].add(name)
        materials.append({"identity": o["identity"], "serialized": d,
                          "references": o["references"]})
    if len(materials) != 67:
        raise ValueError("Require all 67 complete material records (use v2 prefab evidence).")
    clip_records = [x for x in motions["exports"] if x["m_Name"] == "A_fx_seraph_ui_overview_gfx_start_01"]
    if len(clip_records) != 1:
        raise ValueError("Missing/ambiguous original overview clip.")
    clip = Path(clip_records[0]["output"])
    raw = clip.read_text(encoding="utf-8-sig")
    attributes, unresolved_attributes = {}, []
    for encoded in sorted(set(re.findall(r"^    attribute: material\.(\d+)$", raw, re.M)), key=int):
        number = int(encoded)
        names = properties[number & 0x0fffffff]
        if len(names) != 1:
            unresolved_attributes.append({"encoded": encoded, "candidates": sorted(names)})
            continue
        name = next(iter(names))
        if not number & 0x80000000:
            name += "." + ("rgba" if number & 0x40000000 else "xyzw")[(number >> 28) & 3]
        attributes[encoded] = "material." + name
    if unresolved_attributes:
        raise ValueError("Incomplete/ambiguous exact material attribute resolution: " + str(unresolved_attributes))
    normalized = re.sub(r"(^    attribute: )material\.(\d+)$", lambda m: m[1] + attributes[m[2]], raw, flags=re.M)
    # The exporter uses the Unicode infinity symbol. Unity text serialization
    # uses YAML .inf; values and signed stepped tangents are otherwise retained.
    normalized = normalized.replace("-∞", "-.inf").replace("∞", ".inf")
    write("RawMotions/overview-normalized.anim", normalized)
    known_paths = {n["path"] for n in fx["nodes"]}
    path_by_crc = defaultdict(set)
    for path in known_paths:
        path_by_crc[crc(path)].add(path)
    paths = Counter(re.findall(r"^    path: (.*)$", raw, re.M))
    unknown = [{"hash": int(path[5:]), "curveGroups": count,
                "candidates": sorted(path_by_crc[int(path[5:])])}
               for path, count in paths.items() if re.fullmatch(r"path_\d+", path)]
    write("material-evidence.json", {"schema": "endfield-fx-material-evidence-v1", "materials": materials,
          "animationMaterialAttributes": attributes, "nativeShaderPortVerified": False})
    nodes, components, native_counts = [], [], Counter()
    for n in fx["nodes"]:
        go = bodies[n["identity"]["key"]]
        nodes.append({"root": n["root"], "identity": n["identity"]["key"],
                      "transformIdentity": n["transform"]["key"], "name": n["identity"]["name"],
                      "path": n["path"], "active": bool(go["m_IsActive"]),
                      "position": n["localPosition"], "rotation": n["localRotation"], "scale": n["localScale"]})
        for c in n["components"]:
            if c["type"] == "Transform":
                continue
            o, body = records[c["key"]], bodies[c["key"]]
            ptrs = []
            pointer_lookup = defaultdict(set)
            for ref in o["references"]:
                if ref["pathId"] != "0" and ref.get("target"):
                    pointer_lookup[(ref["fileId"], int(ref["pathId"]))].add(ref["target"]["key"])

            def template(value, path=""):
                if isinstance(value, dict):
                    if set(value) == {"m_FileID", "m_PathID"}:
                        target = pointer_lookup[(value["m_FileID"], value["m_PathID"])]
                        if value["m_PathID"] == 0:
                            return {"instanceID": 0}
                        token = -1000000000 - len(ptrs)
                        ptrs.append({"path": path, "token": token,
                                     "targetIdentity": next(iter(target)) if len(target) == 1 else "",
                                     "sourceFileId": value["m_FileID"], "sourcePathId": str(value["m_PathID"])})
                        return {"instanceID": token}
                    return {k: template(v, path + "." + k) for k, v in value.items()}
                if isinstance(value, list):
                    return [template(v, path + f"[{i}]") for i, v in enumerate(value)]
                return value

            payload = template({k: v for k, v in body.items() if k not in ["m_GameObject", "m_Script", "m_Name"]})
            supported = c["type"] in ["ParticleSystem", "ParticleSystemRenderer", "MeshRenderer", "MeshFilter"]
            if supported:
                native_counts[c["type"]] += 1
            components.append({"identity": c["key"], "root": n["root"], "path": n["path"],
                               "type": c["type"], "scriptClass": o["scriptClass"] or "",
                               "nativeProbeSupported": supported,
                               "serializedTemplate": json.dumps(payload, separators=(",", ":"), allow_nan=False),
                               "pointerTokens": ptrs,
                               "enabledModules": [k for k, v in body.items() if isinstance(v, dict) and v.get("enabled") is True]})
    model_objects = {o["identity"]["key"]: o for o in model["objects"]}
    state_cues = []
    for o in model["objects"]:
        if o["identity"]["type"] != "AnimatorController":
            continue
        d = read(a.model_evidence / o["tree"])
        names = {crc(n): n for n in d["m_TOSData"]}
        desc = d["m_StateMachineBehaviourVectorDescription"]
        indices = desc["m_StateMachineBehaviourIndices"]
        for item in desc["m_StateMachineBehaviourRanges"]:
            key, value = item["Key"], item["Value"]
            behaviours = []
            for i in range(value["m_StartIndex"], value["m_StartIndex"] + value["m_Count"]):
                ptr = d["m_StateMachineBehaviours"][indices[i]]
                targets = [x for x in o["references"] if x["pathId"] == str(ptr["m_PathID"]) and x["fileId"] == ptr["m_FileID"] and x.get("target")]
                if len(targets) != 1:
                    raise ValueError("Unresolved behaviour pointer in exact state range.")
                target = model_objects[targets[0]["target"]["key"]]
                b = read(a.model_evidence / target["tree"])
                behaviours.append({"identity": target["identity"]["key"], "scriptClass": target["scriptClass"], "effects": b.get("_effects", [])})
            state_cues.append({"controller": o["identity"]["key"], "stateHash": str(key["m_StateID"]),
                               "state": names.get(key["m_StateID"], ""), "layer": key["m_LayerIndex"], "behaviours": behaviours})
    write("source-reconstruction.json", {"schema": "endfield-fx-native-reconstruction-inputs-v1",
          "roots": [{"identity": r["key"], "name": r["name"]} for r in roots], "nodes": nodes, "components": components,
          "rawClipAsset": "RawMotions/overview-normalized.anim", "sampleTimes": [0, 1, 2, 3, 4, 4.6666665, 6],
          "coordinateSpace": "Unmodified source prefab local TRS. Actor imported-basis attachment is not yet certified.",
          "nativeShaderPortVerified": False, "sourceSchemaVersionMigrationVerified": False})
    write("sequence-evidence.json", {"schema": "endfield-fx-sequence-evidence-v1", "stateCues": state_cues,
          "originalClip": {"identity": "CAB-79e9173fe1de4d19c646c1424edf62c9:-4485494525890514683", "path": str(clip), "sha256": sha(clip)},
          "materialAttributes": attributes, "unresolvedPaths": unknown,
          "scriptAttributes": [{"encoded": "script_2754484623", "property": "_intensity", "crc32": str(crc("_intensity")),
                                "boundary": "Two original post components at all/post share this field; script PPtr identity must select the target."}],
          "boundaries": ["4.6666665-second source clip differs from EffectSetting duration=6; do not truncate particles at clip end.",
                         "Unknown path hashes remain excluded until an exact source path is found.",
                         "Weapon-mounted start/end/fromEquip effects are separate assets and are not yet staged.",
                         "No material shader port, particle schema migration or render parity is certified by this staging step."]})
    write("source-provenance.json", {"schema": "endfield-fx-local-source-staging-v1", "sources": [{"path": str(p.resolve()), "sha256": sha(p)} for p in sources],
          "files": outputs.copy(), "counts": {"nodes": len(nodes), "nativeComponents": dict(native_counts), "materials": len(materials),
                                                "resolvedMaterialAttributeEncodings": len(attributes), "unresolvedPathHashes": len(unknown)}})
    print(json.dumps({"output": str(output), "nodes": len(nodes), "nativeComponents": dict(native_counts),
                      "materialAttributeEncodings": len(attributes), "unresolvedPathHashes": len(unknown)}, ensure_ascii=False))


if __name__ == "__main__":
    main()
