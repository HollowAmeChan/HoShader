#!/usr/bin/env python3
"""Reproduce the two Ardelia transparent-Hair receiver source identities.

Reads capture2 draws105/111, serialized source materials, original FNV index,
native/reflection linkage and hash-locked DXBC. Runs no Unity or GPU. The JSON
is intentionally kept compatible with the already-reviewed source report.
"""
from __future__ import annotations
import argparse
from pathlib import Path
import json

import ardelia_shadow_caster_audit as caster
from fur_instruction_oracle import disassemble

REPO=Path(__file__).resolve().parents[2]
RESULT=REPO/"Tests~/ZMD_viewer/UnityProject/TestResults/ArdeliaFurSource/transparent-hair-receiver-source-audit.json"
SELECTIONS=(
    (105,"M_actor_ardelia_hairt_01","26cb9eaf025aeaf5",226,49,
        "3c4801003b96b35faeb31ffc4961213d984921f98d2dae908d0511a43c438542"),
    (111,"M_actor_ardelia_hair_02","a413674795cbc539",228,51,
        "9cf86c5a71031e5be383269c88b422e00f77f7f4235113dd56e1ae577f8a8483"),
)
VERTEX_SHA="4375f5834448e05f55cb9bea6c391b5d03315e0854c174e95b60427ccd4e8bd1"
VERTEX_RUNTIME="5869b530fc5ca4cf"


def audit():
    capture=caster.one(caster.CAPTURE_ROOT.glob("FrameAnalysis-2026-11-16-025956-*"),"Require unique Ardelia capture2")
    logpath=capture/"log.txt"
    commands=caster.parse_commands(logpath.read_text(encoding="utf-8-sig").splitlines())
    index,links=caster.read(caster.FNV_INDEX),caster.read(caster.LINKS)
    source=REPO/"Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/Ardelia/material_properties.json"
    materials={material["name"]:material for material in caster.read(source)["materials"]}
    rows=[]
    for event,name,runtime,native,ref_entry,ps_sha in SELECTIONS:
        ps=caster.one((x for x in index if x.get("runtimeHash")==runtime),"Expected exact original Hair PS association")
        caster.need(ps["sha256"]==ps_sha,"Original Hair PS SHA changed")
        vertex=[x for x in index if x.get("runtimeHash")==VERTEX_RUNTIME]
        caster.need(vertex and {x["sha256"] for x in vertex}=={VERTEX_SHA},"Original runtime VS association changed")
        link=caster.one((x for x in links["links"] if x["shader"]=="HGRP/CharacterNPR_Hair" and x["nativeEntry"]==native),"Original native Hair program link changed")
        caster.need(link["parameterEntry"]==ref_entry and "HG_ENABLE_SCREEN_SPACE_SHADOW_MASK" in link["keywords"]
            and "_ALPHABLEND_ON" in link["keywords"],"Expected original transparent Hair Forward variant")
        pair={x["stage"]:x["sha256"].lower() for x in link["dxbc"]}
        caster.need(pair=={"pixel":ps_sha,"vertex":VERTEX_SHA},"Exact selected PS/VS pair differs")
        for stage,hash64 in (("PS",runtime),("VS",VERTEX_RUNTIME)):
            caster.need(caster.matching(commands,event,stage+"SetShader")["tail"].endswith("hash="+hash64),"Capture draw did not bind selected program pair")
        # Microsoft D3DDisassemble verifies this exact original DXBC SHA.
        asm=disassemble(Path(ps["path"]),ps_sha,0x80)
        reflection=caster.one((x for x in links["reflections"] if x["shader"]==link["shader"] and x["entry"]==ref_entry),"Selected Hair reflection missing")
        bindings=[binding for descriptor in reflection["descriptorSets"] for binding in descriptor["bindings"]]
        caster.need(not any(binding["name"]=="_ScreenSpaceShadowMask" for binding in bindings),"Opaque screen-mask resource unexpectedly present")
        resources=[]
        for slot,resource_name,operation in (
            (3,"_CSMShadowmapTex","sample_c_lz"),(4,"_PunctualLightShadowTexV2","sample_c_lz"),
            (5,"_CharacterShadowmapTex","gather4"),(7,"_ASMShadowmapTex","sample_c_lz")):
            binding=caster.one((x for x in bindings if x["name"]==resource_name),"Original geometry shadow resource missing")
            caster.need(((binding["packedBinding"]>>16)&255)==slot,"Original shadow texture slot differs")
            queries=[{"disassemblyLine":i+1,"instruction":line.strip()} for i,line in enumerate(asm)
                if operation in line and f" t{slot}." in line]
            caster.need(queries,"Selected PS does not query its geometric shadow resource")
            desc=caster.one(capture.glob(f"{event:06d}-ps-t{slot}=*.dsc"),"Actual shadow binding descriptor missing")
            resources.append({"name":resource_name,"slot":slot,"reflectionBinding":binding,"queries":queries,
                "capturedDescriptor":caster.descriptor(desc),"capturedDescriptorProof":caster.proof(desc)})
        caster.need([len(resource["queries"]) for resource in resources]==[4,9,1,4],"Original CSM/Spot/Role/ASM query structure differs")
        alpha=[{"disassemblyLine":i+1,"context":asm[max(0,i-4):i+1]} for i,line in enumerate(asm) if "discard" in line]
        caster.need(len(alpha)==(1 if name.endswith("hair_02") else 0),"Mixed AlphaBlend/AlphaTest discard structure differs")
        strength=[{"disassemblyLine":i+1,"context":asm[max(0,i-2):i+5]} for i,line in enumerate(asm) if "cb5[34].x" in line]
        caster.need(len(strength)==2,"Geometry role and scene directional strength consumers differ")
        cp=[{"disassemblyLine":i+1,"instruction":line.strip()} for i,line in enumerate(asm)
            if "mad " in line and "cb1[111].z" in line]
        caster.need(cp,"Expected scene-only CP1.z composition")
        material=materials[name];floats={value["name"]:value["value"] for value in material["floats"]}
        caster.need(floats["_SurfaceType"]==1 and floats["_ZWrite"]==1
            and "_ALPHABLEND_ON" in material["valid_keywords"],"Serialized source material is not the expected transparent Hair surface")
        rows.append({"material":name,"event":event,"runtimeVS":VERTEX_RUNTIME,"runtimePS":runtime,
            "originalPS":caster.proof(Path(ps["path"])),"nativeEntry":native,"reflectionEntry":ref_entry,
            "selectedForwardKeywords":link["keywords"],"sourceMaterialKeywords":material["valid_keywords"],
            "sourceMaterialFloats":{key:floats[key] for key in ["_SurfaceType","_ZWrite","_Cull","_EnableAlphaTest","_AlphaClip",
                "_AlphaClipThreshold","_SrcBlend","_DstBlend","_TransparentSortPriority"]},
            "geometryShadowResources":resources,"opaqueScreenSpaceShadowMaskBindingPresent":False,
            "alphaDiscardInstructions":alpha,"directionalStrengthComposition":strength,"sceneOnlyCP1ZComposition":cp})
    caster.need(len(rows)==2,"Both source-transparent Hair materials must remain receivers")
    return {"schema":"endfield-ardelia-transparent-hair-receiver-source-v1","passed":True,
        "capture":str(capture),"log":caster.proof(logpath),"sourceMaterials":caster.proof(source),
        "programLinks":caster.proof(caster.LINKS),"runtimeIndex":caster.proof(caster.FNV_INDEX),
        "expectedTransparentHairReceiverCount":len(rows),"rows":rows,
        "conclusion":"Both HairT01 and Hair02 are selected transparent Hair Forward variants with geometry-local role/scene/Spot consumers rather than opaque screen RG. Hair02 is the mixed AlphaBlend+AlphaTest variant: its extra Forward alpha-discard and absent split specular-normal keyword do not make it an opaque receiver. Preserve both renderers in the transparent-Hair shadow receiver set; caster membership is a separate contract.",
        "scope":"Offline exact runtime PS/VS to original DXBC/reflection association, resource-query instructions, captured descriptors and serialized source material gates. No GPU, complete filter arithmetic equivalence, live receiver buffer contents or final-frame parity claimed."}


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output",type=Path,default=RESULT)
    args=parser.parse_args();report=audit();args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,indent=2)+"\n",encoding="utf-8")
    print(json.dumps({"passed":report["passed"],"receivers":report["expectedTransparentHairReceiverCount"],
        "output":str(args.output),"sha256":caster.sha(args.output.read_bytes())}))


if __name__=="__main__":main()
