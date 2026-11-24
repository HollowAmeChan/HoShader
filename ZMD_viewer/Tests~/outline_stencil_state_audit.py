#!/usr/bin/env python3
"""Bounded original Ake HairT/Outline/Eye stencil state and imported Eye DTO audit.

Reads serialized original ShaderLab, exact VS/PS-to-pass links and actual
capture2 state refs. Does not infer a stencil write from a StencilRef alone.
No Unity/GPU, scene/render-state mutation or full pipeline-state replay.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path
import re

from ardelia_captured_lighting_audit import need,one,proof
from outline_material_inputs_audit import CAPTURES,INDEX,LINKS,PROJECT,program,read

REPO=Path(__file__).resolve().parents[2]
SHADERS=Path("D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1")
OUTPUT=PROJECT/"TestResults/AkekuriFurNative/outline-stencil-source-audit.json"
STENCIL_FIELDS=("stencilOp","stencilOpFront","stencilOpBack","stencilReadMask","stencilWriteMask","stencilRef")
SHADER_SHAS={"HGRP_CharacterNPR_Hair":"22e68f8660a23cb779e0a5f5b72422e719e09643170aa4d8b44ec87472e81069",
             "HGRP_CharacterNPR_Eye":"3e4e0f4a8a61fbf133e84a3d0ae11cb9d6ff7cf48c2aef6d6c78e52cc7b3dbb5"}
PAIRS=(
    dict(name="HairT99",vs="5869b530fc5ca4cf",vsSHA="4375f5834448e05f55cb9bea6c391b5d03315e0854c174e95b60427ccd4e8bd1",
         ps="affb068246254faa",psSHA="4ff889d659cf22f48515e4d73b6e4fa86eab85c04bb185bdfa4be4afb9f75297",
         shader="HGRP/CharacterNPR_Hair",passIndex=0,passName="ForwardLit",native=232,reflection=55),
    dict(name="Outline100",vs="f3b955247775c7bf",vsSHA="4f58c14b26897fb5163ce70705e0b7f3b4e6c292154d56f83ae9e66c829d1061",
         ps="5c9fcb65273d35f5",psSHA="a89f16c20162ba015417fc0f9902de454d7366bc04b09b7370d2a9f9ecd048d5",
         shader="HGRP/CharacterNPR_Hair",passIndex=1,passName="CharacterOutline",native=523,reflection=453),
    dict(name="EyePreGB42and43",vs="d26bb1e2d556faf6",vsSHA="bee21d747a5ee3abea06b5db3535165471eea079222993a339377fe5e28b2a8e",
         ps="e24a99a76178cdf5",psSHA="207e55c4830c804557a1e732cea6f8e5573c0c231ef0f55964f56771f4d09a5f",
         shader="HGRP/CharacterNPR_Eye",passIndex=1,passName="PreGBuffer",native=69,reflection=65),
)


def selected_pass(shaders,family,index):
    document=shaders[family]
    need(document["m_SubShaders"][0]["m_LOD"]==600,"Selected program's ShaderLab LOD changed")
    state=document["m_SubShaders"][0]["m_Passes"][index]["m_State"]
    return dict(shader=family,subshaderIndex=0,lod=600,passIndex=index,name=state["m_Name"],
                stencil={key:state[key] for key in STENCIL_FIELDS})


def op_values(state):return {k:v["val"] for k,v in state["stencil"]["stencilOp"].items()}


def run():
    shader_documents,shader_proofs={},[]
    for family,expected in SHADER_SHAS.items():
        path=SHADERS/family/"serialized_shader.json";evidence=proof(path)
        need(evidence["sha256"]==expected,"Original serialized ShaderLab changed")
        shader_documents[family]=read(path);shader_proofs.append(evidence)
    hair=selected_pass(shader_documents,"HGRP_CharacterNPR_Hair",0)
    outline=selected_pass(shader_documents,"HGRP_CharacterNPR_Hair",1)
    eye=selected_pass(shader_documents,"HGRP_CharacterNPR_Eye",1)
    need(op_values(hair)=={"pass":0,"fail":0,"zFail":0,"comp":8},"Source Forward stencil operations changed")
    need(op_values(outline)=={"pass":0,"fail":0,"zFail":0,"comp":6}
         and outline["stencil"]["stencilRef"]["val"]==16 and outline["stencil"]["stencilReadMask"]["val"]==16,
         "Source Outline NotEqual16/Keep contract changed")
    need(op_values(eye)=={"pass":2,"fail":0,"zFail":0,"comp":8}
         and eye["stencil"]["stencilWriteMask"]["val"]==255
         and eye["stencil"]["stencilRef"]["name"]=="_PreZStencilRefOption","Source Eye PreGB state changed")
    default=one((p for p in shader_documents["HGRP_CharacterNPR_Eye"]["m_PropInfo"]["m_Props"]
                 if p["m_Name"]=="_PreZStencilRefOption"),"Original Eye authoring property missing")
    need(default["m_DefValue"][0]==36 and default["m_Attributes"]==["Enum(Off, 36, On, 52)"],"Original Draw Over Hair default/enum changed")
    source_pairs=[];index=read(INDEX);links=read(LINKS)["links"]
    for pair in PAIRS:
        programs=[]
        for stage in ("vs","ps"):
            aliases=[entry for entry in index if entry["runtimeHash"]==pair[stage]]
            need(aliases and all(entry["sha256"]==pair[stage+"SHA"] for entry in aliases),"Source runtime hash has inconsistent bytecode aliases")
            preferred=[entry for entry in aliases if pair["shader"].replace("/","_") in entry["path"]]
            selected=(preferred or aliases)[0]
            evidence,_=program([selected],pair[stage],pair[stage+"SHA"])
            evidence["identicalBytecodeSourceAliasCount"]=len(aliases)
            programs.append(evidence)
        vs,ps=programs
        exact=one((l for l in links if l["shader"]==pair["shader"] and l["subshaderIndex"]==0
            and l["passIndex"]==pair["passIndex"] and l["nativeEntry"]==pair["native"]
            and all(any(x["sha256"].lower()==q for x in l["dxbc"]) for q in (pair["vsSHA"],pair["psSHA"]))),"Exact source pair/pass link changed")
        need(exact["parameterEntry"]==pair["reflection"] and exact["passName"]==pair["passName"],"Exact reflection/pass identity changed")
        source_pairs.append(dict(name=pair["name"],vertexProgram=vs,pixelProgram=ps,
            nativeEntry=pair["native"],reflectionEntry=pair["reflection"],subshaderIndex=0,passIndex=pair["passIndex"],passName=pair["passName"]))
    cap=one(CAPTURES.glob("FrameAnalysis-2026-11-16-031607-*"),"Unique source capture2 required")
    log=cap/"log.txt";log_proof=proof(log)
    need(log_proof["sha256"]=="087046698775880256393f28a66f69881841e9913d9ef2abe948d06449695a18","Capture2 state log changed")
    lines=log.read_text(encoding="utf-8-sig").splitlines();state_events=[]
    for event,expected_ref in ((42,52),(43,52),(99,0),(100,16)):
        draw_line=one((i for i,s in enumerate(lines) if s.startswith(f"{event:06d} DrawIndexedInstanced(")),"Selected draw missing")
        states=[(i,s) for i,s in enumerate(lines[:draw_line]) if " OMSetDepthStencilState(" in s]
        number,text=states[-1];ref=int(re.search(r"StencilRef:(\d+)\)",text)[1])
        need(ref==expected_ref,"Actual selected stencil ref changed")
        state_events.append(dict(event=event,depthStencilStateLogLine=number+1,stateCommand=text,
            inheritedFromEarlierEvent=not text.startswith(f"{event:06d} "),stencilRef=ref,
            drawLogLine=draw_line+1,drawCommand=lines[draw_line],D3DStateObjectDescriptorExported=False))
    root=PROJECT/"Assets/EndfieldLocal";dtos=sorted(root.glob("*/material_properties.json"))
    dtos += [root/"Original/unity_material_inputs.json",root/"Seraph/unity_material_inputs.json"]
    materials=[];files=[]
    for path in dtos:
        selected=[]
        for m in read(path)["materials"]:
            shader=m.get("shader_name",m.get("shader"))
            if shader!="HGRP/CharacterNPR_Eye":continue
            fields={p["name"]:p["value"] for p in m.get("floats",[])+m.get("ints",[])}
            explicit="_PreZStencilRefOption" in fields;value=fields.get("_PreZStencilRefOption",default["m_DefValue"][0])
            need(value==int(value) and 0<=value<=255,"Source stencil reference is not a byte")
            value=int(value)
            selected.append(dict(actor=path.parent.name,material=m["name"],sourceShader=shader,
                sourcePreZStencilRef=value,explicitValue=explicit,surfaceType=fields.get("_SurfaceType"),
                mask20=value&20,mask16=value&16))
        if selected:files.append(proof(path));materials.extend(selected)
    exceptions=[m for m in materials if not m["explicitValue"] or m["sourcePreZStencilRef"]!=52 or m["surfaceType"]!=0]
    need(len(materials)==24 and not exceptions,"The bounded24 imported Eye DTO contract changed; do not infer a new variant")
    return dict(schema="endfield-outline-stencil-source-audit-v1",passed=True,
        scope="Offline original serialized ShaderLab, exact source VS/PS pass identity, actual capture2 stencil-ref commands and all24 currently imported Eye DTO authoring states. Does not treat a StencilRef as proof of a write by itself, export live D3D state descriptors, prove arbitrary SRP overrides or execute GPU/whole-frame stencil coverage.",
        producer=proof(Path(__file__)),originalShaderLab=shader_proofs,sourceProgramIndex=proof(INDEX),sourceProgramLinks=proof(LINKS),
        selectedSourcePairs=source_pairs,sourceStates=dict(HairT99=hair,Outline100=outline,EyePreGB=eye),
        originalEyeAuthoringProperty=default,sourceCaptureLog=log_proof,capturedStencilEvents=state_events,
        importedEyeSourceFiles=files,importedEyeMaterialCount=len(materials),importedEyeMaterials=materials,exceptions=exceptions,
        findings=dict(HairT99WritesStencil16=False,HairT99OriginalAllOpsKeep=True,
            Outline100ReadsNotEqual16AndKeeps=True,OutlineWriteMask255VersusRuntime0EquivalentWhileAllOpsKeep=True,
            sourceEyePreGBWrites52Not20=True,source52Masked20Equals20=True,source52Masked16Equals16=True,
            currentImportedEyeBrowAndIrisBothRequireBit16=True,EyeNativeIrisShadingToggleIsNotTheSourceStencilAuthoringToggle=True,
            universalEyeDefaultIs52=False,originalEyeDefaultOffIs36=True,
            bounded24MaterialEyeFamilyMappingTo20IsConsumerEquivalent=True),
        sourceStateQualification="Source ShaderLab + actual reference binding support the selected pass contract. Capture log has state-object handles but no independently exported full D3D11_DEPTH_STENCIL_DESC; do not generalize this to unknown RenderStateBlock overrides or all prior frame producers.",
        consumerScope="Mapping52 to private20 is equivalent only for these Overlay readMask20 and Outline readMask16 consumers; source bit32 is not restored. Future explicit Off36/default36 should map4 for these masks, not be forced20 by a family default.",
        GPUExecuted=False,wholeFrameStencilCoverageProven=False,productionModified=False)


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUTPUT);args=parser.parse_args()
    report=run();args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps(dict(passed=True,importedEyeMaterialCount=report["importedEyeMaterialCount"],exceptions=0,HairT99WritesStencil16=False,sourceEyeRef=52,originalEyeDefault=36,output=str(args.output))))


if __name__=="__main__":main()
