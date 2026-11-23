#!/usr/bin/env python3
"""Audit the capture hash of Akekuri's source-derived resident FurMap.

This is a local, offline CRC32C corroboration, NOT a cryptographic proof of
captured texture bytes. No game, Unity editor, GPU capture, or network is used.
The cached XXMI source contains the DataHash -> DescHash call chain, but not
the body of CalcTexture2DDataHash. Two independently bound BC7 source textures
therefore serve as positive controls for the observed top-mip calculation.
"""

from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import shlex
import struct


REPO = Path(__file__).resolve().parents[2]
CAPTURE_ROOT = Path(r"D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI")
SOURCE_ROOT = REPO / "Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/Akekuri/OriginalTextures"
OUTPUT = REPO / "Tests~/ZMD_viewer/UnityProject/TestResults/AkekuriFurNative/fur-resident-hash-audit.json"
CACHED_SOURCE = Path(r"D:/ZMD_unpack/work/live_capture_20261114/efmi-shader-identities/sources/XXMI-Libs-Package")
BUILD = "20261016_66da2b09"
SOURCE_SHA = "9EAB6076C307B4F2480715C77BBD600838B52BDE7DFD4D1F1FDD5EF92C822790"
RESIDENT_SHA = "7BE044A124B667CECCDEDD62CEFCD60102CAED180A319005CFABB0A5DFA322D1"
VS = "1a35d3c7704c57ff"
PS = "587dae3af5b76673"
STAMPS = ("031543", "031607", "031629")
# Exact source material slots, not size-only texture guesses. t15 and t19 are
# the two independent BC7 controls alongside t14's streamed FurMap candidate.
TEXTURES = (
    (14, "_FurMap", "T_actor_karin_fur_01_M", 2, "e7ee6624"),
    (15, "_FurDirMap", "T_actor_karin_hair_01_M", 0, "af5bff70"),
    (19, "_BaseMap", "T_actor_karin_hair_01_D", 0, "78b8b7d4"),
)
DXGI = {"BC7_UNORM": 98, "BC7_UNORM_SRGB": 99}


def need(condition: bool, message: str) -> None:
    if not condition:
        raise ValueError(message)


def sha(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest().upper()


def crc_table() -> tuple[int, ...]:
    values = []
    for value in range(256):
        for _ in range(8):
            value = (value >> 1) ^ (0x82F63B78 if value & 1 else 0)
        values.append(value)
    return tuple(values)


CRC = crc_table()


def crc32c(data: bytes, seed: int = 0) -> int:
    value = seed ^ 0xFFFFFFFF
    for byte in data:
        value = CRC[(value ^ byte) & 255] ^ (value >> 8)
    return value ^ 0xFFFFFFFF


def hex32(value: int) -> str:
    return f"{value:08x}"


def desc_bytes(desc: dict) -> bytes:
    need(desc["type"] == "Texture2D" and desc["format"] in DXGI,
         "Only the audited BC7 Texture2D descriptor contract is supported.")
    need(desc["usage"] == "DEFAULT" and desc["bind_flags"] == "shader_resource"
         and int(desc["cpu_access_flags"]) == 0 and int(desc["misc_flags"]) == 0,
         "Unexpected texture creation descriptor fields.")
    return struct.pack("<11I", *(int(desc[k]) for k in ("width", "height", "mips", "array")),
                       DXGI[desc["format"]], int(desc["msaa"]), int(desc["msaa_quality"]), 0, 8, 0, 0)


def source_payload(root: Path, payload: dict) -> tuple[bytes, dict]:
    path = (root / payload["relativePath"]).resolve()
    need(path.is_relative_to((root / "RawTextures").resolve()), "Payload escaped its RawTextures directory.")
    data = path.read_bytes()
    need(payload["status"] == "exported" and payload["format"] == "BC7", "Expected an exported original BC7 texture.")
    need(len(data) == payload["bytes"] and sha(data) == payload["sha256"].upper(), "Original texture payload hash/size differs.")
    end = 0
    for level, mip in enumerate(payload["mips"]):
        need(mip["level"] == level and mip["offset"] == end, "Original mip layout is not contiguous.")
        end += mip["bytes"]
        need(sha(data[mip["offset"]:end]) == mip["sha256"].upper(), "Original mip hash differs.")
    need(end == len(data), "Unexpected bytes outside the original mip chain.")
    return data, {"path": str(path), "bytes": len(data), "sha256": sha(data)}


def binding(capture: Path, slot: int, log: str) -> dict:
    files = list(capture.glob(f"*-ps-t{slot}=*-vs={VS}-ps={PS}.dsc"))
    need(len(files) == 1, f"Expected one exact Fur PS t{slot} descriptor in {capture}.")
    path = files[0]
    match = re.fullmatch(rf"(\d{{6}})-ps-t{slot}=([0-9a-f]{{8}})-vs={VS}-ps={PS}\.dsc", path.name)
    need(match is not None, "Unexpected captured descriptor name.")
    event, resource_hash = match.groups()
    descriptor_text = path.read_text(encoding="utf-8").strip()
    desc = dict(token.split("=", 1) for token in shlex.split(descriptor_text))
    lines = log.splitlines()
    shader_lines = [(i + 1, line) for i, line in enumerate(lines)
                    if line.startswith(event + " PSSetShader(") and line.endswith("hash=" + PS)]
    need(len(shader_lines) == 1, "The selected event did not bind the exact original Fur PS.")
    resource_lines = []
    in_resources = False
    for i, line in enumerate(lines):
        if re.match(r"^\d{6} ", line):
            in_resources = line.startswith(event + " PSSetShaderResources(")
        if in_resources and re.match(rf"\s+{slot}: .*hash={resource_hash}$", line):
            resource_lines.append(i + 1)
    need(len(resource_lines) == 1, "The captured texture hash is not independently present in its draw's resource-bind log.")
    return {"event": int(event), "slot": slot, "resourceHash": resource_hash,
            "descriptorPath": str(path), "descriptorSha256": sha(path.read_bytes()),
            "descriptor": desc, "shaderLogLine": shader_lines[0][0], "resourceLogLine": resource_lines[0]}


def run(args: argparse.Namespace) -> dict:
    need(crc32c(b"123456789") == 0xE3069283, "CRC32C implementation failed the standard check vector.")
    manifest_path = args.source_root / "unity_texture_payloads.json"
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    need(manifest["schema"] == "endfield-unity-texture-payloads-v1" and manifest["sourceBuild"] == BUILD,
         "Require the audited source-build payload manifest.")
    material_path = args.source_root.parent / "material_properties.json"
    materials = json.loads(material_path.read_text(encoding="utf-8"))["materials"]
    material = next(item for item in materials if item["name"] == "M_actor_karin_fur_01")
    source_slots = {item["slot"]: item.get("texture_name") for item in material["texture_slots"]}
    payloads = {item["name"]: item for item in manifest["textures"]}
    sources = {}
    for _, source_slot, name, mip, _ in TEXTURES:
        need(source_slots.get(source_slot) == name, f"The exact Fur material no longer binds {source_slot} to {name}.")
        payload = payloads[name]
        data, evidence = source_payload(args.source_root, payload)
        selected = payload["mips"][mip]
        resident = data[selected["offset"]:]
        if mip == 2:
            need(sha(data) == SOURCE_SHA and len(data) == 21872 and payload["width"] == 128
                 and payload["height"] == 128 and payload["mipCount"] == 8, "The full FurMap source lock differs.")
            need(selected["offset"] == 20480 and selected["bytes"] == 1024
                 and len(resident) == 1392 and sha(resident) == RESIDENT_SHA, "The FurMap mip2-7 slice lock differs.")
        sources[name] = (payload, selected, resident, evidence)
    captures = []
    for stamp in STAMPS:
        paths = list(args.capture_root.glob(f"FrameAnalysis-2026-11-16-{stamp}-*"))
        need(len(paths) == 1, f"Capture timestamp {stamp} is not unique.")
        capture = paths[0]
        log_path = capture / "log.txt"
        log_bytes = log_path.read_bytes()
        log = log_bytes.decode("utf-8-sig")
        rows = []
        for slot, source_slot, name, first_mip, expected in TEXTURES:
            row = binding(capture, slot, log)
            payload, selected, resident, evidence = sources[name]
            desc = row["descriptor"]
            need(int(desc["width"]) == selected["width"] and int(desc["height"]) == selected["height"]
                 and int(desc["mips"]) == payload["mipCount"] - first_mip and int(desc["array"]) == 1
                 and int(desc["msaa"]) == 1 and int(desc["msaa_quality"]) == 0,
                 "Selected source mip chain does not match the captured descriptor.")
            need(desc["format"] == ("BC7_UNORM_SRGB" if payload["sRGB"] else "BC7_UNORM"), "Captured linear/sRGB format differs.")
            top = resident[:selected["bytes"]]
            descriptor = desc_bytes(desc)
            actual = crc32c(descriptor, crc32c(top))
            descriptor_only = crc32c(descriptor)
            all_mips = crc32c(descriptor, crc32c(resident))
            changed_top = bytes([top[0] ^ 1]) + top[1:]
            top_negative = crc32c(descriptor, crc32c(changed_top))
            need(hex32(actual) == row["resourceHash"] == expected, "Source top-mip CRC32C does not match the captured resource hash.")
            need(descriptor_only != actual and top_negative != actual, "Negative controls unexpectedly match.")
            tail = bytearray(resident)
            tail[selected["bytes"]] ^= 1
            tail_invisible = crc32c(descriptor, crc32c(bytes(tail[:selected["bytes"]]))) == actual
            need(tail_invisible, "The calculation unexpectedly includes lower mip bytes.")
            row.update({"sourceSlot": source_slot, "sourceTexture": name, "source": evidence,
                        "firstSourceMip": first_mip, "selectedSourceOffset": selected["offset"],
                        "topMipBytes": len(top), "topMipSha256": sha(top), "residentChainBytes": len(resident),
                        "residentChainSha256": sha(resident), "topMipDataCRC32C": hex32(crc32c(top)),
                        "topMipPlusDescriptorCRC32C": hex32(actual), "descriptorOnlyCRC32C": hex32(descriptor_only),
                        "fullChainPlusDescriptorCRC32C": hex32(all_mips),
                        "oneChangedTopByteCRC32C": hex32(top_negative),
                        "lowerMipMutationLeavesTopHashUnchanged": tail_invisible, "matched": True})
            rows.append(row)
        captures.append({"directory": str(capture), "logPath": str(log_path), "logSha256": sha(log_bytes), "textures": rows})
    source_evidence = []
    for relative in ("util.h", "DirectX11/HackerDevice.cpp", "DirectX11/FrameAnalysis.cpp"):
        path = CACHED_SOURCE / relative
        source_evidence.append({"path": str(path), "sha256": sha(path.read_bytes())})
    ini = args.capture_root / "d3dx.ini"
    ini_text = ini.read_text(encoding="utf-8-sig")
    need(re.search(r"(?m)^texture_hash\s*=\s*0\s*$", ini_text) is not None
         and re.search(r"(?m)^track_texture_updates\s*=\s*0\s*$", ini_text) is not None,
         "Current cached EFMI texture hash settings changed; reassess hash provenance.")
    return {"schema": "endfield-akekuri-fur-resident-crc32c-audit-v1", "sourceBuild": BUILD,
            "passed": True, "status": "TOP_MIP_CRC32C_CORROBORATED", "captures": captures,
            "payloadManifest": {"path": str(manifest_path), "sha256": sha(manifest_path.read_bytes())},
            "sourceMaterial": {"path": str(material_path), "sha256": sha(material_path.read_bytes())},
            "hashSourceEvidence": source_evidence,
            "cachedEFMIIni": {"path": str(ini), "sha256": sha(ini.read_bytes()), "texture_hash": 0, "track_texture_updates": 0},
            "proofScope": {"threeCaptureFurHashesMatch": True, "positiveBC7ControlsPerCapture": 2,
                           "cryptographicCapturedByteParityProven": False, "lowerMipBytesObserved": False,
                           "runtimeUpdatedGPUBytesProven": False},
            "limits": [
                "The 32-bit non-cryptographic resource hash can collide; no captured pixel payload or captured SHA256 exists.",
                "Only the resident top mip enters this corroborated calculation. A changed lower mip leaves the hash unchanged.",
                "The cached CreateTexture2D code hashes initial data then description. With texture update tracking disabled, creation hash need not describe later GPU bytes.",
                "Current cached d3dx.ini is recorded as corroboration, not proven to be the exact historical configuration file used by every capture.",
                "Cached source lacks CalcTexture2DDataHash/CalcTexture2DDescHash definitions. The exact calculation is corroborated by FurMap plus two separately bound BC7 controls, not certified as a complete implementation of every XXMI hash version.",
                "Source-derived mip2-7 remains a candidate for the full captured mip chain; the new evidence specifically strengthens its top-mip identity."
            ]}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source-root", type=Path, default=SOURCE_ROOT)
    parser.add_argument("--capture-root", type=Path, default=CAPTURE_ROOT)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    result = run(args)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"passed": result["passed"], "status": result["status"], "captures": len(result["captures"]),
                      "matches": sum(len(capture["textures"]) for capture in result["captures"]),
                      "output": str(args.output)}, ensure_ascii=True))


if __name__ == "__main__":
    main()
