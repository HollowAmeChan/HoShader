#!/usr/bin/env python3
"""Audit saved Ardelia Outline90..93 geometry inputs against captured VS CBs.

Reads cached source evidence, the sole viewer scene/prefab and saved materials.
No Unity, GPU, CPU rasterization or production edits. Runtime MPBs cannot be
observed offline; the report states the execution-time guards they require.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import shlex
import struct

from ardelia_captured_lighting_audit import need, one, proof
from ardelia_outline_depth_producers_followup_audit import stage_window
from fur_resident_hash_audit import crc32c, desc_bytes, hex32, source_payload
from outline_material_inputs_audit import PROJECT, fnv0, read

ROOT = Path(__file__).resolve().parents[2]
OUT = PROJECT / "TestResults/ArdeliaFurSource/OpaqueOutlinePrefix"
UPSTREAM = PROJECT / "TestResults/ArdeliaFurSource/outline-final-dsv-continuation-source-audit.json"
ACTOR = PROJECT / "Assets/EndfieldLocal/Ardelia"
SCENE = PROJECT / "Assets/EndfieldPreview/EndministratorPreview.unity"
PREFAB = ACTOR / "ArdeliaFormal.prefab"
DTO = ACTOR / "material_properties.json"
PAYLOADS = ACTOR / "OriginalTextures/unity_texture_payloads.json"


def bits(value):
    return f"{struct.unpack('<I', struct.pack('<f', value))[0]:08x}"


def blocks(text):
    return {m[2]: dict(classId=int(m[1]), text=m[3], line=text.count("\n", 0, m.start()) + 1)
            for m in re.finditer(r"^--- !u!(\d+) &(\d+)(?: stripped)?\n(.*?)(?=^---|\Z)", text, re.M | re.S)}


def texture_env(text, name):
    match = re.search(r"^    - " + re.escape(name) + r":\n(.*?)(?=^    - |^    m_|\Z)", text, re.M | re.S)
    need(match is not None, "Saved texture env missing: " + name)
    body = match[1]
    guid = re.search(r"guid: ([\da-f]{32})", body)
    scale = re.search(r"m_Scale: \{x: ([^,]+), y: ([^}]+)\}", body)
    offset = re.search(r"m_Offset: \{x: ([^,]+), y: ([^}]+)\}", body)
    need(scale is not None and offset is not None, "Texture env ST missing")
    return dict(guid=guid[1] if guid else None,
                st=[float(x) for x in (*scale.groups(), *offset.groups())],
                serializedText=body.strip(), line=text.count("\n", 0, match.start()) + 1)


def mask_contract(row, mask, materials, payloads):
    event = row["event"]
    source_slot = one((t for t in materials["texture_slots"] if t["slot"] == "_OutlineMask"), "Original mask slot missing")
    name = source_slot["texture_name"]
    payload = one((t for t in payloads["textures"] if t["name"] == name), "Original mask payload missing")
    raw, raw_proof = source_payload(PAYLOADS.parent, payload)
    asset_path = ACTOR / "SourceTextures" / (name + ".asset")
    meta_path = asset_path.with_suffix(".asset.meta")
    guid = one(re.findall(r"^guid: ([\da-f]{32})$", meta_path.read_text(), re.M), "Texture meta GUID missing")
    need(guid == mask["guid"], "Saved material mask GUID does not bind original texture")
    text = asset_path.read_text(encoding="utf-8-sig")
    actual = bytes.fromhex(one(re.findall(r"^  _typelessdata: ([\da-fA-F]+)$", text, re.M), "Inline texture payload missing"))
    need(actual == raw, "Target compressed mask payload differs from original full mip chain")
    fields = {name: float(one(re.findall(r"^\s+" + name + r": ([^\n]+)$", text, re.M), "Texture field missing: " + name))
              for name in ("m_Width", "m_Height", "m_TextureFormat", "m_MipCount", "m_ColorSpace", "m_FilterMode", "m_MipBias", "m_WrapU", "m_WrapV")}
    need([fields[k] for k in ("m_Width", "m_Height", "m_TextureFormat", "m_MipCount", "m_ColorSpace")] ==
         [payload["width"], payload["height"], 25, payload["mipCount"], 0], "Target mask texture layout/color space differs")
    desc_path = Path(row["maskDescriptor"]["path"])
    desc = dict(x.split("=", 1) for x in shlex.split(desc_path.read_text(encoding="utf-8-sig")))
    need(int(desc["width"]) == payload["width"] and int(desc["height"]) == payload["height"]
         and int(desc["mips"]) == payload["mipCount"] and desc["format"] == "BC7_UNORM", "Captured mask is not the complete linear mip0 resource")
    top = raw[:payload["mips"][0]["bytes"]]
    actual_hash = hex32(crc32c(desc_bytes(desc), crc32c(top)))
    source_hash = one([re.search(r"hash=([\da-f]{8})$", s)[1] for s in row["actualMaskBinding"]["details"] if re.match(r"\s+1:", s)], "Captured VS t1 hash missing")
    changed_hash = hex32(crc32c(desc_bytes(desc), crc32c(bytes([top[0] ^ 1]) + top[1:])))
    need(actual_hash == source_hash and changed_hash != source_hash, "Source mask top-mip+descriptor CRC does not match original VS t1")
    return dict(sourceTexture=name, sourceMaterialTextureSlot=source_slot, sourcePayload=raw_proof,
                targetAsset=proof(asset_path), targetMeta=proof(meta_path), targetGUID=guid, targetTextureSettings=fields,
                targetFullCompressedBytesEqualSource=True, sourceBinding=row["actualMaskBinding"],
                sourceSamplerBinding=row["actualSamplerBinding"], sourceDescriptor=proof(desc_path), sourceDescriptorValues=desc,
                capturedResourceHash=source_hash, computedTopMipAndDescriptorCRC32C=actual_hash,
                oneChangedTopByteCRC32C=changed_hash, sourceMip=0, reflection=row["reflection"],
                samplingContract="Original VS261 samples t1 RG at LOD0; R scales expanded XY, G scales Zoffset. UV is BaseMap_ST from cb3[10]; independent OutlineMask ST is not consumed.",
                scope="Saved GUID/layout/full compressed bytes and original top-mip resource-hash corroboration. No live GPU residency or independent runtime sampler descriptor is asserted.")


def run(output):
    upstream = read(UPSTREAM)
    need(upstream["passed"] and upstream["prefixDepthOnlySourceDependency"]["allSevenOriginalProgramsSHAAndFNVLocked"], "Frozen prefix source evidence failed")
    cap = Path(upstream["sourceLog"]["path"]).parent
    lines = (cap / "log.txt").read_text(encoding="utf-8-sig").splitlines()
    materials = {m["name"]: m for m in read(DTO)["materials"]}
    payloads = read(PAYLOADS)
    scene_text = SCENE.read_text(encoding="utf-8-sig")
    scene, prefab = blocks(scene_text), blocks(PREFAB.read_text(encoding="utf-8-sig"))
    bindings = [dict(renderer=m[1], slot=int(m[2]), guid=m[3], event=int(m[4])) for m in re.finditer(
        r"^  - renderer: \{fileID: (\d+)\}\n    materialSlot: (\d+)\n    material: \{fileID: 2100000, guid: ([\da-f]{32}), type: 2\}\n    sourceEvent: (\d+)", scene_text, re.M)]
    rows, differences = [], []
    source_programs = {x["runtimeHash"]: x for x in upstream["prefixDepthOnlySourceDependency"]["originalDXBCPrograms"]}
    masks = {x["event"]: x for x in upstream["prefixDepthOnlySourceDependency"]["maskAndA2CByDraw"]}
    for source in upstream["outline90Through93Continuation"]:
        event, geometry = source["event"], source["geometry"]
        material_name, renderer_name = geometry["material"], geometry["renderer"]
        binding = one((b for b in bindings if b["event"] == geometry["matchingPreGBEvent"]), "Saved PreGB binding missing")
        need(binding["slot"] == geometry["materialSlot"], "Saved material slot differs")
        renderer = scene[binding["renderer"]]
        source_renderer_id = one(re.findall(r"m_CorrespondingSourceObject: \{fileID: (\d+),", renderer["text"]), "Stripped scene renderer lacks prefab identity")
        prefab_renderer = prefab[source_renderer_id]
        go_id = one(re.findall(r"m_GameObject: \{fileID: (\d+)\}", prefab_renderer["text"]), "Renderer GameObject missing")
        actual_name = one(re.findall(r"^  m_Name: (.+)$", prefab[go_id]["text"], re.M), "Renderer GameObject name missing")
        need(actual_name == renderer_name, "Saved renderer name differs from source exact index match")
        slot_guids = re.findall(r"^  - \{fileID: 2100000, guid: ([\da-f]{32}), type: 2\}$", prefab_renderer["text"], re.M)
        need(slot_guids[binding["slot"]] == binding["guid"], "Prefab renderer material slot differs from source binding")
        instance_id = one(re.findall(r"m_PrefabInstance: \{fileID: (\d+)\}", renderer["text"]), "Scene prefab instance missing")
        overrides = []
        for m in re.finditer(r"^    - target: \{fileID: (\d+),[^\n]+\}\n      propertyPath: ([^\n]+)\n      value: ([^\n]*)\n      objectReference: ([^\n]+)", scene[instance_id]["text"], re.M):
            if m[1] == source_renderer_id:
                overrides.append(dict(propertyPath=m[2], value=m[3], objectReference=m[4]))
        need(not any(o["propertyPath"].startswith("m_Materials") for o in overrides), "Scene changes audited renderer material slot")
        mat_path = ACTOR / "Materials" / (material_name + ".mat")
        mat_meta = mat_path.with_suffix(".mat.meta")
        need(one(re.findall(r"^guid: ([\da-f]{32})$", mat_meta.read_text(), re.M), "Material meta GUID missing") == binding["guid"], "Saved material GUID differs")
        text = mat_path.read_text(encoding="utf-8-sig")
        scalars = {k: float(v) for k, v in re.findall(r"^    - (_\w+): ([-+\d.eE]+)$", text, re.M)}
        base, mask = texture_env(text, "_BaseMap"), texture_env(text, "_OutlineMask")
        raw, cb_proof = stage_window(cap, lines, event, "VS", 3, source["pixelProgram"])
        row = 14 if event < 92 else 12
        expected = dict(_OutlineWidth=struct.unpack_from("<f", raw, row * 16)[0],
                        _OutlineOffsetZ=struct.unpack_from("<f", raw, row * 16 + 4)[0],
                        _OutlineAverageNormal=struct.unpack_from("<f", raw, (row + 1) * 16)[0],
                        _OutlineMaskEnable=float(masks[event]["hasOutlineMask"]))
        comparisons = {}
        for key, value in expected.items():
            actual = scalars[key]
            equal = bits(actual) == bits(value)
            comparisons[key] = dict(source=value, target=actual, sourceFloat32Bits=bits(value), targetFloat32Bits=bits(actual), float32Identical=equal)
            if not equal: differences.append(dict(event=event, property=key, source=value, target=actual))
        source_st = list(struct.unpack_from("<4f", raw, 160))
        st_equal = [bits(x) for x in base["st"]] == [bits(x) for x in source_st]
        if not st_equal: differences.append(dict(event=event, property="_BaseMap_ST", source=source_st, target=base["st"]))
        source_state = source["resolvedSourceState"]
        need([source_state[k]["value"] for k in ("zTest", "zWrite", "culling", "stencilRef", "stencilReadMask", "stencilWriteMask", "alphaToMask")] ==
             [2, 1, 1, 36, 255, 255, 0], "Source prefix fixed state changed")
        need([source_state["stencilOp"][k]["value"] for k in ("comp", "pass", "fail", "zFail")] == [8, 2, 0, 0], "Source prefix stencil operation changed")
        program = source_programs[source["vertexProgram"]]
        program_path = Path(program["original"]["path"])
        need(proof(program_path)["sha256"] == program["original"]["sha256"] and fnv0(program_path.read_bytes()) == source["vertexProgram"], "Source VS identity changed")
        texture = mask_contract(masks[event], mask, materials[material_name], payloads) if masks[event]["hasOutlineMask"] else dict(
            sourceUsesMask=False, savedMaskBinding=mask, samplerOrTextureNotReadByOriginalVariant=True)
        rows.append(dict(event=event, rendererName=renderer_name, sceneRendererFileId=binding["renderer"],
                         prefabRendererFileId=source_renderer_id, prefabRendererLine=prefab_renderer["line"],
                         sceneRendererLine=renderer["line"], sceneRendererOverrides=overrides,
                         materialSlot=binding["slot"], material=proof(mat_path), materialMeta=proof(mat_meta), materialGUID=binding["guid"],
                         sourceVertexProgram=program, sourcePixelProgram=source["pixelProgram"], physicalVSConstantWindow=cb_proof,
                         outlineInputs=comparisons, sourceBaseUVTransform=source_st, targetBaseMap=base,
                         baseMapSTFloat32Identical=st_equal, targetOutlineMask=mask, maskContract=texture,
                         resolvedSourceState=source_state, actualDepthStencilState=source["actualDepthStencilState"],
                         actualRasterizerState=source["actualRasterizerState"], targetForwardOrPreGBCull=scalars["_Cull"],
                         prefixCullMustBeFixedFront=True, targetZWrite=scalars["_ZWrite"],
                         indexCount=geometry["indexCount"], sourceExactIndexIdentity=geometry["originalIndices"]))
    need([r["event"] for r in rows] == [90, 91, 92, 93], "Expected ordered four-draw prefix")
    report = dict(schema="endfield-ardelia-outline-prefix-saved-target-contract-v1", passed=not differences,
                  extractor=proof(Path(__file__)), sourceAudit=proof(UPSTREAM), sourceMaterialDTO=proof(DTO),
                  sourceTexturePayloadManifest=proof(PAYLOADS), scene=proof(SCENE), prefab=proof(PREFAB),
                  drawCount=4, draws=rows, inconsistencies=differences,
                  normalizedGeometryEvidence=upstream["prefixDepthOnlySourceDependency"]["normalizedCompleteVSFamilies"],
                  reuse=dict(kernel="EndfieldOutlineNativePosition -> EndfieldOutlineNativeRasterNormal/Geometry",
                             permitted="Post-skin current-Unity position/normal/tangent plus original smoothNormalTS and source material controls; unmasked draws supply maskRG=(1,1).",
                             required="Clone source58 D32S8 privately, then ordered90..93 continuation with fixed CullFront/ZTestLess/ZWriteOn/StencilRef36/Read255/Write255/Always/Replace/Keep/Keep; no pixel clip or color writes.",
                             maskUV="Current helper uses shared BaseMap_ST UV and explicit LinearRepeat LOD0 RG, matching source's cb3[10] consumption. Do not apply OutlineMask_ST.",
                             scope="Reuses previously proven complete VS family normalization; original skin-palette/packed-stream replay and captured raster coverage are not reproduced by this saved-input audit."),
                  executionTimeMaterialGuard=dict(observedLive=False,
                      scalarNames=["_OutlineWidth", "_OutlineOffsetZ", "_OutlineAverageNormal", "_OutlineMaskEnable"], textureName="_OutlineMask", vectorName="_BaseMap_ST",
                      required="Snapshot exact scalar/texture/ST identity at graph recording, check material and both renderer-level and material-index MPBs at execution. Absent or exactly equal overrides accepted; differing overrides rejected. If HasProperty is true, require the matching Float/Texture/Vector type as well as exact value. Check original renderer/mesh/material slot/shader/pass remain valid. No epsilon vector equality.",
                      reusableCurrentGuards=[dict(path=str(ROOT / "ZMD_URP/Runtime/Universal/EndfieldNativePreGB.cs"), lines=[152, 164, 169, 171, 172, 181, 189, 212]),
                                             dict(path=str(ROOT / "ZMD_URP/Runtime/Universal/EndfieldNativeRimDepth.cs"), lines=[61, 68, 73, 75, 80, 83, 84])]),
                  unresolvedBoundaries=dict(runtimeMPBs="Not serialized in scene/prefab YAML; only execution-time guard can certify current overrides.",
                      nativeState="API logs export state handles/ref, not full D3D state descriptors; source state resolves exact serialized shader pass and source material.",
                      viewportScissor=upstream["viewportScissorBoundary"], currentCamera="Current noTAA skin/view/grid adapter; no source captured pixel or full-frame equality claim."),
                  UnityExecuted=False, GPUExecuted=False, productionModified=False)
    output.mkdir(parents=True, exist_ok=True)
    (output / "source-target-contract-audit.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUT)
    args = parser.parse_args()
    result = run(args.output.resolve())
    print(json.dumps({k: result[k] for k in ("passed", "drawCount", "inconsistencies", "GPUExecuted", "productionModified")}, indent=2))
    if not result["passed"]: raise SystemExit(1)
