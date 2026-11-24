#!/usr/bin/env python3
"""Execute the five selected non-Hair Ardelia PreGB original PS normal slices.

Source instructions, not the candidate or a reduced reimplementation, produce
the expected values. Texture RGBA is an explicit post-decode cutpoint.
"""
from __future__ import annotations
import argparse
import copy
import json
import math
from pathlib import Path

from ardelia_captured_lighting_audit import need,proof
from ardelia_pregb_other_normals_audit import OUTPUT as MANIFEST,ROUTES,from_bits
from fur_instruction_oracle import f32,from_bits as float_from_bits
from outline_material_inputs_audit import INDEX,PROJECT,read
from ardelia_outline_normal_producer_audit import shader
from outline_prelight_oracle import OriginalSlice,slice_evidence

HERE=Path(__file__).resolve().parent
REPO=HERE.parent.parent
CANDIDATE=HERE/"EndfieldSurfacePreGBNormalCandidate.hlsl"
OUTPUT=PROJECT/"TestResults/ArdeliaFurSource/surface-pregb-normal-original-fixtures.json"

def cases(mapped):
    base=dict(rawNormal=[.2,.73,.13],rawTangent=[.68,.12,.31,1.],N=[.9,.2,.3,.8],bumpScale=1.,frontFace=True,backFaceNormalFlip=0.)
    def c(name,**changes):
        result=copy.deepcopy(base);result.update(changes);result["name"]=name;return result
    rows=[c("nonunit-nonorthogonal"),c("front-ignores-backflip",backFaceNormalFlip=.25),
        c("back-flip-zero",frontFace=False),c("back-flip-one",frontFace=False,backFaceNormalFlip=1.),
        c("back-flip-quarter",frontFace=False,backFaceNormalFlip=.25),c("back-flip-three-quarter",frontFace=False,backFaceNormalFlip=.75),
        c("lower-hemisphere",rawNormal=[.2,-.73,.13]),c("x-positive-y-zero",rawNormal=[1,0,0],rawTangent=[0,1,0,1],N=[.5,.5,.3,1]),
        c("x-negative-y-zero",rawNormal=[-1,0,0],rawTangent=[0,1,0,1],N=[.5,.5,.3,1]),
        c("z-positive-y-zero",rawNormal=[0,0,1],rawTangent=[1,0,0,1],N=[.5,.5,.3,1]),
        c("z-negative-y-zero",rawNormal=[0,0,-1],rawTangent=[1,0,0,1],N=[.5,.5,.3,1]),
        c("near-zero-facing-negative",frontFace=False,backFaceNormalFlip=.4999),
        c("near-zero-facing-positive",frontFace=False,backFaceNormalFlip=.5001)]
    if mapped:
        rows.extend([c("alpha-one-BC5-control",N=[.9,.2,.3,1]),c("alpha-changes-red",N=[.9,.2,.3,.2]),
            c("B-unused-control",N=[.9,.2,.99,.8]),c("scale-zero",bumpScale=0.),c("scale-fraction",bumpScale=.54),
            c("scale-above-one",bumpScale=2.12),c("negative-scale",bumpScale=-.5),
            c("disk-boundary",N=[0,.5,.3,1]),c("outside-disk",N=[.99,.01,.3,1]),
            c("negative-tangent-hand",rawTangent=[.68,.12,.31,-1]),c("fractional-tangent-hand",rawTangent=[.68,.12,.31,.37]),
            c("zero-tangent-hand",rawTangent=[.68,.12,.31,0.])])
    else:
        rows.extend([c("no-tangent-input",rawTangent=[0,0,0,0]),c("no-map-consumer-control",N=[.01,.99,.25,.03],bumpScale=7.)])
    return rows

def run():
    manifest=read(MANIFEST);need(manifest["passed"],"Source mode manifest failed")
    reports=[];fixtures=[]
    for ps,route in ROUTES.items():
        identity,asm=shader(read(INDEX),ps,route["sha"]);mapped=route["mode"]==3
        slices={k:slice_evidence(asm,a-1,b-1) for k,(a,b) in route["ranges"].items()}
        # Exclude alpha clip (a separate already frozen source qualification).
        # Cutout variant contains unrelated motion instructions71..86 that do
        # not feed normal r0.xyz; those are not replaced by made-up geometry.
        reports.append(dict(sourcePS=identity,normalMode=route["mode"],metadataABits="0x"+route["metadata"],sourceSlices=slices))
        for item in cases(mapped):
            item["name"]=route["name"]+"/"+item["name"]
            for key in ("rawNormal","rawTangent","N"):item[key]=list(map(f32,item[key]))
            item["bumpScale"]=f32(item["bumpScale"]);item["backFaceNormalFlip"]=f32(item["backFaceNormalFlip"])
            mb,gb=route["materialCB"],route["globalCB"]
            regs={"v1":[.17,.63,0,0],"v3":[*item["rawNormal"],0],"v4":item["rawTangent"],
                route["frontFaceRegister"].split(".")[0]:[float_from_bits(1 if item["frontFace"] else 0),0,0,0],
                f"cb{mb}[0]":[0,0,0,item["bumpScale"]],f"cb{mb}[1]":[0,item["backFaceNormalFlip"],0,0],f"cb{gb}[26]":[-1,0,0,0]}
            machine=OriginalSlice(regs,{"t1":item["N"]});expected={}
            if mapped:
                if "rawBitangent" in slices:machine.run(slices["rawBitangent"]["instructions"])
                decode=slices["sampleAndDecodeAndCombine"]["instructions"]
                if ps=="f3926abc95fa801a":
                    machine.run(decode[:9]);expected["tangentNormal"]=machine.registers["r0"][:3];machine.run(decode[9:])
                else:
                    machine.run(decode);expected["tangentNormal"]=[machine.registers["r1"][2],machine.registers["r1"][3],machine.registers["r0"][3]]
                expected["rawCombined"]=machine.registers["r0"][:3]
            machine.run(slices["firstNormalizeAndFacing"]["instructions"])
            expected["signedMapped"]=machine.registers["r0"][:3]
            expected["sourceFacingFactor"]=machine.registers["r1"][0] if ps=="f3926abc95fa801a" else machine.registers["r0"][3]
            machine.run(slices["secondNormalize"]["instructions"])
            expected["normalizedMaterial"]=machine.registers["r1" if ps in ("78015be8a27acd24","69107d3c6860ba9a") else "r0"][:3]
            machine.run(slices["XZYOct"]["instructions"]);machine.run(slices["metadataBA"]["instructions"])
            expected["encodedMetadata"]=machine.registers["o3"]
            expected["quantizedR10G10B10A2"]=[f32(round(v*1023)/1023) for v in expected["encodedMetadata"][:3]]+[f32(round(expected["encodedMetadata"][3]*3)/3)]
            need(all(math.isfinite(x) for v in expected.values() for x in (v if isinstance(v,list) else [v])),"Fixture left defined original source domain")
            item.update(normalMode=route["mode"],metadataA=from_bits(route["metadata"]),metadataABits="0x"+route["metadata"],
                sourcePixelSHA256=identity["source"]["sha256"],expected=expected,sourceDomainValid=True,sharedBaseUV=[.17,.63],nativeSampleBias=-1.,expectedDraws=6 if mapped else 4)
            fixtures.append(item)
    need(len(fixtures)==105,"The bounded105 fixture set changed")
    return dict(schema="endfield-surface-pregb-normal-original-fixtures-v1",passed=True,
        scope="Selected Ardelia Eye/Face geometric and Body/Cloth R*A source instruction arithmetic at injected raw interpolated N/T and already-decoded RGBA cutpoints. No Hair730 repetition, actual source texture filtering, clip, geometry or normal attachment proof.",
        producer=proof(Path(__file__)),sourceModeManifest=proof(MANIFEST),candidateHLSL=proof(CANDIDATE),reusedNativeNormalCore=proof(REPO/"ZMD_URP/Runtime/Shaders/EndfieldNativeNormalCore.hlsl"),
        originalRoutes=reports,fixtureCount=len(fixtures),totalExpectedDraws=sum(f["expectedDraws"] for f in fixtures),fixtures=fixtures,
        readiness=dict(candidateGPUExecuted=False,sourceSamplerPixelsProven=False,materialNormalAttachmentProduced=False,wholeFrameValidated=False),
        undefinedDomain="Zero geometric N, zero raw mapped combination or backface flip exactly.5 before the second normalization can be undefined in source. No invented fallback is asserted.")

def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUTPUT);args=parser.parse_args()
    report=run();args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(json.dumps(report,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps(dict(passed=True,fixtureCount=report["fixtureCount"],totalExpectedDraws=report["totalExpectedDraws"],report=str(args.output))))

if __name__=="__main__":main()
