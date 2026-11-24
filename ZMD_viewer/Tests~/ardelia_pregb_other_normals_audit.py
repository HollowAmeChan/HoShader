#!/usr/bin/env python3
"""Source-only extension contract for the ten Ardelia PreGB normal outputs.

The frozen depth-order v1 manifest remains unchanged. This companion audits
Eye/Face geometric and Body/Cloth R*A normal branches; Hair730 is referenced
from its existing separate qualification. No Unity/GPU or asset edits.
"""
from __future__ import annotations
import argparse
import hashlib
import json
from pathlib import Path
import re
import struct

from ardelia_captured_lighting_audit import need,one,proof
from ardelia_hair_pregb_qualification_audit import ACTOR,floats,texture_asset,texture_slot
from ardelia_outline_normal_producer_audit import constant_window,nonempty_command,resource,shader
from fur_resident_hash_audit import crc32c,hex32
from outline_material_inputs_audit import CAPTURES,INDEX,LINKS,PROJECT,read
from outline_prelight_oracle import slice_evidence

HERE=Path(__file__).resolve().parent
REPO=HERE.parent.parent
ORDER=PROJECT/"TestResults/ArdeliaFurSource/pregb-depth-order-source-manifest.json"
HAIR=PROJECT/"TestResults/ArdeliaFurSource/hair-pregb-qualification-source-audit.json"
OUTPUT=PROJECT/"TestResults/ArdeliaFurSource/pregb-normal-mode-source-manifest.json"
CORE=REPO/"ZMD_URP/Runtime/Shaders/EndfieldNativeNormalCore.hlsl"
# Ranges are one-based original D3DDisassemble hex-operand line numbers.
ROUTES={
 "e24a99a76178cdf5":dict(name="EyeGeometric",mode=2,metadata="3f333333",sha="207e55c4830c804557a1e732cea6f8e5573c0c231ef0f55964f56771f4d09a5f",
   ranges=dict(firstNormalizeAndFacing=(75,80),secondNormalize=(81,83),XZYOct=(84,92),metadataBA=(93,93)),materialCB=2,globalCB=0,frontFaceRegister="v7.x"),
 "69107d3c6860ba9a":dict(name="FaceGeometric",mode=2,metadata="3ecccccd",sha="4d081d6dc8f5bd141d69ecb4a9c0b33ac48c6fddc1e544bca1af7a7a35370c13",
   ranges=dict(firstNormalizeAndFacing=(77,82),secondNormalize=(83,85),XZYOct=(86,94),metadataBA=(95,95)),materialCB=3,globalCB=1,frontFaceRegister="v7.x"),
 "78015be8a27acd24":dict(name="SkinRAMapped",mode=3,metadata="3ecccccd",sha="907e0a39de60c6fc742ef86c230eb59ef2034b9a92909ce529df469a1986e1bc",
   ranges=dict(rawBitangent=(80,82),sampleAndDecodeAndCombine=(83,94),firstNormalizeAndFacing=(95,101),secondNormalize=(102,104),XZYOct=(105,113),metadataBA=(114,114)),materialCB=3,globalCB=1,frontFaceRegister="v8.x"),
 "816908364e93e433":dict(name="ClothRAMapped",mode=3,metadata="00000000",sha="cf35bcfab626ca6ba74fdb95f36f0947b8a5df93eed4adf2f94cedf9951feca0",
   ranges=dict(rawBitangent=(78,80),sampleAndDecodeAndCombine=(81,92),firstNormalizeAndFacing=(93,99),secondNormalize=(100,102),XZYOct=(103,111),metadataBA=(112,112)),materialCB=2,globalCB=0,frontFaceRegister="v8.x"),
 "f3926abc95fa801a":dict(name="ClothCutoutRAMapped",mode=3,metadata="00000000",sha="344b3ef13a70808303a402a2c3c71809efc378e74acb094f4edc73f90c7cff26",
   ranges=dict(alphaDiscard=(51,54),sampleAndDecodeAndCombine=(56,70),firstNormalizeAndFacing=(87,93),secondNormalize=(94,96),XZYOct=(97,105),metadataBA=(117,117)),materialCB=2,globalCB=0,frontFaceRegister="v8.x")}

def f32(x):return struct.unpack("<f",struct.pack("<f",x))[0]
def bits(x):return struct.unpack("<I",struct.pack("<f",x))[0]
def from_bits(x):return struct.unpack("<f",struct.pack("<I",int(x,16)))[0]

def source_payload(payload):
    path=ACTOR/"OriginalTextures"/payload["relativePath"]
    raw=path.read_bytes()
    need(len(raw)==payload["bytes"] and hashlib.sha256(raw).hexdigest()==payload["sha256"].lower(),"Original normal payload changed")
    end=0
    for level,m in enumerate(payload["mips"]):
        need(m["level"]==level and m["offset"]==end,"Original normal mip layout changed")
        end+=m["bytes"]
        need(hashlib.sha256(raw[m["offset"]:end]).hexdigest()==m["sha256"].lower(),"Original normal mip payload changed")
    need(end==len(raw),"Trailing original normal bytes")
    return raw,proof(path)

def descriptor_bytes(d):
    need(d["type"]=="Texture2D" and d["usage"]=="DEFAULT" and d["bind_flags"]=="shader_resource"
         and int(d["cpu_access_flags"])==int(d["misc_flags"])==0,"Unsupported original normal descriptor")
    return struct.pack("<11I",*(int(d[k]) for k in ("width","height","mips","array")),
        {"BC5_UNORM":83,"BC7_UNORM":98,"BC7_UNORM_SRGB":99}[d["format"]],int(d["msaa"]),int(d["msaa_quality"]),0,8,0,0)

def stage_material_window(cap,lines,event,vs,ps):
    command=nonempty_command(lines,event,"VSSetConstantBuffers1","3: resource=")
    entry=one((x for x in command["lines"] if re.match(r"\s+3: resource=",x)),"VS material binding missing")
    m=re.fullmatch(r"\s+3: resource=(0x[\da-fA-F]+) hash=([\da-f]+) first_constant=(\d+) num_constants=(\d+)",entry)
    need(m is not None,"VS material window format changed")
    handle,h,first,count=m.groups();offset,size=int(first)*16,int(count)*16
    path=one(cap.glob(f"{event:06d}-vs-cb3={h}-vs={vs}-ps={ps}.buf"),"VS material pool missing")
    raw=path.read_bytes()[offset:offset+size];need(len(raw)==size,"VS material window exceeds pool")
    return raw,dict(stage="VS",slot=3,binding=command,pool=proof(path),offsetBytes=offset,lengthBytes=size,windowSHA256=hashlib.sha256(raw).hexdigest())

def run():
    order=read(ORDER);need(order["passed"] and len(order["draws"])==10,"Frozen original depth-order audit failed")
    cap=one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"),"Unique Ardelia capture2 required")
    log=cap/"log.txt";lines=log.read_text(encoding="utf-8-sig").splitlines()
    mats_path=ACTOR/"material_properties.json";mats={m["name"]:m for m in read(mats_path)["materials"]}
    payload_path=ACTOR/"OriginalTextures/unity_texture_payloads.json";payloads={p["name"]:p for p in read(payload_path)["textures"]}
    index,links=read(INDEX),read(LINKS)
    route_reports={};rows=[];texture_reports={}
    for d in order["draws"]:
        event=d["sourceEvent"];ps=d["sourcePS"]["runtimeHash"];vs=d["sourceVS"]["runtimeHash"]
        mat=mats[d["sourceMaterial"]];values={x["name"]:x["value"] for x in mat["floats"]};slots={x["slot"]:x for x in mat["texture_slots"]}
        target=Path(d["targetMaterial"]["path"]);target_text=target.read_text();tv=floats(target_text)
        # Hair is already qualified separately; do not repeat its HN arithmetic.
        if event==47:
            need(read(HAIR)["passed"],"Existing Hair-only qualification no longer passes")
            rows.append(dict(sourceEvent=47,normalMode=1,sourceMaterial=d["sourceMaterial"],targetRendererName=d["targetRendererName"],targetMaterialSlot=0,
                targetMaterialGUID=d["targetMaterialGUID"],sourceVS=d["sourceVS"],sourcePS=d["sourcePS"],sourceNativeLinks=d["sourceNativeLinks"],
                metadataB=0,metadataA=1,metadataABits="0x3f800000",packedA2=3,existingQualification=proof(HAIR),
                sourceUseBumpMap=values.get("_UseBumpMap"),sourceUseSpecBumpMap=values.get("_UseSpecBumpMap"),
                currentTargetMaterialType=tv["_MaterialType"],currentTargetUseBumpMap=tv.get("_UseBumpMap"),currentTargetUseSpecBumpMap=tv.get("_UseSpecBumpMap"),
                clipMode=d["clipMode"],clipEvidence=d["clips"],sourceDepthStencil=d["sourceDepthStencil"],
                productionEnableRequested=False))
            continue
        r=ROUTES[ps];mapped=r["mode"]==3
        identity,asm=shader(index,ps,r["sha"]);vertex,vasm=shader(index,vs,d["sourceVS"]["source"]["sha256"])
        if ps not in route_reports:
            slices={name:slice_evidence(asm,a-1,b-1) for name,(a,b) in r["ranges"].items()}
            need(slices["metadataBA"]["instructions"]==[f"mov o3.zw, l(0x00000000,0x00000000,0x00000000,0x{r['metadata']})"],"Original normal metadata literal changed")
            need(("l(0x00800000)" in "\n".join(slices["firstNormalizeAndFacing"]["instructions"]))==mapped,"Original first-normalize floor changed")
            route_reports[ps]=dict(name=r["name"],sourcePS=identity,sourceVS=vertex,normalMode=r["mode"],sourceSlices=slices,
                sourceNormalRegister="v3.xyz",sourceTangentRegister="v4.xyzw" if mapped else None,sourceFrontFaceRegister=r["frontFaceRegister"],
                firstNormalize="rsqrt(max(dot(N,N),asfloat(0x00800000)))" if mapped else "rsqrt(dot(N,N)); no floor",
                facing="frontFace ? 1 : mad(_BackFaceNormalFlip,2,-1)",secondNormalize="multiply by rsqrt(dot(signedMapped,signedMapped)); no floor",
                sharedCodec="XZY oct; fold when Y<=0; axis signs use >=0; mad(oct,.5,.5)",metadataB=0,metadataABits="0x"+r["metadata"],
                reusableFirstCore="EndfieldNativeNormalCoreMapped" if mapped else "EndfieldNativeNormalCoreGeometric",
                missingProductionGlue="Second normalize + shared XZY oct encoder + this source metadata literal; source-mode qualification and draw/state integration still required")
        raw,cb=constant_window(cap,lines,event,r["materialCB"],ps)
        globalraw,gcb=constant_window(cap,lines,event,r["globalCB"],ps)
        vsraw,vcb=stage_material_window(cap,lines,event,vs,ps)
        need(raw==vsraw,"Original PreGB VS and PS material packets differ")
        flip=struct.unpack_from("<f",raw,20)[0];bias=struct.unpack_from("<f",globalraw,416)[0]
        bump=struct.unpack_from("<f",raw,12)[0] if mapped else None
        need(flip==f32(values["_BackFaceNormalFlip"]) and bias==-1,"Original facing or native mip bias changed")
        if mapped:need(bump==f32(values["_BumpScale"]) and values.get("_UseBumpMap")==1 and "_NORMALMAP" in mat["valid_keywords"],"Original mapped branch/scale changed")
        else:need("_NORMALMAP" not in mat["valid_keywords"],"Original geometric branch gained _NORMALMAP")
        base_st=list(struct.unpack_from("<4f",vsraw,160))
        uv_lines=[dict(line=i+1,instruction=x.strip()) for i,x in enumerate(vasm) if x.strip().startswith("mad o1.xy")]
        need(len(uv_lines)==1 and "v1.xyxx, cb3[10].xyxx, cb3[10].zwzz" in uv_lines[0]["instruction"],"Original shared BaseUV transform changed")
        normal_sample=None
        if mapped:
            name=slots["_BumpMap"]["texture_name"];payload=payloads[name];bytes_,payloadproof=source_payload(payload)
            binding=resource(cap,lines,event,1,ps);desc=binding["descriptor"]
            need(desc["format"]==("BC5_UNORM" if payload["format"]=="BC5" else "BC7_UNORM_SRGB" if payload["sRGB"] else "BC7_UNORM")
                and [int(desc[k]) for k in ("width","height","mips")]==[payload["width"],payload["height"],payload["mipCount"]],"Captured normal resident layout differs from original full source")
            mip=payload["mips"][0];crc=hex32(crc32c(descriptor_bytes(desc),crc32c(bytes_[mip["offset"]:mip["offset"]+mip["bytes"]])))
            need(crc==binding["creationHash"],"Source normal creation CRC corroboration differs")
            asset=texture_asset(ACTOR/"SourceTextures"/(name+".asset"));target_slot=texture_slot(target_text,"_BumpMap")
            need(target_slot["guid"]==asset["GUID"] and asset["payloadSHA256"]==payload["sha256"].lower()
                and asset["fields"]["m_ColorSpace"]==int(payload["sRGB"]),"Current target normal payload/color-space binding differs")
            reflection=one((x for x in links["reflections"] if x["shader"]==d["sourceShader"] and x["entry"]==d["sourceNativeLinks"][0]["parameterEntry"]),"Source reflection missing")
            bindings=[x for s in reflection["descriptorSets"] for x in s["bindings"]]
            sampler=one((x for x in bindings if x["name"]=="s_linear_repeat_sampler"),"Source linear-repeat sampler missing")
            need(sampler["packedBinding"]==0xff00ff03,"Source PS s0 Repeat binding changed")
            normal_sample=dict(textureName=name,sourceTextureSlot="_BumpMap",PSRegister="t1",samplerRegister="s0",sourceSampler=sampler,
                sampleKind="SampleBias",nativeBias=bias,UV="v1.xy already transformed by shared BaseMap_ST once; no independent BumpMap_ST consumer",
                decodedChannels="sample t1.xywz -> r.xyz; multiply sampled R*A, retain G; decode 2*x-1; BA are not RG-only Hair730",
                sourceNormalST=dict(scale=slots["_BumpMap"]["scale"],offset=slots["_BumpMap"]["offset"],consumed=False),
                sourceResource=binding,sourceCreationCRC32C=crc,sourcePayload=payloadproof,currentTexture=asset,currentTargetSlot=target_slot,
                samplerBinding=nonempty_command(lines,event,"PSSetSamplers","0: handle="))
            texture_reports[name]=dict(format=payload["format"],sRGB=payload["sRGB"],width=payload["width"],height=payload["height"],mipCount=payload["mipCount"],sourcePayload=payloadproof,currentTextureGUID=asset["GUID"],creationCRC32C=crc)
        expected_type=4 if event in (40,41) else 0 if event==42 else 2 if event==43 else 1
        need(tv["_MaterialType"]==expected_type,"Current material family does not match this bounded source branch")
        a=from_bits(r["metadata"])
        rows.append(dict(sourceEvent=event,targetRendererName=d["targetRendererName"],targetMaterialSlot=d["targetMaterialSlot"],sourceMaterial=d["sourceMaterial"],sourceMaterialPathID=d["sourceMaterialPathID"],sourceShader=d["sourceShader"],
            sourceVS=vertex,sourcePS=identity,sourceNativeLinks=d["sourceNativeLinks"],targetMaterial=proof(target),targetMaterialGUID=d["targetMaterialGUID"],
            normalMode=r["mode"],normalRoute=r["name"],metadataB=0,metadataA=a,metadataABits="0x"+r["metadata"],packedA2=round(a*3),
            currentTargetMaterialType=expected_type,sourceUseBumpMap=values.get("_UseBumpMap"),sourceUseSpecBumpMap=values.get("_UseSpecBumpMap"),
            sourceUseBumpMapPropertyPresent="_UseBumpMap" in values,sourceUseSpecBumpMapPropertyPresent="_UseSpecBumpMap" in values,
            currentTargetUseBumpMap=tv.get("_UseBumpMap"),currentTargetUseSpecBumpMap=tv.get("_UseSpecBumpMap"),currentTargetBumpScale=tv.get("_BumpScale"),
            sourceKeywords=mat["valid_keywords"],bumpScale=bump,bumpScaleByteOffset=12 if mapped else None,backFaceNormalFlip=flip,backFaceByteOffset=20,nativeBias=bias,
            physicalMaterialCB=cb,physicalGlobalsCB=gcb,physicalVSMaterialCB=vcb,BaseST=base_st,BaseSTByteOffset=160,sourceBaseUVProducer=uv_lines[0],
            normalSample=normal_sample,clipMode=d["clipMode"],clipEvidence=d["clips"],sourceDepthStencil=d["sourceDepthStencil"],productionEnableRequested=False))
    need([d["sourceEvent"] for d in rows]==list(range(40,50)),"Source normal assignment is incomplete")
    need(len(texture_reports)==5,"Unexpected original mapped normal texture count")
    return dict(schema="endfield-ardelia-pregb-normal-mode-source-v1",passed=True,
        scope="Static original source/input contract for ten capture2 PreGB draws; Eye/Face/Body/Cloth audited here, Hair references existing frozen qualification",
        frozenDepthOrderManifest=proof(ORDER),existingHairQualification=proof(HAIR),sourceMaterialDTO=proof(mats_path),originalTextureManifest=proof(payload_path),sourceProgramLinks=proof(LINKS),nativeNormalCore=proof(CORE),
        normalModeABI={"0":"No claimed source normal; coverage invalid","1":"Existing audited Hair HN.RG","2":"Audited geometric normal, no normal sampler and no tangent prerequisite","3":"Audited Body/Cloth R*A mapped normal"},
        metadataContract="o3.B always0. o3.A is a PS literal, independent of other MRT type/motion fields. Bounded existing _MaterialType mapping:0/2->asfloat(0x3ecccccd),4->asfloat(0x3f333333),1->0,3->1. No new authored material property is necessary only while exact source program/type/mode/useBump/spec eligibility is locked.",
        drawCount=10,geometricDrawCount=3,raMappedDrawCount=6,hairRGDrawCount=1,draws=rows,sourceRoutes=route_reports,originalMappedTextures=texture_reports,
        priority=["Eye40/41 + Face43: existing geometric first normalize; add the common second normalize/oct/metadata. No default-map or fabricated tangent.","Body42 + Cloth44/45/46/48/49: existing mapped core R*A/rawTBN; preserve original sampling color space, clip and state. Fur01 BC7 sRGB is intentional."],
        limitations=["No GPU arithmetic/quantization validation for the newly audited families yet; existing Hair tests do not qualify them.","No source camera/TBN/animation geometry parity assertion; inputs are the real VS outputs interpolated by actual rasterization.","Captured SRV descriptors plus original-payload top-mip CRC are creation-identity corroboration, not exported captured pixels, lower-mip/update proof or filter precision.","First and second normalization must remain separate. Undefined zero-vector/zero facing-factor domains are not repaired by invented normals.","The frozen initial clear/order/stencil/clip contract remains authoritative. Source type literals alone do not qualify other source variants or characters."],
        gpuExecuted=False,productionChanged=False,normalAttachmentValidated=False,wholeFrameValidated=False)

def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUTPUT);args=parser.parse_args()
    report=run();args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(dict(passed=report["passed"],draws=report["drawCount"],geometric=report["geometricDrawCount"],mappedRA=report["raMappedDrawCount"],report=str(args.output)),ensure_ascii=False))

if __name__=="__main__":main()
