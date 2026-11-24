#!/usr/bin/env python3
"""Audit selected Ardelia opaque Hair01 Forward AutoRim/NPR3 depth inputs.

Only original cached DXBC/reflection, capture85 physical bindings and current
source code are read. Writes one independent report, never Runtime/Assets/docs,
Unity, GPU, native replay or earlier frozen source reports.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import struct

from ardelia_captured_lighting_audit import need, one, proof
from ardelia_outline_normal_producer_audit import constant_window, nonempty_command, resource, shader
from ardelia_outline_depth_producers_followup_audit import stage_window
from ardelia_pregb_depth_order_audit import inherited
from fur_instruction_oracle import f32
from outline_material_inputs_audit import CAPTURES, INDEX, LINKS, PROJECT, fnv0, read
from outline_prelight_oracle import OriginalSlice, slice_evidence

ROOT = Path(__file__).resolve().parents[2]
OUT = PROJECT / "TestResults/ArdeliaFurSource"
OUTPUT = OUT / "forward-hair01-rim-depth-source-audit.json"
COPY = OUT / "outline-scene-depth-copy-source-audit.json"
COPY_SHA = "b12b74701e9a8afd4d0459db4d696a6740670f4a6ce06a39cba4e99bbef2df8c"
NORMAL = OUT / "hair-normal-variant-source-audit.json"
PS, VS = "3d2d6ee19fc7732f", "5869b530fc5ca4cf"
PS_SHA = "b84f4d70ba795ada599a0f78ca4f60c6d1efa39f2974e293d2d694e7222e5cee"
VS_SHA = "4375f5834448e05f55cb9bea6c391b5d03315e0854c174e95b60427ccd4e8bd1"


def row(raw, index): return list(struct.unpack_from("<4f", raw, index * 16))
def words(raw, index): return list(struct.unpack_from("<4I", raw, index * 16))


def current(path, marker, radius=3):
    path = ROOT / path
    text = path.read_text(encoding="utf-8-sig"); lines = text.splitlines()
    matches = [i for i, line in enumerate(lines) if marker in line]
    need(len(matches) == 1, "Current source comparison missing/ambiguous: " + marker)
    index = matches[0]; first, last = max(0, index-radius), min(len(lines), index+radius+1)
    return dict(file=proof(path), line=index+1, marker=marker, firstLine=first+1, lines=lines[first:last])


def original_gate_fixtures(assembly, z):
    auto = [s.strip() for s in assembly[1451:1459]]
    npr = [s.strip() for s in assembly[1933:1941]]
    result = []
    for fragment in (.25, .5, 1., 3., 5.):
        for gap in (.05, .15, .3):
            fragment = f32(fragment); linear = f32(fragment + gap)
            raw = f32((1. / linear - z[3]) / z[2])
            outputs = []
            for value in (fragment, f32(1./fragment)):
                registers = {"cb1[2]": z, "v0": [0., 0., 0., value], "r3": [raw, 0., 0., 0.], "r5": [0.]*4,
                             "r15": [0., 0., 0., raw], "r17": [0.]*4}
                left = OriginalSlice(registers).run(auto).registers["r3"][0]
                right = OriginalSlice(registers).run(npr).registers["r15"][3]
                need(left == right, "Source AutoRim and NPR3 depth-gate slices differ")
                outputs.append(left)
            result.append(dict(fragmentPositionW=fragment, injectedSampledRawDepth=raw, requestedLinearSample=linear,
                               expectedOriginalGate=outputs[0], wrongReciprocalOperandGate=outputs[1],
                               differs=outputs[0] != outputs[1]))
    need(sum(x["differs"] for x in result) >= 8, "Counterexamples do not distinguish raw W from reciprocal")
    return result


def run():
    cap = one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"), "Unique Ardelia capture2 required")
    log = cap / "log.txt"; lines = log.read_text(encoding="utf-8-sig").splitlines()
    need(proof(COPY)["sha256"] == COPY_SHA, "Earlier frozen source58 chain changed")
    copy = read(COPY); need(copy["passed"], "Source58 chain failed")
    identity, ps = shader(read(INDEX), PS, PS_SHA); vertex, vs = shader(read(INDEX), VS, VS_SHA)
    need(fnv0(Path(identity["source"]["path"]).read_bytes()) == PS
         and fnv0(Path(vertex["source"]["path"]).read_bytes()) == VS, "Original DXBC FNV associations changed")
    need(inherited(lines,85," VSSetShader(")["command"].endswith("hash="+VS)
         and inherited(lines,85," PSSetShader(")["command"].endswith("hash="+PS), "Actual draw85 program pair changed")
    normal = read(NORMAL)
    selected = one((x for x in normal["programs"] if x["label"] == "hair01"), "Source normal material identity missing")
    observed = one((x for x in normal["captureBindings"] if x["stamp"] == "025956" and x["material"] == "M_actor_ardelia_hair_01"), "Source Hair01 source capture missing")
    need(selected["runtimePS"] == PS and selected["runtimeVS"] == VS and observed["event"] == 85
         and selected["nativeEntry"] == 220 and selected["reflectionEntry"] == 46, "Hair01 source material/program eligibility changed")
    links = read(LINKS)
    link = one((x for x in links["links"] if x["shader"] == "HGRP/CharacterNPR_Hair" and x["nativeEntry"] == 220), "Source Forward link missing")
    need(link["parameterEntry"] == 46 and link["passName"] == "ForwardLit" and link["passIndex"] == 0
         and "_SPECULAR_NORMALMAP" in link["keywords"] and "_ALPHABLEND_ON" not in link["keywords"], "Selected opaque mapped-Hair program changed")
    reflection = one((x for x in links["reflections"] if x["shader"] == "HGRP/CharacterNPR_Hair" and x["entry"] == 46), "Source Forward reflection missing")
    depth_binding = one((b for s in reflection["descriptorSets"] for b in s["bindings"] if b["name"] == "_CameraDepthTexture"), "Source depth slot missing")
    point = one((b for s in reflection["descriptorSets"] for b in s["bindings"] if b["name"] == "s_point_clamp_sampler"), "Source PointClamp missing")
    need(depth_binding["packedBinding"] == 0xff03ff02 and point["packedBinding"] == 0xff00ff03, "Source depth t3/s0 mapping changed")
    depth = resource(cap, lines, 85, 3, PS)
    need(depth["resource"] == copy["outline94DepthBinding"]["resource"] == "0x00000018DBAB5120"
         and depth["view"] == copy["outline94DepthBinding"]["view"] and depth["descriptor"]["format"] == "R32_FLOAT",
         "Forward85 does not read the exact source58 output / Outline94 SRV")
    sampler = nonempty_command(lines,85,"PSSetSamplers","0: handle=")
    need(any("0: handle="+copy["sameDepthBlitAndOutlineSamplerHandle"] in x for x in sampler["lines"]), "Forward depth sampler differs from source58 PointClamp")
    data, windows = {}, []
    for slot in range(8):
        data[slot], evidence = constant_window(cap,lines,85,slot,PS); windows.append(evidence)
    globals_, transform, lights = data[1], data[0], data[3]
    need(windows[0]["windowSHA256"] == "ccfd5c49bf30d0413cce25a224f5f20b20c9cc2f94bd921814c8f3afd3d143f9"
         and windows[1]["windowSHA256"] == "7a61e51a10cf841ad787cd028e762982f7fea937b8c95988182062bf8130b6b6",
         "Source Forward camera packet differs from source40..54 / Outline94")
    need(row(globals_,118) == [0.,0.,0.,1.], "Captured AutoRim color is no longer dormant")
    active_npr = []
    for index in range(8):
        if words(lights,6+8*index+3)[3] == 3:
            active_npr.append(dict(nativeIndex=index, record3=row(lights,6+8*index+3), record3Words=words(lights,6+8*index+3),
                                   record4=row(lights,6+8*index+4), color=row(lights,6+8*index)))
    need([x["nativeIndex"] for x in active_npr] == [0,5], "Current source NPR3 record list changed")
    need(words(data[2],4)[3] & 16, "Selected Hair01 does not select the source skin-palette root")
    palette_base = words(data[2],5)[0]
    palette_binding = resource(cap,lines,85,1,PS)
    palette_path = one(cap.glob(f"000085-ps-t1=*-vs={VS}-ps={PS}.buf"), "Captured source palette payload missing")
    palette_raw = palette_path.read_bytes(); palette_rows = [row(palette_raw,palette_base+i) for i in range(3)]
    palette_window = palette_raw[palette_base*16:(palette_base+3)*16]
    need(len(palette_window) == 48 and palette_binding["descriptor"]["stride"] == "16", "Original palette root record changed")
    source_origin = [r[3] for r in palette_rows]
    need(not any(re.match(r"\s*\w+ r7\.([xyzw]*[xyz][xyzw]*),",s) for s in ps[130:1903]),
         "Source radial XYZ is overwritten before unshadowed NPR3 eligibility")
    #These are original exact HEX slices, not decimal pretty-print reductions.
    need(ps[1453].strip() == "add r3.x, r3.x, -v0.w" and ps[1935].strip() == "add r15.w, r15.w, -v0.w",
         "The original depth operands changed")
    need(ps[74].strip() == "dcl_input_ps_siv linear noperspective v0.xyw, position", "Source PS position semantic changed")
    need(vs[319].strip() == "mov o0.zw, r8.zzzw" and "cb1[19]." in vs[287], "Forward VS positionW / XY-only jitter contract changed")
    w = [row(transform,32+i)[3] for i in range(4)]
    view_z = [-row(transform,i)[2] for i in range(3)] + [0.]
    need(w == view_z, "Source clipW no longer equals negative camera-relative ViewZ")
    source_slices = {name: slice_evidence(ps,a-1,b-1) for name,a,b in (
        ("screenUV",207,207), ("materialNormalViewXYAndBounds",1431,1440),
        ("autoRimUVAndDepthGate",1447,1459), ("autoRimColorGateAndTint",1460,1470),
        ("paletteRadialSource",100,130), ("unshadowedNPRRadialEligibility",1898,1908),
        ("NPR3FirstTintMAD",1524,1524), ("NPR3GateAndContribution",1927,1953))}
    fixtures = original_gate_fixtures(ps,row(globals_,2))
    runtime = dict(
        autoRim=current("ZMD_URP/Runtime/Shaders/EndfieldIlluminationBinding.hlsl","gate=EndfieldSecondaryHairAutoRimDepthGate(",3),
        autoRimDormantGate=current("ZMD_URP/Runtime/Shaders/EndfieldIlluminationBinding.hlsl","if(!any(cp.cp8.rgb!=0.0)",2),
        nprFragmentDepth=current("ZMD_URP/Runtime/Shaders/EndfieldIlluminationBinding.hlsl","punctual.fragmentLinearEyeDepth=-TransformWorldToView(input.positionWS).z;",5),
        nprDepthSample=current("ZMD_URP/Runtime/Shaders/EndfieldIlluminationBinding.hlsl","float rawDepth=SAMPLE_TEXTURE2D_X_LOD(_EndfieldPunctualCameraDepth",3),
        nprUV=current("ZMD_URP/Runtime/Shaders/EndfieldPunctualBinding.hlsl","query.hairRimDepthUV = EndfieldPunctualHairRimSampleUV",2),
        nprGate=current("ZMD_URP/Runtime/Shaders/EndfieldPunctualBinding.hlsl","samples.hairRimLinearEyeDepth, material.fragmentLinearEyeDepth);",2),
        nprUnshadowedDefault=current("ZMD_URP/Runtime/Shaders/EndfieldIlluminationBinding.hlsl","float shadow=1.0;",4),
        nprLightBinding=current("ZMD_URP/Runtime/Shaders/EndfieldPunctualBinding.hlsl","light.shadow = resolvedPunctualShadow;",3),
        shadowProducer=current("ZMD_URP/Runtime/Universal/EndfieldCharacterShadowRendererFeature.cs","if(depthValid){builder.UseTexture(cameraDepth",2),
        fallbackProducer=current("ZMD_URP/Runtime/Universal/EndfieldPunctualVisibilityRendererFeature.cs","TextureHandle depth = resources.cameraDepthTexture;",2),
        outlineUsesOwnProduct=current("ZMD_URP/Runtime/Universal/EndfieldNativeOpaqueOutlinePass.cs","data.color=resources.activeColorTexture;data.depth=sourceDepth?rimDepth.RawDepth:resources.cameraDepthTexture;",1),
        currentVertex=current("ZMD_URP/Runtime/Shaders/EndfieldGeometry.hlsl","output.positionWS = p.positionWS;",4),
        nprContextComment=current("ZMD_URP/Runtime/Shaders/EndfieldPunctualBinding.hlsl","// Original 1/gl_FragCoord.w,",2))
    raster_probe = OUT / "outline-position-w-raster-gpu.json"
    prior_probe = read(raster_probe); need(prior_probe["passed"], "Existing actual D3D11 position-W probe missing")
    return dict(schema="endfield-ardelia-forward-hair01-rim-depth-source-v1", passed=True,
        scope="Only captured Ardelia opaque Hair01 Forward85 / native220/ref46 PS3d2d6ee19fc7732f. Source depth/operand and current source-code comparison; no Unity/GPU/production change, actual Forward pixel probe, all-character/Fur/HairT or full-PS/frame claim.",
        extractor=proof(Path(__file__)), sourceLog=proof(log), material="M_actor_ardelia_hair_01",
        sourceEligibility=proof(NORMAL), sourceProgramLinks=proof(LINKS), sourceVS=vertex, sourcePS=identity,
        nativeEntry=220, reflectionEntry=46, exactKeywords=link["keywords"], sourceDepthReflection=depth_binding, sourceSamplerReflection=point,
        actualVSBind=inherited(lines,85," VSSetShader("), actualPSBind=inherited(lines,85," PSSetShader("),
        physicalConstantWindows=windows, sourceDepth=depth, sourceSampler=sampler, exactSource58AndOutline94Resource=True,
        frozenSource58Chain=proof(COPY), sourceScreen=row(globals_,0), sourceScreenParams=row(globals_,5),
        sourceDepthParameters=row(globals_,2), sourceProjectionParams=row(globals_,3),
        capturedAutoRimCP8=row(globals_,118), capturedAutoRimCP9=row(globals_,119), capturedAutoRimCP15=row(globals_,125),
        capturedAutoRimRGBDormant=True, capturedNPR3Records=active_npr,
        sourcePaletteRadial=dict(binding=palette_binding, payload=proof(palette_path), baseFloat4=palette_base,
            sourceInstanceFlags=words(data[2],4)[3], rootRows=palette_rows, rootOrigin=source_origin,
            root48ByteSHA256=hashlib.sha256(palette_window).hexdigest(),
            formula="r7=normalize(float3(carrierAbsoluteWS.x-rootOrigin.x,asfloat(0x38800000),carrierAbsoluteWS.z-rootOrigin.z)). Source XYZ remains unchanged through the unshadowed NPR3 branch.",
            nprUnshadowed="At negative original shadow index, source1903-1904 gives saturate(dot(r7,lightDirection)+1), multiplied by depthGate at1942. Light0 has shadowIndex-1; light5 uses original shadow944 instead.",
            currentNativeBoundHairMissing=True,
            scope="Original animated captured palette origin, not a rest-pose calibration or a new animation/model claim."),
        sourceInstructions=source_slices, sourceVSProjectionAndJitter=slice_evidence(vs,278,289), sourceVSWStore=slice_evidence(vs,319,319),
        fragmentPositionContract=dict(sourceDeclaration=ps[74].strip(), sourceClipWCoefficients=w, negativeSourceViewZCoefficients=view_z,
            coefficientsExactlyEqual=True, sourceJitterOnlyChangesXY=True,
            rawOperand="Both original AutoRim1454 and NPR3 1936 subtract v0.w directly after linearizing t3.R. There is no reciprocal of fragment W in either gate.",
            existingActualD3D11Probe=proof(raster_probe),
            currentNPRViewDepth="For this non-Fur ordinary Forward VS, unexpanded positionWS and raster position come from the same vertex transform; perspective interpolation commutes with affine ViewZ. Thus current -TransformWorldToView(positionWS).z equals raw PS clipW algebraically. This source audit does not establish floating-bit equality for the actual current Hair01 draw.",
            forbiddenGeneralization="Fur raster expansion can separate carrier WS from raster W; this Hair01 result does not qualify that variant or change Overlay/Akekuri transparent semantics."),
        originalGateFixtures=fixtures, counterexampleCount=sum(x["differs"] for x in fixtures),
        fixtureBoundary="15 independently executed original-HEX AutoRim/NPR3 linearization+gate slices with injected decoded depth and W. Wrong reciprocal changes the gate; no sampler or current material RGB test is performed.",
        currentCode=runtime,
        pointByPoint=[
            dict(point="Normal/query UV", source="HN diffuse normal r22, source View XY unguarded normalize, X aspect height/width; raster v0.xy*ScreenSize.zw; width*.006; bounds ScreenParams.zw-1 and2-ScreenParams.zw.", current="Native Hair diffuseNormal, matching existing AutoRim/Punctual UV kernels; current screen/view inputs remain camera adapters."),
            dict(point="Depth producer", source="Same58 R32 resource/SRV and PointClamp sampler as Outline94; direct raw R mip0, not current40..49 selectedDepth.", current="Both Forward consumers still read _EndfieldPunctualCameraDepth. Existing Shadow and fallback visibility features publish URP resources.cameraDepthTexture. The new NativeRimDepth.RawDepth is wired only to the separate opaque Outline caller.", mismatch=True),
            dict(point="Fragment depth", source="raw v0.w", current="AutoRim uses rcp(input.positionCS.w): incorrect for this original D3D11 contract, presently color-dormant because CP8.rgb0. Native NPR3 already uses -ViewZ(interpolated positionWS), algebraically compatible; its old translated-W/4.82 comment is unsupported and stale.", latentAutoRimMismatch=True, nprReciprocalCurrentlyUsed=False),
            dict(point="Depth gate", source="Linearize SampleLevel0 R by Z.zw, subtract rawW, subtract HEX0xbdcccccd=.1, saturate timesHEX0x41200000=10, Hermite x*x*(3-2*x).", current="Shared gate math is compatible when supplied the matching producer parameters and raw-W-equivalent operand."),
            dict(point="Selected activation", source="AutoRim CP8=(0,0,0,1); NPR3 native indices0/5 width.35, tint1/.8, latter shadow944.", current="AutoRim early-out preserves zero current color; both NPR3 entries remain active and can expose a source-vs-URP depth difference."),
            dict(point="Unshadowed NPR3 eligibility", source="Source1903-1904 uses saturate(dot(original palette-root radial,lightDirection)+1) when shadow index is negative;1942 multiplies this by the depth gate. Captured light0 takes that branch, light5 instead reads shadow944.", current="EndfieldApplyBoundPunctual initializes shadow=1 and only replaces it for sampled shadows. Its Hair material context has no source-palette radial and the geometry resolver receives no palette frame. Thus the captured light0 radial eligibility is missing from this native Forward path, even though the separate opaque Outline caller supplies it.", mismatch=True),
            dict(point="Independent remaining precision", source="Forward1524 fuses MAD(source albedo,.96,-.5); AutoRim1467 fuses MAD(albedo,.96,-.25).", current="Helpers subtract .5/.25 from already-rounded nativeDiffuseColor. This report does not test that MAD operand-order rounding or repeat the previous Punctual core acceptance; it is a separate precision boundary, not proof of a present large RGB difference.")],
        recommendedBoundedNextStep=[
            "Route only this verified opaque Hair01 Forward depth lookup to the completed same-graph NativeRimDepth product, with owner/grid/origin/projection parameters and producer-readiness rejection. Preserve current other-family fallback behavior until their source contracts are audited.",
            "For selected Hair01 AutoRim use raw PS position.w (or separately verified equivalent); retain current CP8=0 and add a bounded nonzero-CP8 diagnostic rather than claiming a captured color delta.",
            "Native NPR3 need not be described as using rcp: current code already supplies -ViewZ. If replacing that equivalent with raw position.w, verify actual Forward fragment transport independently; do not change Fur from this evidence.",
            "Transport the already source-identified Hair01 palette root as an independent radial eligibility input, applying it for this captured negative-shadow-index NPR3 branch. Do not substitute the material normal, generic actor origin or white visibility, and do not broaden other material families from this one program.",
            "Correct stale source/translated-W comments and compare actual Forward with source vs preview depth using delta-of-deltas, so the separately fixed Outline contribution cannot masquerade as Forward progress."],
        readiness=dict(source85DepthAndRawWClosed=True, sourceAutoRimDormant=True, currentForwardSource58Bound=False,
                       newGPUExecuted=False, productionModified=False, actualForwardRawWProbeExecuted=False, fullFrameParity=False))


def main():
    parser = argparse.ArgumentParser(description=__doc__); parser.add_argument("--output",type=Path,default=OUTPUT)
    args = parser.parse_args(); result = run(); args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(result,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps(dict(passed=True, draw=85, nativeEntry=220, sourceDepth58=True, sourceRawW=True,
        autoRimDormant=True, originalGateCases=len(result["originalGateFixtures"]), counterexamples=result["counterexampleCount"], output=str(args.output)),ensure_ascii=True))


if __name__ == "__main__": main()
