#!/usr/bin/env python3
"""Original Ardelia Hair PreGB HN.RG/raw-TBN/facing/oct fixtures.

Only the selected native730/ref696 original instructions are interpreted.
Decoded texture RGBA and raw interpolated N/T are explicit cutpoints; no
geometry, carrier, original sampler pixels or normal attachment is invented.
"""
from __future__ import annotations

import argparse
import copy
import json
import math
from pathlib import Path
import struct

from ardelia_captured_lighting_audit import need,one,proof
from ardelia_outline_normal_producer_audit import PRE_PS,PRE_SHA,constant_window,nonempty_command,resource,shader
from fur_instruction_oracle import f32,from_bits
from fur_resident_hash_audit import crc32c,desc_bytes,hex32,source_payload
from outline_material_inputs_audit import CAPTURES,INDEX,LINKS,PROJECT,read
from outline_prelight_oracle import OriginalSlice,slice_evidence

REPO=Path(__file__).resolve().parents[2]
HERE=Path(__file__).resolve().parent
OUTPUT=PROJECT/"TestResults/ArdeliaFurSource/hair-pregb-normal-original-fixtures.json"
CANDIDATE=HERE/"EndfieldHairPreGBNormalCandidate.hlsl"
RANGES={"HN_RG_sample_and_tangent_decode":(58,65),"rawTBN_combine":(66,71),
        "firstNormalization_andFacing":(88,94),"secondNormalization":(95,97),
        "XZY_oct_and_RG_output":(98,106),"normal_metadata_BA":(118,118)}


def vec(values):return [f32(x) for x in values]


def original_inputs():
    cap=one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"),"Unique original Ardelia capture2 required")
    log=cap/"log.txt";lines=log.read_text(encoding="utf-8-sig").splitlines()
    raw,cb=constant_window(cap,lines,47,2,PRE_PS)
    need((cb["offsetBytes"],cb["lengthBytes"],cb["windowSHA256"])==
        (455680,512,"b3be458a21c451f12c626a28aaf4b12432d393eabdf2e1499e7a7876fade058f"),"Source Hair PreGB material window changed")
    globals_raw,globals_proof=constant_window(cap,lines,47,0,PRE_PS)
    bump=struct.unpack_from("<f",raw,12)[0];back=struct.unpack_from("<f",raw,20)[0];bias=struct.unpack_from("<f",globals_raw,26*16)[0]
    need((bump,back,bias)==(1.,0.,-1.),"Selected source normal/facing/bias changed")
    hn=resource(cap,lines,47,1,PRE_PS)
    need(hn["descriptor"]["format"]=="BC7_UNORM" and hn["descriptor"]["width"]==hn["descriptor"]["height"]=="2048"
        and hn["descriptor"]["mips"]=="12","Captured source HN layout changed")
    payload_path=PROJECT/"Assets/EndfieldLocal/Ardelia/OriginalTextures/unity_texture_payloads.json"
    payload=one((p for p in read(payload_path)["textures"] if p["name"]=="T_actor_ardelia_hair_01_HN"),"Original HN payload missing")
    bytes_,payload_proof=source_payload(payload_path.parent,payload)
    need(payload_proof["sha256"].lower()=="28e930df8f69f23655c922309e47a4b9107b31af923ae0a5a6211c5f90c9f849"
         and not payload["sRGB"],"Original linear HN identity changed")
    mip=payload["mips"][0]
    crc=hex32(crc32c(desc_bytes(hn["descriptor"]),crc32c(bytes_[mip["offset"]:mip["offset"]+mip["bytes"]])))
    need(crc==hn["creationHash"]=="7e20b792","Original HN top-payload/descriptor CRC corroboration changed")
    samplers=nonempty_command(lines,47,"PSSetSamplers","0: handle=")
    return dict(capture=str(cap),event=47,log=proof(log),materialCB=cb,globalCB=globals_proof,
        bumpScale=bump,backFaceNormalFlip=back,nativeSampleBias=bias,
        HNResource=hn,originalHN=payload_proof,HNTopCreationCRC32C=crc,samplerBinding=samplers,
        samplerContract="t1 _SplitNormalMap, s0 s_linear_repeat_sampler, SampleBias(cb0[26].x=-1), RG only; shared BaseUV input v1. Capture exports a sampler handle, not an independent full D3D sampler descriptor.",
        CRCscope="Original creation-payload identity corroboration; captured texture pixels/mip updates and filter precision are not exported.")


def run():
    identity,source=shader(read(INDEX),PRE_PS,PRE_SHA)
    slices={name:slice_evidence(source,a-1,b-1) for name,(a,b) in RANGES.items()}
    need(slices["HN_RG_sample_and_tangent_decode"]["instructions"][0]==
         "sample_b_indexable(texture2d)(float,float,float,float) r0.xy, v1.xyxx, t1.xyzw, s0, cb0[26].x",
         "Original HN SampleBias/RG dataflow changed")
    need(slices["normal_metadata_BA"]["instructions"]==["mov o3.zw, l(0x00000000,0x00000000,0x00000000,0x3f800000)"],"Original normal metadata output changed")
    links=read(LINKS)
    link=one((p for p in links["links"] if p["shader"]=="HGRP/CharacterNPR_Hair" and p["nativeEntry"]==730),"Selected Hair PreGB native link missing")
    reflection=one((r for r in links["reflections"] if r["shader"]=="HGRP/CharacterNPR_Hair" and r["entry"]==696),"Selected reflection missing")
    need(link["parameterEntry"]==696 and link["passName"]=="PreGBuffer"
         and reflection["sha256"].lower()=="dcbcf4e1632621c1ebf05d23a4f7f76eb793ca01eb7cf391ec201f60e3b9eca6",
         "Selected Hair PreGB reflection identity changed")
    inputs=original_inputs()
    base=dict(rawNormal=[.2,.73,.13],rawTangent=[.68,.12,.31,1.],HN=[.9,.2,.3,.8],bumpScale=1.,frontFace=True,backFaceNormalFlip=0.)
    def case(name,**changes):
        result=copy.deepcopy(base);result.update(changes);result["name"]=name;return result
    cases=[
        case("flat-unit",rawNormal=[0,1,0],rawTangent=[1,0,0,1],HN=[.5,.5,.2,.8]),
        case("raw-nonunit-slope"),case("RG-same-BA-different",HN=[.9,.2,.99,.01]),
        case("back-flip-zero",frontFace=False),case("back-flip-one",frontFace=False,backFaceNormalFlip=1.),
        case("back-flip-quarter",frontFace=False,backFaceNormalFlip=.25),
        case("back-flip-three-quarter",frontFace=False,backFaceNormalFlip=.75),
        case("front-ignores-fractional-backflag",backFaceNormalFlip=.25),
        case("scale-zero",bumpScale=0.),case("scale-fraction",bumpScale=.35),
        case("scale-above-one",bumpScale=2.12),case("signed-scale",bumpScale=-.5),
        case("RG-outside-unit-disk-a",HN=[.99,.01,.3,.8]),case("RG-outside-unit-disk-b",HN=[.01,.99,.3,.8]),
        case("disk-boundary-x",HN=[0,.5,.3,.8]),case("disk-boundary-y",HN=[.5,1,.3,.8]),
        case("lower-hemisphere",rawNormal=[0,-.7,0],rawTangent=[.8,.1,.2,1],HN=[.5,.5,.2,.8]),
        case("oct-y-zero-positive-x",rawNormal=[1,0,0],rawTangent=[0,0,1,1],HN=[.5,.5,.2,.8]),
        case("oct-y-zero-negative-x",rawNormal=[-1,0,0],rawTangent=[0,0,1,1],HN=[.5,.5,.2,.8]),
        case("oct-y-zero-positive-z",rawNormal=[0,0,1],rawTangent=[1,0,0,1],HN=[.5,.5,.2,.8]),
        case("oct-y-zero-negative-z",rawNormal=[0,0,-1],rawTangent=[1,0,0,1],HN=[.5,.5,.2,.8]),
        case("negative-tangent-hand",rawNormal=[0,1,0],rawTangent=[1,0,0,-1],HN=[.75,.75,.1,.9]),
        case("nonorthogonal-interpolated-TBN",rawNormal=[.23,.7,.4],rawTangent=[.9,.41,.17,1]),
        case("larger-interpolated-lengths",rawNormal=[2.2,.7,-.3],rawTangent=[.4,1.8,.9,-1]),
        case("fractional-tangent-w",rawTangent=[.68,.12,.31,.37]),
        case("zero-tangent-w-valid-N-T-combine",rawTangent=[.68,.12,.31,0.]),
        case("negative-normal-y-slope",rawNormal=[.2,-.73,.13],rawTangent=[.68,.12,.31,-1]),
        case("near-facing-zero-negative",frontFace=False,backFaceNormalFlip=.4999),
        case("near-facing-zero-positive",frontFace=False,backFaceNormalFlip=.5001),
        case("scale-zero-back",bumpScale=0.,frontFace=False),
        case("mixed-source-oct-quadrant",rawNormal=[.05,.68,.34],rawTangent=[.86,.03,-.14,-1],HN=[.25,.1,.4,.8]),
    ]
    fixtures=[]
    for item in cases:
        for key in ("rawNormal","rawTangent","HN"):item[key]=vec(item[key])
        item["bumpScale"]=f32(item["bumpScale"]);item["backFaceNormalFlip"]=f32(item["backFaceNormalFlip"])
        regs={"v1":[.17,.63,0.,0.],"v3":[*item["rawNormal"],0.],"v4":item["rawTangent"],
            "v8":[from_bits(1 if item["frontFace"] else 0),0.,0.,0.],
            "cb0[26]":[-1.,0.,0.,0.],"cb2[0]":[0.,0.,0.,item["bumpScale"]],
            "cb2[1]":[0.,item["backFaceNormalFlip"],0.,0.]}
        machine=OriginalSlice(regs,{"t1":item["HN"]});expected={}
        for name in RANGES:
            machine.run(slices[name]["instructions"]);r=machine.registers
            if name=="HN_RG_sample_and_tangent_decode":expected["tangentNormal"]=r["r0"][:3]
            elif name=="rawTBN_combine":expected["rawCombined"]=r["r0"][:3]
            elif name=="firstNormalization_andFacing":expected.update(signedMapped=r["r0"][:3],sourceFacingFactor=r["r1"][0])
            elif name=="secondNormalization":expected["normalizedMaterial"]=r["r0"][:3]
        expected["encodedMetadata"]=machine.registers["o3"]
        expected["quantizedR10G10B10A2"]=[f32(round(v*1023)/1023) for v in expected["encodedMetadata"][:2]]+[0.,1.]
        need(all(math.isfinite(x) for value in expected.values() for x in (value if isinstance(value,list) else [value])),"Source normal fixture leaves its defined normalization domain")
        item.update(expected=expected,sourceDomainValid=True,sharedBaseUV=[.17,.63],nativeSampleBias=-1.)
        fixtures.append(item)
    need(len(fixtures)==31,"Bounded31 source-domain fixture set changed")
    need(fixtures[1]["expected"]==fixtures[2]["expected"],"HN BA leaked into the RG diffuse-normal output")
    return dict(schema="endfield-hair-pregb-normal-original-fixtures-v1",passed=True,
        scope="Ardelia selected Hair PreGB native730/ref696 original HN.RG sample/decode, raw interpolated TBN, first normalization/facing, second normalization and XZY oct/o3 BA0,1 instructions at explicit cutpoints. Includes31 defined-domain fixtures, nonunit/nonorthogonal N/T, back faces, fractional source-facing controls, bump scales, disk/hemisphere boundaries and BA nonconsumer pair. No source carrier/geometry, original texture filtering, BrowMask clip, MRT0/1/2/4, full PS or current-camera attachment is produced or proven.",
        producer=proof(Path(__file__)),pixelProgram=identity,selectedNativeEntry=730,selectedReflectionEntry=696,
        sourceProgramLinks=proof(LINKS),originalSlices=slices,originalSourceInputs=inputs,
        candidateHLSL=proof(CANDIDATE),reusedHairCore=proof(REPO/"ZMD_URP/Runtime/Shaders/EndfieldHairCore.hlsl"),
        sourceNormalCoreBoundary="Reuse Hair RG tangent decode/combine/first facing normalization only. Body/Cloth NativeNormalCoreTangent multiplies R*A and is not the selected HN.RG decode. Generic normalize(N)/normalize(T) or HN.BA spec normal must not replace it.",
        fixtureCount=len(fixtures),fixtures=fixtures,expectedDrawsPerFixture=6,totalExpectedDraws=len(fixtures)*6,
        undefinedSourceDomain="Exact backface flag .5 yields factor0 before a second rsqrt(dot0); original output is non-finite. No fake axis/normal/encoded midpoint is asserted. All31 accepted fixtures avoid that undefined domain.",
        readiness=dict(candidateGPUExecuted=False,sourceCarrierProduced=False,sourceSamplerPixelsProven=False,materialNormalAttachmentProduced=False,wholeOpaqueOutlineReady=False))


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUTPUT);args=parser.parse_args()
    report=run();args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps(dict(passed=True,fixtureCount=report["fixtureCount"],totalExpectedDraws=report["totalExpectedDraws"],output=str(args.output))))


if __name__=="__main__":main()
