#!/usr/bin/env python3
"""Freeze the ten original Ardelia PreGB draws and their depth/stencil/clip inputs.

This is a source/static input contract, not current Unity geometry/frame parity.
Actual source index-buffer slices are compared to original native mesh indices.
The explicitly observed far0/stencil0 clear supersedes earlier prior-DSV guesses.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import struct

from ardelia_captured_lighting_audit import need,one,proof
from ardelia_outline_normal_producer_audit import constant_window,nonempty_command,resource,shader
from ardelia_hair_pregb_qualification_audit import ACTOR,guid,texture_slot,floats
from outline_material_inputs_audit import CAPTURES,INDEX,LINKS,PROJECT,read
from outline_prelight_oracle import slice_evidence

OUTPUT=PROJECT/"TestResults/ArdeliaFurSource/pregb-depth-order-source-manifest.json"
SHADERS=Path("D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1")
DRAW_TARGETS=(
    (40,"S_actor_ardelia_iris_01_lod0",0,996,"e24a99a76178cdf5"),
    (41,"S_actor_ardelia_brow_01_lod0",0,2598,"e24a99a76178cdf5"),
    (42,"S_actor_ardelia_body_01_lod0",0,14664,"78015be8a27acd24"),
    (43,"S_actor_ardelia_face_01_lod0",0,9282,"69107d3c6860ba9a"),
    (44,"S_actor_ardelia_cloth_06_lod0",0,3879,"816908364e93e433"),
    (45,"S_actor_ardelia_cloth_01_lod0",0,53472,"816908364e93e433"),
    (46,"S_actor_ardelia_fur_01_lod0",0,2565,"816908364e93e433"),
    (47,"S_actor_ardelia_hair_01_lod0",0,51789,"00cf31fc5c40c10d"),
    (48,"S_actor_ardelia_cloth_02_lod0",0,83514,"f3926abc95fa801a"),
    (49,"S_actor_ardelia_cloth_03_lod0",0,11112,"f3926abc95fa801a"),
)


def inherited(lines,event,token):
    end=one((i for i,l in enumerate(lines) if l.startswith(f"{event:06d} DrawIndexedInstanced(")),"Selected draw missing")
    hits=[(i,l) for i,l in enumerate(lines[:end]) if token in l]
    i,l=hits[-1]
    return dict(logLine=i+1,command=l,inheritedFromEarlierEvent=not l.startswith(f"{event:06d} "))


def index_slice(cap,lines,event,vs,ps,mesh,submesh):
    binding=inherited(lines,event," IASetIndexBuffer(")
    m=re.search(r"Format:(\d+), Offset:(\d+)\) hash=([\da-f]+)",binding["command"])
    need(m is not None,"Source IA index-buffer bind changed")
    format_,offset,hash32=m.groups();format_,offset=int(format_),int(offset)
    need(format_ in (42,57),"Source index format is not R32/R16_UINT")
    path=one(cap.glob(f"{event:06d}-ib=*{hash32}*-vs={vs}-ps={ps}.buf"),"Captured index pool missing")
    width=2 if format_==57 else 4;count=submesh["indexCount"]
    with path.open("rb") as stream:stream.seek(offset);raw=stream.read(count*width)
    need(len(raw)==count*width,"Selected captured IB slice exceeds pool")
    source=PROJECT/mesh["indices"]["path"]
    original=source.read_bytes();need(hashlib.sha256(original).hexdigest()==mesh["indices"]["sha256"].lower(),"Original native index source changed")
    original_values=struct.unpack("<"+str(len(original)//4)+"I",original)
    # These source selected ranges all have StartIndexLocation=0 and base0.
    selected=original_values[:count]
    actual=struct.unpack("<"+str(count)+("H" if width==2 else "I"),raw)
    need(actual==selected,"Actual source IA index sequence does not match the identified mesh/submesh")
    return dict(binding=binding,pool=proof(path),sourceNativeIndices=proof(source),byteOffset=offset,
        indexFormat=format_,indexCount=count,sliceSHA256=hashlib.sha256(raw).hexdigest(),
        exactOriginalIndexSequenceMatch=True)


def run():
    cap=one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"),"Unique original Ardelia capture2 required")
    log=cap/"log.txt";lines=log.read_text(encoding="utf-8-sig").splitlines()
    clear=one((dict(logLine=i+1,command=l,resourceLine=lines[i+1]) for i,l in enumerate(lines)
        if l.startswith("000040 ClearDepthStencilView(")),"Original PreGB initial clear is not unique")
    need("pDepthStencilView:0x00000018DADA12E0" in clear["command"] and "ClearFlags:3, Depth:0.000000, Stencil:0" in clear["command"]
         and "resource=0x00000018B53158A0 hash=c5057d7e" in clear["resourceLine"],"Original PreGB far0/stencil0 clear changed")
    mats_path=ACTOR/"material_properties.json";mats={m["name"]:m for m in read(mats_path)["materials"]}
    slots_path=ACTOR/"renderer-material-slots.json";slots={r["name"]:r["materials"] for r in read(slots_path)["renderers"]}
    meshes_path=ACTOR/"NativeMeshStreams/native-mesh-streams.json";meshes=read(meshes_path)["meshes"]
    links=read(LINKS)["links"];index=read(INDEX);rows=[];shader_docs={};shader_files={}
    for event,renderer,slot,count,expected_ps in DRAW_TARGETS:
        vsbind=inherited(lines,event," VSSetShader(");psbind=inherited(lines,event," PSSetShader(")
        vs=vsbind["command"].rsplit("hash=",1)[1];ps=psbind["command"].rsplit("hash=",1)[1]
        need(ps==expected_ps,"Selected source pixel program changed")
        vp,_=shader(index,vs);pp,asm=shader(index,ps)
        mesh=one((m for m in meshes if m["rendererPath"].split("/")[-1]==renderer),"Unique original source renderer mesh missing")
        submesh=mesh["submeshes"][min(slot,len(mesh["submeshes"])-1)]
        need(submesh["indexCount"]==count and submesh["baseVertex"]==0,"Original selected submesh range changed")
        material=mats[slots[renderer][slot]];family=material["shader_name"]
        scalars={v["name"]:v["value"] for v in material["floats"]};colors={v["name"]:v["value"] for v in material["colors"]}
        matching=[l for l in links if l["shader"]==family and l["passName"]=="PreGBuffer" and l["subshaderIndex"]==0
            and all(any(d["sha256"].lower()==sha for d in l["dxbc"]) for sha in (vp["source"]["sha256"],pp["source"]["sha256"]))]
        need(matching,"Source VS/PS pair has no exact family PreGB link")
        pass_ids={l["passIndex"] for l in matching};need(len(pass_ids)==1,"Source pair has inconsistent pass state identities")
        pass_index=next(iter(pass_ids))
        if family not in shader_docs:
            path=SHADERS/family.replace("/","_")/"serialized_shader.json"
            shader_docs[family]=read(path);shader_files[family]=proof(path)
        state=shader_docs[family]["m_SubShaders"][0]["m_Passes"][pass_index]["m_State"]
        need(state["m_Name"]=="PreGBuffer","Source ShaderLab pass state mismatch")
        stencil={k:state[k] for k in ("stencilOp","stencilReadMask","stencilWriteMask","stencilRef")}
        ref_name=stencil["stencilRef"]["name"]
        ref=scalars[ref_name] if ref_name!="<noninit>" else stencil["stencilRef"]["val"]
        stencil_bind=inherited(lines,event," OMSetDepthStencilState(")
        actual_ref=int(re.search(r"StencilRef:(\d+)\)",stencil_bind["command"])[1]);need(ref==actual_ref,"Source ShaderLab/material ref differs from actual capture ref")
        cull=scalars[state["culling"]["name"]] if state["culling"]["name"]!="<noninit>" else state["culling"]["val"]
        need(state["zTest"]["val"]==4 and state["zWrite"]["val"]==1 and cull in (0,2),"Source PreGB depth/write/cull contract changed")
        # Skin PreGB retains a Transform CB at PSb0 and moves the same source
        # Globals/PerMaterial to b1/b3. Other selected families use b0/b2.
        material_slot,global_slot=(3,1) if family=="HGRP/CharacterNPR_Skin" else (2,0)
        cbraw,cbproof=constant_window(cap,lines,event,material_slot,ps)
        gr,grproof=constant_window(cap,lines,event,global_slot,ps)
        bias=struct.unpack_from("<f",gr,26*16)[0];need(bias==-1,"Original native sampling bias changed")
        discards=[i for i,l in enumerate(asm) if l.strip().startswith("discard_")]
        clips=[]
        if ps=="00cf31fc5c40c10d":
            need(len(discards)==1 and discards[0]==54,"Original Brow clip moved")
            threshold=struct.unpack_from("<f",cbraw,192)[0];need(threshold==scalars["_HairBrowMaskThreshold"]==.5,"Original Brow threshold changed")
            clips.append(dict(kind="BrowMaskRed",sourceInstructions=slice_evidence(asm,51,54),textureRegister=2,samplerRegister=0,
                sampler="s_linear_repeat_sampler",sampleKind="SampleBias",bias=bias,channel="R",UV="shared BaseMap-transformed v1.xy",
                predicate="discard(sampledR-threshold<0); equality survives",threshold=threshold,thresholdSource="PSb2 byte192/cb2[12].x",
                texture=resource(cap,lines,event,2,ps),capturedPixelsExported=False,authoredSourceTexture=None,authoredDefault="white"))
        elif ps=="f3926abc95fa801a":
            need(len(discards)==1 and discards[0]==53,"Original alpha clip moved")
            threshold=struct.unpack_from("<f",cbraw,36)[0];alpha=struct.unpack_from("<f",cbraw,108)[0]
            source_alpha=colors["_BaseColor"].get("a",colors["_BaseColor"].get("A"))
            need(threshold==scalars["_AlphaClipThreshold"] and alpha==source_alpha,"Original material alpha clip inputs differ")
            clips.append(dict(kind="BaseMapAlphaTimesBaseColorAlpha",sourceInstructions=slice_evidence(asm,50,53),textureRegister=0,samplerRegister=0,
                sampler="s_linear_repeat_sampler",sampleKind="SampleBias",bias=bias,channel="A",UV="shared BaseMap-transformed v1.xy",
                predicate="discard(mad(BaseMap.a,BaseColor.a,-threshold)<0); equality survives",threshold=threshold,baseColorAlpha=alpha,
                thresholdSource="PSb2 byte36/cb2[2].y",baseColorAlphaSource="PSb2 byte108/cb2[6].w",texture=resource(cap,lines,event,0,ps)))
        else:need(not discards,"Unexpected source discard in a no-clip seed")
        target=ACTOR/"Materials"/(material["name"]+".mat");text=target.read_text();tv=floats(text)
        target_clip=dict(alphaClip=tv.get("_AlphaClip"),cutoff=tv.get("_Cutoff"),
            HairDrawUnderBrow=tv.get("_HairDrawUnderBrow"),HairBrowMaskThreshold=tv.get("_HairBrowMaskThreshold"),
            BackFaceNormalFlip=tv.get("_BackFaceNormalFlip"),BaseMap=texture_slot(text,"_BaseMap"),HairBrowMask=texture_slot(text,"_HairBrowMask"))
        ib=index_slice(cap,lines,event,vs,ps,mesh,submesh)
        rows.append(dict(order=len(rows),sourceEvent=event,targetRendererName=renderer,targetMaterialSlot=slot,
            sourceMaterial=material["name"],sourceMaterialPathID=material["path_id"],sourceShader=family,
            sourceNativeLinks=[{k:l[k] for k in ("nativeEntry","parameterEntry","passIndex","passName","keywords")} for l in matching],
            sourceVS=vp,sourcePS=pp,VSBinding=vsbind,PSBinding=psbind,indexCount=count,indexSource=ib,
            sourceDepthStencil=dict(zWrite=1,zTestShaderLab=4,zTestName="LEqual",cull=cull,cullName="Off" if cull==0 else "Back",stencil=stencil,resolvedStencilRef=ref,
                stencilCompare=stencil["stencilOp"]["comp"]["val"],stencilPass=stencil["stencilOp"]["pass"]["val"],
                stencilFail=stencil["stencilOp"]["fail"]["val"],stencilZFail=stencil["stencilOp"]["zFail"]["val"],
                stencilReadMask=stencil["stencilReadMask"]["val"],stencilWriteMask=stencil["stencilWriteMask"]["val"],capturedBinding=stencil_bind),
            sourceMaterialCB=cbproof,sourceGlobalsCB=grproof,clipCount=len(clips),clips=clips,
            clipMode=2 if ps=="00cf31fc5c40c10d" else 1 if ps=="f3926abc95fa801a" else 0,
            noSourceDiscard=not clips,targetMaterial=proof(target),targetMaterialGUID=guid(target.with_suffix(".mat.meta")),currentTargetClipInputs=target_clip,
            plannedNativeNormalMode=1 if event==47 else 0,
            plannedOutput="Audited Hair730 material normal and valid1" if event==47 else "No claimed source material normal; valid0 overwrites any earlier Hair pixel when this source depth/stencil draw wins"))
    need([r["sourceEvent"] for r in rows]==list(range(40,50)),"The ten-draw source order is incomplete")
    after=[]
    for event in range(50,55):
        vb=inherited(lines,event," VSSetShader(");pb=inherited(lines,event," PSSetShader(")
        h=pb["command"].rsplit("hash=",1)[1]
        record=dict(event=event,VSBinding=vb,PSBinding=pb,stencil=inherited(lines,event," OMSetDepthStencilState("))
        matches=[x for x in index if x["runtimeHash"]==h]
        if matches:
            identity,asm=shader(index,h);record.update(pixelProgram=identity,writesO3=any(re.search(r"\bo3\.",x) and not x.startswith("dcl_") for x in asm))
        else:record.update(originalPixelProgramUnavailable=True,writesO3="unknown")
        after.append(record)
    return dict(schema="endfield-ardelia-pregb-depth-order-source-v1",passed=True,
        scope="Exact ten captured actor PreGB40-49 ordered source VS/PS, material/SMR/index sequence, source ShaderLab and actual refs/clip inputs. Current target material identities/clip settings are static evidence. No Unity/GPU, posed mesh parity, current-camera output, original normal pixels, full frame or unqualified attachment acceptance.",
        extractor=proof(Path(__file__)),captureLog=proof(log),sourceMaterials=proof(mats_path),sourceRendererSlots=proof(slots_path),nativeMeshManifest=proof(meshes_path),
        sourceShaderLab=list(shader_files.values()),sourceLinks=proof(LINKS),initialDepthStencilClear=clear,
        initialDepthStencil=dict(depth=0.,stencil=0,clearDepth=True,clearStencil=True,reversedZFar=True,
            qualification="Explicit source ClearDepthStencilView flags3 at event40 discards all earlier DepthOnly contents. Do not seed from current geometric-nearest depth: it would block source Eye-before-Hair selection."),
        draws=rows,drawCount=len(rows),allOriginalIndexSequencesMatched=True,onlyAuditedMaterialNormalMode1Event=47,
        stage50Through54=after,postStageBoundary="DepthOnlyOutline50-52 do not write normalo3 but can change the shared DSV.53/54 are not source-identified Character material contributors. This ten-draw product is bounded to source actor PreGB selection before those later stages, not restored whole source57/copy/background/normal-clear coverage. Conservatively reject unsupported ownership/background and external nearer scene depth after actor selection; do not overwrite its source stencil/depth selection with a geometric-nearest actor seed.",
        actualSourceNormalRTClearRGBA="unknown: ClearRenderTargetView only exports ColorRGBA pointer; valid0 must carry unavailable normal coverage rather than a fake default normal.",
        coveragePolicy="Independent actor native DSV starts observed far0/stencil0. Replay these ten current posed draws in frozen source order/state, source exact clip or explicit null-default adapter. All mode0 depth winners write valid0; only Hair47 writes audited normal/valid1. Keep original geometric product unchanged. A separate GeomActorNearest plus mainDepth check may conservatively reject external/unsupported visibility but is not an alternate source DSV seed.",
        GPUExecuted=False,materialNormalAttachmentProduced=False,wholeOpaqueOutlineReady=False)


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUTPUT);args=parser.parse_args()
    report=run();args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps(dict(passed=True,draws=report["drawCount"],allOriginalIndexSequencesMatched=True,sourceClearDepth=0,sourceClearStencil=0,output=str(args.output))))


if __name__=="__main__":main()
