#!/usr/bin/env python3
"""Independent original Hair01 radial/depth/tint fixtures; no Unity or GPU.

Source radial/gate/tint expectations execute frozen original HEX instructions.
World/source rotations are explicit labeled preview adapter controls. Tint
stays research-only; it is not required by this round's Runtime integration.
"""
from __future__ import annotations

import argparse
import json
import math
from pathlib import Path

from ardelia_captured_lighting_audit import need, proof
from ardelia_outline_normal_producer_audit import shader
from fur_instruction_oracle import f32, bits, from_bits
from outline_material_inputs_audit import INDEX, PROJECT, read
from outline_prelight_oracle import OriginalSlice, slice_evidence

OUT = PROJECT / "TestResults/ArdeliaFurSource"
OUTPUT = OUT / "forward-hair01-rim-original-fixtures.json"
AUDIT = OUT / "forward-hair01-rim-depth-source-audit.json"
PS = "3d2d6ee19fc7732f"
SHA = "b84f4d70ba795ada599a0f78ca4f60c6d1efa39f2974e293d2d694e7222e5cee"


def dot(a,b): return f32(sum(float(x)*float(y) for x,y in zip(a,b)))
def mv(m,v): return [dot(r,v) for r in m]
def mm(a,b): return [[sum(a[r][k]*b[k][c] for k in range(3)) for c in range(3)] for r in range(3)]
def unit(v):
    length=math.sqrt(sum(x*x for x in v));return [f32(x/length) for x in v]


def inverse(m):
    a,b,c=m[0];d,e,f=m[1];g,h,i=m[2]
    det=a*(e*i-f*h)-b*(d*i-f*g)+c*(d*h-e*g)
    return [[f32(x/det) for x in r] for r in [[e*i-f*h,c*h-b*i,b*f-c*e],[f*g-d*i,a*i-c*g,c*d-a*f],[d*h-e*g,b*g-a*h,a*e-b*d]]]


def run():
    audit=read(AUDIT);need(audit["passed"] and audit["sourcePS"]["source"]["sha256"]==SHA,"Frozen Hair01 source audit missing")
    identity,asm=shader(read(INDEX),PS,SHA)
    radial=slice_evidence(asm,125,129); eligibility=slice_evidence(asm,1902,1903)
    auto_gate=slice_evidence(asm,1451,1458);npr_gate=slice_evidence(asm,1933,1940)
    auto_tint=slice_evidence(asm,1466,1467)
    npr_tint=dict(firstMAD=slice_evidence(asm,1523,1523),secondMAD=slice_evidence(asm,1951,1951))
    c=[[ -1.,0.,0.],[0.,1.,0.],[0.,0.,-1.]]
    yaw=.73;tilt=.47;roll=-.31
    ry=[[math.cos(yaw),0,math.sin(yaw)],[0,1,0],[-math.sin(yaw),0,math.cos(yaw)]]
    rx=[[1,0,0],[0,math.cos(tilt),-math.sin(tilt)],[0,math.sin(tilt),math.cos(tilt)]]
    rz=[[math.cos(roll),-math.sin(roll),0],[math.sin(roll),math.cos(roll),0],[0,0,1]]
    captured=[r[:3] for r in read(OUT/"StageDepth/stage53-54-depth-asset-contract.json")["sourceToPreview"]["punctualPublisher"]["sourceToPreview"][:3]]
    maps=[("identity",[[1,0,0],[0,1,0],[0,0,1]]),("C180",c),("yaw",ry),("tilt-roll-C",mm(mm(rz,rx),c)),("captured-rigid-map",captured)]
    # Keep the adapter inversion controls well conditioned. The source's
    # literal2^-14 is still exercised exactly by the zero-delta cases; a tiny
    # XZ hidden behind a large rotated Y would mostly test unspecified DP3
    # cancellation/rounding in a new coordinate adapter rather than this kernel.
    deltas=[[.13,.25,.31],[-.18,-.4,-.12],[0.,0.,0.],[.04,.8,-.09]]
    lights=[[0.,0.,-1.],[0.,0.,1.],[1.,0.,0.],unit([.4,-.3,-.7])]
    radial_rows=[]
    for map_name,matrix in maps:
        matrix=[[f32(x) for x in r] for r in matrix];inv=inverse(matrix)
        origin=[f32(x) for x in [.023,1.47,-.003]]
        for index,(delta,light) in enumerate(zip(deltas,lights)):
            delta=[f32(x) for x in delta];delta_world=mv(matrix,delta)
            carrier=[f32(x+y) for x,y in zip(origin,delta_world)]
            # CPU adapter prefix is independent of the original source kernel.
            # Feed its reconstructed source delta to original126..130; do not
            # assume a float rigid inverse recovers the pre-rounded delta bits.
            world_delta=[f32(x-y) for x,y in zip(carrier,origin)]
            source_delta=mv(inv,world_delta)
            machine=OriginalSlice({"r7":[0.,0.,0.,0.],"r11":[*source_delta,0.],"r3":[0.]*4}).run(radial["instructions"])
            source_radial=machine.registers["r7"][:3]
            preview_radial=mv(matrix,source_radial);light_preview=mv(matrix,light)
            native_eligibility=OriginalSlice({"r7":[*source_radial,0.],"r27":[*light,0.],"r15":[0.]*4,"r14":[0.]*4}).run(eligibility["instructions"]).registers["r14"][2]
            # Current adapter must dot directions in the same preview basis;
            # finite source-to-preview matrix rounding is retained explicitly.
            mapped_eligibility=OriginalSlice({"r7":[*preview_radial,0.],"r27":[*light_preview,0.],"r15":[0.]*4,"r14":[0.]*4}).run(eligibility["instructions"]).registers["r14"][2]
            wrong=unit([world_delta[0],from_bits(0x38800000),world_delta[2]])
            wrong_eligibility=f32(min(1.,max(0.,dot(wrong,light_preview)+1.)))
            radial_rows.append(dict(name=map_name+"-delta"+str(index),sourceKind="original radial HEX with explicit preview-space prefix",
                carrierWS=carrier,paletteOriginWS=origin,worldToSourceRotation=inv,sourceToWorldRotation=matrix,lightDirectionWS=light_preview,
                reconstructedSourceDelta=source_delta,expectedSourceRadial=source_radial,expectedPreviewRadial=preview_radial,
                expectedEligibility=mapped_eligibility,sourceSpaceEligibility=native_eligibility,
                sourceToPreviewDotRounding=abs(native_eligibility-mapped_eligibility),wrongPreviewXZEligibility=wrong_eligibility,
                expectedWhiteSubstitutionDiffers=mapped_eligibility!=1.))
    z=audit["sourceDepthParameters"];depth=[]
    for fragment in (.25,.5,1.,3.,5.):
        for gap in (.05,.15,.3):
            w=f32(fragment);linear=f32(fragment+gap);raw=f32((1./linear-z[3])/z[2]);expected=[]
            for value in [w,f32(1./w)]:
                r={"r3":[raw,0.,0.,0.],"r5":[0.]*4,"r15":[0.,0.,0.,raw],"r17":[0.]*4,"v0":[0.,0.,0.,value],"cb1[2]":z}
                a=OriginalSlice(r).run(auto_gate["instructions"]).registers["r3"][0]
                n=OriginalSlice(r).run(npr_gate["instructions"]).registers["r15"][3]
                need(a==n,"Original AutoRim/NPR3 gate mismatch");expected.append(a)
            denom=f32(raw*z[2]+z[3]);decoded=f32(1./denom)
            depth.append(dict(name="w"+str(w)+"-gap"+str(gap),sampledRawDepth=raw,zBufferParams=z,fragmentPositionW=w,
                expectedLinearDepth=decoded,expectedGate=expected[0],expectedWrongReciprocalGate=expected[1],wrongReciprocalDiffers=expected[0]!=expected[1]))
    tint=[]
    for anchor,constant in [(f32(.5/.96),.5),(f32(.25/.96),.25)]:
        for offset in (-1,0,1):
            value=from_bits(bits(anchor)+offset);albedo=[value,f32(.137),f32(1.31)]
            for strength in (.8,1.,1.3):
                if constant==.5:
                    r={"r9":[*albedo,0.]};m=OriginalSlice(r).run(npr_tint["firstMAD"]["instructions"]);first=m.registers["r9"][:3]
                    m.registers.update({"cb3[0]":[0.,f32(strength),0.,0.],"r28":[0.]*4})
                    # Source has dynamic cb3[r17.w+6]. Inject that already
                    # selected record without changing any MAD operands.
                    original=npr_tint["secondMAD"]["instructions"][0].replace("cb3[r17.w + 6]","cb3[0]")
                    m.run([original]);final=m.registers["r28"][:3]
                else:
                    r={"r9":[*albedo,0.],"r16":[0.]*4,"cb1[119]":[0.,0.,f32(strength),0.]}
                    m=OriginalSlice(r).run(auto_tint["instructions"][:1]);first=m.registers["r16"][:3]
                    m.run(auto_tint["instructions"][1:]);final=m.registers["r16"][:3]
                rounded=[f32(x*f32(.96)) for x in albedo]
                old_first=[f32(x-constant) for x in rounded]
                old_final=[f32(f32(strength)*x+constant) for x in old_first]
                tint.append(dict(name=("NPR" if constant==.5 else "Auto")+"-adj"+str(offset)+"-strength"+str(strength),
                    kind="research-only tint MAD, not this Runtime round",albedo=albedo,strength=f32(strength),offset=constant,
                    expectedFirstMAD=first,expectedSecondMAD=final,legacyRoundedFirst=old_first,legacyRoundedSecond=old_final,
                    firstDifferentBits=[bits(x)!=bits(y) for x,y in zip(first,old_first)],finalDifferentBits=[bits(x)!=bits(y) for x,y in zip(final,old_final)]))
    need(len(radial_rows)==20 and len(depth)==15 and len(tint)==18,"Unexpected independent fixture inventory")
    return dict(schema="endfield-forward-hair01-rim-original-fixtures-v1",passed=True,extractor=proof(Path(__file__)),sourceAudit=proof(AUDIT),sourcePS=identity,
        scope="20 source radial+rigid-adapter cases and15 source raw-W depth-gate cases for selected opaque Ardelia Hair01 Forward220/ref46. Eighteen separately labeled tint opcode-order observations remain research-only. No runtime edit, GPU, sampler/producer/raster/actual Forward fragment acceptance.",
        originalSlices=dict(radial=radial,eligibility=eligibility,autoDepthGate=auto_gate,nprDepthGate=npr_gate,autoTint=auto_tint,nprTint=npr_tint),
        spatialContract="Use original source global XZ, not animated root-bone axes: deltaSource=worldToSourceRotation*(carrierWS-paletteOriginWS); radialSource=normalize(float3(deltaSource.x,asfloat0x38800000,deltaSource.z)); radialWS=sourceToWorldRotation*radialSource. Do not renormalize after the rigid map or substitute previewXZ/material normal/white. Matrix inversion and preview carrier/root inputs are explicit adapter cutpoints.",
        sourceEligibility="For the selected negative shadow index NPR3 light0: saturate(dot(radialWS,lightDirectionWS)+1). Shadowed light5 retains original944 visibility. No change to other families or unrelated NPR variants follows from this source.",
        radialCount=len(radial_rows),depthCount=len(depth),tintResearchCount=len(tint),radialFixtures=radial_rows,depthFixtures=depth,tintResearch=tint,
        negativeControls=dict(whiteEligibilityDifferences=sum(x["expectedWhiteSubstitutionDiffers"] for x in radial_rows),wrongReciprocalDifferences=sum(x["wrongReciprocalDiffers"] for x in depth),
            tintFirstMADCasesWithDifferentBits=sum(any(x["firstDifferentBits"]) for x in tint),tintFinalCasesWithDifferentBits=sum(any(x["finalDifferentBits"]) for x in tint)),
        runtimeGate="_NativeHairRimSource=1 only for original Ardelia Hair01/PS3d2d6ee19fc7732f, with completed owned source58 depth/map and identified palette root. Unsupported/missing scope must not silently substitute a white eligibility or generic depth.",
        gpuExecuted=False,fullFrameParity=False)


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUTPUT);args=parser.parse_args();r=run()
    args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(json.dumps(r,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps(dict(passed=True,radial=r["radialCount"],depth=r["depthCount"],tintResearch=r["tintResearchCount"],negativeControls=r["negativeControls"],output=str(args.output)),ensure_ascii=True))


if __name__=="__main__":main()
