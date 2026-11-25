#!/usr/bin/env python3
"""Audit captured, active Emission Color transport; no Unity/GPU or asset writes.

Only this script and the sole validation project's TestResults report are owned.
The selected three actors are linked by existing exact mesh/program evidence;
other DTO-only emission materials are explicitly not promoted to this contract.
"""
from __future__ import annotations

import hashlib
import json
from pathlib import Path
import re
import struct
import sys

sys.dont_write_bytecode = True
from fur_instruction_oracle import disassemble
from fur_resident_hash_audit import crc32c
from hair_normal_variant_source_audit import capture_window

REPO = Path(__file__).resolve().parents[2]
PROJECT = REPO / "Tests~/ZMD_viewer/UnityProject"
SOURCE = Path("D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1")
COMPARISON = Path("D:/ZMD_unpack/work/perlica_lifeng_akekuri_capture_comparison.json")
LINKS = Path("D:/ZMD_unpack/work/secondary_specular_validation/character-program-links.json")
INDEX = Path("D:/ZMD_unpack/work/live_capture_20261114/capture-shader-identity-20261115/original-shader-fnv64-index.json")
OUTPUT = PROJECT / "TestResults/EmissionColorTransport/source-audit.json"
ACTORS = {"akekuri": "Akekuri", "pelica": "Pelica", "lifeng": "Lifeng"}
MATERIALS = {"akekuri": "M_actor_karin_cloth_01", "pelica": "M_actor_pelica_cloth_02", "lifeng": "M_actor_lifeng_cloth_02"}
PS = "c459aece0e923e44"
PS_SHA = "374c588943f910c24e7884c5265bf9969d2e85786c7b30b0f005c3f83f9cdc8a"


def need(value, message):
    if not value:
        raise ValueError(message)


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def proof(path):
    raw = path.read_bytes()
    return {"path": str(path), "bytes": len(raw), "sha256": sha(raw)}


def f32(value):
    return struct.unpack("<f", struct.pack("<f", value))[0]


def bits(values):
    return [f"{struct.unpack('<I', struct.pack('<f', x))[0]:08x}" for x in values]


def author_linear_reference(value):
    # Diagnostic color-encoding corroboration only. This double-precision CPU
    # expression is not a native GPU output oracle or Unity Color.linear clone.
    return value / 12.92 if value <= .04045 else ((value + .055) / 1.055) ** 2.4


def current_material(path):
    text = path.read_text(encoding="utf-8-sig")
    match = re.search(r"^    - _EmissionColor: \{r: ([^,]+), g: ([^,]+), b: ([^,]+), a: ([^}]+)\}", text, re.M)
    need(match is not None, "Current EmissionColor is missing")
    floats = {name: f32(float(value)) for name, value in re.findall(r"^    - (_\w+): ([\-+0-9.eE]+)$", text, re.M)}
    return {"proof": proof(path), "savedEmissionColor": [f32(float(x)) for x in match.groups()],
            "emissionStrength": floats["_EmissionStrength"], "nativeIllumination": floats.get("_NativeIllumination", 0),
            "boundary": "Serialized HDR Color plus current source code observation; this script performs no target GPU uniform readback."}


def texture_contract(actor_root, material):
    slot = next(t for t in material["texture_slots"] if t["slot"] == "_EmissionMap")
    name = slot["texture_name"]
    root = actor_root / "OriginalTextures"
    payload = next(t for t in read(root / "unity_texture_payloads.json")["textures"] if t["name"] == name)
    settings = next(t for t in read(root / "unity_resource_settings.json")["textures"] if t["name"] == name)
    raw_path = root / payload["relativePath"]
    if not raw_path.exists():
        raw_path = root / "RawTextures" / (name + ".bytes")
    raw = raw_path.read_bytes()
    need(sha(raw) == payload["sha256"].lower() and payload["format"] == "BC7" and payload["sRGB"], "Source emission payload/format differs")
    asset = actor_root / "SourceTextures" / (name + ".asset")
    yaml = asset.read_text(encoding="utf-8-sig")
    match = re.search(r"^  _typelessdata: ([0-9a-fA-F]+)$", yaml, re.M)
    need(match is not None and bytes.fromhex(match[1]) == raw, "Current Texture2D payload differs from complete source BC7 mip chain")
    return {"name": name, "sourceSlot": "_EmissionMap", "textureSlot": 19, "payload": proof(raw_path), "asset": proof(asset),
            "payloadManifest": proof(root / "unity_texture_payloads.json"), "resourceSettings": proof(root / "unity_resource_settings.json"),
            "format": payload["format"], "sRGB": payload["sRGB"], "width": payload["width"], "height": payload["height"],
            "mipCount": payload.get("mipCount", len(payload["mips"])), "settings": settings,
            "fullTargetPayloadEqualsSource": True}, raw, payload


def run():
    comparison, links, index = read(COMPARISON), read(LINKS), read(INDEX)
    original = next(x for x in index if x["runtimeHash"] == PS)
    need(original["sha256"] == PS_SHA, "Original selected program changed")
    link = next(x for x in links["links"] if x["shader"] == "HGRP/CharacterNPR" and x["nativeEntry"] == 667)
    need(link["parameterEntry"] == 114 and link["passName"] == "ForwardLit" and "_EMISSION" in link["keywords"], "Exact native/reflection/active keyword differs")
    need(next(x for x in link["dxbc"] if x["stage"] == "pixel")["sha256"].lower() == PS_SHA, "Selected source link does not match actual runtime PS")
    ref = next(x for x in links["reflections"] if x["shader"] == link["shader"] and x["entry"] == 114)
    parameters = {p["name"]: p for c in ref["constantBuffers"] for p in c["parameters"]}
    need(parameters["_EmissionColor"]["byteOffset"] == 112 and parameters["_EmissionBrightness"]["byteOffset"] == 28, "Original material field offsets changed")
    binding = next(b for section in ref["descriptorSets"] for b in section["bindings"] if b["name"] == "_EmissionMap")
    need((binding["packedBinding"] >> 16) & 255 == 19, "Original EmissionMap slot changed")
    asm = disassemble(Path(original["path"]), PS_SHA, 0x80)
    samples = [(n, x) for n, x in enumerate(asm, 1) if x.startswith("sample_b_") and " t19." in x]
    need(len(samples) == 1 and ", s1, cb1[26].x" in samples[0][1], "Original emission SampleBias/sampler differs")
    consumers = [(n, x) for n, x in enumerate(asm, 1) if "cb6[7].xyzx" in x]
    need(len(consumers) == 1 and consumers[0][1] == "mul r9.xyz, r9.xyzx, cb6[7].xyzx", "Original RGB color consumer differs")
    source_shader = SOURCE / "HGRP_CharacterNPR/serialized_shader.json"
    emission_property = next(p for p in read(source_shader)["m_PropInfo"]["m_Props"] if p["m_Name"] == "_EmissionColor")
    need(emission_property["m_Type"] == 0 and emission_property["m_Flags"] == 0 and not emission_property["m_Attributes"], "Selected source EmissionColor is no longer ordinary Color")
    shader = REPO / "ZMD_URP/Runtime/Shaders/EndfieldCharacter.shader"
    need('[HDR] _EmissionColor("Emission Color", Color)' in shader.read_text(encoding="utf-8-sig"), "Target EmissionColor HDR contract changed")
    materials = {}; raw_textures = {}; payloads = {}; rows = []
    for actor, folder in ACTORS.items():
        actor_root = PROJECT / "Assets/EndfieldLocal" / folder
        dto_path = actor_root / "material_properties.json"
        m = next(m for m in read(dto_path)["materials"] if m["name"] == MATERIALS[actor])
        floats = {x["name"]: x["value"] for x in m["floats"]}
        color = next(x["value"] for x in m["colors"] if x["name"] == "_EmissionColor")
        author = [f32(color[k]) for k in ("R", "G", "B", "A")]
        need(m["shader_name"] == "HGRP/CharacterNPR" and "_EMISSION" in m["valid_keywords"] and floats["_UseEmission"] == 1 and floats["_EmissionBrightness"] > 0, "Source emission branch is not active")
        texture, raw_textures[actor], payloads[actor] = texture_contract(actor_root, m)
        materials[actor] = {"name": m["name"], "shader": m["shader_name"], "sourceDTO": proof(dto_path), "sourceKeywords": m["valid_keywords"],
            "authorRGBA": author, "authorFloat32Bits": bits(author), "brightness": f32(floats["_EmissionBrightness"]), "texture": texture,
            "current": current_material(actor_root / "Materials" / (m["name"] + ".mat"))}
    for captured in comparison["captures"]:
        actor = captured.get("actor")
        if actor not in ACTORS:
            continue
        for draw in captured["meshDraws"]:
            if draw["ps"] != PS or MATERIALS[actor] not in draw["sourceRenderer"]["materials"]:
                continue
            need(draw["sourceRenderer"]["enabled"] and draw["sourceRenderer"]["activeSelf"] and draw["submeshIndex"] == 0, "Selected source renderer/submesh is inactive")
            cap = Path(captured["capture"]); log = cap / "log.txt"
            need(sha(log.read_bytes()) == captured["captureLogSha256"], "Capture log identity changed")
            lines = log.read_text(encoding="utf-8-sig").splitlines()
            window, cb = capture_window(cap, draw["event"], draw["vs"], draw["ps"], lines, 6, {})
            rgba = list(struct.unpack_from("<4f", window, 112)); brightness = struct.unpack_from("<f", window, 28)[0]
            need(brightness == materials[actor]["brightness"] and brightness > 0 and rgba[3] == materials[actor]["authorRGBA"][3], "Actual color alpha/brightness differs from source material")
            texture = draw["textureDescriptors"]["ps-t19"]; desc = texture["descriptor"]; payload = payloads[actor]
            need(desc["format"] == "BC7_UNORM_SRGB" and desc["width"] == payload["width"] and desc["height"] == payload["height"] and desc["mips"] == len(payload["mips"]), "Actual emission texture descriptor differs")
            top = raw_textures[actor][:payload["mips"][0]["bytes"]]
            packed_desc = struct.pack("<11I", desc["width"], desc["height"], desc["mips"], 1, 99, 1, 0, 0, 8, 0, 0)
            resource_crc = f"{crc32c(packed_desc, crc32c(top)):08x}"
            need(resource_crc == texture["hash"], "Original top-payload plus actual descriptor does not match captured EmissionMap hash")
            reference = [author_linear_reference(x) for x in materials[actor]["authorRGBA"][:3]]
            linear_error = max(abs(x - y) for x, y in zip(reference, rgba))
            need(linear_error <= 2e-7, "Captured source color does not corroborate ordinary author-linear transport")
            rows.append({"actor": ACTORS[actor], "material": MATERIALS[actor], "capture": str(cap), "event": draw["event"],
                "mesh": draw["mesh"], "sourceRenderer": draw["sourceRenderer"], "submesh": draw["submeshIndex"], "runtimeVS": draw["vs"], "runtimePS": draw["ps"],
                "log": proof(log), "materialCB": cb, "capturedRGBA": rgba, "capturedFloat32Bits": bits(rgba), "capturedBrightness": brightness,
                "sourceEmissionColorByteOffset": 112, "sourceBrightnessByteOffset": 28,
                "texture": texture, "topMipPlusDescriptorCRC32C": resource_crc, "textureIdentityBoundary": "Top mip CRC corroboration and complete source/target payload identity; no exported captured GPU texel chain.",
                "authorLinearDoubleReferenceRGB": reference, "authorLinearReferenceMaxAbsError": linear_error,
                "rawAuthorMaxAbsDifference": max(abs(x-y) for x,y in zip(materials[actor]["authorRGBA"][:3], rgba)),
                "savedHDRColorMaxAbsDifference": max(abs(x-y) for x,y in zip(materials[actor]["current"]["savedEmissionColor"][:3], rgba)),
                "passed": True})
    need(len(rows) == 12 and all(sum(x["actor"] == name for x in rows) == count for name, count in [("Akekuri", 3), ("Pelica", 3), ("Lifeng", 6)]), "Require exact3+3+6 original executions")
    for actor in ACTORS:
        captured = [r for r in rows if r["actor"] == ACTORS[actor]]
        need(len({tuple(r["capturedFloat32Bits"]) for r in captured}) == 1, "Same source material has different captured color")
        materials[actor]["capturedRGBA"] = captured[0]["capturedRGBA"]
        materials[actor]["captureExecutions"] = len(captured)
        materials[actor]["requiresNonidentitySourceColorTransport"] = captured[0]["rawAuthorMaxAbsDifference"] > 1e-5
    other_active = []
    for p in sorted((PROJECT / "Assets/EndfieldLocal").glob("*/material_properties.json")):
        for m in read(p).get("materials", []):
            f = {x["name"]: x["value"] for x in m.get("floats", [])}
            if "_EMISSION" in m.get("valid_keywords", []) and f.get("_UseEmission", 0) > .5 and m["name"] not in MATERIALS.values():
                other_active.append({"actor": p.parent.name, "material": m["name"], "brightness": f.get("_EmissionBrightness"),
                    "status": "DTO-only inventory; no source-program/CB qualification by this report; do not generalize a conversion from texture presence."})
    return {"schema": "endfield-character-emission-color-transport-source-v1", "passed": True, "sourceBuild": "20261016_66da2b09",
        "scope": "Offline exact source-program/reflection/active material/physical CB/texture identity and current saved HDR input observations. No Unity/GPU, CPU expected shader RGB, Forward/image/raster or deployment acceptance.",
        "inputs": [proof(Path(__file__)), proof(COMPARISON), proof(LINKS), proof(INDEX)],
        "program": {"runtimePS": PS, "sourcePS": proof(Path(original["path"])), "link": link, "reflectionSHA256": ref["sha256"],
            "emissionColor": parameters["_EmissionColor"], "brightness": parameters["_EmissionBrightness"], "textureBinding": binding,
            "sourceSample": {"line": samples[0][0], "instruction": samples[0][1]}, "sourceRGBColorConsumer": {"line": consumers[0][0], "instruction": consumers[0][1]},
            "sourceShader": proof(source_shader), "sourceEmissionColorProperty": emission_property},
        "materials": materials, "captures": rows, "activeCases": [{"actor": r["actor"], "material": r["material"], "sourceShader": "HGRP/CharacterNPR", "runtimePS": PS, "sourcePSSHA256": PS_SHA, "nativeEntry": 667, "reflectionEntry": 114, "capture": r["capture"], "event": r["event"], "materialCB": r["materialCB"], "expectedCBRGBA": r["capturedRGBA"], "expectedCBFloat32Bits": r["capturedFloat32Bits"], "capturedBrightness": r["capturedBrightness"], "sourceColorByteOffset": 112, "sourceBrightnessByteOffset": 28, "passed": True} for r in rows], "otherActiveDTOMaterialsNotPromoted": other_active,
        "targetSnapshot": {"shader": proof(shader), "targetEmissionColorHDR": True,
            "genericImporter": proof(REPO / "ZMD_viewer/Editor/EndfieldFormalActorImporter.cs"),
            "consumer": proof(REPO / "ZMD_URP/Runtime/Shaders/EndfieldLighting.hlsl"),
            "observationOnly": "Current implementation/asset identities may change after repair. Passed means source evidence checks passed, not that observed target inputs already match."},
        "minimumRepair": "For individually qualified material/program/source-color identities, convert immutable author EmissionColor to linear once when targeting the HDR Color in Linear space; preserve alpha, original active brightness and texture payload. Existing EndfieldOriginalMaterials captured contract does not automatically apply to the generic actor importer.",
        "limits": ["CPU standard-sRGB diagnostic reference uses double precision; original CB is authoritative, not that expression or its last bits.",
            "No target GPU Color property readback or real Forward contribution measured here. Existing HDR transport GPU evidence must be linked independently.",
            "Lifeng white emission is an identity-color control; it does not independently discriminate conversion.",
            "Only12 source executions of the three named materials/one exact PS are qualified; unrelated fields/families/builds and other DTO-only emission materials remain unqualified."]}


def main():
    result = run()
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    OUTPUT.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"passed": result["passed"], "captures": len(result["captures"]), "materials": list(result["materials"]), "output": str(OUTPUT)}, ensure_ascii=False))


if __name__ == "__main__":
    main()
