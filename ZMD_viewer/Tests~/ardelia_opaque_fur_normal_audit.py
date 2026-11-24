#!/usr/bin/env python3
"""Audit Ardelia opaque Fur01 normals against mapped shell Fur02, offline only.

This compares original hash-locked instruction slices with decoded samples
injected. It does not run a GPU or claim source sampler/full-frame parity.
"""
from __future__ import annotations
import itertools
import json
from pathlib import Path
import re
import shlex
import struct

from fur_instruction_oracle import SOURCE_ROOT, SliceMachine, disassemble, f32, sha, source_slice

ROOT = Path(__file__).resolve().parents[2]
RESULT = ROOT / "Tests~/ZMD_viewer/UnityProject/TestResults/ArdeliaFurSource/opaque-fur-normal-source-audit.json"
LINKS = Path("D:/ZMD_unpack/work/secondary_specular_validation/character-program-links.json")
FNV_INDEX = Path("D:/ZMD_unpack/work/live_capture_20261114/capture-shader-identity-20261115/original-shader-fnv64-index.json")
CAPTURES = Path("D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI")
OPAQUE_SHA = "42749db70cefa084520d48d676491aede57d4bc98b785440229e7d0bb3f15f1d"
SHELL_SHA = "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
VS_SHA = "bb0f73f04f0878aa1b144a54d5c595d47ad5af23c5eb8d7a0da0b5a8b7011c9f"
PS_RUNTIME = "a84606ad5ad04c1d"
VS_RUNTIME = "1479b2b594b9c91a"
SOURCE = Path("D:/ZMD_unpack/work/ardelia_20261122/original-textures")


def need(value, text):
    if not value: raise ValueError(text)


def read(path): return json.loads(path.read_text(encoding="utf-8-sig"))
def proof(path): return {"path":str(path), "sha256":sha(path.read_bytes())}


def window(capture, event, slot, log):
    prefix = rf"^{event:06d} "
    selected = re.findall(prefix+rf"PSSetConstantBuffers1\(StartSlot:{slot},[^\n]*\n[^\n]*first_constant=(\d+) num_constants=(\d+)",log,re.M)
    paths = re.findall(prefix+rf"3DMigoto Dumping Buffer [^\n]*-ps-cb{slot}=[^\n]*\.buf -> [^\n]*deduped\\([^\s]+\.buf)",log,re.M)
    need(len(selected)==len(paths)==1, f"Expected one exact draw{event} PS CB{slot} bind/dump")
    offset,length=(int(x)*16 for x in selected[0])
    path=capture/"deduped"/paths[0]
    raw=path.read_bytes()[offset:offset+length]
    need(len(raw)==length,"Selected physical buffer window is truncated")
    return raw,{"physicalPool":proof(path),"firstConstant":offset//16,"numConstants":length//16,
        "byteOffset":offset,"byteLength":length,"windowSHA256":sha(raw)}


def run():
    links=read(LINKS)
    link=next(x for x in links["links"] if x["shader"]=="HGRP/CharacterNPR" and x["nativeEntry"]==643)
    need(link["parameterEntry"]==93 and link["passName"]=="ForwardLit","Opaque Forward reflection link changed")
    need(set(link["keywords"])==set(["HG_ENABLE_PER_OBJECT_MV","HG_ENABLE_SCREEN_SPACE_SHADOW_MASK",
        "SRP_INSTANCING_ON","_DIFF_RAMP_ON","_NORMALMAP"]),"Selected opaque keywords changed")
    for stage,expected in [("pixel",OPAQUE_SHA),("vertex",VS_SHA)]:
        p=next(x for x in link["dxbc"] if x["stage"]==stage)
        need(p["sha256"].lower()==expected and sha(Path(p["path"]).read_bytes())==expected,"Original DXBC differs")
    index=read(FNV_INDEX)
    for runtime,expected in [(PS_RUNTIME,OPAQUE_SHA),(VS_RUNTIME,VS_SHA)]:
        rows=[x for x in index if x.get("runtimeHash")==runtime]
        need(rows and {x["sha256"] for x in rows}=={expected},"Runtime hash to original shader association changed")
    reflection=next(x for x in links["reflections"] if x["shader"]=="HGRP/CharacterNPR" and x["entry"]==93)
    parameters=next(x["parameters"] for x in reflection["constantBuffers"] if x["name"]=="UnityPerMaterial")
    need(next(x["byteOffset"] for x in parameters if x["name"]=="_BumpScale")==12,"BumpScale is not original byte12")
    normal_binding=next(b for s in reflection["descriptorSets"] for b in s["bindings"] if b["name"]=="_BumpMap")
    sampler_binding=next(b for s in reflection["descriptorSets"] for b in s["bindings"] if b["name"]=="s_linear_repeat_sampler")
    need((normal_binding["packedBinding"]>>16)&255==16,"Opaque normal map is not PS t16")
    need(sampler_binding["packedBinding"]&0xffffff==0x1ff03 and sampler_binding["packedInfo"]==65537,"Repeat sampler contract differs")
    opaque_path=SOURCE_ROOT/(OPAQUE_SHA.upper()+".dxbc")
    shell_path=SOURCE_ROOT/(SHELL_SHA.upper()+".dxbc")
    opaque=disassemble(opaque_path,OPAQUE_SHA,0x80)
    shell=disassemble(shell_path,SHELL_SHA,0x80)
    opaque_decode=source_slice(opaque,"sample_b_indexable(texture2d)(float,float,float,float) r7.xyz, v1.xyxx, t16.xywz, s1, cb1[26].x",
        "mul r3.zw, r3.zzzw, cb6[0].wwww")
    opaque_tbn=source_slice(opaque,"mul r8.xyz, v3.zxyz, v4.yzxy","mul r9.xyz, r3.zzzz, r8.xyzx")
    shell_decode=source_slice(shell,"sample_b_indexable(texture2d)(float,float,float,float) r9.xyz, v1.xyxx, t20.xywz, s1, cb1[26].x",
        "mul r4.zw, r4.zzzw, cb6[0].wwww")
    shell_tbn=source_slice(shell,"mul r7.xyz, v3.zxyz, v4.yzxy","mul r10.xyz, r4.zzzz, r7.xyzx")
    need([opaque_decode["instructionCount"],opaque_tbn["instructionCount"],shell_decode["instructionCount"],shell_tbn["instructionCount"]]==[9,13,9,13],"Normal slice length changed")
    captures=[]
    for stamp,event in [("025910",86),("025956",84),("030028",86)]:
        matches=list(CAPTURES.glob("FrameAnalysis-2026-11-16-"+stamp+"-*"))
        need(len(matches)==1,"Capture directory not unique")
        capture=matches[0];logpath=capture/"log.txt";log=logpath.read_text(encoding="utf-8-sig")
        for stage,runtime in [("PS",PS_RUNTIME),("VS",VS_RUNTIME)]:
            need(len(re.findall(rf"^{event:06d} {stage}SetShader\([^\n]*hash={runtime}$",log,re.M))==1,"Selected draw shader differs")
        draw=re.findall(rf"^{event:06d} DrawIndexedInstanced\(([^\n]*)\)",log,re.M)
        need(draw==["IndexCountPerInstance:2565, InstanceCount:1, StartIndexLocation:0, BaseVertexLocation:0, StartInstanceLocation:0"],"Opaque base submesh changed")
        global_raw,global_proof=window(capture,event,1,log)
        material_raw,material_proof=window(capture,event,6,log)
        need(global_proof["byteOffset"]==66048 and global_proof["byteLength"]==3328,"Global binding range differs")
        need(material_proof["byteLength"]==512,"Opaque material binding range differs")
        bias=struct.unpack_from("<f",global_raw,26*16)[0]
        scale=struct.unpack_from("<f",material_raw,12)[0]
        flip=struct.unpack_from("<f",material_raw,20)[0]
        need(bias==-1 and scale==f32(.54) and flip==1,"Captured normal parameters differ")
        descriptors=list(capture.glob(f"{event:06d}-ps-t16=05f2621c-vs={VS_RUNTIME}-ps={PS_RUNTIME}.dsc"))
        need(len(descriptors)==1,"Original normal texture descriptor missing")
        descriptor=dict(x.split("=",1) for x in shlex.split(descriptors[0].read_text().strip()))
        need(all(descriptor[k]==v for k,v in {"width":"512","height":"512","mips":"10","format":"BC7_UNORM_SRGB"}.items()),"Opaque normal texture format differs")
        need(re.search(rf"^{event:06d} PSSetShaderResources\([^\n]*(?:\n[ \t]+[^\n]*)*\n[ \t]+16: [^\n]*hash=05f2621c$",log,re.M),"Normal descriptor is not independently bound in the resource log")
        captures.append({"capture":str(capture),"event":event,"draw":draw[0],"log":proof(logpath),
            "global":global_proof,"material":material_proof,"normalDescriptor":proof(descriptors[0]),
            "normalDescriptorFields":descriptor,"mipBias":bias,"bumpScale":scale,"backFaceNormalFlip":flip})
    material=next(x for x in read(SOURCE/"unity_material_inputs.json")["materials"] if x["name"]=="M_actor_ardelia_fur_01")
    need(set(material["keywords"])==set(["_DIFF_RAMP_ON","_NORMALMAP"]),"Opaque source material keywords changed")
    normal_slot=next(x for x in material["textures"] if x["name"]=="_BumpMap")
    need(normal_slot["textureName"]=="T_actor_ardelia_fur_04_D","Source normal slot differs")
    payload=next(x for x in read(SOURCE/"unity_texture_payloads.json")["textures"] if x["name"]==normal_slot["textureName"])
    need(payload["format"]=="BC7" and payload["sRGB"] and payload["width"]==512 and payload["mipCount"]==10,"Source payload format differs")
    need(sha((SOURCE/payload["relativePath"]).read_bytes()).lower()==payload["sha256"].lower(),"Original normal payload SHA differs")
    fixtures=[];maximum=0.
    frames=[([0,0,1],[1,0,0,1]),([.3,-.2,.7],[.8,.1,-.15,-1]),([-.2,.5,.4],[.3,.9,.2,.5])]
    for (normal,tangent),packed,scale,(front,flip) in itertools.product(frames,
            ([.45,.61,.23,.8],[.9,.2,.7,.35],[1,1,0,1],[.5,.5,1,1],[0,0,1,0]),
            (0,.54,1,2.12),[(True,0),(False,0),(False,.65)]):
        initial={"v1":[.2,.4,0,0],"v3":[*normal,0],"v4":tangent,"cb1[26]":[-1,0,0,0],
            "cb6[0]":[0,0,0,scale],"cb6[1]":[0,flip,0,0]}
        outputs=[];factor=None
        for decode,tbn,slot,register,component,out in [(opaque_decode,opaque_tbn,"t16","r3",2,"r9"),
                (shell_decode,shell_tbn,"t20","r4",2,"r10")]:
            machine=SliceMachine(initial,{slot:packed}).run(decode["instructions"]).run(tbn["instructions"][:7])
            # Select the original FRONT_FACE movc only; all arithmetic stays original.
            machine.registers[register][component]=1.0 if front else machine.registers[register][component]
            factor=machine.registers[register][component]
            machine.run(tbn["instructions"][8:]);outputs.append(machine.registers[out][:3])
        error=max(abs(a-b) for a,b in zip(*outputs));maximum=max(maximum,error)
        fixtures.append({"mapped":True,"normal":normal,"tangent":tangent,"packed":packed,"scale":scale,
            "frontFace":front,"backFaceNormalFlip":flip,"frontBackFactor":factor,
            "expected":outputs[0],"shellExpected":outputs[1],"error":error})
    need(maximum==0,"Original opaque/shell normal arithmetic differ")
    report={"schema":"endfield-ardelia-opaque-fur-normal-source-v1","passed":True,"material":"M_actor_ardelia_fur_01",
        "sourceBuild":"20261016_66da2b09","runtimePS":PS_RUNTIME,"runtimeVS":VS_RUNTIME,
        "opaquePS":proof(opaque_path),"shellPS":proof(shell_path),"nativeEntry":643,"reflectionEntry":93,
        "links":proof(LINKS),"runtimeIndex":proof(FNV_INDEX),"keywords":link["keywords"],
        "samplerBinding":sampler_binding,"normalBinding":normal_binding,"normalSlot":normal_slot,"payload":payload,
        "captures":captures,"slices":{"opaqueDecode":opaque_decode,"opaqueRawTBN":opaque_tbn,
        "shellDecode":shell_decode,"shellRawTBN":shell_tbn},"fixtures":fixtures,"maxOriginalSliceDifference":maximum,
        "conclusion":"Opaque base uses the same native RA normal decode/raw-TBN/face kernel as the mapped shell, independent of illumination reconstruction; scale .54 versus shell2.12. It must not enable shell geometry merely to select this normal path.",
        "scope":"Hash-locked original instructions and three live opaque base draws corroborate slot/format/bias/scale. CPU f32 fixtures inject decoded texture values and raw interpolants. No GPU/sampler/full-stage/frame parity or light/shadow publication is established."}
    RESULT.parent.mkdir(parents=True,exist_ok=True)
    RESULT.write_text(json.dumps(report,indent=2)+"\n",encoding="utf-8")
    print(json.dumps({"passed":True,"fixtures":len(fixtures),"maxDifference":maximum,"report":str(RESULT),"sha256":sha(RESULT.read_bytes())}))


if __name__=="__main__":run()
