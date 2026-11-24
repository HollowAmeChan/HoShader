#!/usr/bin/env python3
"""Qualify only the captured Ardelia Hair PreGB730 HN material/renderer slot.

Offline original program/window/authoring and current serialized input audit.
No Unity/GPU, importer/asset edit, normal attachment or whole-frame assertion.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import struct

from ardelia_captured_lighting_audit import need,one,proof
from ardelia_outline_normal_producer_audit import PRE_PS,PRE_SHA,constant_window,nonempty_command,resource,shader
from fur_instruction_oracle import disassemble
from outline_material_inputs_audit import CAPTURES,INDEX,LINKS,PROJECT,read
from outline_prelight_oracle import slice_evidence

REPO=Path(__file__).resolve().parents[2]
ACTOR=PROJECT/"Assets/EndfieldLocal/Ardelia"
SOURCE=Path("D:/ZMD_unpack/work/ardelia_20261122/model-prefab-evidence")
SHADER_JSON=Path("D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/HGRP_CharacterNPR_Hair/serialized_shader.json")
OUTPUT=PROJECT/"TestResults/ArdeliaFurSource/hair-pregb-qualification-source-audit.json"
VS="7b3a141f99cd9b39"
VS_SHA="588e2efbfc43c84cdd37d2c1295c69089d534802b1facdfaa3906c2d4fd36c77"


def guid(path):return one(re.findall(r"(?m)^guid: ([0-9a-f]{32})$",path.read_text()),"Unique Unity GUID required")


def floats(text):return {name:float(value) for name,value in re.findall(r"(?m)^    - (\w+): ([-+\deE.]+)$",text)}


def texture_slot(text,name):
    found=one(re.finditer(r"(?m)^    - "+re.escape(name)+r":\r?\n(.*?)(?=^    - |^    m_|\Z)",text,re.S),"Current material texture slot missing")
    block=found[1];g=re.search(r"guid: ([0-9a-f]{32})",block)
    def st(field):
        m=one(re.finditer(r"m_"+field+r": \{x: ([-+\deE.]+), y: ([-+\deE.]+)\}",block),"Current material ST unavailable")
        return [float(m[1]),float(m[2])]
    return dict(guid=g[1] if g else None,scale=st("Scale"),offset=st("Offset"))


def texture_asset(path):
    text=path.read_text(encoding="utf-8-sig")
    fields={}
    for key in ("m_Width","m_Height","m_TextureFormat","m_MipCount","m_ColorSpace","m_MipsStripped","m_IgnoreMipmapLimit"):
        fields[key]=int(one(re.findall(r"(?m)^  "+key+r": (\d+)$",text),"Current compressed texture field missing"))
    data=one(re.findall(r"(?m)^  _typelessdata: ([0-9a-fA-F]+)$",text),"Serialized compressed payload missing")
    raw=bytes.fromhex(data)
    return dict(asset=proof(path),meta=proof(path.with_suffix(path.suffix+".meta")),GUID=guid(path.with_suffix(path.suffix+".meta")),
                fields=fields,payloadBytes=len(raw),payloadSHA256=hashlib.sha256(raw).hexdigest())


def stage_window(cap,lines,event,stage,slot):
    command=nonempty_command(lines,event,stage+"SetConstantBuffers1",f"{slot}: resource=")
    entry=one((x for x in command["lines"] if re.match(rf"\s+{slot}: resource=",x)),"Unique stage CB entry required")
    m=re.fullmatch(rf"\s+{slot}: resource=(0x[\da-fA-F]+) hash=([\da-f]+) first_constant=(\d+) num_constants=(\d+)",entry)
    need(m is not None,"Original stage CB window shape changed")
    handle,hash32,first,count=m.groups();offset,size=int(first)*16,int(count)*16
    path=one(cap.glob(f"{event:06d}-{stage.lower()}-cb{slot}={hash32}-vs={VS}-ps={PRE_PS}.buf"),"Selected stage CB pool missing")
    raw=path.read_bytes()[offset:offset+size];need(len(raw)==size,"Selected stage CB exceeds physical pool")
    return raw,dict(stage=stage,slot=slot,binding=command,offsetBytes=offset,lengthBytes=size,
                    windowSHA256=hashlib.sha256(raw).hexdigest(),pool=proof(path))


def source_variant(link):
    ps=one((d for d in link["dxbc"] if d["stage"]=="pixel"),"Unique original pixel bytecode required")
    source=Path(ps["path"]);asm=disassemble(source,ps["sha256"].lower(),0x80)
    return dict(nativeEntry=link["nativeEntry"],reflectionEntry=link["parameterEntry"],keywords=link["keywords"],
        pixelProgram=proof(source),sourceTextureReads=[dict(line=i+1,instruction=x.strip()) for i,x in enumerate(asm) if "sample_b_" in x],
        normalizationAndMetadata=[dict(line=i+1,instruction=x.strip()) for i,x in enumerate(asm)
            if "dp3 " in x or "rsq " in x or "cb2[1].y" in x or "o3." in x])


def run():
    index,links=read(INDEX),read(LINKS)
    vs,vs_asm=shader(index,VS,VS_SHA);ps,ps_asm=shader(index,PRE_PS,PRE_SHA)
    link=one((l for l in links["links"] if l["shader"]=="HGRP/CharacterNPR_Hair" and l["nativeEntry"]==730),"Selected source pair missing")
    need(link["parameterEntry"]==696 and link["subshaderIndex"]==0 and link["passIndex"]==3
        and all(any(d["sha256"].lower()==s for d in link["dxbc"]) for s in (VS_SHA,PRE_SHA)),"Original exact PreGB pair changed")
    materials_path=ACTOR/"material_properties.json";source_materials=read(materials_path)["materials"]
    candidates=[m for m in source_materials if m["shader_name"]=="HGRP/CharacterNPR_Hair"]
    source_main=one((m for m in candidates if m["name"]=="M_actor_ardelia_hair_01"),"Source Hair material missing")
    values={x["name"]:x["value"] for x in source_main["floats"]};slots={x["slot"]:x for x in source_main["texture_slots"]}
    need(source_main["path_id"]==-878353450648969030 and values["_SurfaceType"]==0
        and values["_BumpScale"]==1 and values["_BackFaceNormalFlip"]==0 and values["_DrawUnderBrow"]==1
        and values["_HairBrowMaskThreshold"]==.5 and values["_HairStencilRef"]==36
        and values["_UseBumpMap"]==values["_UseSpecBumpMap"]==1,
        "Selected source Hair authoring parameters changed")
    need({"_NORMALMAP","_SPECULAR_NORMALMAP","_DRAW_UNDER_BROW"}.issubset(source_main["valid_keywords"])
        and not {"_ALPHATEST_ON","_ALPHABLEND_ON","DITHER","VFX_CHARACTER_DISSOLVE"}.intersection(source_main["valid_keywords"]),
        "Selected source Hair keyword variant changed")
    need(slots["_SplitNormalMap"]["texture_name"]=="T_actor_ardelia_hair_01_HN" and slots["_BumpMap"]["texture_name"] is None
        and slots["_HairBrowMask"]["texture_name"] is None,"Selected source Hair slot identities changed")
    shader_doc=read(SHADER_JSON);state=shader_doc["m_SubShaders"][0]["m_Passes"][3]["m_State"]
    default_brow=one((p for p in shader_doc["m_PropInfo"]["m_Props"] if p["m_Name"]=="_HairBrowMask"),"Source Brow default missing")
    need(default_brow["m_DefTexture"]["m_DefaultName"]=="white","Source null Brow default changed")
    source_renderer=SOURCE/"objects/CAB-4b0ba44eb5925fee9a8eb60a7803a619_-4215024329544202422.json"
    smr=read(source_renderer)
    need(smr["m_Materials"]==[{"m_FileID":8,"m_PathID":-878353450648969030},{"m_FileID":9,"m_PathID":-8311992754578375580}],
         "Original renderer/material slot mapping changed")
    target=ACTOR/"Materials/M_actor_ardelia_hair_01.mat";target_text=target.read_text();target_values=floats(target_text)
    target_guid=guid(target.with_suffix(".mat.meta"));target_slots={k:texture_slot(target_text,k) for k in ("_BaseMap","_BumpMap","_HairBrowMask")}
    need(target_values["_MaterialType"]==3 and target_values["_Surface"]==0 and target_values["_BumpScale"]==1
        and target_values["_BackFaceNormalFlip"]==0 and target_values["_HairDrawUnderBrow"]==1
        and target_values["_HairBrowMaskThreshold"]==.5 and target_values["_UseBumpMap"]==target_values["_UseSpecBumpMap"]==1
        and target_values["_AlphaClip"]==0,"Current formal Hair inputs no longer satisfy the selected source branch")
    hn=texture_asset(ACTOR/"SourceTextures/T_actor_ardelia_hair_01_HN.asset")
    need(hn["GUID"]==target_slots["_BumpMap"]["guid"]=="522122ebacca91142bdd0f87970ecf26"
        and hn["fields"]==dict(m_Width=2048,m_Height=2048,m_TextureFormat=25,m_MipCount=12,m_ColorSpace=0,m_MipsStripped=0,m_IgnoreMipmapLimit=1)
        and hn["payloadSHA256"]=="28e930df8f69f23655c922309e47a4b9107b31af923ae0a5a6211c5f90c9f849",
        "Current formal texture is not the full original linear BC7 HN payload")
    need(target_slots["_BaseMap"]["scale"]==[1.,1.] and target_slots["_BaseMap"]["offset"]==[0.,0.]
        and target_slots["_HairBrowMask"]["guid"] is None,"Current shared BaseST/default Brow differs from source")
    prefab=ACTOR/"ArdeliaFormal.prefab";text=prefab.read_text();docs=re.split(r"(?m)^--- !u!",text)
    go=one((x for x in docs if x.startswith("1 ") and "  m_Name: S_actor_ardelia_hair_01_lod0\n" in x),"Formal Hair GO missing")
    go_id=re.match(r"1 &(-?\d+)",go)[1]
    current_smr=one((x for x in docs if x.startswith("137 ") and f"  m_GameObject: {{fileID: {go_id}}}" in x),"Formal Hair SMR missing")
    current_matlist=one(re.findall(r"(?m)^  m_Materials:\n((?:  -[^\n]*\n)+)",current_smr),"Formal Hair material list missing")
    current_guids=re.findall(r"guid: ([0-9a-f]{32})",current_matlist)
    need(len(current_guids)==2 and current_guids[0]==target_guid,"Formal opaque Hair slot0 does not bind the audited target")
    captures=[]
    for stamp,event in (("025910",48),("025956",47),("030028",48)):
        cap=one(CAPTURES.glob(f"FrameAnalysis-2026-11-16-{stamp}-*"),"Unique Ardelia capture required")
        log=cap/"log.txt";lines=log.read_text(encoding="utf-8-sig").splitlines()
        draw=one((s for s in lines if s.startswith(f"{event:06d} DrawIndexedInstanced(")),"Selected source draw missing")
        need("IndexCountPerInstance:51789" in draw,"Source Hair index range changed")
        windows=[]
        rawmat,material_proof=constant_window(cap,lines,event,2,PRE_PS);windows.append(material_proof)
        global_raw,global_proof=constant_window(cap,lines,event,0,PRE_PS);windows.append(global_proof)
        object_raw,object_proof=constant_window(cap,lines,event,1,PRE_PS);windows.append(object_proof)
        vs_mat,vs_matproof=stage_window(cap,lines,event,"VS",3);windows.append(vs_matproof)
        transform,transform_proof=stage_window(cap,lines,event,"VS",0);windows.append(transform_proof)
        need(rawmat==vs_mat and hashlib.sha256(rawmat).hexdigest()=="b3be458a21c451f12c626a28aaf4b12432d393eabdf2e1499e7a7876fade058f",
             "Source PreGB VS/PS material windows are not the audited byte-identical packet")
        base_st=list(struct.unpack_from("<4f",vs_mat,160));bias=struct.unpack_from("<f",global_raw,26*16)[0]
        need(base_st==[1.,1.,0.,0.] and bias==-1.,"Source PreGB shared ST/bias changed")
        source_hn=resource(cap,lines,event,1,PRE_PS);brow=resource(cap,lines,event,2,PRE_PS)
        need(source_hn["creationHash"]=="7e20b792" and brow["creationHash"]=="b7ff7a6e","Selected captured HN/Brow identity changed")
        captures.append(dict(stamp=stamp,event=event,log=proof(log),draw=draw,physicalWindows=windows,
            sourceHN=source_hn,sourceBrow=brow,BaseST=base_st,nativeMipBias=bias,
            jitterRow19=list(struct.unpack_from("<4f",global_raw,19*16)),
            noJitterClipColumns32Through35=[list(struct.unpack_from("<4f",transform,(32+i)*16)) for i in range(4)]))
    variants=[]
    for native in (716,718,728,729,730,732):
        variants.append(source_variant(one((l for l in links["links"] if l["shader"]=="HGRP/CharacterNPR_Hair" and l["nativeEntry"]==native),"Source comparison variant missing")))
    exclusions=[dict(material=m["name"],pathId=m["path_id"],sourceShader=m["shader_name"],validKeywords=m["valid_keywords"],
        surfaceType=next(x["value"] for x in m["floats"] if x["name"]=="_SurfaceType"),
        reason="Transparent HairT is not the captured opaque native730 contributor; same HN presence is insufficient." if "hairt" in m["name"]
          else "Transparent Hair02 has _NORMALMAP without _SPECULAR_NORMALMAP and selects N.RA, plus AlphaTest/Brow branch; do not use730 HN.RG.")
        for m in candidates if m["name"]!=source_main["name"]]
    return dict(schema="endfield-ardelia-hair-pregb-qualification-v1",passed=True,
        scope="Only one exact captured Ardelia opaque Hair source variant/material/SMR slot and current serialized texture/parameter qualification. No producer activation, Unity/GPU, decoded source Brow pixels, full shared-depth/stencil coverage, skinning or complete opaque Outline parity claim.",
        extractor=proof(Path(__file__)),originalVertexProgram=vs,originalPixelProgram=ps,nativeEntry=730,reflectionEntry=696,
        sourceLinks=proof(LINKS),sourceMaterialManifest=proof(materials_path),sourceShaderLab=proof(SHADER_JSON),
        allowlist=[dict(characterId="chr_0025_ardelia",sourceShader="HGRP/CharacterNPR_Hair",sourceMaterial=source_main["name"],
            sourceMaterialPathID=source_main["path_id"],sourceRenderer=proof(source_renderer),sourceRendererPathID="-4215024329544202422",
            sourceMeshPPtr=smr["m_Mesh"],sourceRootBonePPtr=smr["m_RootBone"],renderer="S_actor_ardelia_hair_01_lod0",materialSlot=0,
            formalPrefab=proof(prefab),formalMaterial=proof(target),formalMaterialGUID=target_guid,formalRendererMaterialGUIDs=current_guids,
            sourceAuthoringFloats={k:values[k] for k in ("_SurfaceType","_UseBumpMap","_UseSpecBumpMap","_BumpScale","_BackFaceNormalFlip","_DrawUnderBrow","_HairBrowMaskThreshold","_HairStencilRef","_Cull")},
            sourceKeywords=source_main["valid_keywords"],targetParameters={k:target_values[k] for k in ("_MaterialType","_Surface","_UseBumpMap","_UseSpecBumpMap","_BumpScale","_BackFaceNormalFlip","_HairDrawUnderBrow","_HairBrowMaskThreshold","_NormalEncoding","_AlphaClip")},
            currentSlots=target_slots,currentHNTexture=hn)],excludedCurrentHairMaterials=exclusions,capturedSourceBindings=captures,
        shaderInputs=dict(sharedUV=slice_evidence(vs_asm,230,230),rawPerVertexNAndT=slice_evidence(vs_asm,231,238),
            currentNoJitterAndRasterJitter=slice_evidence(vs_asm,212,222),unjitteredCarrierClipOutput=slice_evidence(vs_asm,250,252),
            BrowClip=slice_evidence(ps_asm,51,54),normalCore=slice_evidence(ps_asm,57,70),normalFacingAndOct=slice_evidence(ps_asm,87,105)),
        noNormalAndOtherVariantComparison=variants,
        noNormalBoundary="native728/ref694 has same Brow clip but no HN/N sample or TBN map: it first normalizes v3 directly without the mapped FLT_MIN floor, applies facing and normalizes again before oct. Source generic native716 is also geometric. Do not treat missing HN, _UseBumpMap=0 or scale0 as permission to reuse mapped730 or mark native-valid; they need their own source-variant qualification. native729/732 read N.RA, not HN.RG. native718 lacks Brow clip and has another PS even though it uses split RG.",
        sourceBrowDefault=dict(originalProperty=default_brow,capturedPixelPayloadPresent=False,currentMaterialExplicitTexture=False,
            sourceShaderDefault="white",targetShaderDefault="white",qualification="Authored null->white default is explicit, but captured4x4sRGB creation resource has no exported pixels. Do not claim original Brow image/sampler proof."),
        coverageBoundary=dict(sourceHairStencil={k:state[k] for k in ("stencilOp","stencilReadMask","stencilWriteMask","stencilRef")},
            sourceRef=36,sourceComp="GreaterEqual7",sourceReadMask=16,sourceWriteMask=239,
            qualification="Original Hair PreGB preserves/excludes Eye bit16; current geometric Receiver nonEye CompAlways/Ref4/Write255 is an adapter. Adding mapped normal to it alone does not establish original pixel/stencil coverage. Current camera/owner/scene-depth valid pixels remain a bounded explicit contract; no background, other-family or source57 copy inference."),
        stageABIBoundary="PreGB PS b0 is Globals66048/3328, b1 is per-instance, b2 is PreGB material; VS b0 is Transform64512/1536, b2 per-instance, b3 same material. Do not reuse Outline PS b6/b1 slot assumptions or Fur b6 material windows. All captured native surface biases are -1; BaseST resides same PreGB material byte160 (VS cb3[10]).",
        currentCameraBoundary="Source VS uses CB0[32..35] non-jittered clip and applies cb1[19].zw manual raster shift once; outputs o5 current unjittered XYW. The live source-qualified attachment must use the current actual camera raster/viewport, not frozen capture matrices/jitter, and its consumer must use matching unexpanded carrier projection. Current no-TAA owned camera producer can supply that bounded contract; animation/carrier/previous-frame/MRT parity is separate.",
        importerRecommendation=dict(marker="Hidden _NativeMaterialNormalMode=1 (HairPreGB730_HN_RG); 0 means unresolved native normal, not geometric fallback.",
            activation="Initialize disabled. Enable only after matching this exact original shader/material/keyword/surface/slot/CB and immutable HN byte/GUID/format/mip contract, plus current target ST/scale/facing/Brow inputs. Do not key only on material family, HN presence or NativeIllumination. Leave HairT/Hair02/other families native-valid0; preserve existing geometric product separately.",
            doesNotSupply="Marker does not publish current camera, pixel ownership, opaque scene occlusion, Brow pixels, carrier or a full source PreGB producer."),
        nativeMaterialNormalAttachmentProduced=False,wholeOpaqueOutlineReady=False,GPUExecuted=False)


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUTPUT);args=parser.parse_args()
    report=run();args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps(dict(passed=True,allowlist=len(report["allowlist"]),excluded=len(report["excludedCurrentHairMaterials"]),captures=len(report["capturedSourceBindings"]),output=str(args.output))))


if __name__=="__main__":main()
