"""Stage the exact original Endministrator ForceField Texture3D locally.

Input is the read-only AnimeStudio Texture3D evidence (texture3d-tree.json and
provenance.json), not decoded PNG slices. No Unity process is started. Original
volume bytes, all five mips and source sampler fields are preserved verbatim.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
from pathlib import Path


IDENTITY = "CAB-40349914e91e3ff488688f280280046d:-72851360742510437"
SOURCE_BUILD = "20261016_66da2b09"
BUNDLE_SHA = "e7cd6cb0e9272d8ecaaed107d0fd719be3f6c8c2e92b454e59a2bff353474baa"
TREE_SHA = "72b2bee8d73a04010e7e63da109206f7c560f9b8518d7610c0c5c1f5ed6eec55"
PAYLOAD_SHA = "778df2d4e841830ff2f23ec6de9d593971a863a9c1dfc0f84882891b8101fcd7"
FORCE_FIELDS = [
    "CAB-72044df92f6ff49458941a0aad30ac4d:" + str(value)
    for value in (3040835817142447225, 9151654824322952313, 5803149947776298105,
                  6923483394376363129, -7913548314601034631, -3082531011633058695)
]


def sha(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def encoded(value) -> bytes:
    return (json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False) + "\n").encode("utf-8")


def read_evidence(directory: Path):
    tree_bytes = (directory / "texture3d-tree.json").read_bytes()
    provenance_bytes = (directory / "provenance.json").read_bytes()
    if sha(tree_bytes) != TREE_SHA:
        raise ValueError("Texture3D TypeTree bytes differ from the independently recovered exact source.")
    tree = json.loads(tree_bytes)
    provenance = json.loads(provenance_bytes)
    bundle = Path(provenance["source"])
    if (provenance.get("identity") != IDENTITY or provenance.get("type") != "Texture3D"
            or provenance.get("sourceSha256", "").lower() != BUNDLE_SHA
            or bundle.name != "73680578f325514318b8b01f.ab"
            or sha(bundle.read_bytes()) != BUNDLE_SHA):
        raise ValueError("Exact source bundle/provenance identity or SHA-256 differs.")
    expected = {"m_Name": "T_fx_noise_worley3d_01", "m_Format": 8, "m_ColorSpace": 0,
                "m_Width": 16, "m_Height": 16, "m_Depth": 16, "m_MipCount": 5,
                "m_DataSize": 18724, "m_UsageMode": 0, "m_IsReadable": True,
                "m_ForcedFallbackFormat": 4, "m_DownscaleFallback": False,
                "m_IsAlphaChannelOptional": False}
    if any(tree.get(key) != value for key, value in expected.items()):
        raise ValueError("Original Texture3D header differs from the exact supported volume.")
    settings = tree["m_TextureSettings"]
    if settings != {"m_FilterMode": 1, "m_Aniso": 1, "m_MipBias": 0,
                    "m_WrapU": 0, "m_WrapV": 0, "m_WrapW": 0, "m_TextureGroup": 0}:
        raise ValueError("Original Texture3D sampler/fork fields differ.")
    if tree["m_StreamData"] != {"offset": 0, "size": 0, "path": ""}:
        raise ValueError("Only the independently verified complete inline source payload is supported.")
    values = tree["image data"]
    if not isinstance(values, list) or any(type(value) is not int or not 0 <= value <= 255 for value in values):
        raise ValueError("Texture3D payload is not an exact byte array.")
    raw = bytes(values)
    if len(raw) != 18724 or sha(raw) != PAYLOAD_SHA:
        raise ValueError("Original Texture3D raw payload differs.")
    mips, offset = [], 0
    for level in range(5):
        size = max(1, 16 >> level)
        count = size ** 3 * 4
        mips.append({"level": level, "width": size, "height": size, "depth": size,
                     "offset": offset, "bytes": count, "sha256": sha(raw[offset:offset + count])})
        offset += count
    if offset != len(raw):
        raise ValueError("Original mip sizes do not consume the exact payload.")
    return raw, mips, tree_bytes, provenance_bytes


def prepare(directory: Path):
    raw, mips, tree_bytes, provenance_bytes = read_evidence(directory)
    proofs = {"SourceProofs/texture3d-tree.json": tree_bytes,
              "SourceProofs/source-provenance.json": provenance_bytes}
    contract = {
        "schema": "endfield-endministrator-forcefield-volume-inputs-v1",
        "sourceBuild": SOURCE_BUILD,
        "sourceBundleSha256": BUNDLE_SHA,
        "proofs": [{"path": path, "sha256": sha(data)} for path, data in proofs.items()],
        "volumes": [{"identity": IDENTITY, "name": "T_fx_noise_worley3d_01",
                     "rawFile": "RawTextures/T_fx_noise_worley3d_01.bytes", "sha256": PAYLOAD_SHA,
                     "bytes": len(raw), "width": 16, "height": 16, "depth": 16, "mipCount": 5,
                     "graphicsFormatId": 8, "graphicsFormat": "R8G8B8A8_UNorm",
                     "textureFormatId": 4, "textureFormat": "RGBA32", "sRGB": False,
                     "sourceColorSpaceField": 0, "filterMode": 1, "anisoLevel": 1,
                     "mipMapBias": 0, "wrapModeU": 0, "wrapModeV": 0, "wrapModeW": 0,
                     "sourceReadable": True, "sourceTextureGroup": 0, "sourceUsageMode": 0,
                     "forceFieldIdentities": FORCE_FIELDS, "mips": mips}],
        "forceFieldBehaviorVerified": False,
        "boundary": "Exact original inline Texture3D bytes, authored mip chain and sampler only. "
                    "No native Unity import, external-force environment, force behavior or rendering parity is certified."
    }
    return {**proofs, "RawTextures/T_fx_noise_worley3d_01.bytes": raw,
            "forcefield-volume-contract.json": encoded(contract)}


def reject_links(path: Path):
    for ancestor in (path, *path.parents):
        if ancestor.exists() and (ancestor.is_symlink() or getattr(ancestor, "is_junction", lambda: False)()):
            raise ValueError("Refusing a symlink/junction output ancestor: " + str(ancestor))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source-evidence", type=Path, required=True)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    repo = Path(__file__).resolve().parents[2]
    allowed = repo / "Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/Endministrator/Effects/MaterialInputsV1/ForceFieldVolumes"
    output = args.output or allowed
    reject_links(output)
    if output.resolve() != allowed.resolve():
        parser.error("Output must be the exact sole project's local-only ForceFieldVolumes directory.")
    payloads = prepare(args.source_evidence)
    # Check all destinations first. Native assets and independently generated
    # read-back reports can coexist; none of the four source files is replaced.
    for relative, data in payloads.items():
        target = output / relative
        reject_links(target)
        if target.exists() and (not target.is_file() or target.read_bytes() != data):
            raise ValueError("Refusing differing existing source content: " + str(target))
    created = 0
    for relative, data in payloads.items():
        target = output / relative
        if not target.exists():
            target.parent.mkdir(parents=True, exist_ok=True)
            temporary = target.with_name(target.name + ".staging")
            with temporary.open("xb") as stream:
                stream.write(data)
            os.replace(temporary, target)
            created += 1
        if target.read_bytes() != data:
            raise IOError("Staged source read-back differs: " + str(target))
    print(json.dumps({"output": str(output.resolve()), "filesVerified": len(payloads), "filesCreated": created,
                      "identity": IDENTITY, "payloadBytes": 18724, "mipCount": 5,
                      "unityExecuted": False, "forceFieldBehaviorVerified": False}, ensure_ascii=False))


if __name__ == "__main__":
    main()
