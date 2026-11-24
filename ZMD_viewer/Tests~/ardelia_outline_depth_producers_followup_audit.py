#!/usr/bin/env python3
"""Close Outline94 PS-position-W and stage53/54/depth-Blit58 source gaps.

Only cached original DXBC, manifests, physical capture bytes and existing
current-camera reports are read. No source extraction, Runtime/Assets edits,
Unity or GPU. Earlier frozen fixture reports remain untouched.
"""
from __future__ import annotations
import argparse
import hashlib
import html
import json
from pathlib import Path
import re
import struct

from ardelia_captured_lighting_audit import need,one,proof
from ardelia_outline_normal_producer_audit import PS,PS_SHA,commands,constant_window,nonempty_command,resource,shader
from ardelia_pregb_depth_order_audit import inherited
from fur_instruction_oracle import disassemble,f32
from outline_material_inputs_audit import CAPTURES,INDEX,LINKS,PROJECT,fnv0,read
from outline_prelight_oracle import slice_evidence

REPO=Path(__file__).resolve().parents[2]
OUT=PROJECT/"TestResults/ArdeliaFurSource"
OUTPUT=OUT/"outline-depth-producer-followup-source-audit.json"
STAGE=Path("D:/ZMD_unpack/work/live_capture_20261114/stage-ground-audit-061736")
COPY=PROJECT/"TestResults/AkekuriFurNative/ardelia-outline-copy-source-audit.json"
CAMERA=PROJECT/"TestResults/AkekuriFurNative/outline-camera-inputs-gpu.json"
SPEC=OUT/"D3D11_3_FunctionalSpec.htm"
SPEC_URL="https://microsoft.github.io/DirectX-Specs/d3d/archive/D3D11_3_FunctionalSpec.htm#PixelShaderInputs"

def row(raw,i):return list(struct.unpack_from("<4f",raw,i*16))
def words(raw,i):return list(struct.unpack_from("<4I",raw,i*16))
def dot(a,b):return sum(x*y for x,y in zip(a,b))
def mv(rows,value):return [dot(r,value) for r in rows]
def matrix_rows(columns):return [[columns[c][r] for c in range(4)] for r in range(4)]
def original(path,runtime):
    p=Path(path);raw=p.read_bytes();need(hashlib.sha256(raw).hexdigest()==p.stem.lower() and fnv0(raw)==runtime,"Original program SHA/FNV identity changed")
    return dict(runtimeHash=runtime,source=proof(p)),disassemble(p,p.stem.lower(),0x80)

def stage_window(cap,lines,event,stage,slot,ps):
    command=nonempty_command(lines,event,stage+"SetConstantBuffers1",f"{slot}: resource=")
    line=one((x for x in command["lines"] if re.match(rf"\s+{slot}: resource=",x)),"Unique stage window missing")
    m=re.fullmatch(rf"\s+{slot}: resource=(0x[\da-fA-F]+) hash=([\da-f]+) first_constant=(\d+) num_constants=(\d+)",line)
    need(m is not None,"Stage CB binding format changed");_,h,first,count=m.groups();offset,size=int(first)*16,int(count)*16
    p=one(cap.glob(f"{event:06d}-{stage.lower()}-cb{slot}={h}-vs=*-ps={ps}.buf"),"Stage CB pool missing")
    with p.open("rb") as f:f.seek(offset);raw=f.read(size)
    need(len(raw)==size,"Stage CB window exceeds pool")
    return raw,dict(stage=stage,slot=slot,event=event,offsetBytes=offset,lengthBytes=size,windowSHA256=hashlib.sha256(raw).hexdigest(),pool=proof(p),binding=command)

def vertex_index_identity(cap,event,record):
    vs,ps=record["vsRuntimeHash"],record["psRuntimeHash"]
    text=one(cap.glob(f"{event:06d}-vb0=*-vs={vs}-ps={ps}.txt"),"Current vertex layout missing")
    with text.open(encoding="utf-8-sig") as f:header="".join(f.readline() for _ in range(90))
    def integer(label):return int(one(re.findall(r"(?m)^"+re.escape(label)+r": (\d+)$",header),"Vertex header missing: "+label))
    offset,stride,count=integer("byte offset"),integer("stride"),integer("vertex count")
    need(stride==40 and "SemanticName: POSITION\n  SemanticIndex: 0\n  Format: R32G32B32_FLOAT\n  InputSlot: 0\n  AlignedByteOffset: 0" in header,"Current position layout differs from original source contract")
    mesh_path=Path(record["geometry"]["sourceMesh"]);mesh=read(mesh_path)
    need(count==mesh["m_VertexCount"],"Current vertex count differs from source mesh")
    p=text.with_suffix(".buf")
    with p.open("rb") as f:f.seek(offset);raw=f.read(count*stride)
    actual=b"".join(raw[i*stride:i*stride+12] for i in range(count));expected=struct.pack("<"+str(len(mesh["positions"]))+"f",*mesh["positions"])
    need(actual==expected,"Current original-order vertex float32 bytes differ from source mesh")
    ib=one(cap.glob(f"{event:06d}-ib=*-vs={vs}-ps={ps}.txt"),"Current index layout missing")
    with ib.open(encoding="utf-8-sig") as f:ih="".join(f.readline() for _ in range(20))
    im=re.search(r"(?m)^byte offset: (\d+)$",ih);need(im is not None,"Current index offset missing")
    io=int(im[1]);ip=ib.with_suffix(".buf")
    with ip.open("rb") as f:f.seek(io);iraw=f.read(len(mesh["indices"])*2)
    expected_indices=struct.pack("<"+str(len(mesh["indices"]))+"H",*mesh["indices"])
    need(iraw==expected_indices,"Current original-order index sequence differs from source mesh")
    return dict(sourceMesh=proof(mesh_path),vertexHeader=proof(text),vertexPool=proof(p),vertexOffset=offset,vertexStride=stride,vertexCount=count,
        positionFloat32SHA256=hashlib.sha256(actual).hexdigest(),positionsExactFloat32InOriginalOrder=True,
        indexHeader=proof(ib),indexPool=proof(ip),indexOffset=io,indexCount=len(mesh["indices"]),indexSliceSHA256=hashlib.sha256(iraw).hexdigest(),indicesExact=True)

def position_w(cap,lines):
    text=SPEC.read_text(encoding="utf-8-sig");plain=re.sub(r"\s+"," ",html.unescape(re.sub(r"<[^>]+>"," ",text)))
    quote="w is the reciprocal of the linearly interpolated 1/w value."
    need(quote in plain,"Primary Direct3D position-W definition changed")
    p,psasm=shader(read(INDEX),PS,PS_SHA)
    need("dcl_input_ps_siv linear noperspective v0.xyw, position" in psasm,"Original PS position declaration changed")
    vs_hash=inherited(lines,94," VSSetShader(")["command"].rsplit("hash=",1)[1]
    v,vsasm=shader(read(INDEX),vs_hash,"4f58c14b26897fb5163ce70705e0b7f3b4e6c292154d56f83ae9e66c829d1061")
    need(vsasm[314].strip()=="mov o0.w, r3.z","Original Outline no longer preserves carrier clipW")
    raw,cb=constant_window(cap,lines,94,0,PS)
    view=[row(raw,i) for i in range(4)];vp=[row(raw,i) for i in range(32,36)]
    clip_w_coeff=[c[3] for c in vp];minus_view_z=[-view[i][2] for i in range(3)]+[0.]
    need(clip_w_coeff==minus_view_z,"Captured source VP.w is not exactly negative camera-relative View.z")
    # Actual matrix coefficients on bounded camera-relative points, including
    # a near-Hair point and nonzero x/y. These are algebra controls, not pixels.
    numeric=[]
    for point in ([0.,0.,-3.,1.],[.2,.7,-4.8,1.],[-.1,.9,-2.9,1.]):
        cw=dot(clip_w_coeff,point);eye=dot(minus_view_z,point)
        numeric.append(dict(cameraRelativePoint=point,sourceClipW=cw,negativeViewZ=eye,reciprocalClipW=1/cw))
        need(cw==eye and cw>0,"Source matrix depth control failed")
    w=[2.,4.,8.];bary=[.2,.3,.5];inverse_interpolated=sum(a/b for a,b in zip(bary,w));psw=1/inverse_interpolated
    perspective_weights=[(a/b)/inverse_interpolated for a,b in zip(bary,w)]
    need(abs(sum(a*b for a,b in zip(perspective_weights,w))-psw)<1e-14,"Inverse interpolation reciprocal algebra failed")
    camera=read(CAMERA);need(camera["passed"] and camera["device"]=="Direct3D11","Existing actual camera report unavailable")
    camera_checks=[]
    for s in camera["stages"]:
        matrices={m["name"]:[m["rows"][i:i+4] for i in range(0,16,4)] for m in s["gpuMatrices"]}
        vectors={x["name"]:x["value"] for x in s["gpuVectors"]}
        point=vectors["world test point"];viewpoint=mv(matrices["UNITY_MATRIX_V"],point);clip=vectors["actualVP times point"]
        camera_checks.append(dict(stage=s["name"],actualGpuPRow3=matrices["UNITY_MATRIX_P"][3],actualGpuClipW=clip[3],negativeViewZ=-viewpoint[2],
            error=abs(clip[3]+viewpoint[2]),reciprocalWouldBe=1/clip[3]))
        need(matrices["UNITY_MATRIX_P"][3]==[0.,0.,-1.,0.] and abs(clip[3]+viewpoint[2])<2e-6,"Actual camera clipW/depth algebra differs")
    return dict(primarySource=dict(url=SPEC_URL,localCopy=proof(SPEC),section="16.3 Pixel Shader Inputs",quote=quote,
            appliesTo="Pixel Shader input v# declared system-interpreted position, at LINEAR_NOPERSPECTIVE pixel-center coordinates. This is not the VS output-stage definition or GLSL gl_FragCoord.w."),
        formula="PS position.w = 1 / sum(screenBarycentric_i / clipW_i), not sum(screenBarycentric_i / clipW_i). It equals perspective-correct interpolation of vertex clipW.",
        sourcePS=p,sourceVS=v,sourcePSDeclaration="dcl_input_ps_siv linear noperspective v0.xyw, position",
        sourceVSClipWSlices=dict(projection=slice_evidence(vsasm,217,220),preservedOutputW=slice_evidence(vsasm,314,318)),
        sourceDepthSubtract=slice_evidence(psasm,890,897),physicalTransformCB=cb,sourceClipWCoefficients=clip_w_coeff,negativeViewZCoefficients=minus_view_z,coefficientsEqual=True,numericSourceMatrixChecks=numeric,
        interpolationControl=dict(clipW=w,screenBarycentric=bary,interpolatedInverseW=inverse_interpolated,hardwarePositionW=psw,perspectiveInterpolationOfClipW=sum(a*b for a,b in zip(perspective_weights,w))),
        existingActualUnityCameraReport=proof(CAMERA),actualCameraMatrixCrossChecks=camera_checks,
        currentSourceCaller=dict(outlineNative=proof(REPO/"ZMD_URP/Runtime/Shaders/EndfieldOutlineNative.hlsl"),outlineGeometry=proof(REPO/"ZMD_URP/Runtime/Shaders/EndfieldOutlineGeometry.hlsl"),
            contract="Current dedicated Outline varying uses SV_POSITION, and native geometry preserves carrierClip.w. For this D3D11 perspective path direct fragment positionCS.w has the same hardware semantic as original v0.w. Applying reciprocal again changes the quantity. Deriving -viewZ from the perspective-interpolated unexpanded carrier is algebraically equivalent when the same VP.w coefficients and no extra world displacement apply; floating transport equivalence still needs the actual caller check.",
            caution="The older PunctualBinding comment attributing the 4.82/.207 distinction to Unity translation is not the hardware definition. A numeric old report/raw file supporting4.82 was not found here; that number is not promoted as newly verified evidence. The surviving actual-camera matrix report proves clipW3 versus reciprocal1/3 at its explicit test point, not a new mesh-fragment readback."),
        readiness=dict(normativeMappingEstablished=True,sourceProjectionMappingEstablished=True,currentCameraMatrixMappingEstablished=True,newFragmentGPUReadback=False))

def blit58(cap,lines):
    old=read(COPY);need(old["passed"],"Cached original Blit recovery failed")
    p,pa=original(old["source"]["pixel"]["original"]["path"],"369077d5c1ad162e")
    v,va=original(old["source"]["vertex"]["original"]["path"],"29650ea7d07a6c9a")
    need(pa[25].strip()=="sample_l_indexable(texture2d)(float,float,float,float) o0.xyzw, v1.xyxx, t0.xyzw, s0, cb0[2].x","Original Blit PS no longer copies its sampled RGBA")
    raw,cb=constant_window(cap,lines,58,0,"369077d5c1ad162e");vsraw,vcb=stage_window(cap,lines,58,"VS",0,"369077d5c1ad162e")
    need(row(raw,0)==[1.,1.,0.,0.] and row(raw,2)[0]==0 and vsraw[:16]==raw[:16],"Depth Blit58 scale/offset/mip changed")
    sampler=nonempty_command(lines,58,"PSSetSamplers","0: handle=");reference=nonempty_command(lines,94,"PSSetSamplers","0: handle=")
    def handle(cmd):return one((re.search(r"0: handle=(0x[\da-fA-F]+)",s)[1] for s in cmd["lines"] if "0: handle=" in s),"Sampler handle missing")
    need(handle(sampler)==handle(reference),"Blit58 sampler is not the independently source-identified Outline point-clamp handle")
    inp=resource(cap,lines,58,0,"369077d5c1ad162e");out=resource(cap,lines,94,3,PS)
    dst=one((b for b in commands(lines,58,"OMSetRenderTargets") if any("0: view=" in s and "resource="+out["resource"] in s for s in b["lines"])),"Depth Blit58 output differs from later Outline t3")
    return dict(originalRecovery=proof(COPY),sourceObject=old["source"]["sourceObject"],sourceSmallBundle=old["source"]["smallBundle"],sourcePS=p,sourceVS=v,
        sourcePSInstructions=pa[18:27],sourceVSInstructions=va[24:39],PSMaterialCB=cb,VSMaterialCB=vcb,BlitScaleBias=row(raw,0),BlitMipLevel=row(raw,2)[0],
        sourceSampler=sampler,independentPointClampReference=reference,sameRuntimeSamplerHandle=handle(sampler),sourceInput=inp,sourceOutput=dst,laterOutlineDepthTexture=out,
        operation="Hidden/HGRP/Blit PointClamp pass0, explicit SampleLevel0 of original shared DSV through t0, float4 direct output to source R32_FLOAT t3 resource. No color/depth transform in PS; no opaque identity gap remains.",
        boundary="Captured viewport/scissor setters expose pointers only. Identity full-grid texel copy follows conditionally for viewport origin0/full source extent and unit scale-bias; captured pixels, live sampler descriptor and hardware bit-copy equality are not newly proven.")

def stages53_54(cap,lines):
    path=STAGE/"stage-frame-audit.json";old=read(path);source_path=STAGE/"source/stage-source.json";sources=read(source_path);result=[]
    for event in (53,54):
        r=one((x for x in old["records"] if x["event"]==event),"Old exact stage source row missing")
        need(inherited(lines,event," VSSetShader(")["command"].endswith("hash="+r["vsRuntimeHash"]) and inherited(lines,event," PSSetShader(")["command"].endswith("hash="+r["psRuntimeHash"]),"Actual Ardelia stage shader pair differs")
        v,va=original(r["originalVS"][0]["path"],r["vsRuntimeHash"]);p,pa=original(r["originalPS"][0]["path"],r["psRuntimeHash"])
        need(not any("discard" in x or "oDepth" in x or x.strip().startswith("retc") for x in pa),"Original source stage can clip/write custom depth")
        geometry=vertex_index_identity(cap,event,r)
        draw,draw_proof=stage_window(cap,lines,event,"VS",2,r["psRuntimeHash"]);columns=[row(draw,i) for i in range(4)];rows=matrix_rows(columns)
        need(words(draw,4)[3]==0 and rows==r["perDraw"]["objectToWorldRows"],"Actual source stage pose/instancing flags differ from independently original-matched stage")
        node=one((n for n in sources["nodes"] if n["name"]==r["node"]),"Source stage PPtr node missing")
        ds=inherited(lines,event," OMSetDepthStencilState(");raster=inherited(lines,event," RSSetState(")
        known=inherited(lines,42," OMSetDepthStencilState(")["command"].split("pDepthStencilState:",1)[1].split(",",1)[0]
        need("pDepthStencilState:"+known in ds["command"],"Source stage no longer shares the verified opaque depth/stencil object")
        mat=node["materials"][0]["target"]
        result.append(dict(event=event,sourceName=r["node"],sourceVS=v,sourcePS=p,sourcePassCandidates=[{k:c[k] for k in ("shader","nativeEntry","parameterEntry","passIndex","passName","keywords")} for c in r["exactVSPSPairCandidates"]],
            sourceGO=node["source"],sourceTransformPathID=node["transformPathId"],sourceRenderer=node["renderer"]["source"],sourceMeshPPtr=node["meshFilter"]["mesh"],sourceMaterial=mat,
            actualGeometry=geometry,actualObjectToWorld=rows,actualObjectCB=draw_proof,instanceFlagsUInt32=words(draw,4)[3],objectTransformMatchesPreviouslySourceIdentifiedFrameExactly=True,
            actualDepthStencil=ds,actualRasterState=raster,sourceState=dict(zWrite=1,zTest=4,stencilCompare=8,stencilPass=2,stencilReadMask=255,stencilWriteMask=255,stencilRef=0 if event==53 else 5,cull=0 if event==53 else 2),
            clip=dict(discardInstructionCount=0,customDepthOutput=False,conditionalReturnCount=0,shaderBytecodeVerified=True,
                implication="No source alpha/texture clip and no SV_Depth override: depth is the rasterized source VS position. A depth-only replay need not restore original Lit/VFX color sampling.",
                sourcePSInstructionSHA256=hashlib.sha256("\n".join(pa).encode()).hexdigest()),
            depthVSOutputInstructions=[dict(line=i+1,instruction=x.strip()) for i,x in enumerate(va) if "o0." in x]))
    return dict(existingExactStageAudit=proof(path),originalStageSource=proof(source_path),draws=result,
        closure="This Ardelia frame now independently matches both old source node identities by original VS/PS FNV+SHA, exact position float32 order, exact u16 index order and actual object matrices/flags. No guessed Ground/material label or new bundle recovery is used.")

def run():
    cap=one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"),"Unique source capture2 required");log=cap/"log.txt";lines=log.read_text(encoding="utf-8-sig").splitlines()
    return dict(schema="endfield-ardelia-outline-depth-producer-followup-source-v1",passed=True,producer=proof(Path(__file__)),sourceLog=proof(log),
        scope="Offline closure of remaining cached source identities and D3D11 PS-position-W semantics. Earlier frozen29 fixtures and ten-draw normal manifests are not rewritten. No Runtime/Assets/Unity/GPU or whole source-frame claim.",
        positionW=position_w(cap,lines),depthBlit58=blit58(cap,lines),postActorStages53_54=stages53_54(cap,lines),
        supersedes=["Prior opaque-Rim contract's sourceCopyOriginalProgramRecovered=false is stale: Blit was already recovered in a separate cached single-bundle report outside the character index.","Prior53/54 program/mesh/clip unknowns are closed here; their actual Ardelia physical streams and transforms match exact original SphereOutside/CharFloorEffect sources.","The source v0.w quantity is not 1/clipW. Normative PS position.w is the reciprocal of linearly interpolated1/clipW, and selected source VS preserves clipW=-viewZ."],
        minimalProducerDeployment=["Preserve ten-draw actor PreGB40..49 DSV selection; do not replace it with geometric-nearest depth.","Replay source expanded DepthOnlyOutline50..52 using their separately frozen geometry/mask/clip/stencil rules.","Replay SphereOutside53 mesh509/2304 and CharFloorEffect54 mesh4/6 with their actual source ObjectToWorld/current rigid source-to-preview map, source current clip projection, depth/stencil/cull. Their depth needs no original color-texture reconstruction because both PSs have no discard/custom depth.","Snapshot that completed depth into a point-clamp LOD0 R32 current-camera input with the matching projection/near/far Z parameters and explicit graph lifetime; the recovered source58 operation has no conversion.","Use actual perspective SV_POSITION.w directly as the original v0.w counterpart on this D3D11 native Outline caller; do not reciprocal it. If deriving -viewZ from carrier, retain the same interpolation/VP.w relation and validate floating transport.","Keep typed actor material-normal coverage distinct from this later whole-scene depth. Restoring depth53/54 does not publish their normals or enable opaque Outline automatically."],
        readiness=dict(sourceProgramIdentitiesClosed=True,source53_54GeometryAndClipClosed=True,normativeFragmentWMappingClosed=True,newFragmentGPUValidation=False,depthProducerImplemented=False,wholeFrameValidated=False))

def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUTPUT);args=parser.parse_args();x=run()
    args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(json.dumps(x,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps(dict(passed=True,positionW="reciprocal of interpolated inverseW",stageNames=[r["sourceName"] for r in x["postActorStages53_54"]["draws"]],depthCopy="Hidden/HGRP/Blit PointClamp",output=str(args.output)),ensure_ascii=False))

if __name__=="__main__":main()
