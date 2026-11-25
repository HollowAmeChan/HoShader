#!/usr/bin/env python3
"""Bind Yvonne's active October ClearCoat program/material/texture evidence.

Read-only source audit: no Unity, GPU, imports or production/document writes.
Output is restricted to the sole project's TestResults. Historical July mesh
identity is explicitly rejected; the existing October source export is reused.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import shlex
import struct

from PIL import Image
from ardelia_captured_lighting_audit import command, need, one, proof
from fur_instruction_oracle import disassemble, source_slice

ROOT = Path(__file__).resolve().parents[2]
PROJECT = ROOT / "Tests~/ZMD_viewer/UnityProject"
RESULTS = PROJECT / "TestResults"
CAPTURES = Path("D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI")
SOURCE = Path("D:/ZMD_unpack/work/yvonne_20261118")
LINKS = Path("D:/ZMD_unpack/work/secondary_specular_validation/character-program-links.json")
INDEX = Path("D:/ZMD_unpack/work/live_capture_20261114/capture-shader-identity-20261115/original-shader-fnv64-index.json")
OCTOBER = RESULTS / "CapturedMaterialPose/OctoberYvonne/combined-mesh-streams.json"
MATERIAL, MESH = "M_actor_yvonne_cloth_03", "S_actor_yvonne_cloth_03_lod0"
PS, VS = "9c7e7b7df24d3228", "1479b2b594b9c91a"
PS_SHA = "a49e7666f087e5d8f703d61d103dec548028be4d325dd970929a047e0c516592"
CB_SHA = "384ce09ec31ce8fb4f673c400b08c5bc3b32738c5f787876bedc57779f87ddc8"
OCT_INDEX_SHA = "3819819caa238336603c52d3fdf54e0400c09df5c38fec6b00b9611f02fa318d"
OCT_POSITION_SHA = "2fcab8aac29e44446fe4e30b5c411911eed7a495edb2e7fdfb7a01934c17ccdd"


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def fnv0(raw):
    value = 0
    for byte in raw:
        value = ((value * 0x100000001B3) ^ byte) & 0xFFFFFFFFFFFFFFFF
    return f"{value:016x}"


def cb(cap, lines, event, slot):
    line, block = command(lines, event, "PSSetConstantBuffers1", slot)
    match = re.fullmatch(r"\s+\d+: resource=(0x[\da-fA-F]+) hash=([\da-f]{8}) first_constant=(\d+) num_constants=(\d+)", block[1])
    need(len(block) == 2 and match is not None, "Material/global/instance CB subrange missing")
    handle, hash32, first, count = match.groups()
    offset, size = int(first) * 16, int(count) * 16
    path = one(cap.glob(f"{event:06d}-ps-cb{slot}={hash32}-vs={VS}-ps={PS}.buf"), "Physical CB pool missing")
    pool = path.read_bytes(); raw = pool[offset:offset + size]
    need(len(raw) == size, "CB exceeds captured physical pool")
    return raw, {"slot": slot, "bindingLogLine": line, "resource": handle, "resourceHash": hash32,
        "firstConstant": int(first), "numConstants": int(count), "byteOffset": offset, "byteLength": size,
        "sha256": sha(raw), "physicalPool": proof(path)}


def texture(cap, lines, event, slot, expected_hash, expected):
    line, block = command(lines, event, "PSSetShaderResources", 0)
    entry = one((s for s in block if re.match(rf"\s+{slot}: ", s)), "Texture binding missing")
    match = re.fullmatch(r"\s+\d+: view=(0x[\da-fA-F]+) resource=(0x[\da-fA-F]+) hash=([\da-f]{8})", entry)
    need(match is not None and match[3] == expected_hash, "Captured texture identity changed")
    path = one(cap.glob(f"{event:06d}-ps-t{slot}={expected_hash}-vs={VS}-ps={PS}.dsc"), "Texture descriptor missing")
    descriptor = dict(token.split("=", 1) for token in shlex.split(path.read_text(encoding="utf-8-sig")))
    need(all(descriptor.get(k) == v for k, v in expected.items()), "Texture format/color space/mips changed")
    sampler_line, sampler_block = command(lines, event, "PSSetSamplers", 0)
    sampler_slot = 1 if slot == 16 else 0
    sampler = one((s.strip() for s in sampler_block if re.match(rf"\s+{sampler_slot}: ", s)), "Live sampler binding missing")
    return {"slot": slot, "bindingLogLine": line, "view": match[1], "resource": match[2], "resourceHash": match[3],
        "descriptorFile": proof(path), "descriptor": descriptor, "samplerSlot": sampler_slot,
        "samplerBindingLogLine": sampler_line, "actualSamplerBinding": sampler,
        "samplerStateDescriptorCaptured": False}


def program():
    entry = one((x for x in read(INDEX) if x["runtimeHash"] == PS), "Unique original PS missing")
    path = Path(entry["path"]); raw = path.read_bytes()
    need(sha(raw) == PS_SHA and fnv0(raw) == PS, "Original PS identity changed")
    data = read(LINKS)
    link = one((x for x in data["links"] if x["shader"] == "HGRP/CharacterNPR" and x["nativeEntry"] == 838), "Native838 missing")
    need(link["parameterEntry"] == 250 and link["passName"] == "ForwardLit" and "_CLEARCOAT" in link["keywords"], "Active program/variant differs")
    vertex = one((x for x in link["dxbc"] if x["stage"] == "vertex"), "Selected VS missing")
    need(fnv0(Path(vertex["path"]).read_bytes()) == VS, "Source VS differs from actual three draws")
    vs_asm = disassemble(Path(vertex["path"]), vertex["sha256"].lower(), 0x80)
    need("dcl_input_sgv v9.x, instance_id" in vs_asm and "mov o9.x, v9.x" in vs_asm,
         "PS instance index does not directly preserve the original draw instance ID")
    reflection = one((x for x in data["reflections"] if x["shader"] == link["shader"] and x["entry"] == 250), "Reflection250 missing")
    material = one((x for x in reflection["constantBuffers"] if x["name"] == "UnityPerMaterial"), "Material reflection missing")
    expected = {"_ClearCoatSmoothness": 192, "_ClearCoatMetallic": 196, "_ClearCoatNormalMode": 200, "_ClearCoatColor": 208}
    need(all(one((p for p in material["parameters"] if p["name"] == k), "Coat field reflection missing")["byteOffset"] == v for k, v in expected.items()), "Coat CB offsets changed")
    bindings = [b for s in reflection["descriptorSets"] for b in s["bindings"]]
    selected = [one((b for b in bindings if b["name"] == name), "Resource/sampler reflection missing")
                for name in ("_ClearCoatMask", "_SpecRampMap", "s_linear_repeat_sampler", "s_linear_clamp_sampler")]
    need([((b["packedBinding"] >> 16) & 255) for b in selected] == [16, 15, 1, 0], "Coat resource or sampler slots changed")
    asm = disassemble(path, PS_SHA, 0x80)
    slices = {
        "coatInputsAndNormal": source_slice(asm, "add r8.w, l(0x3f800000), -cb6[12].x", "mad r18.xyz, cb6[12].zzzz, r18.xyzx, r11.xyzx"),
        "mainCoatBranch": source_slice(asm, "lt r14.w, l(0x3a83126f), r10.w", "mad r27.xyz, r27.xyzx, r22.xyzx, r28.yzwy"),
        "mainNdfAdjacent": source_slice(asm, "mad r19.w, r15.w, r18.w, -r15.w", "movc r15.w, r19.w, r15.w, l(0x3f800000)"),
        "punctualNdfAdjacent": source_slice(asm, "mad r22.w, r16.z, r8.w, -r16.z", "movc r16.z, r17.w, r16.z, l(0x3f800000)"),
        "coatEnvironment": source_slice(asm, "dp3 r3.w, -r2.xyzx, r18.xyzx", "mad r23.xyz, r15.xyzx, r10.wwww, r23.xyzx"),
    }
    main = slices["mainNdfAdjacent"]["instructions"]; point = slices["punctualNdfAdjacent"]["instructions"]
    need(len(main) == 8 and len(point) == 9, "Original interleaved NDF slices changed")
    slices["mainNdfSixArithmeticInstructions"] = [main[i] for i in (0, 1, 2, 5, 6, 7)]
    slices["punctualNdfSixArithmeticInstructions"] = [point[i] for i in (0, 1, 2, 6, 7, 8)]
    return {"runtimePS": PS, "runtimeVS": VS, "originalPS": proof(path), "originalVS": proof(Path(vertex["path"])),
        "link": link, "reflectionSHA256": reflection["sha256"], "materialFields": material, "bindings": selected, "sourceSlices": slices,
        "instanceIndexContract": "Original VS dcl_input_sgv v9.x,instance_id -> mov o9.x,v9.x; PS v9.x indexes CB2 by 16 rows. Actual selected draws have one instance and StartInstanceLocation0."}, asm


def run(output):
    manifest = read(OCTOBER)
    mesh = one((m for m in manifest["meshes"] if m["name"] == MESH), "Matched existing October mesh missing")
    index_path, position_path = Path(mesh["indices"]["path"]), Path(mesh["positions"]["path"])
    indices_raw, positions = index_path.read_bytes(), position_path.read_bytes()
    need(sha(indices_raw) == OCT_INDEX_SHA and sha(positions) == OCT_POSITION_SHA, "October source streams changed")
    indices = tuple(struct.unpack("<8622I", indices_raw)); need(mesh["vertexCount"] == 1871, "Mesh vertex count changed")
    july_manifest = SOURCE / "native-mesh-streams/mesh-streams.json"
    july_mesh = one((m for m in read(july_manifest)["meshes"] if m["name"] == MESH), "Historical negative control missing")
    july_raw = Path(july_mesh["indices"]["path"]).read_bytes()
    need(july_raw != indices_raw, "Historical July mesh unexpectedly equals October source")
    material_file = Path("D:/ZMD_unpack/output/endfield/builds/20260711_22ed0593/character_workspaces/yvonne_v1/assets/model/material_properties.json")
    material = one((m for m in read(material_file)["materials"] if m["name"] == MATERIAL), "Historical author DTO missing")
    floats = {x["name"]: x["value"] for x in material["floats"]}
    need(floats["_ClearCoat"] == 1 and floats["_ClearCoatNormalMode"] == 1, "Historical author coat scalar changed")
    source_program, asm = program(); captures = []
    for stamp, event in (("031317", 105), ("031414", 100), ("031455", 99)):
        cap = one(CAPTURES.glob("FrameAnalysis-2026-11-16-" + stamp + "*"), "Actual capture missing")
        log = cap / "log.txt"; lines = log.read_text(encoding="utf-8-sig").splitlines()
        shader_line = one((i + 1 for i, s in enumerate(lines) if s.startswith(f"{event:06d} PSSetShader(") and s.endswith("hash=" + PS)), "Actual original PS not bound")
        draw = one((s for s in lines if s.startswith(f"{event:06d} DrawIndexedInstanced(")), "Actual draw command missing")
        need(draw == f"{event:06d} DrawIndexedInstanced(IndexCountPerInstance:8622, InstanceCount:1, StartIndexLocation:0, BaseVertexLocation:0, StartInstanceLocation:0)",
             "Draw range/instance-zero qualification changed")
        ib = one(cap.glob(f"{event:06d}-ib=510debd5*-vs={VS}-ps={PS}.txt"), "Exact draw index dump missing")
        actual = tuple(int(x) for line in ib.read_text(encoding="utf-8-sig").splitlines() if re.fullmatch(r"\d+ \d+ \d+", line) for x in line.split())
        need(actual == indices, "Full captured indices do not match October source")
        vb_text = one(cap.glob(f"{event:06d}-vb0=*-vs={VS}-ps={PS}.txt"), "Captured position descriptor missing")
        header = vb_text.read_text(encoding="utf-8-sig"); offset = int(re.search(r"byte offset: (\d+)", header)[1])
        need("stride: 16\n" in header and "vertex count: 1871\n" in header, "Position stream stride/count differs")
        vb = one(cap.glob(f"{event:06d}-vb0=*-vs={VS}-ps={PS}.buf"), "Raw position pool missing"); pool = vb.read_bytes()
        packed_positions = b"".join(pool[offset + i * 16:offset + i * 16 + 12] for i in range(1871))
        need(packed_positions == positions, "Captured source positions differ from October source")
        raw, material_cb = cb(cap, lines, event, 6)
        need((material_cb["byteOffset"], len(raw), sha(raw)) == (2619136, 512, CB_SHA), "Actual material CB window changed")
        rows = {str(i): list(struct.unpack_from("<4f", raw, i * 16)) for i in (0, 1, 5, 12, 13)}
        need(rows["12"] == [.8500000238418579, .5170000195503235, 1., 0.] and rows["13"] == [1., 1., 1., 1.], "Active coat inputs changed")
        material_cb["selectedFloat4Rows"] = rows
        global_raw, globals_cb = cb(cap, lines, event, 1); instance_raw, instance_cb = cb(cap, lines, event, 2)
        override = struct.unpack_from("<4f", global_raw, 120 * 16); effects = struct.unpack_from("<4I", instance_raw, 13 * 16)
        need(override[0] == 0 and effects[:2] == (0, 0), "Dry instance-zero material weather qualification changed")
        globals_cb["row120"] = override; globals_cb["textureMipBias"] = struct.unpack_from("<f", global_raw, 26 * 16)[0]
        instance_cb["instanceZeroRow13UInt4"] = effects
        captures.append({"path": str(cap), "event": event, "log": proof(log), "shaderLogLine": shader_line, "drawCommand": draw,
            "indices": proof(ib), "indexCount": len(actual), "exactOctoberSourceIndices": True,
            "positions": {"pool": proof(vb), "descriptor": proof(vb_text), "byteOffset": offset, "stride": 16,
                          "packedPositionSHA256": sha(packed_positions), "exactOctoberSourcePositions": True},
            "materialCB": material_cb, "globalsCB": globals_cb, "instanceCB": instance_cb,
            "mask": texture(cap, lines, event, 16, "1ae5a1d1", {"width": "512", "height": "512", "mips": "10", "format": "BC7_UNORM"}),
            "specRamp": texture(cap, lines, event, 15, "6d436895", {"width": "256", "height": "1", "mips": "1", "format": "R8G8B8A8_UNORM"})})
    payload_file = SOURCE / "original-textures/unity_texture_payloads.json"; textures = []
    for name in ("T_actor_yvonne_cloth_01_M", "T_actor_yvonne_cloth_04_RS"):
        record = one((t for t in read(payload_file)["textures"] if t["name"] == name), "Source texture payload missing")
        path = payload_file.parent / record["relativePath"]; raw = path.read_bytes()
        need(sha(raw) == record["sha256"].lower() and not record["sRGB"], "Linear source payload changed")
        for mip in record["mips"]:
            need(sha(raw[mip["offset"]:mip["offset"] + mip["bytes"]]) == mip["sha256"].lower(), "Source mip identity changed")
        asset = PROJECT / "Assets/EndfieldLocal/Yvonne/SourceTextures" / (name + ".asset")
        asset_text = asset.read_text(encoding="utf-8-sig"); match = re.search(r"^\s*_typelessdata: ([0-9a-fA-F]+)$", asset_text, re.M)
        need(match is not None and bytes.fromhex(match[1]) == raw, "Saved native texture asset differs from source payload")
        textures.append({"record": record, "payload": proof(path), "savedAsset": proof(asset), "exactSavedRawPayload": True})
    png = PROJECT / "Assets/EndfieldLocal/Yvonne/SourceTextures/T_actor_yvonne_cloth_01_M.png"
    image = Image.open(png).convert("RGBA"); red = image.getchannel("R"); histogram = red.histogram()
    need(sum(histogram[1:]) > 0, "Source mask is wholly zero")
    target = PROJECT / "Assets/EndfieldLocal/Yvonne/Materials" / (MATERIAL + ".mat")
    target_text = target.read_text(encoding="utf-8-sig")
    target_floats = {k: float(v) for k, v in re.findall(r"^    - (_[^:]+): ([\d.eE+-]+)$", target_text, re.M)}
    need(target_floats.get("_NativeIllumination") == 1 and target_floats.get("_ClearCoat") == 1 and "  - _CLEARCOAT\n" in target_text, "Current saved caller is not enabled")
    implementation = {}
    for relative in ("EndfieldLighting.hlsl", "EndfieldEnvironment.hlsl", "EndfieldIlluminationBinding.hlsl", "EndfieldPunctual.hlsl", "EndfieldPunctualBinding.hlsl", "EndfieldInput.hlsl"):
        path = ROOT / "ZMD_URP/Runtime/Shaders" / relative
        implementation[relative] = dict(proof(path), relevantLines=[{"line": i + 1, "text": line.strip()} for i, line in enumerate(path.read_text(encoding="utf-8-sig").splitlines()) if any(token in line for token in ("coatDenominator", "coatNdf", "coatNH", "ClearCoat", "clearCoat", "coveredBase"))])
    report = {"schema": "endfield-yvonne-clearcoat-source-audit-v1", "passed": True,
        "boundary": "Offline program/material/binding/source-mesh and saved texture-byte audit. No Unity/GPU, original pixel coverage, full PS or final-image parity. Captured GPU texture bytes are unavailable; declared samplers and actual bound handles are distinguished from uncaptured D3D sampler-state descriptors.",
        "program": source_program, "captures": captures, "sourceMesh": {"manifest": proof(OCTOBER), "indices": proof(index_path), "positions": proof(position_path), "sourceBundle": mesh["sourceBundle"], "vertexCount": 1871, "indexCount": 8622},
        "historicalNegativeControl": {"manifest": proof(july_manifest), "indices": proof(Path(july_mesh["indices"]["path"])), "exactCapturedIndices": False,
            "boundary": "Saved production prefab still uses historical July geometry; the reused October source export establishes capture identity only, not production mesh/skin/pose alignment."},
        "authorMaterial": {"file": proof(material_file), "record": material, "sourceBuild": "20260711_22ed0593", "boundary": "Historical author DTO fields agree bitwise with actual October coat CB. Actual compiled keyword authority is October native838/ref250, not inferred from this DTO."},
        "textures": textures, "maskNonzeroDiagnostic": {"png": proof(png), "redRange": red.getextrema(), "nonzeroRedTexels": sum(histogram[1:]), "texels": image.width * image.height, "boundary": "Decoded source/target PNG diagnostic, not native GPU texture bytes, sampling or screen-space visible coverage."},
        "consumerContract": {"normal": "Continuous two-MAD lerp(geometric,mappedFacing,NormalMode), no threshold/extra normalization; actual mode1",
            "mask": "sample_b t16.yzwx -> destination.w selects source R; original UV v1.xy, s1 declared LinearRepeat and cb1[26].x mip bias; strict mask>.001 gate",
            "f0AndRs": "mad(metallic,.96,.04)*Color.rgb then t15 RGB at(saturate(dot(coatNormal,view)) squared,.5), s0 declared LinearClamp LOD0; RS does not affect base lobe in this variant",
            "main": "Raw NoH; Schlick uses saturated view-half dot. maskedFresnel=mask*Fresnel; base specular*(1-maskedFresnel)^2 + clamp(D*visibility*maskedFresnel,0,20); diffuse transmission=1-mask*maskedFresnel, hence mask squared",
            "ndf": "alpha=max((1-smoothness)^2,1/128); alphaSq=alpha*alpha; d=mad(mad(NoH,alphaSq,-NoH),NoH,1); D=(d*d!=alphaSq)?alphaSq/(d*d):1; no NoH clamp or epsilon",
            "punctual": "Same six NDF arithmetic operations under register renaming (NE operands swapped, symmetric). Separate additive coat lobe reuses main-sampled RS F0. Current EndfieldPunctual.hlsl already preserves this NDF chain.",
            "environment": "Base IBL plus mask*independent coat IBL; both use CP16 yaw. Coat has its own normal/roughness/F0; base IBL has no main-light transmission multiplier."},
        "savedMaterial": {"file": proof(target), "selectedFloats": {k: target_floats.get(k) for k in ("_NativeIllumination", "_ClearCoat", "_ClearCoatSmoothness", "_ClearCoatMetallic", "_ClearCoatNormalMode")}},
        "implementationSnapshot": implementation,
        "specificDifference": {"mainNdf": "Current/historical main coat code expands precise (1-NoH^2)+alphaSq*NoH^2 instead of the original two-MAD sequence. These round differently for active captured smoothness .85. Restore original order in a shared kernel; punctual already has that order.",
            "extraGuards": "Main currently clamps NoH[-1,1] and floors squared denominator to1e-12; selected source does neither. Out-of-range NoH / near-mirror controls qualify the arithmetic contract, not proof those values occur in the captured .85 material.",
            "noMissingSlotClaim": "Mask, RS, normal/F0, base transmission, punctual and two-layer IBL already have production consumers; this is an active main-NDF precision/operation restoration, not a newly unmapped texture slot."},
        "requiredAcceptance": ["Bounded original-token GPU NDF oracle with actual .85 alpha profile, equality branch, near-mirror and signed/out-of-range NoH controls; wrappers/signatures/cutpoint inputs modified, not whole PS",
            "Production kernel exact float32 bits; actual main Forward validates the new consumer while retaining correct punctual and context semantics",
            "Saved scene visibility/lighting with current July geometry remains a separate adapter result; no original whole-frame or October geometry/pose claim"]}
    output = output.resolve(); need(output.is_relative_to(RESULTS.resolve()), "Output must remain in sole TestResults")
    output.mkdir(parents=True, exist_ok=True)
    (output / "source-original-ps.hex.asm").write_text("\n".join(asm) + "\n", encoding="utf-8")
    result = output / "source-audit.json"; result.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return {"passed": True, "report": str(result), "captures": 3, "exactOctoberIndicesPerDraw": 8622, "exactOctoberPositionsPerDraw": 1871,
        "nativeEntry": 838, "parameterEntry": 250, "maskNonzeroTexels": sum(histogram[1:]), "mainNdfNeedsOriginalMadOrder": True, "punctualNdfAlreadyMatchesOrder": True}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=RESULTS / "YvonneClearCoat")
    print(json.dumps(run(parser.parse_args().output), ensure_ascii=False, indent=2))
