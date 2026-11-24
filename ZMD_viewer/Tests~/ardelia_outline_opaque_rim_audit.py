#!/usr/bin/env python3
"""Original opaque Outline94 NPR3 depth query/gate and depth-stage contract.

No Unity/GPU/scene or production edits. Frozen input/ASM cutpoints yield CPU
expected fixtures independently from the candidate. Source v0.w remains an
explicit operand; a Unity SV_Position mapping is not guessed.
"""
from __future__ import annotations
import argparse
import copy
import hashlib
import json
import math
from pathlib import Path
import re
import struct

from ardelia_captured_lighting_audit import need,one,proof
from ardelia_hair_pregb_qualification_audit import ACTOR
from ardelia_outline_normal_producer_audit import PS,PS_SHA,commands,constant_window,nonempty_command,resource,shader
from ardelia_pregb_depth_order_audit import inherited
from ardelia_pregb_other_normals_audit import stage_material_window
from fur_instruction_oracle import f32,bits,from_bits
from outline_material_inputs_audit import CAPTURES,INDEX,LINKS,PROJECT,read
from outline_prelight_oracle import OriginalSlice,slice_evidence

HERE=Path(__file__).resolve().parent
REPO=HERE.parent.parent
OUTPUT=PROJECT/"TestResults/ArdeliaFurSource/outline-opaque-rim-depth-source-audit.json"
CANDIDATE=HERE/"EndfieldOutlineOpaqueRimCandidate.hlsl"
ORDER=PROJECT/"TestResults/ArdeliaFurSource/pregb-depth-order-source-manifest.json"
SHADER_ROOT=Path("D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1")
RANGES={"rasterUV":(107,107),"viewMatrixProjection":(482,484),"normalizeAndAspect":(485,489),"UVBounds":(490,491),
 "tintFirstMAD":(537,537),"incomingAccumulatorSelection":(551,551),"depthUVSample":(886,890),"linearDepth":(891,892),"depthGapGate":(893,898),
 "visibilityAndAttenuation":(899,900),"projectedLightDirection":(901,907),"mappedNormalAndTint":(908,909),
 "zeroSpecular":(910,910),"lightColor":(923,923),"rawContribution":(925,928),"finalAlphaMAD":(929,929)}

def row(raw,i):return list(struct.unpack_from("<4f",raw,i*16))
def words(raw,i):return list(struct.unpack_from("<4I",raw,i*16))
def code_marker(path,text):
    code=path.read_text(encoding="utf-8-sig");need(text in code,"Runtime producer comparison moved: "+text)
    return dict(file=proof(path),line=code[:code.index(text)].count("\n")+1,marker=text)

class DynamicOriginalSlice(OriginalSlice):
    def read(self,operand):
        # Resolve the original dynamic address from the explicit uint register
        # cutpoint. No source arithmetic is replaced by the candidate formula.
        def address(m):
            register,channel,offset=m.groups()
            return f"cb3[{bits(self.registers[register]['xyzw'.index(channel)])+int(offset)}]"
        return super().read(re.sub(r"cb3\[(r\d+)\.([xyzw]) \+ (\d+)\]",address,operand))

def capture_index_slice(cap,lines,event,vs,ps,count):
    bind=inherited(lines,event," IASetIndexBuffer(")
    m=re.search(r"Format:(\d+), Offset:(\d+)\) hash=([\da-f]+)",bind["command"]);need(m is not None,"Source IA bind changed")
    fmt,offset,h=m.groups();width={57:2,42:4}[int(fmt)];offset=int(offset)
    path=one(cap.glob(f"{event:06d}-ib=*{h}*-vs={vs}-ps={ps}.buf"),"Original IB pool missing")
    with path.open("rb") as stream:stream.seek(offset);raw=stream.read(count*width)
    need(len(raw)==count*width,"Captured IB slice exceeds pool")
    return dict(binding=bind,pool=proof(path),byteOffset=offset,indexFormat=int(fmt),indexCount=count,sliceSHA256=hashlib.sha256(raw).hexdigest())

def source_depth_stage(cap,lines,index,links):
    old=read(ORDER);oldrows={r["sourceEvent"]:r for r in old["draws"]};mats={m["name"]:m for m in read(ACTOR/"material_properties.json")["materials"]}
    rows=[]
    for event,pre_event,material_name in ((50,47,"M_actor_ardelia_hair_01"),(51,48,"M_actor_ardelia_cloth_02"),(52,49,"M_actor_ardelia_cloth_03")):
        vs=inherited(lines,event," VSSetShader(")["command"].rsplit("hash=",1)[1];ps=inherited(lines,event," PSSetShader(")["command"].rsplit("hash=",1)[1]
        vp,vasm=shader(index,vs);pp,pasm=shader(index,ps)
        link=one((x for x in links["links"] if x["passName"]=="DepthOnlyOutline" and all(any(d["sha256"].lower()==sha for d in x["dxbc"]) for sha in (vp["source"]["sha256"],pp["source"]["sha256"]))),"Unique original depth-outline pair missing")
        mat=mats[material_name];values={x["name"]:x["value"] for x in mat["floats"]}
        path=SHADER_ROOT/link["shader"].replace("/","_")/"serialized_shader.json";state=read(path)["m_SubShaders"][0]["m_Passes"][link["passIndex"]]["m_State"]
        need(state["zTest"]["val"]==4 and state["zWrite"]["val"]==1 and state["culling"]["val"]==1,"Original depth-outline z/cull changed")
        count=oldrows[pre_event]["indexCount"];ib=capture_index_slice(cap,lines,event,vs,ps,count)
        need(ib["sliceSHA256"]==oldrows[pre_event]["indexSource"]["sliceSHA256"],"DepthOnlyOutline actual index sequence differs from audited source mesh")
        mr,mp=constant_window(cap,lines,event,1,ps);gr,gp=constant_window(cap,lines,event,0,ps)
        vr,vp_cb=stage_material_window(cap,lines,event,vs,ps)
        threshold=struct.unpack_from("<f",mr,192 if event==50 else 36)[0]
        need(threshold==.5 and struct.unpack_from("<f",gr,416)[0]==-1.,"Depth-outline source clip/bias changed")
        refname=state["stencilRef"]["name"];ref=values[refname]
        ds=inherited(lines,event," OMSetDepthStencilState(");need(f"StencilRef:{int(ref)})" in ds["command"],"Actual depth-outline stencil ref mismatch")
        normal_mask_reads=[dict(line=i+1,instruction=x.strip()) for i,x in enumerate(vasm) if x.strip().startswith("sample_l_")]
        reflection=one((r for r in links["reflections"] if r["shader"]==link["shader"] and r["entry"]==link["parameterEntry"]),"Depth-outline reflection missing")
        sampler=one((b for s in reflection["descriptorSets"] for b in s["bindings"] if b["name"]=="s_linear_repeat_sampler"),"Depth-outline Repeat sampler missing")
        # Masked VS also binds this sampler at VSs0; its high byte is0 rather
        # than255. The selected pixel sampler byte remains PSs0 in all three.
        need((sampler["packedBinding"]>>16)&255==0,"Depth-outline PS s0 mapping differs")
        rows.append(dict(sourceEvent=event,sourceMaterial=material_name,targetRendererName=oldrows[pre_event]["targetRendererName"],targetMaterialSlot=0,
            sourceVS=vp,sourcePS=pp,sourcePair=link,actualIndexSlice=ib,exactIndicesMatchPreGBEvent=pre_event,
            sourceShaderLab=proof(path),sourceState=dict(zWrite=1,zTest=4,cull=1,stencilRef=ref,stencilCompare=state["stencilOp"]["comp"]["val"],stencilPass=2,stencilReadMask=state["stencilReadMask"]["val"],stencilWriteMask=state["stencilWriteMask"]["val"]),
            actualDSState=ds,actualRasterState=inherited(lines,event," RSSetState("),
            clipKind="BrowMask.R" if event==50 else "BaseMap.A * BaseColor.A",clipThreshold=threshold,
            clipInstructions=slice_evidence(pasm,33,36),clipTexture=resource(cap,lines,event,0,ps),clipSampler=sampler,
            PSGlobals=gp,PSMaterial=mp,VSMaterial=vp_cb,sourceVSBaseST=row(vr,10),
            sourceVSOutlineWidth=row(vr,13)[0],sourceVSOutlineOffsetZ=row(vr,13)[1],sourceVSOutlineAverageNormal=row(vr,14)[0],
            sourceOutlineMaskEnabled=values["_EnableOutlineMask"],sourceVSExplicitLODTextureReads=normal_mask_reads,
            sourceVSGeometryReadiness="Exact original VS identity/index/mask and material scalars are locked; no current Unity expanded rasterization parity is asserted."))
    # The D3D object identity is sufficient to carry the already source-linked
    # depth/stencil and raster states into two otherwise unrecognized programs.
    known_depth=inherited(lines,42," OMSetDepthStencilState(")["command"].split("pDepthStencilState:",1)[1].split(",",1)[0]
    known_off=inherited(lines,44," RSSetState(")["command"].split("pRasterizerState:",1)[1].split(")",1)[0]
    known_back=inherited(lines,42," RSSetState(")["command"].split("pRasterizerState:",1)[1].split(")",1)[0]
    for event,count,ref,cull,rs in ((53,2304,0,0,known_off),(54,6,5,2,known_back)):
        ds=inherited(lines,event," OMSetDepthStencilState(");raster=inherited(lines,event," RSSetState(")
        need(f"pDepthStencilState:{known_depth}, StencilRef:{ref})" in ds["command"] and f"pRasterizerState:{rs})" in raster["command"],"Unknown source geometry no longer shares the verified D3D state object")
        rows.append(dict(sourceEvent=event,indexCount=count,sourceVSBinding=inherited(lines,event," VSSetShader("),sourcePSBinding=inherited(lines,event," PSSetShader("),
            sourceProgramAndMeshIdentity="unknown",sourceClip="unknown",actualDSState=ds,actualRasterState=raster,
            sourceState=dict(zWrite=1,zTest=4,stencilCompare=8,stencilPass=2,stencilReadMask=255,stencilWriteMask=255,stencilRef=ref,cull=cull),
            stateProof="Same captured D3D depth/stencil object as exact source-linked PreGB42; same raster state as PreGB44(CullOff) or42(CullBack). Identity/clip and actual raster coverage are not inferred."))
    input_depth=resource(cap,lines,58,0,"369077d5c1ad162e")
    need(input_depth["resource"]=="0x00000018B53158A0","Fullscreen depth producer no longer reads the original shared actor DSV")
    output=one((b for b in commands(lines,58,"OMSetRenderTargets") if any("0: view=" in s and "resource=0x00000018DBAB5120" in s for s in b["lines"])),"Original camera-depth R32 destination missing")
    return dict(frozenPreGBManifest=proof(ORDER),draws=rows,sourceSharedDepthResource="0x00000018B53158A0",
        sourceDepthSnapshotEvent=58,sourceDepthInput=input_depth,sourceDepthOutput=output,
        sourceCopyRuntimePS="369077d5c1ad162e",sourceCopyOriginalProgramRecovered=False,
        sourceCopyBoundary="Captured fullscreen draw58 reads the shared DSV through t0 and writes the R32 texture later consumed by Outline94 t3. Original copy shader is absent from the current recovered-program index, so original bit-copy/transform precision is not claimed.",
        dependency="Start with explicit source40 far0/stencil0 clear, replay audited40..49, then expanded DepthOnlyOutline50..52 plus53/54 before the sampled depth snapshot. All-ten native material-normal selectedDepth ends before these extra draws and cannot stand for t3.")

def fixture_cases(source_transform,source_screen,source_z,source_lights):
    n=[.2,.7,.4];length=math.sqrt(sum(x*x for x in n));n=[f32(x/length) for x in n]
    base=dict(normal=n,viewColumns=source_transform,screenParams=source_screen,screenReciprocal=[f32(1/source_screen[0]),f32(1/source_screen[1])],rasterPosition=[1280.5,800.5],
        zBufferParams=source_z,sampledRawDepth=.024,sourceFragmentWOperand=4.,cameraBackward=source_transform[3][:3],
        lightDirection=[.35,.3,.8],lightColor=source_lights[0]["color"],nprWidth=source_lights[0]["width"],nprTint=source_lights[0]["tint"],nativeLightIndex=0,
        activeAttenuation=.37,nativeVisibilityOrRadialEligibility=.73,prelight=[.1234567,.81,1.37],alphaPremultiplyFactor=1.,incomingColor=[.14,.27,.64])
    def c(name,**changes):x=copy.deepcopy(base);x.update(changes);x["name"]=name;return x
    rows=[c("captured-NPR0-parameters-injected-carrier"),c("captured-NPR5-parameters-injected-carrier",nativeLightIndex=5,lightColor=source_lights[1]["color"],nprTint=source_lights[1]["tint"]),
        c("depth-gate-dark",sampledRawDepth=.03),c("depth-gate-full",sampledRawDepth=.02),c("far0",sampledRawDepth=0.),c("near1",sampledRawDepth=1.),
        c("gap-control-below",zBufferParams=[0,0,0,1],sourceFragmentWOperand=1.),c("gap-control-low",zBufferParams=[0,0,0,1],sourceFragmentWOperand=.9),
        c("gap-control-half",zBufferParams=[0,0,0,1],sourceFragmentWOperand=.85),c("gap-control-high",zBufferParams=[0,0,0,1],sourceFragmentWOperand=.8),
        c("width-zero",nprWidth=0.),c("width-negative",nprWidth=-.35),c("width-large",nprWidth=100.),
        c("left-edge",rasterPosition=[.5,800.5],normal=[1,0,0],nprWidth=10.),c("right-edge",rasterPosition=[2559.5,800.5],normal=[-1,0,0],nprWidth=10.),
        c("top-edge",rasterPosition=[1280.5,.5],normal=[0,-1,0],nprWidth=10.),c("bottom-edge",rasterPosition=[1280.5,1599.5],normal=[0,1,0],nprWidth=10.),
        c("visibility-zero",nativeVisibilityOrRadialEligibility=0.),c("visibility-full",nativeVisibilityOrRadialEligibility=1.),c("attenuation-zero",activeAttenuation=0.),
        c("alpha-fraction-finalMAD",alphaPremultiplyFactor=.37),c("alpha-zero-keeps-prior",alphaPremultiplyFactor=0.),c("nonzero-HDR-accumulator",incomingColor=[3.1,.002,17.]),
        c("tint-zero",nprTint=0.),c("tint-over-one",nprTint=1.3),c("red-HDR-prelight",prelight=[4.17,.013,.63]),
        c("identity-view",viewColumns=[[1,0,0,0],[0,1,0,0],[0,0,1,0],[0,0,1,0]],cameraBackward=[0,0,1]),
        c("long-camera-backward",cameraBackward=[f32(x*2) for x in base["cameraBackward"]]),
        c("portrait-grid",screenParams=[720,1280,f32(1+1/720),f32(1+1/1280)],screenReciprocal=[f32(1/720),f32(1/1280)],rasterPosition=[.5,1279.5],nprWidth=10.)]
    return rows

def run():
    cap=one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"),"Unique source capture2 required")
    log=cap/"log.txt";lines=log.read_text(encoding="utf-8-sig").splitlines();index,links=read(INDEX),read(LINKS)
    identity,asm=shader(index,PS,PS_SHA);slices={k:slice_evidence(asm,a-1,b-1) for k,(a,b) in RANGES.items()}
    transform,tp=constant_window(cap,lines,94,0,PS);globals_,gp=constant_window(cap,lines,94,1,PS);lights,lp=constant_window(cap,lines,94,3,PS)
    screen,z=row(globals_,5),row(globals_,2);need(screen[:2]==[2560.,1600.] and z[2:]==[f32(9.9999),f32(.0001)],"Source camera depth constants changed")
    normal_view=[row(transform,i) for i in (0,1,2,6)]
    source_lights=[]
    for i in (0,5):
        need(words(lights,6+8*i+3)[3]==3,"Current source light is not NPR3")
        source_lights.append(dict(nativeIndex=i,color=row(lights,6+8*i)[:3],width=row(lights,6+8*i+4)[0],tint=row(lights,6+8*i+4)[1],shadowIndex=row(lights,6+8*i+3)[0]))
    reflection=one((r for r in links["reflections"] if r["shader"]=="HGRP/CharacterNPR_Hair" and r["entry"]==455),"Source Outline reflection missing")
    depth_sampler=one((b for s in reflection["descriptorSets"] for b in s["bindings"] if b["name"]=="s_point_clamp_sampler"),"Point-clamp sampler reflection missing")
    need(depth_sampler["packedBinding"]==0xff00ff03,"Actual Outline PS s0 is not source point-clamp")
    fixtures=[]
    for item in fixture_cases(normal_view,screen,z,source_lights):
        for k in ("normal","screenParams","screenReciprocal","rasterPosition","zBufferParams","cameraBackward","lightDirection","lightColor","prelight","incomingColor"):item[k]=list(map(f32,item[k]))
        item["viewColumns"]=[list(map(f32,r)) for r in item["viewColumns"]]
        for k in ("sampledRawDepth","sourceFragmentWOperand","nprWidth","nprTint","activeAttenuation","nativeVisibilityOrRadialEligibility","alphaPremultiplyFactor"):item[k]=f32(item[k])
        light_index=item["nativeLightIndex"];npr_row=6+8*light_index+4;color_row=6+8*light_index
        regs={"v0":[*item["rasterPosition"],0,item["sourceFragmentWOperand"]],"r10":[*item["normal"],item["nativeVisibilityOrRadialEligibility"]],
            "r3":[*item["prelight"],0],"r8":[0,0,0,item["activeAttenuation"]],"r17":[*item["incomingColor"],0],"r18":[0,0,0,1],"r23":[*item["lightDirection"],0],
            "r14":[0,0,from_bits(npr_row-6),0],"r12":[0,0,0,from_bits(color_row-6)],"r2":[0,0,0,item["alphaPremultiplyFactor"]],
            "cb1[0]":[*item["screenParams"][:2],*item["screenReciprocal"]],"cb1[5]":item["screenParams"],"cb1[2]":item["zBufferParams"],
            f"cb3[{npr_row}]":[item["nprWidth"],item["nprTint"],0,0],f"cb3[{color_row}]":[*item["lightColor"],0],
            "cb0[0]":item["viewColumns"][0],"cb0[1]":item["viewColumns"][1],"cb0[2]":item["viewColumns"][2],"cb0[6]":[*item["cameraBackward"],0]}
        machine=DynamicOriginalSlice(regs,{"t3":[item["sampledRawDepth"],.21,.63,.81]});expected={}
        for name,cut in slices.items():
            machine.run(cut["instructions"]);r=machine.registers
            if name=="rasterUV":expected["rasterUV"]=r["r8"][:2]
            elif name=="viewMatrixProjection":expected["rawNormalViewXY"]=r["r15"][:2]
            elif name=="normalizeAndAspect":expected["aspectDirection"]=r["r15"][:2]
            elif name=="depthUVSample":expected["depthUV"]=r["r25"][:2]
            elif name=="linearDepth":expected["sampledLinearDepth"]=r["r13"][1]
            elif name=="depthGapGate":expected["depthGapGate"]=r["r13"][1]
            elif name=="visibilityAndAttenuation":expected["weightedAttenuation"]=r["r8"][3]
            elif name=="projectedLightDirection":expected["projectedLightDirection"]=[-x for x in r["r23"][:3]]
            elif name=="mappedNormalAndTint":expected.update(normalLight=r["r17"][3],tint=r["r22"][:3])
            elif name=="rawContribution":expected["rawContribution"]=r["r14"][:3]
            elif name=="finalAlphaMAD":expected["accumulatedColor"]=r["r18"][:3]
        need(all(math.isfinite(x) for v in expected.values() for x in (v if isinstance(v,list) else [v])),"Source fixture left a defined projection/depth domain")
        item["expected"]=expected;item["sourceDomainValid"]=True;fixtures.append(item)
    need(len(fixtures)==29,"Frozen opaque-rim fixture set changed")
    return dict(schema="endfield-ardelia-outline-opaque-rim-depth-source-v1",passed=True,
        scope="Original Outline94 native526/ref455 active NPR3 query, depth-linearization/gap, material normal, original tint and final alpha-MAD cutpoints. Independent CPU execution of hash-locked original ASM on injected raw depth and geometry cutpoints. No GPU/real texture pixels/Unity source-v0.w mapping/producer/BSDF/full frame claim.",
        producer=proof(Path(__file__)),sourcePS=identity,sourceLog=proof(log),sourceInstructions=slices,physicalTransformCB=tp,physicalGlobalsCB=gp,physicalLightsCB=lp,
        originalCameraInputs=dict(sourceScreenReciprocal=row(globals_,0)[2:],screenParams=screen,zBufferParams=z,viewColumns0_1_2_6=normal_view),sourceLights=source_lights,
        originalDepthResource=resource(cap,lines,94,3,PS),sourcePointClampSampler=depth_sampler,actualSamplerBinding=nonempty_command(lines,94,"PSSetSamplers","0: handle="),
        depthProducer=source_depth_stage(cap,lines,index,links),candidateHLSL=proof(CANDIDATE),reusedPunctualKernel=proof(REPO/"ZMD_URP/Runtime/Shaders/EndfieldPunctual.hlsl"),
        existingCurrentCameraAdapter=dict(
            graphProduct=code_marker(REPO/"ZMD_URP/Runtime/Universal/EndfieldPunctualVisibilityRendererFeature.cs","TextureHandle depth = resources.cameraDepthTexture;"),
            matchingCameraProjection=code_marker(REPO/"ZMD_URP/Runtime/Universal/EndfieldPunctualVisibilityRendererFeature.cs","public static Vector4 DepthParameters("),
            publicBindingAPI=code_marker(REPO/"ZMD_URP/Runtime/EndfieldExternalInputs.cs","public static void BindNativePunctualInputs("),
            actualSurfaceSample=code_marker(REPO/"ZMD_URP/Runtime/Shaders/EndfieldIlluminationBinding.hlsl","float rawDepth=SAMPLE_TEXTURE2D_X_LOD(_EndfieldPunctualCameraDepth,sampler_PointClamp,query.hairRimDepthUV,0).r;"),
            existingUnityOperandAdapter=code_marker(REPO/"ZMD_URP/Runtime/Shaders/EndfieldIlluminationBinding.hlsl","punctual.fragmentLinearEyeDepth=-TransformWorldToView(input.positionWS).z;"),
            scope="Existing EndfieldPunctualVisibilityProduct.CameraDepth is a real same-camera URP prepass handle with current near/far/reversed-Z coefficients and fixed screen grid; the pass and end-camera clear establish lifetime. A new graph consumer must explicitly read that handle and bind/use its matching camera parameters, not inherit post-render globals. This is an available preview depth adapter, not proof it contains source expanded depth-only draws50..52 or unknown53/54.",
            originalVsCurrentProjection="Captured source near/far gives Z.z9.9998998642/Z.w.00009999999747. A current Unity depth texture needs coefficients from its actual projection; do not apply this captured pair to a different current near/far texture merely because dimensions match."),
        reusable=dict(query="EndfieldPunctualHairRimSampleUV: original normalized material-normal viewXY, native ScreenParams aspect and zw bounds, NPR width*.006",depth="EndfieldPunctualHairRimDepthGate: source linear sample minus independently supplied source fragment operand, .1 offset,10 multiplier and exact Hermite",direction="EndfieldPunctualRimDirection: original raw cameraBackward double-cross sign/normalize"),
        newCallerWork=["Supply actual current-camera point-clamp LOD0 raw depth matching the source post40..54 snapshot contract, not private preGB selectedDepth; keep a readiness/provenance boundary for unknown53/54 and unrecovered copy shader.","Project source material-normal (not radial or bias normal) with actual source-view basis. Expanded raster pixel UV feeds depth offset; the carrier-projection pixel used to obtain material normal is a separate query.","Resolve sourcePS v0.w correspondence using a real current-camera draw and matching source VS clip contract. This audit does not assert Unity SV_Position.w, its reciprocal or an inferred view depth is the source operand.","Use already-resolved Spot944/radial eligibility and active geometry attenuation; neither gate is manufactured here.","Keep original MAD(prelight,.96,-.5) before NPR tint. Generic EndfieldEvaluatePunctualRim takes rounded nativeDiffuse-.5 and is not an exact replacement at this cutpoint; add a thin opaque source combiner or parameterize the already exact Outline tint combiner.","Final source update is MAD(rawContribution,sourceMainAlphaFactor,incomingRGB), after main and earlier lights. Do not pre-multiply into generic surface BSDF or reorder the two active NPR3 lights."],
        fixtureCount=len(fixtures),fixtures=fixtures,undefinedDomains="Zero material-normal viewXY, parallel camera/light double-cross or zero linear-depth denominator remain original undefined domains; no invented direction, white visibility or repaired depth is asserted.",
        readiness=dict(GPUExecuted=False,sourceDepthProducerRestored=False,UnityFragmentOperandMappingProven=False,wholeFrameValidated=False))

def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUTPUT);args=parser.parse_args()
    result=run();args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(json.dumps(result,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps(dict(passed=True,fixtures=result["fixtureCount"],depthStages=[r["sourceEvent"] for r in result["depthProducer"]["draws"]],report=str(args.output)),ensure_ascii=False))

if __name__=="__main__":main()
