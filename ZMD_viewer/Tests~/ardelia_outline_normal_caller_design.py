#!/usr/bin/env python3
"""Freeze the Ardelia94 normal-fetch contract and a bounded no-TAA caller API.

Read-only source/design audit. No Runtime/Assets changes or Unity/GPU work.
The suggested live adapter rejects unavailable pixels; that extra policy is
explicitly distinguished from the original full-scene GBuffer consumer.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path
import struct

from ardelia_captured_lighting_audit import need, one, proof
from ardelia_outline_normal_producer_audit import constant_window, sliced
from outline_material_inputs_audit import CAPTURES, INDEX, PROJECT, program, read

REPO = Path(__file__).resolve().parents[2]
OUT = PROJECT / "TestResults/AkekuriFurNative/ardelia-outline-normal-caller-design.json"
SOURCE = Path("D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/HGRP_CharacterNPR_Hair/serialized_shader.json")


def run():
    index = read(INDEX)
    ps, asm = program(index, "75576a00d3d97fdf", "ba531aa9a0bfb47310fa1a1ab793d6aa0381fdf39da7cbcc666cecca91739cbf")
    loads = [(i + 1, s.strip()) for i, s in enumerate(asm) if "t13." in s]
    need(loads == [(120, "ld_indexable(texture2d)(float,float,float,float) r8.zw, r9.xyzz, t13.zwxy")],
         "Selected normal-channel consumer changed")
    capture = one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"), "Unique Ardelia capture2 required")
    lines = (capture / "log.txt").read_text(encoding="utf-8-sig").splitlines()
    globals_raw, globals_proof = constant_window(capture, lines, 94, 1, "75576a00d3d97fdf")
    material_raw, material_proof = constant_window(capture, lines, 94, 6, "75576a00d3d97fdf")
    jitter = list(struct.unpack_from("<4f", globals_raw, 19 * 16))
    screen = list(struct.unpack_from("<4f", globals_raw))
    surface = struct.unpack_from("<f", material_raw, 32)[0]
    need(surface == 0.0 and jitter[2] != 0.0 and jitter[3] != 0.0, "Selected source branch changed")
    state = one((p["m_State"] for sub in read(SOURCE)["m_SubShaders"] for p in sub["m_Passes"]
                 if p["m_State"]["m_Name"] == "CharacterOutline"), "Unique original Outline state required")
    need(state["zTest"]["val"] == 2 and state["stencilOp"]["comp"]["val"] == 6
         and state["stencilReadMask"]["val"] == 16 and state["stencilRef"]["val"] == 16,
         "Original opaque Outline depth/stencil state changed")
    runtime = REPO / "ZMD_URP/Runtime"
    return {
        "schema": "endfield-ardelia-opaque-outline-normal-caller-design-v1", "passed": True,
        "scope": "Exact source fetch/channel/state audit plus an explicit current-Viewer no-TAA adapter design. No production implementation or GPU pixel proof.",
        "GPUExecuted": False, "wholeOpaqueOutlineReady": False,
        "source": {"extractor": proof(Path(__file__)), "originalPS": ps,
            "fetchAndDecode": sliced(asm, 107, 132), "alpha": sliced(asm, 968, 970),
            "globalWindow": globals_proof, "materialWindow": material_proof,
            "screenSize": screen, "row19": jitter, "surfaceType": surface,
            "shaderLab": proof(SOURCE), "outlineState": {
                **{k: state[k] for k in ["zTest", "zWrite", "culling", "stencilOp", "stencilReadMask", "stencilWriteMask", "stencilRef"]},
                "rtBlend0": state["rtBlend"][0]},
            "stateMeaning": "Authored ShaderLab zTest2=Less, Cull1=Front, StencilComp6=NotEqual, Ref16/ReadMask16. Actual runtime D3D depth descriptor/reverse-Z lowering is not exported; do not substitute a hardware compare enum from this authored value."},
        "exactFetch": {
            "carrier": "PS v2.xyz unexpanded world position, perspective-interpolated under expanded Outline raster geometry. Expanded SV_Position.xy is used elsewhere, never substitute it for this lookup.",
            "reprojection": "In PS: clipXYW=carrier.y*cb0[33].xyw; mad(cb0[32].xyw,carrier.x,clipXYW); mad(cb0[34].xyw,carrier.z,clipXYW); add cb0[35].xyw. Preserve Ymul/Xmad/Zmad/add source order at the integer-pixel boundary.",
            "doNotReuseInterpolatedClip": "Source reprojects interpolated carrier in PS. Passing a VS-computed MainClip varying is algebraically equivalent but differs in floating arithmetic/interpolation and is not source exact near ftou boundaries.",
            "jitter": "Clip x-=2*w*row19.z; clip y+=2*w*row19.w; then divide by w. Source row19.zw are real nonzero offsets, not optional arbitrary padding.",
            "topLeftUV": ["0.5*clip.x/clip.w + 0.5 - row19.z", "0.5 - 0.5*clip.y/clip.w - row19.w"],
            "pixel": "ftou(uv * source ScreenSize.xy), integer mip0 Load(t13.RG). Original selected PS has no clamp, owner/type, depth or coverage validity test around that Load.",
            "decode": "x,z=RG*2-1; y=1-abs(x)-abs(z); if(y<0) xz=sign(xz)*(1-abs(zx)); normalize(float3(x,y,z)). World-space Y-up XZY oct.",
            "alphaAndTypes": "Only RG is fetched. GBuffer B/A classifications do not select/enable this normal or affect opacity in this selected program. Final alpha is prelight.a only when SurfaceType==1, otherwise1; current opaque SurfaceType0 always1.",
            "threeNormalsStaySeparate": ["Material-normal sampled from PreGB drives material main/probe/punctual lighting.",
                "Normalized interpolated VS geometric normal is direct Spot comparison bias normal.",
                "Horizontal palette-root radial is punctual eligibility direction. Neither replaces the sampled material normal."]},
        "normalSpace": {
            "original": "Original PreGB mapped/geometric normal is encoded in source world coordinates, matching source light directions, view and palette vectors.",
            "live": "New live attachment is generated from current Unity-skinned TBN in preview world coordinates. Existing captured-light installer already maps source directions/positions into preview world and requires a rigid SourceToPreview transform.",
            "consumer": "Decode live attachment directly as previewWS. Do not apply SourceToPreview a second time. For a source-oracle comparison only, rotate original sourceWS normal using verified rigid SourceToPreview; translation never participates.",
            "nonRigid": "Do not generalize this normal/direction mapping to nonuniform scale/shear. Current installer rejects non-rigid transforms; an expanded contract would require an explicit normal matrix and separate source semantics review.",
            "radial": "Palette horizontalization is performed in source XZ space before mapping to preview. It is not world-normal decoding and must remain the existing independent path."},
        "boundedCallerInterface": {
            "build": "During this camera RecordRenderGraph, acquire existing EndfieldCharacterReceiverProduct plus NativeMaterialNormals and NativeMaterialCoverage. Require same camera, same graph/frame, selected subject/role, descriptor width/height and positive dimensions; defaults invalid.",
            "resourceOwnership": "Keep TextureHandles only inside the current graph ContextItem/PassData. Do not retain them on a MonoBehaviour/static or across cameras/frames. Clone scalar/matrix metadata rather than retaining UniversalCameraData. Reset product and validity each camera.",
            "drawDependencies": "Consumer must declare UseTexture(Read) for native normal, coverage and whichever owner/raw-depth/current-scene-depth it actually loads. Retain the producer-to-consumer graph dependency; no normal texture read/write alias or use of unregistered stale global.",
            "binding": "TryBindNativeNormalInputs(expectedCameraFrame, product, activeOutlineColor, RasterGraphContext, out reason): first clear only Outline-owned normal validity; verify exact CPU camera/frame/size ownership and texture handles; bind native normal+coverage and required actual depth/owner inputs; publish validity last; Reset after scoped Outline draw. Preserve shared Receiver/Shadow flags.",
            "matrixAndOrigin": "Use the actual native-normal producer raster VP and texture orientation to reproject carrier into its pixels. Existing OutlineCameraInputs VP was resolved against activeColor; reuse it only when producer and consumer size/origin/matrix convention are verified equal. Otherwise publish an independently owned normal-producer VP/UV scale-bias or reject; never guess a flip from the current final color alone.",
            "producerVerification": "At the producer raster pass, compare the proposed owned producer VP with actual UNITY_MATRIX_P/VP in a same-pass probe. Deriving GL.GetGPUProjectionMatrix from metadata alone is not proof that the standard receiver draw used that matrix.",
            "noTAA": "Current Viewer allows only full-viewport non-XR base Game camera, no temporal jitter/upscaler, no dynamic resolution. NativeNormal jitter offset is exactly0. Do not transplant captured row19.zw into another camera. Preserve legitimate lens-shift terms; do not zero matrix off-axis components.",
            "lookup": "TryLoadNativeMaterialNormal(carrierWS,out normalWS): require valid inputs; PS reproject carrier using normal producer VP in source arithmetic order; require finite clip with positive visible W and UV in[0,1); compute integer pixel after bounds check; point Load coverage; require qualified coverage; Load native RG and decode XZY once; require finite nondegenerate result.",
            "coverage": "Fifth R8UNorm coverage is separate from fourth R10G10B10A2 source metadata. Unsupported nearer opaque surfaces must participate in private depth and write coverage0 so qualified pixels behind cannot leak. Coverage0 never means decode cleared RG or synthesize a fallback normal.",
            "typePolicy": "Do not require source A==Hair1. The carrier can hit visible face/cloth/eye through source HairBrow holes. Preserve source BA on new normal MRT; alpha2 metadata is not validity or opacity.",
            "scopeFlag": "Caller reports liveActorMaterialNormals/noTAA as adapter source-kind, not originalFullSceneGBuffer. If a selected normal variant or coverage producer is unsupported, reject that normal-dependent opaque Outline branch explicitly."},
        "environmentAndOcclusion": {
            "original": "Original t13 is the copied full-scene PreGB normal buffer, not a role-filtered private actor map. The selected PS will decode whichever texel is present at carrier pixel; there is no actor owner or A-type gate. Expanded raster visibility separately obeys original depth/stencil state.",
            "viewerPrivateBoundary": "Current Receiver is selected-actor-only. Its private nearest depth can still contain an actor behind environment, and source background clear/unknown environment normals are unavailable. Fifth coverage solves unsupported selected foreground geometry only; it cannot invent omitted environment visibility.",
            "safeInitialAdapter": "Where needed compare current scene opaque depth at the same normal-producer pixel with private actor raw depth, in the matching camera/projection/reversed-Z convention. If scene geometry is nearer, mark unavailable/reject rather than treating behind-occluder actor normal as visible.",
            "notSourceEquivalent": "This rejection is an explicit live-actor adaptation, not the original PS. If a foreground environment covers carrier but not expanded outline raster, original can shade outline with environment normal; the safe actor-only adapter rejects until that environment's actual normal producer is recovered.",
            "background": "Source clear RGBA is not exported. No owner/depth, out-of-bounds, uncovered or unknown scene-only pixels remain unresolved. Do not decode cleared RG as a fake down/up normal, clamp to edge, borrow VS normal or use A as a fallback rule.",
            "noAdditionalCopy": "Recovered source57 is PointClamp mip0 unchanged RGBA between equal R10G10B10A2 buffers. Direct live attachment reads are sufficient when current grid/origin/coverage/quantization/lifetime are established; source57 does not require a separate normal-conversion pass."},
        "negativeControls": [
            "Same carrierWS with larger outline width: sampled normal pixel unchanged; expanded raster pixel changes.",
            "Normal texture signed XY ramp and per-pixel coverage checker: validate integer truncation, exact UV orientation, edges0/1 and source-like no-clamp behavior with explicit adapter reject.",
            "Move camera/lens shift and use second camera: correct current producer matrix per camera; stale/wrong frame, wrong subject/role, wrong dimensions or mismatched target origin must clear/reject.",
            "Enable TAA/dynamic resolution/XR/subviewport: reject instead of publishing zero jitter as if supported.",
            "Source sentinel normal transformed once vs live previewWS sentinel: detect accidental double SourceToPreview and improper translation.",
            "Hair/Face/Cloth/Eye normal sentinels with BA1/1⁄3/0/2⁄3: every qualified coverage1 loads its normal; BA must not change fetch validity or final opaque alpha1.",
            "Near unsupported selected surface writes coverage0 and depth in front of qualified hair: reject, never reveal behind hair normal. Disable that occluder and verify qualified normal restores.",
            "Non-actor opaque occluder covers carrier only vs expanded raster only: record actor-only reject boundary separately from source full-scene behavior; do not hide it in a broad pass claim.",
            "Clear/no-owner/out-of-bounds/nonfinite carrier/zero W: no texture-edge clamp, fake geometry normal or previous camera globals; no draw on unavailable input.",
            "Repeated same camera/material/time render restores identical HDR after controls; all actual shader errors and nonfinite output fail."],
        "currentCodeSnapshot": {
            "cameraInputs": proof(runtime / "Universal/EndfieldOutlineCameraInputs.cs"),
            "receiverProduct": proof(runtime / "Universal/EndfieldCharacterReceiverRendererFeature.cs"),
            "nativeCaller": proof(runtime / "Shaders/EndfieldOutlineNative.hlsl"),
            "sourceSpaceInstaller": proof(REPO / "ZMD_viewer/Editor/EndfieldArdeliaCapturedLighting.cs")}}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUT)
    args = parser.parse_args()
    result = run()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    print(json.dumps({"passed": True, "GPUExecuted": False, "output": str(args.output),
                      "normalLoads": 1, "sourceNormalMetadataConsumed": False, "sourceOpaqueAlpha": 1}))


if __name__ == "__main__":
    main()
