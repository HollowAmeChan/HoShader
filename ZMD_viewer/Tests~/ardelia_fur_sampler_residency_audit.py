#!/usr/bin/env python3
"""Audit Ardelia Fur source payloads against three captures without running a GPU.

The observed 32-bit creation hashes corroborate top mip + D3D11 descriptor;
they are not cryptographic proof of captured pixels or of lower mip contents.
Only this script and its local TestResults JSON are written.
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path
import re
import shlex
import struct

from fur_instruction_oracle import disassemble
from fur_resident_hash_audit import crc32c, desc_bytes, hex32, need, sha, source_payload


REPO = Path(__file__).resolve().parents[2]
SOURCE_ROOT = Path("D:/ZMD_unpack/work/ardelia_20261122/original-textures")
CAPTURE_ROOT = Path("D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI")
LINKS = Path("D:/ZMD_unpack/work/secondary_specular_validation/character-program-links.json")
OUTPUT = REPO / "Tests~/ZMD_viewer/UnityProject/TestResults/ArdeliaFurSource/fur-sampler-residency-audit.json"
VS = "2a196905f2a6b8f5"
PS = "6c2a09200fc882b9"
STAMPS = (("025910", 114), ("025956", 110), ("030028", 114))
TEXTURES = (
    (14, "_FurMap", "T_actor_ardelia_fur_01_M", "d45e5c03", 512, 1, False),
    (15, "_FurDyeMap", "T_actor_ardelia_fur_01_D", "71f76e51", 2048, 12, True),
    (16, "_FurDirMap", "T_actor_ardelia_fur_03_D", "abd764c3", 512, 10, True),
    (20, "_BumpMap", "T_actor_ardelia_fur_04_D", "05f2621c", 512, 10, True),
)
LOCKS = {
    "pixel": "871A71CA1C5B93F113083FCA06E91AFF1D177CC327B445E0891770AAC5197EE9",
    "vertex": "3E9E90C237F9AC952E154D822477CB1D8BE7A139A9C7039A03991DBB580D67DE",
}


def file_evidence(path: Path) -> dict:
    return {"path": str(path), "sha256": sha(path.read_bytes())}


def command(lines: list[str], event: int, name: str, slot: int | None = None) -> tuple[int, list[str]]:
    prefix = f"{event:06d} {name}("
    starts = [i for i, line in enumerate(lines)
              if line.startswith(prefix) and (slot is None or f"StartSlot:{slot}," in line)]
    need(len(starts) == 1, f"Expected one exact {event} {name} slot {slot} command.")
    first = starts[0]
    end = next((i for i in range(first + 1, len(lines)) if re.match(r"^\d{6} ", lines[i])), len(lines))
    return first + 1, lines[first:end]


def binding(capture: Path, event: int, slot: int, lines: list[str]) -> dict:
    prefix = f"{event:06d}-ps-t{slot}="
    files = list(capture.glob(prefix + f"*-vs={VS}-ps={PS}.dsc"))
    need(len(files) == 1, f"Expected one exact PS t{slot} descriptor in {capture}.")
    path = files[0]
    match = re.fullmatch(rf"{event:06d}-ps-t{slot}=([0-9a-f]{{8}})-vs={VS}-ps={PS}\.dsc", path.name)
    need(match is not None, "Unexpected descriptor filename.")
    resource_hash = match.group(1)
    desc = dict(token.split("=", 1) for token in shlex.split(path.read_text(encoding="utf-8").strip()))
    line, block = command(lines, event, "PSSetShaderResources", 0)
    bound = [(line + i, x) for i, x in enumerate(block) if re.match(rf"\s+{slot}: .*hash={resource_hash}$", x)]
    need(len(bound) == 1, f"t{slot} descriptor hash is not independently bound in its draw log.")
    siblings = sorted(p.suffix.lower() for p in capture.glob(path.stem + ".*"))
    return {"event": event, "slot": slot, "resourceHash": resource_hash,
            "descriptor": desc, "descriptorFile": file_evidence(path),
            "resourceLogLine": bound[0][0], "drawResourceFileExtensions": siblings,
            "capturedPixelPayloadPresentForBinding": any(x in (".dds", ".buf", ".bin") for x in siblings)}


def cbuffer_window(capture: Path, event: int, lines: list[str]) -> dict:
    line, block = command(lines, event, "PSSetConstantBuffers1", 1)
    need(len(block) == 2, "Unexpected CB1 bind command shape.")
    match = re.fullmatch(r"\s+1: resource=(0x[0-9A-Fa-f]+) hash=([0-9a-f]{8}) first_constant=(\d+) num_constants=(\d+)", block[1])
    need(match is not None, "CB1 dynamic subrange is not available in the log.")
    resource, resource_hash, first, count = match.groups()
    first, count = int(first), int(count)
    files = list(capture.glob(f"{event:06d}-ps-cb1={resource_hash}-vs={VS}-ps={PS}.buf"))
    need(len(files) == 1 and count > 26, "Expected one physical CB1 pool and row 26 in its selected window.")
    path = files[0]
    raw = path.read_bytes()
    offset, length = first * 16, count * 16
    need(offset + length <= len(raw), "CB1 selected window exceeds its physical capture pool.")
    window = raw[offset:offset + length]
    values = struct.unpack_from("<4f", window, 26 * 16)
    return {"resource": resource, "resourceHash": resource_hash, "bindingLogLine": line,
            "firstConstant": first, "numConstants": count, "physicalPool": file_evidence(path),
            "resolvedPoolPath": str(path.resolve()), "physicalPoolBytes": len(raw),
            "windowByteOffset": offset, "windowBytes": length, "windowSha256": sha(window),
            "row26": list(values), "globalMipBias": values[0], "row26PhysicalByteOffset": offset + 26 * 16}


def source_programs() -> dict:
    data = json.loads(LINKS.read_text(encoding="utf-8"))
    link = next(x for x in data["links"] if x["shader"] == "HGRP/CharacterNPR" and x["nativeEntry"] == 769)
    need(link["parameterEntry"] == 198, "Original Fur reflection association changed.")
    reflection = next(x for x in data["reflections"] if x["shader"] == link["shader"] and x["entry"] == 198)
    samplers = [b for s in reflection["descriptorSets"] for b in s["bindings"]
                if b["name"] == "s_linear_repeat_sampler" and b["descriptorType"] == 0]
    need(len(samplers) == 1 and samplers[0]["packedBinding"] == 130819
         and samplers[0]["packedInfo"] == 65537, "Serialized explicit Repeat sampler differs.")
    evidence = {}
    for program in link["dxbc"]:
        stage = program["stage"]
        need(program["sha256"] == LOCKS[stage], "Original DXBC lock changed.")
        path = Path(program["path"])
        asm = disassemble(path, LOCKS[stage].lower())
        if stage == "vertex":
            samples = [{"line": i + 1, "instruction": x.strip()} for i, x in enumerate(asm) if "sample_l_" in x and " t1." in x]
            need(len(samples) == 1 and ", s0, l(0.000000)" in samples[0]["instruction"], "VS FurDirMap is not exact SampleLevel 0 / s0.")
        else:
            samples = []
            for slot, _, _, _, _, _, _ in TEXTURES:
                rows = [{"line": i + 1, "instruction": x.strip()} for i, x in enumerate(asm)
                        if "sample_b_" in x and f" t{slot}." in x]
                need(len(rows) == 1 and ", s1, cb1[26].x" in rows[0]["instruction"], f"PS t{slot} does not use exact SampleBias / s1 / cb1[26].x.")
                samples.extend(rows)
        evidence[stage] = {"dxbc": file_evidence(path), "sampleInstructions": samples}
    calibration = REPO / "ZMD_URP/Documentation~/Archive/2026-11/Native2DSamplerAudit.md"
    return {"linkIndex": file_evidence(LINKS), "nativeEntry": 769, "reflectionEntry": 198,
            "keywords": link["keywords"], "serializedRepeatSampler": samplers[0],
            "repeatSamplerDecodedContract": "MinMagLinearMipPoint / Repeat",
            "decoderCalibrationDocument": file_evidence(calibration), "programs": evidence}


def run(args: argparse.Namespace) -> dict:
    need(crc32c(b"123456789") == 0xE3069283, "CRC32C standard check vector failed.")
    manifest_path = args.source_root / "unity_texture_payloads.json"
    material_path = args.source_root / "unity_material_inputs.json"
    settings_path = args.source_root / "unity_resource_settings.json"
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    need(manifest["sourceBuild"] == "20261016_66da2b09", "Unexpected source build.")
    materials = json.loads(material_path.read_text(encoding="utf-8"))["materials"]
    material = next(x for x in materials if x["name"] == "M_actor_ardelia_fur_02")
    slots = {x["name"]: x for x in material["textures"]}
    payloads = {x["name"]: x for x in manifest["textures"]}
    settings = {x["name"]: x for x in json.loads(settings_path.read_text(encoding="utf-8"))["textures"]}
    sources = {}
    for _, slot, name, _, size, mips, srgb in TEXTURES:
        need(slots[slot]["textureName"] == name, f"Exact source material {slot} binding differs.")
        payload = payloads[name]
        raw, evidence = source_payload(args.source_root, payload)
        setting = settings[name]
        need(payload["width"] == payload["height"] == size and payload["mipCount"] == mips
             and payload["sRGB"] == srgb, f"{name} original texture contract differs.")
        need(setting["width"] == setting["height"] == size and setting["sourceMipCount"] == mips
             and setting["sourceFormat"] == "BC7" and setting["sRGB"] == srgb, "Source texture sidecar contract differs.")
        sources[name] = (payload, raw, evidence, setting)
    captures = []
    for stamp, event in STAMPS:
        paths = list(args.capture_root.glob(f"FrameAnalysis-2026-11-16-{stamp}-*"))
        need(len(paths) == 1, f"Capture {stamp} is not unique.")
        capture = paths[0]
        log_path = capture / "log.txt"
        lines = log_path.read_text(encoding="utf-8-sig").splitlines()
        for stage, runtime in (("VS", VS), ("PS", PS)):
            _, shader = command(lines, event, stage + "SetShader")
            need(shader[0].endswith("hash=" + runtime), "The Fur draw bound a different runtime shader.")
        vs_line, vs_sampler = command(lines, event, "VSSetSamplers", 0)
        ps_line, ps_sampler = command(lines, event, "PSSetSamplers", 0)
        vs_handle = re.search(r"0: handle=(0x[0-9a-fA-F]+)", "\n".join(vs_sampler)).group(1)
        ps_handle = re.search(r"1: handle=(0x[0-9a-fA-F]+)", "\n".join(ps_sampler)).group(1)
        need(vs_handle == ps_handle, "VS s0 and PS s1 are not the same captured sampler handle.")
        cb = cbuffer_window(capture, event, lines)
        rows = []
        for slot, source_slot, name, expected, size, mip_count, srgb in TEXTURES:
            row = binding(capture, event, slot, lines)
            desc = row["descriptor"]
            need(int(desc["width"]) == int(desc["height"]) == size and int(desc["mips"]) == mip_count
                 and int(desc["array"]) == int(desc["msaa"]) == 1 and int(desc["msaa_quality"]) == 0,
                 f"t{slot} captured resource no longer matches the full source mip chain descriptor.")
            need(desc["format"] == ("BC7_UNORM_SRGB" if srgb else "BC7_UNORM"), "Captured sRGB format differs.")
            payload, raw, evidence, setting = sources[name]
            top = raw[:payload["mips"][0]["bytes"]]
            descriptor = desc_bytes(desc)
            actual = crc32c(descriptor, crc32c(top))
            descriptor_only = crc32c(descriptor)
            changed = crc32c(descriptor, crc32c(bytes([top[0] ^ 1]) + top[1:]))
            need(hex32(actual) == row["resourceHash"] == expected, "Top mip + descriptor CRC32C does not match captured binding hash.")
            need(actual != descriptor_only and actual != changed, "CRC negative control unexpectedly matched.")
            lower_mutation = None
            if mip_count > 1:
                altered = bytearray(raw)
                altered[len(top)] ^= 1
                lower_mutation = crc32c(descriptor, crc32c(altered[:len(top)])) == actual
                need(lower_mutation, "Top-mip calculation unexpectedly includes lower mip bytes.")
            row.update({"sourceSlot": source_slot, "sourceTexture": name, "source": evidence,
                        "sourceTextureSetting": setting, "sourceTextureST": slots[source_slot],
                        "firstSourceMip": 0, "fullSourceDimensionsAndMipCountMatch": True,
                        "topMipBytes": len(top), "topMipSha256": sha(top),
                        "topMipPlusDescriptorCRC32C": hex32(actual),
                        "fullChainPlusDescriptorCRC32C": hex32(crc32c(descriptor, crc32c(raw))),
                        "descriptorOnlyCRC32C": hex32(descriptor_only), "oneChangedTopByteCRC32C": hex32(changed),
                        "lowerMipMutationLeavesTopHashUnchanged": lower_mutation,
                        "lowerMipMutationNotApplicableReason": "Single-mip texture has no lower mip." if mip_count == 1 else None,
                        "matched": True})
            rows.append(row)
        # VS samples the identical Dir resource at explicit LOD 0.
        vs_desc = list(capture.glob(f"{event:06d}-vs-t1=abd764c3-vs={VS}-ps={PS}.dsc"))
        need(len(vs_desc) == 1 and vs_desc[0].read_bytes() == Path(rows[2]["descriptorFile"]["path"]).read_bytes(),
             "VS t1 Dir descriptor differs from PS t16.")
        captures.append({"directory": str(capture), "event": event, "log": file_evidence(log_path),
                         "constantBuffer1": cb, "samplers": {"vsS0LogLine": vs_line, "psS1LogLine": ps_line,
                         "sameCapturedHandle": vs_handle, "sameHandleProven": True},
                         "vsDirDescriptor": file_evidence(vs_desc[0]), "textures": rows})
    ini = args.capture_root / "d3dx.ini"
    ini_text = ini.read_text(encoding="utf-8-sig")
    need(re.search(r"(?m)^texture_hash\s*=\s*0\s*$", ini_text)
         and re.search(r"(?m)^track_texture_updates\s*=\s*0\s*$", ini_text), "Cached EFMI hash settings changed.")
    return {"schema": "endfield-ardelia-fur-sampler-residency-audit-v1", "passed": True,
            "status": "FULL_SIZE_DESCRIPTOR_AND_TOP_MIP_CRC32C_CORROBORATED", "sourceBuild": manifest["sourceBuild"],
            "sourceMaterial": {"name": material["name"], "manifest": file_evidence(material_path)},
            "sourcePayloadManifest": file_evidence(manifest_path), "sourceTextureSettingsManifest": file_evidence(settings_path),
            "sourcePrograms": source_programs(), "captures": captures,
            "cachedEFMIIni": {**file_evidence(ini), "texture_hash": 0, "track_texture_updates": 0},
            "proofScope": {"captureCount": 3, "textureMatches": 12, "allFirstSourceMipZero": True,
                           "anyResidentSubchainAdaptationRequiredByObservedDescriptor": False,
                           "cryptographicCapturedByteParityProven": False, "lowerMipBytesObserved": False,
                           "runtimeUpdatedGPUBytesProven": False, "liveSamplerCreationDescriptorCaptured": False},
            "limits": [
                "CRC32C is a 32-bit non-cryptographic resource creation hash; collisions are possible.",
                "Only descriptor files are present for these draw texture bindings; no captured texture pixel SHA256 exists.",
                "The corroborated calculation observes only the source top mip. Matching full-size descriptors does not prove lower-mip bytes.",
                "Current cached texture_hash=0 and track_texture_updates=0 are recorded, not proven historical capture settings; creation hashes need not describe later GPU updates.",
                "Sampler filter/address interpretation comes from original serialized reflection and the existing stock encoding calibration; logs independently prove VS s0 and PS s1 use the same handle but do not expose its live creation descriptor.",
                "No Unity, game, GPU rendering, or native draw replay is performed by this audit."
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
    print(json.dumps({"passed": result["passed"], "status": result["status"],
                      "matches": result["proofScope"]["textureMatches"],
                      "mipBiases": [c["constantBuffer1"]["globalMipBias"] for c in result["captures"]],
                      "output": str(args.output)}, ensure_ascii=True))


if __name__ == "__main__":
    main()
