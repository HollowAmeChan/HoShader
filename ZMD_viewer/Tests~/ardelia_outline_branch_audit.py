#!/usr/bin/env python3
"""Compare captured Ardelia opaque Outline94 to the installed Ake-only caller.

Original PS/VS and physical CB windows are authoritative. Static source cuts
and actual branch constants only: no production edit, Unity, GPU or final-frame
claim. Normal, radial, bias and current-camera depth producers stay distinct.
"""
from __future__ import annotations
import argparse
import hashlib
import json
from pathlib import Path
import struct

from ardelia_captured_lighting_audit import need,one,proof
from ardelia_hair_pregb_qualification_audit import ACTOR,SHADER_JSON
from ardelia_outline_normal_producer_audit import PS,PS_SHA,constant_window,nonempty_command,resource,shader
from ardelia_pregb_depth_order_audit import inherited
from fur_instruction_oracle import disassemble
from outline_material_inputs_audit import CAPTURES,INDEX,LINKS,PROJECT,read
from outline_prelight_oracle import slice_evidence

REPO=Path(__file__).resolve().parents[2]
OUTPUT=PROJECT/"TestResults/ArdeliaFurSource/outline-opaque-captured-branch-source-audit.json"
LIGHTING=PROJECT/"TestResults/ArdeliaFurSource/native-lighting-source-audit.json"
RANGES={
 "sourcePaletteOriginAndView_BrowClip":(66,87),
 "basePrelight_Radial_VSnormalBias":(88,106),
 "unexpandedCarrier_NoJitter_GBufferNormalLoadDecode":(107,132),
 "AutoIV_dynamicVolume_OnlyWhenCP1yBelowHalf":(133,327),
 "materialShadowBrightnessSaturation_NoLUT":(328,332),
 "sourceMotionOutput":(333,354),
 "resolveMainDirectionColor_RawScreenShadowRG":(355,364),
 "materialNormal_RampQuery":(365,394),
 "materialNormal_ViewGate_Probe_ResolvedDiffuse":(395,459),
 "alphaPremultiply_MainComposition":(441,464),
 "autoRim_direction_depthUV_depthGap_radialEligibility_mappedNoL":(465,531),
 "localBinning_CandidateScan":(532,563),
 "localGeometry_dispatch":(599,718),
 "localSpot9_UsesNormalizedVSnormal":(718,865),
 "localDefault0_Ramp1_OpaqueRim3_FinalAlphaMAD":(866,934),
 "materialColorAdjustment_Dormant":(945,967),
 "exposure_FinalAlpha_GlobalFogGate":(968,994),
 "globalFog_NoVolume":(1078,1150)}

def row(raw,i):return list(struct.unpack_from("<4f",raw,i*16))
def words(raw,i):return list(struct.unpack_from("<4I",raw,i*16))
def marker(path,text):
    code=path.read_text(encoding="utf-8-sig");need(text in code,"Runtime comparison marker moved: "+text)
    return dict(file=proof(path),line=code[:code.index(text)].count("\n")+1,marker=text)

def run():
    cap=one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"),"Unique Ardelia capture2 required")
    log=cap/"log.txt";lines=log.read_text(encoding="utf-8-sig").splitlines()
    identity,asm=shader(read(INDEX),PS,PS_SHA);links=read(LINKS)
    link=one((x for x in links["links"] if x["shader"]=="HGRP/CharacterNPR_Hair" and x["nativeEntry"]==526),"Exact source Outline native526 missing")
    need(link["parameterEntry"]==455 and link["passName"]=="CharacterOutline" and link["passIndex"]==1
         and any(d["sha256"].lower()==PS_SHA for d in link["dxbc"]),"Source opaque Outline pair changed")
    alias=one((x for x in links["links"] if x["shader"]==link["shader"] and x["nativeEntry"]==606),"Source native606 alias missing")
    need(alias["parameterEntry"]==455 and {d["sha256"] for d in alias["dxbc"]}=={d["sha256"] for d in link["dxbc"]},"Source alias has different VS/PS")
    vb=inherited(lines,94," VSSetShader(");vs_hash=vb["command"].rsplit("hash=",1)[1]
    vertex,vasm=shader(read(INDEX),vs_hash,"4f58c14b26897fb5163ce70705e0b7f3b4e6c292154d56f83ae9e66c829d1061")
    need(inherited(lines,94," PSSetShader(")["command"].endswith("hash="+PS),"Selected draw PS changed")
    constants={};windows=[]
    for slot in range(7):
        raw,evidence=constant_window(cap,lines,94,slot,PS);constants[slot]=raw;windows.append(evidence)
    globals_,objects,lights,shadow,material=(constants[x] for x in (1,2,3,5,6))
    cp=[row(globals_,110+i) for i in range(17)]
    need(cp[1]==[0.,1.,0.,1.] and cp[8]==[0.,0.,0.,1.] and cp[12]==[1.,1.,1.,0.],"Captured CP branch qualification changed")
    need(row(shadow,34)[0]==1. and row(globals_,83)[2]==0.,"Captured strength/no-volume qualification changed")
    resolve_raw,resolve_cb=constant_window(cap,lines,74,3,"1be870a2fa6e28c3")
    need(resolve_raw==shadow and row(resolve_raw,35)==[0.,0.,1.,1.],"Original Resolve74 no longer forces scene visibility1")
    resolve_program=Path("D:/ZMD_unpack/work/source_shadow_recovery/shaders/HGRP_ScreenSpaceShadowResolve/1F30E122A6D9C3257FDC2CC3BDC2B72EF60F7D1926138F89DBD6962C7FA24C52.dxbc")
    resolve_asm=disassemble(resolve_program,resolve_program.stem.lower(),0x80)
    resolve_cuts={name:slice_evidence(resolve_asm,a-1,b-1) for name,(a,b) in {
        "sceneForcedBranchGate":(82,83),"forcedSceneSelect":(330,334),"sceneStrengthAndRawRoleOutput":(416,420)}.items()}
    need(resolve_cuts["forcedSceneSelect"]["instructions"][3]=="mov r0.z, cb3[35].z","Original forced-scene producer changed")
    source_material_path=ACTOR/"material_properties.json"
    mat=one((m for m in read(source_material_path)["materials"] if m["name"]=="M_actor_ardelia_hair_01"),"Source Hair01 DTO missing")
    floats={f["name"]:f["value"] for f in mat["floats"]}
    parameters={name:struct.unpack_from("<f",material,offset)[0] for name,offset in {
        "_AlphaPremultiply":24,"_SurfaceType":32,"_EnableVFXColorAdjustment":48,
        "_ShadowColorBrightness":72,"_ShadowColorSaturation":76,"_HairBrowMaskThreshold":192,
        "_OutlineColorBrightness":216,"_OutlineColorSaturation":220,"_OutlineTintEnable":236}.items()}
    for name,value in parameters.items():
        # OutlineTintEnable is shader-default authoring absent from this DTO.
        if name in floats:need(value==struct.unpack("<f",struct.pack("<f",floats[name]))[0],"Source DTO/CB disagreement: "+name)
    need(parameters["_AlphaPremultiply"]==parameters["_SurfaceType"]==parameters["_EnableVFXColorAdjustment"]==parameters["_OutlineTintEnable"]==0.,"Source inactive alpha/color-adjust/tint branch changed")
    need(floats["_UseShadowLutTex"]==0 and "_SHADOW_LUT_TEX" not in mat["valid_keywords"],"Source Outline shadow branch gained LUT")
    slices={name:slice_evidence(asm,a-1,b-1) for name,(a,b) in RANGES.items()}
    need(slices["materialShadowBrightnessSaturation_NoLUT"]["instructions"]==[
        "mul r11.xyz, r3.xyzx, l(0x3f75c28f, 0x3f75c28f, 0x3f75c28f, 0x00000000)",
        "dp3 r2.w, r7.xyzx, l(0x3e59c6ed, 0x3f371437, 0x3d93d07d, 0x00000000)",
        "mad r7.xyz, r3.xyzx, cb6[4].zzzz, -r2.wwww",
        "mad r7.xyz, cb6[4].wwww, r7.xyzx, r2.wwww",
        "mul r7.xyz, r7.xyzx, l(0x3f75c28f, 0x3f75c28f, 0x3f75c28f, 0x00000000)"],"Source non-LUT shadow dataflow changed")
    rsrc={}
    for slot in (0,1,2,3,4,5,12,13,14,15):rsrc[str(slot)]=resource(cap,lines,94,slot,PS)
    scattering=nonempty_command(lines,94,"PSSetShaderResources","16: view=")
    rsrc["16"]=dict(slot=16,binding=scattering,descriptorExported=False,
        contract="Source IntegratedLightScattering binding exists; this selected event exports no t16 descriptor/pixels. Volume flag0 does not consume it, and no replacement texture is invented.")
    # Source root selection is independently read from this Outline's object
    # window, not borrowed from Fur110's different palette entry77953.
    root_index=words(objects,5)[0];need(words(objects,4)[3]&16 and root_index==76996,"Source Hair Outline palette selector changed")
    palette=Path(rsrc["1"]["descriptorFile"]["path"]).with_suffix(".buf")
    with palette.open("rb") as stream:stream.seek(root_index*16);rootraw=stream.read(48)
    need(len(rootraw)==48,"Selected source Hair root palette unavailable")
    lighting_audit=read(LIGHTING);source_frames=lighting_audit["sourceFrames"]
    frame=one((r for r in source_frames["rootBoneBindings"] if r["rendererPath"].endswith("S_actor_ardelia_hair_01_lod0")),"Exact Hair rootBone source proof missing")
    entries=[]
    for index,kind in enumerate((3,0,0,0,0,3,0,4)):
        records=[row(lights,6+index*8+i) for i in range(8)];raw=[words(lights,6+index*8+i) for i in range(8)]
        need(raw[3][3]==kind and records[5][3]==0 and records[7][3]==-1,"Actual Outline punctual record contract changed")
        entries.append(dict(nativeIndex=index,nprKind=kind,requiresSpotShadow=index==5,sourceShadowIndex=944 if index==5 else -1,
            records=records,recordUInt32=raw,materialNormalConsumer=kind in (0,1,3),depthGapConsumer=kind==3))
    bin_path=Path(rsrc["0"]["descriptorFile"]["path"]).with_suffix(".buf")
    bin_bytes=bin_path.read_bytes()
    need(hashlib.sha256(bin_bytes).hexdigest()==lighting_audit["binning"]["resource"]["payload"]["sha256"],"Outline's actual binning bytes differ from independently audited membership")
    punctual_raw=Path(rsrc["2"]["descriptorFile"]["path"]).with_suffix(".buf").read_bytes()
    spot_base=words(shadow,65)[0]+944*96
    spot_sha=hashlib.sha256(punctual_raw[spot_base:spot_base+96]).hexdigest()
    need(spot_sha=="2dc2bc00032baaf95dcd219777c6bf93f7e2b3b284a68711bf34eb093f74066b","Outline's actual Spot944 record differs")
    reflection=one((r for r in links["reflections"] if r["shader"]==link["shader"] and r["entry"]==455),"Exact Outline reflection missing")
    descriptors=[b for s in reflection["descriptorSets"] for b in s["bindings"]]
    runtime=REPO/"ZMD_URP/Runtime/Shaders"
    comparisons={
        "AkeCallerEligibility":marker(runtime/"EndfieldOutlineNative.hlsl","bool EndfieldOutlineNativeInputsReady()"),
        "AkeFrameProducer":marker(runtime/"EndfieldOutlineNative.hlsl","bool EndfieldOutlineNativeFrame("),
        "AkeUnconditionalShadowLUT":marker(runtime/"EndfieldOutlineNative.hlsl","float3 lut=EndfieldClothShadowLookup(prelight.rgb);"),
        "AkeMain":marker(runtime/"EndfieldOutlineLighting.hlsl","bool EndfieldOutlineAkeEvaluateMain("),
        "AkeTransparentRim":marker(runtime/"EndfieldOutlineLighting.hlsl","float3 EndfieldOutlineAkeNpr3("),
        "CommonIllumination":marker(runtime/"EndfieldIllumination.hlsl","EndfieldIlluminationResult EndfieldEvaluateIllumination("),
        "CommonOpaqueRimUV":marker(runtime/"EndfieldPunctual.hlsl","float2 EndfieldPunctualHairRimSampleUV("),
        "CommonOpaqueRimDepth":marker(runtime/"EndfieldPunctual.hlsl","float EndfieldPunctualHairRimDepthGate("),
        "CommonGlobalFogNoVolume":proof(runtime/"EndfieldOutlineFogNoVolume.hlsl")}
    states=read(SHADER_JSON)["m_SubShaders"][0]["m_Passes"][1]["m_State"]
    return dict(schema="endfield-ardelia-opaque-outline-captured-branch-source-v1",passed=True,
        scope="Exact capture2 Outline94 native526/ref455 source/physical-input audit and bounded reuse plan; no production implementation, Unity/GPU, full-PS/frame or normal-product assertion",
        producer=proof(Path(__file__)),capture=str(cap),event=94,log=proof(log),sourcePS=identity,sourceVS=vertex,VSBinding=vb,
        sourceExactPair=link,sourceNativeAlias606HasSameDXBC=True,sourceReflectionSHA256=reflection["sha256"],
        physicalConstantWindows=windows,characterParams0Through16=cp,sourceMaterial=proof(source_material_path),sourceMaterialName=mat["name"],sourceMaterialParameters=parameters,
        actualBranchFacts=dict(customTint=True,CP1y=1,autoIVVolumeActive=False,CP8=cp[8],autoRimColorActive=False,
            forceDirectionCP1w=1,forceColorCP12y=1,forceExposureEnvironmentAndIntensityCP12w=0,
            sceneDirectionalCustomData1=row(lights,3),environmentGlobalParams0=row(globals_,29),exposure=row(globals_,27),directionalShadowStrength=1,
            sceneShadowForcedLitByCP1z=False,sceneShadowForcedLitBySourceResolve=True,materialColorAdjustmentActive=False,outlineTintEnabled=False,alphaPremultiplyFlag=0,opaqueFinalAlpha=1,
            globalFogActive=True,globalFogVolumeActive=False,sourceBrowDiscardActive=True),
        sourceInstructions=slices,sourceResources=rsrc,reflectionBindings=descriptors,sourcePassState=states,
        sourceSceneShadowProducer=dict(event=74,capturedRuntimePS="1be870a2fa6e28c3",capturedPSBinding=one((dict(logLine=i+1,command=s)
            for i,s in enumerate(lines) if s.startswith("000074 PSSetShader(") and s.endswith("hash=1be870a2fa6e28c3")),"Original Resolve PS binding missing"),
            existingRecoveredOriginalProgram=proof(resolve_program),existingRecoveryContract=proof(resolve_program.parent.parent.parent/"source-shadow-contract.json"),
            physicalShadowData=resolve_cb,identicalToOutlineShadowData=True,row35=row(shadow,35),sourceInstructions=resolve_cuts,
            capturedBranchSceneR=1,scope="Original recovered/previously validated ScreenSpaceResolve branch plus actual equal ShadowData windows. CP1.z is0, but source Resolve row35.w1 chooses forcedScene1 before Outline reads R. No captured screen-mask pixel payload is asserted."),
        sourceHairRadialRoot=dict(instanceRow4UInt32=words(objects,4),instanceRow5UInt32=words(objects,5),rootIndex=root_index,
            byteOffset=root_index*16,lengthBytes=48,windowSHA256=hashlib.sha256(rootraw).hexdigest(),rows=[row(rootraw,i) for i in range(3)],
            capturedSourceOrigin=[row(rootraw,i)[3] for i in range(3)],paletteBuffer=proof(palette),sourceRootBoneBinding=frame,
            contract="Source66..74 selects palette[rootIndex+2].w as Z and palette[rootIndex].w as X; source89 adds original camera-world translation, then source90/94 creates horizontal epsilonY radial. This is Hair Head_Local, not Fur110 Pelvis entry77953."),
        sourceNormalRoles=dict(materialNormal="r10 = decoded and normalized t13 RG at unexpanded carrier projection with source no-jitter correction; feeds Main NoL/RD, ambient CP6/7 probe, view-gate, Default/Ramp NoL and NPR3 mappedNoL",
            radial="r5 = source carrier minus Hair palette XZ, Y=2^-14 then normalize; feeds AutoRim/NPR1/3 unshadowed eligibility, not source main material normal",
            shadowBias="r6 = normalize(raw interpolated VS v3), independent of r10/r5; feeds inline Spot source bias",
            view="r0.yzw = source perspective/ortho view with max(dot,asfloat0x322bcc77); no invented camera axis"),
        mainReuseDecision=dict(allowedInCapturedBranch=True,currentAkeWrapperDropIn=False,
            exactReusableKernels=["EndfieldOutlinePrelight","EndfieldResolveIlluminationMainLight","EndfieldResolveIlluminationEnvironment (CustomTint)","EndfieldIlluminationClothHairRampU","EndfieldOutlineAkeViewGate (pass material normal)","EndfieldIlluminationClothHairGates(1,rawOpaqueRoleG,RD.a,materialNormalViewGate)","EndfieldEvaluateIllumination","existing source-order alpha/main composition","EndfieldOutlineFogRGBNoVolumeEvaluate"],
            requiredChanges=["Keep material normal, radial and normalized VS bias normal as separate inputs. Current Ake frame.paletteRadialWS is hardwired as Main/probe/RD/View normal and cannot stand for all three.",
                "Replace unconditional Ake LUT lookup for this source variant by exact shadow brightness/saturation sequence329..332: Sat(prelight*.55,1.1)*.96. Source has no ShadowLUT resource/read.",
                "Read opaque roleG at the SAME unexpanded carrier pixel as t13. Source sceneR gets directional strength and CP1.z; Resolve74 row35=(0,0,1,1) proves captured sceneR1, so current sourceForcedScene1 producer is valid here. G enters gates raw; Ake Main re-strengthens Role4. Captured strength1 gives a bounded numerical equivalence, not general opaque-G permission.",
                "Opaque caller must pass source Brow clip, type3/surface0 and the ten-draw source normal validity/order contract; current Ake readiness only allows type3/surface1. Forced scene-shadow readiness itself is already supported by the actual Resolve74 contract.",
                "Reuse Default0/Ramp1/Fog4 math with materialNormal NoL, radial eligibility and actual Spot9. Replace transparent NPR3 analytic view-width gate by original opaque Hair depth query/gap, retaining final alpha MAD."],
            forbiddenAdditions=["No strand/RS spec, cubemap, emission or generic Hair surface BRDF: original Outline has none.","Do not add EndfieldNativeCustomTintDefaultRim merely because surface binding has it; source465..531 is explicit CP8 AutoRim, whose RGB is zero here."]),
        localLights=dict(candidateIndices=list(range(8)),sourceBinningAudit=proof(LIGHTING),actualOutlineBinningPayload=proof(bin_path),actualSpot944RecordSHA256=spot_sha,records=entries,
            activeDifference="Native indices0 and5 are NPR3. Both require original point-clamp camera-depth offset/gap test; index5 additionally requires Spot944. They are current captured work, not optional future branches.",
            sourceDepthContract="Expanded raster UV v0.xy*ScreenReciprocal, offset normalized(viewMatrixXY*materialNormal) with width/aspect*.006, source ScreenParams zw clamps; point-clamp SampleLevel0(t3), original ZBufferParams linearization then smoothstep((sampledDepth-fragmentEyeDepth-.1)*10). Material-normal carrier pixel is a different query."),
        heldBranches=dict(AutoIV="CP1.y<.5 would require original 3D IV A/B lod0/1/3 and SH reconstruction133..324; currentCP1.y1 bypasses, do not fake white volume.",
            AutoRim="CP8.rgb0 means zero color; source has depth-based opaque AutoRim465..531. Existing Ake AddAutoRim uses transparent view gate and would not cover future nonzeroCP8.",
            materialColorAdjustment="cb6[3].x0 bypasses945..967; keep explicit captured guard or implement exact material saturation/contrast/brightness/color/rim sequence later.",
            fogVolume="globalFog[12].z=0 selects non-volume1078..1131. Volume/IntegratedScattering branch994..1077 remains separate unsupported input.",
            secondaryMRT="Original opaque Outline also writes motion/type targeto1 (source333..354,1151), not normal metadata. Current preview color can be bounded separately; no source motion-buffer parity is established."),
        runtimeComparison=comparisons,readiness=dict(sourceInputAudit=True,sourceArithmeticGPUValidated=False,productionImplemented=False,normalAttachmentConsumed=False,wholeFrameValidated=False))

def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUTPUT);args=parser.parse_args()
    result=run();args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(json.dumps(result,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(dict(passed=True,event=94,customTint=True,autoIVActive=False,activeNPR3=[0,5],report=str(args.output)),ensure_ascii=False))

if __name__=="__main__":main()
