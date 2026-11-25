#!/usr/bin/env python3
"""Audit Rossi Cloth03's active RS selector from existing files, without Unity/GPU.

Writes only the sole validation project's TestResults/RossiSpecRamp directory.
This establishes program, binding, source-value and original instruction evidence;
it is not a hardware texture replay, production shader test or captured-frame match.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import shlex
import struct

from ardelia_captured_lighting_audit import command, need, one, proof
from fur_instruction_oracle import disassemble, source_slice


REPO = Path(__file__).resolve().parents[2]
PROJECT = REPO / "Tests~/ZMD_viewer/UnityProject"
SOURCE = Path("D:/ZMD_unpack/work/rossi_20261122")
CAPTURES = Path("D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI")
LINKS = Path("D:/ZMD_unpack/work/secondary_specular_validation/character-program-links.json")
INDEX = Path("D:/ZMD_unpack/work/live_capture_20261114/capture-shader-identity-20261115/original-shader-fnv64-index.json")
PS = "1c713293230ca0d6"
VS = "1479b2b594b9c91a"
PS_SHA = "cb4d9e01dbbacef0ef4b634554ceb597d2728810675656f63bb1b73d7ab1c7ac"
RS_SHA = "8e5c45196a01b785fc02897688f87028d20b15b082d2474dd95739be127b9a69"
MATERIAL = "M_actor_wulfa_cloth_03"
TEXTURE = "T_actor_wulfa_cloth_03_RS"
MESH = "S_actor_wulfa_cloth_03_lod0"
WINDOW = (2339072, 512, "10061a5c5a7dd33b8f320bd7c4be784c5b7e43a34dcd68845f2f956a0705d916")


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def fnv0(raw):
    value = 0
    for byte in raw:
        value = ((value * 0x100000001B3) ^ byte) & 0xFFFFFFFFFFFFFFFF
    return f"{value:016x}"


def captured_material(cap, lines, event):
    line, block = command(lines, event, "PSSetConstantBuffers1", 6)
    need(len(block) == 2, "Unexpected material CB binding shape")
    match = re.fullmatch(r"\s+6: resource=(0x[\da-fA-F]+) hash=([\da-f]{8}) first_constant=(\d+) num_constants=(\d+)", block[1])
    need(match is not None, "Material CB subrange is not available")
    handle, hash32, first, count = match.groups()
    offset, size = int(first) * 16, int(count) * 16
    path = one(cap.glob(f"{event:06d}-ps-cb6={hash32}-vs={VS}-ps={PS}.buf"), "Unique material pool missing")
    pool = path.read_bytes()
    raw = pool[offset:offset + size]
    need((offset, size, sha(raw)) == WINDOW, "Captured material window changed")
    floats = struct.unpack_from("<8f", raw)
    need(floats == (struct.unpack("<f", struct.pack("<f", .317))[0], 1., 1., 1., 1., 0., 0., 0.), "Captured material scalar values changed")
    return {
        "bindingLogLine": line, "resource": handle, "resourceHash": hash32,
        "firstConstant": int(first), "numConstants": int(count), "byteOffset": offset,
        "byteLength": size, "sha256": sha(raw), "physicalPool": proof(path),
        "smoothness": floats[0], "specular": floats[1], "metallic": floats[2],
        "normalScale": floats[3], "iridescentMode": floats[4],
        "iridescentModeByteOffset": 16,
    }


def captured_texture(cap, lines, event):
    line, block = command(lines, event, "PSSetShaderResources", 0)
    match = one((re.fullmatch(r"\s+12: view=(0x[\da-fA-F]+) resource=(0x[\da-fA-F]+) hash=([\da-f]{8})", text)
                 for text in block if text.lstrip().startswith("12:")), "Unique captured RS t12 binding missing")
    need(match is not None, "Captured RS binding is malformed")
    view, handle, hash32 = match.groups()
    need(hash32 == "5e4473dd", "Captured RS resource hash changed")
    path = one(cap.glob(f"{event:06d}-ps-t12={hash32}-vs={VS}-ps={PS}.dsc"), "Captured RS descriptor missing")
    desc = dict(token.split("=", 1) for token in shlex.split(path.read_text(encoding="utf-8-sig")))
    need(all(desc.get(key) == value for key, value in {
        "type": "Texture2D", "width": "256", "height": "256", "mips": "1",
        "array": "1", "format": "R8G8B8A8_UNORM",
    }.items()), "Captured RS format/dimensions/color space changed")
    return {"slot": 12, "bindingLogLine": line, "view": view, "resource": handle,
            "resourceHash": hash32, "descriptor": desc, "descriptorFile": proof(path)}


def source_program():
    runtime = one((item for item in read(INDEX) if item["runtimeHash"] == PS), "Unique original PS identity required")
    path = Path(runtime["path"])
    raw = path.read_bytes()
    need(sha(raw) == PS_SHA and fnv0(raw) == PS, "Original PS bytecode SHA/FNV changed")
    links = read(LINKS)
    link = one((item for item in links["links"] if item["shader"] == "HGRP/CharacterNPR" and item["nativeEntry"] == 664), "Native664 association missing")
    need(link["parameterEntry"] == 111 and link["passName"] == "ForwardLit" and "_SPEC_RAMP_ON" in link["keywords"], "Original variant/reflection association changed")
    need(one((item for item in link["dxbc"] if item["stage"] == "pixel"), "Selected PS missing")["sha256"].lower() == PS_SHA, "Linked PS identity differs")
    vertex = one((item for item in link["dxbc"] if item["stage"] == "vertex"), "Selected VS missing")
    need(fnv0(Path(vertex["path"]).read_bytes()) == VS, "Linked VS does not match captured draw")
    reflection = one((item for item in links["reflections"] if item["shader"] == link["shader"] and item["entry"] == 111), "Selected reflection missing")
    pm = one((item for item in reflection["constantBuffers"] if item["name"] == "UnityPerMaterial"), "PerMaterial reflection missing")
    mode = one((item for item in pm["parameters"] if item["name"] == "_SpecRampIridescentMode"), "Mode reflection missing")
    need(mode["byteOffset"] == 16 and mode["columns"] == 1, "Original selector offset changed")
    bindings = [b for section in reflection["descriptorSets"] for b in section["bindings"]]
    rs = one((b for b in bindings if b["name"] == "_SpecRampMap"), "RS reflection missing")
    sampler = one((b for b in bindings if b["name"] == "s_linear_clamp_sampler"), "RS sampler reflection missing")
    need((rs["packedBinding"] >> 16) & 255 == 12, "Original RS slot changed")
    need((sampler["packedBinding"] >> 16) & 255 == 0 and sampler["packedInfo"] == 65621, "Original LinearClamp sampler changed")
    asm = disassemble(path, PS_SHA, 0x80)
    slices = {
        "f0BeforeRs": source_slice(asm, "mul r7.w, l(0x3d23d70a), cb6[0].y", "mad r15.xyz, r3.xxxx, r15.xyzx, r7.wwww"),
        "rsUvSampleDirectAndEnvironmentF0": source_slice(asm, "mul r16.x, r26.x, r26.x", "mad r15.xyz, cb6[1].xxxx, r22.xzwx, r15.xyzx"),
        "mainSpecularConsumer": source_slice(asm, "mul r24.yzw, r8.yyyy, r23.xxyz", "mad r9.xyz, r22.xzwx, r13.wwww, r9.xyzx"),
        "environmentBrdfF0Consumer": source_slice(asm, "mad r16.yzw, r15.xxyz, r11.xxxx, r16.xxxx", "add r11.x, r11.x, r16.x"),
        "environmentReflectionConsumer": source_slice(asm, "sample_l_indexable(texturecube)(float,float,float,float) r18.xyz, r27.xyzx, t18.xyzw, s0, r2.w", "mad r9.xyz, r15.xyzx, r14.xyzx, r9.xyzx"),
        "punctualSpecularConsumer": source_slice(asm, "mul r14.xyz, r14.xxxx, r23.xyzx", "mul r14.xyz, r14.xyzx, cb3[r18.w + 6].zzzz"),
    }
    need(slices["rsUvSampleDirectAndEnvironmentF0"]["instructionCount"] == 12, "RS cutpoint slice changed")
    return {"runtimePS": PS, "runtimeVS": VS, "originalPS": proof(path), "link": link,
            "reflectionSHA256": reflection["sha256"], "modeReflection": mode,
            "rsBinding": rs, "samplerBinding": sampler, "sourceSlices": slices}, asm


def run(output):
    material_file = SOURCE / "original-textures/unity_material_inputs.json"
    need(sha(material_file.read_bytes()) == "47dcc76c32ea21d2f7e845452423f54171c51746d5590a9f3a2781c75df55a3c", "Original source DTO changed")
    material = one((item for item in read(material_file)["materials"] if item["name"] == MATERIAL), "Source material missing")
    floats = {item["name"]: item["value"] for item in material["floats"]}
    rs_slot = one((item for item in material["textures"] if item["name"] == "_SpecRampMap"), "Source RS slot missing")
    need(floats["_SpecRampIridescentMode"] == 1 and "_SPEC_RAMP_ON" in material["keywords"] and rs_slot["textureName"] == TEXTURE, "Active source selector/texture contract differs")
    renderer_file = SOURCE / "model-prefab-evidence/renderer-material-slots.json"
    renderer = one((item for item in read(renderer_file)["renderers"] if MATERIAL in item["materials"]), "Source renderer missing")
    need(renderer["enabled"] and renderer["activeSelf"] and renderer["name"] == MESH, "The candidate renderer is disabled or replaced")
    mesh_file = SOURCE / "NativeMeshStreams/mesh-streams.json"
    mesh = one((item for item in read(mesh_file)["meshes"] if item["name"] == MESH), "Original mesh stream missing")
    index_path = Path(mesh["indices"]["path"])
    source_indices = list(struct.unpack("<888I", index_path.read_bytes()))
    program, asm = source_program()
    captures = []
    for stamp, event in (("025629", 95), ("025700", 97), ("025802", 96)):
        cap = one(CAPTURES.glob("FrameAnalysis-2026-11-16-" + stamp + "*"), "Unique Rossi capture missing")
        log = cap / "log.txt"
        lines = log.read_text(encoding="utf-8-sig").splitlines()
        ps_line = one((i + 1 for i, text in enumerate(lines) if text.startswith(f"{event:06d} PSSetShader(") and text.endswith("hash=" + PS)), "Exact original PS not bound")
        ib = one(cap.glob(f"{event:06d}-ib=730fe2bb*-vs={VS}-ps={PS}.txt"), "Exact source draw index buffer missing")
        captured_indices = [int(token) for line in ib.read_text(encoding="utf-8-sig").splitlines() if re.fullmatch(r"\d+ \d+ \d+", line) for token in line.split()]
        need(captured_indices == source_indices, "Captured draw differs from original source Cloth03 indices")
        captures.append({"path": str(cap), "event": event, "log": proof(log), "shaderLogLine": ps_line,
                         "indices": proof(ib), "indexCount": len(captured_indices), "exactSourceIndices": True,
                         "materialCB": captured_material(cap, lines, event), "rsTexture": captured_texture(cap, lines, event)})
    payload_file = SOURCE / "original-textures/unity_texture_payloads.json"
    payload = one((item for item in read(payload_file)["textures"] if item["name"] == TEXTURE), "Original RS payload missing")
    payload_path = (payload_file.parent / payload["relativePath"]).resolve()
    raw = payload_path.read_bytes()
    need(sha(raw) == RS_SHA and payload["format"] == "RGBA32" and not payload["sRGB"]
         and payload["width"] == payload["height"] == 256 and payload["mipCount"] == 1 and len(raw) == 262144, "Original RS payload contract differs")
    row0 = raw[:1024]
    need(any(row0[i:i + 3] != b"\xff\xff\xff" for i in range(0, 1024, 4)), "Metallic1's selected V0 row is neutral white")
    target = PROJECT / "Assets/EndfieldLocal/Wulfa/Materials" / (MATERIAL + ".mat")
    target_text = target.read_text(encoding="utf-8-sig")
    saved = {name: float(value) for name, value in re.findall(r"^    - (_[^:]+): ([\d.eE+-]+)$", target_text, re.M)}
    need(saved.get("_UseSpecRamp") == 1, "Saved material no longer requests its existing RS texture")
    source_snapshot = {}
    for relative in ("ZMD_URP/Runtime/Shaders/EndfieldCharacter.shader", "ZMD_URP/Runtime/Shaders/EndfieldInput.hlsl",
                     "ZMD_URP/Runtime/Shaders/EndfieldLighting.hlsl", "ZMD_URP/Runtime/Shaders/EndfieldIlluminationBinding.hlsl",
                     "ZMD_viewer/Editor/EndfieldFormalActorImporter.cs"):
        path = REPO / relative
        source_snapshot[relative] = dict(proof(path), containsSelector="_SpecRampIridescentMode" in path.read_text(encoding="utf-8-sig"))
    inactive = one((item for item in read(Path("D:/ZMD_unpack/work/ardelia_20261122/original-textures/unity_material_inputs.json"))["materials"] if item["name"] == "M_actor_ardelia_cloth_05"), "Inactive control material missing")
    inactive_floats = {item["name"]: item["value"] for item in inactive["floats"]}
    inactive_rs = one((item for item in inactive["textures"] if item["name"] == "_SpecRampMap"), "Inactive control RS slot missing")
    need(inactive_floats["_SpecRampIridescentMode"] == 1 and "_SPEC_RAMP_ON" not in inactive["keywords"] and not inactive_rs["textureName"], "Ardelia inactive control changed")
    report = {
        "schema": "endfield-rossi-iridescent-source-audit-v1", "passed": True,
        "boundary": "Offline source-program/binding/material evidence only. No Unity, GPU, hardware sampler or final-image validation.",
        "sourceMaterial": dict(material, file=proof(material_file)), "sourceRenderer": dict(renderer, file=proof(renderer_file)),
        "sourceMesh": {"file": proof(mesh_file), "indices": proof(index_path), "indexCount": 888, "vertexCount": 299},
        "program": program, "captures": captures,
        "sourceTexture": {"manifest": proof(payload_file), "record": payload, "payload": proof(payload_path),
                          "selectedVAtSourceMetallic1": 0., "row0RGBMin": [min(row0[c::4]) for c in range(3)],
                          "row0RGBMax": [max(row0[c::4]) for c in range(3)],
                          "row0RGBAAtColumns": {str(i): list(row0[i * 4:i * 4 + 4]) for i in (0, 64, 128, 192, 255)},
                          "capturedPayloadByteIdentityProven": False,
                          "identityBoundary": "Actual t12 binding is tied through original material slot, exact shader reflection and matching descriptor. Capture exports no texture bytes. Do not treat the BC7-calibrated CRC model as proof for this RGBA32 payload."},
        "consumerContract": {
            "rsUV": "U=mad(mode,NoV*NoV-baseNdfU,baseNdfU); baseNdfU=NDF/(1/(alpha*alpha+.0001)); V=roughness*(1-metallic)",
            "directMainAndPunctual": "F0*RS.rgb from one shared LOD0 LinearClamp sample; no mode multiplier on resulting direct F0",
            "environment": "mad(mode,mad(F0,RS.rgb,-F0),F0), then rational environment BRDF and multiscattering",
            "diffuse": "No RS color multiplier in this selected original program",
            "clamps": "No saturate on material mode, F0, sampled RGB or F0 transitions; NoV is saturated upstream. Alpha is max(roughness squared,.0078125).",
            "channels": "t12.xwyz with destination r22.xzw places source RGB in r22.xzw; A is ignored",
        },
        "savedMaterialObservation": {"file": proof(target), "iridescentModePresent": "_SpecRampIridescentMode" in target_text,
                                     "selectedFloats": {name: saved.get(name) for name in ("_SpecRampIridescentMode", "_UseSpecRamp", "_UsePackedMap", "_ClothRsStrength", "_SpecRampStrength", "_NativeIllumination", "_Metallic", "_Reflectivity", "_Roughness")}},
        "implementationSnapshot": source_snapshot,
        "inactiveControl": {"material": inactive["name"], "mode": 1, "specRampKeywordEnabled": False, "sourceRsTexture": "",
                            "conclusion": "Ardelia Cloth05's selector alone is not evidence of an active missing RS contribution."},
        "requiredAcceptance": ["Hash-locked original instruction arithmetic and actual production UV/direct/environment cutpoints",
                               "Real importer keeps keyword authority and saves source mode1 for Rossi Cloth03; old mode0 materials retain behavior",
                               "Production Forward and sole saved scene demonstrate nonzero character contribution with finite HDR/alpha and exact restoration",
                               "Separate source texture sampling and full original-image parity from controlled arithmetic fixtures"],
    }
    output = output.resolve()
    need(output.is_relative_to((PROJECT / "TestResults").resolve()), "Output must remain in the sole validation project's TestResults")
    output.mkdir(parents=True, exist_ok=True)
    (output / "source-original-ps.hex.asm").write_text("\n".join(asm) + "\n", encoding="utf-8")
    (output / "iridescent-source-audit.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return {"passed": True, "report": str(output / "iridescent-source-audit.json"), "captures": len(captures), "nativeEntry": 664,
            "reflectionEntry": 111, "materialMode": 1, "textureSlot": 12, "sourceIndicesPerDraw": 888}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=PROJECT / "TestResults/RossiSpecRamp")
    print(json.dumps(run(parser.parse_args().output), ensure_ascii=False, indent=2))
