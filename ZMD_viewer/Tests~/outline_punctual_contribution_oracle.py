#!/usr/bin/env python3
"""Original Ake Default0/Ramp1 raw contributions plus final alpha/color MAD.

Expected values execute hash-locked selected original instruction strings.
Light geometry, shadow visibility, material energy colors and previous color
are injected arithmetic cutpoints. No Unity/GPU, cluster/atlas/material sampler
or complete native Outline dispatcher is executed by this producer.
"""
from __future__ import annotations

import argparse
import itertools
import json
import math
from pathlib import Path

from ardelia_captured_lighting_audit import need,proof
from fur_instruction_oracle import f32,from_bits,sat
from outline_lighting_kernels_oracle import BoundLightSlice
from outline_material_inputs_audit import ACTORS,INDEX,program,read
from outline_prelight_oracle import slice_evidence

REPO=Path(__file__).resolve().parents[2]
HERE=Path(__file__).resolve().parent
OUTPUT=REPO/"Tests~/ZMD_viewer/UnityProject/TestResults/AkekuriFurNative/outline-punctual-contribution-original-fixtures.json"
CANDIDATE=HERE/"EndfieldOutlinePunctualContributionCandidate.hlsl"
RANGES={"defaultLimitScale":(775,776),"defaultAdjustedColorAndMaterial":(1106,1121),
        "rampGateAndShadowMaterial":(1148,1151),"rampDiffuseMaterialMask":(1155,1155),
        "rampRawLightColor":(1157,1157),"rawContribution":(1159,1162),"finalAlphaColorMAD":(1163,1163)}


def vec(v):return [f32(x) for x in v]


def run():
    identity,source=program(read(INDEX),ACTORS[0]["ps"],ACTORS[0]["psSHA"])
    slices={name:slice_evidence(source,a-1,b-1) for name,(a,b) in RANGES.items()}
    need(slices["finalAlphaColorMAD"]["instructions"]==["mad r14.xyz, r10.xyzx, r5.wwww, r14.xyzx"],
         "Original final contribution alpha/color MAD changed")
    fixtures=[]
    for number,(kind,alpha,no_l,energy) in enumerate(itertools.product((0,1),(0.,.37,.644,.79,1.),(-.7,.12,.91),(0,1))):
        attenuation=f32((.001,.27,1.7)[number%3]);shadow=f32((0.,.35,1.)[(number//2)%3]);cast=f32((0.,.41,1.)[(number//3)%3])
        alpha,no_l=f32(alpha),f32(no_l)
        npr=vec((.61,1.3,0.,0.) if energy else (.17,.43,0.,0.))
        color=vec((1.41,.27,2.11) if energy else (.41,1.2,.08))
        main=vec((1.1,.03,.71) if energy else (.17,.31,.07))
        diffuse=vec((.93,1.71,.82) if energy else (.13,.63,.23))
        native_shadow=vec((.47,.05,.29) if energy else (.09,.21,.17))
        prior=vec((.021,.003,.0107) if energy else (.017,.041,.009))
        registers={"cb3[r10.y + 6]":[*color,0.],"cb3[r17.y + 6]":npr,
            "r3":[0.,0.,0.,cast],"r5":[0.,0.,0.,alpha],"r6":[native_shadow[0],0.,native_shadow[1],native_shadow[2]],
            "r9":[*diffuse,0.],"r10":[attenuation,0.,no_l,0.],"r13":[*main,0.],"r14":[*prior,shadow],
            "r15":[0.,from_bits(0xffffffff),0.,f32(sat(no_l))]}
        machine=BoundLightSlice(registers)
        if kind==0:
            machine.run(slices["defaultLimitScale"]["instructions"])
            machine.run(slices["defaultAdjustedColorAndMaterial"]["instructions"])
        else:
            machine.run(slices["rampGateAndShadowMaterial"]["instructions"])
            machine.run(slices["rampDiffuseMaterialMask"]["instructions"])
            machine.run(slices["rampRawLightColor"]["instructions"])
        adjusted=machine.registers["r19"][:3]
        gate=machine.registers["r15"][3]
        machine.run(slices["rawContribution"]["instructions"])
        contribution=machine.registers["r10"][:3]
        material_mix=machine.registers["r15"][1:4]
        machine.run(slices["finalAlphaColorMAD"]["instructions"])
        accumulated=machine.registers["r14"][:3]
        rounded=[f32(f32(c*alpha)+p) for c,p in zip(contribution,prior)]
        need(all(math.isfinite(v) for value in (adjusted,contribution,material_mix,accumulated,rounded) for v in value),
             "Source contribution input is incomplete/non-finite")
        fixtures.append(dict(name=f"{'Default0' if kind==0 else 'Ramp1'}-{number}-alpha{alpha}",nprType=kind,
            lightColor=color,attenuation=attenuation,visibility=shadow,castShadow=cast,npr=npr,rawNormalLight=no_l,
            resolvedMainDiffuse=main,nativeDiffuse=diffuse,nativeShadow=native_shadow,alphaFactor=alpha,priorColor=prior,
            expectedAdjustedColor=adjusted,expectedGate=gate,expectedMaterialMix=material_mix,
            expectedContribution=contribution,expectedAccumulated=accumulated,expectedRoundedMultiplyThenAdd=rounded,
            separateRoundVsSourceMADError=max(abs(a-b) for a,b in zip(rounded,accumulated))))
    differing=[f for f in fixtures if f["separateRoundVsSourceMADError"]>0]
    need(len(differing)>0,"Fractional alpha/nonzero previous color controls did not expose separate-rounding differences")
    return dict(schema="endfield-outline-punctual-contribution-original-fixtures-v1",passed=True,
        scope="Selected Akekuri native523/ref453 Default0/Ramp1 source instructions for complete raw light/material contribution and final1163 MAD. Injected geometry/visibility/material/previous-color arithmetic cutpoints; includes fraction alpha and nonzero previous color. Tests minimal caller plan: existing Runtime lowlevel Default/Ramp premultiply=1 returns raw contribution; apply alpha and accumulation once with MAD. No original cluster/light/atlas/texture producer, full dispatcher, Unity/GPU/FMA precision or final frame claim.",
        producer=proof(Path(__file__)),pixelProgram=identity,candidateHLSL=proof(CANDIDATE),originalSlices=slices,
        productionLowLevel=proof(REPO/"ZMD_URP/Runtime/Shaders/EndfieldPunctualDiffuse.hlsl"),
        fixtureCount=len(fixtures),fixtures=fixtures,expectedOutputsPerFixture=5,totalExpectedDraws=len(fixtures)*5,
        CPUSeparateRoundingDifferenceCount=len(differing),maxCPUSeparateRoundingDifference=max(f["separateRoundVsSourceMADError"] for f in fixtures),
        readiness=dict(candidateGPUExecuted=False,productionCallerEdited=False,wholeOutlineReady=False))


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUTPUT);args=parser.parse_args()
    report=run();args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps({key:report[key] for key in ("passed","fixtureCount","totalExpectedDraws","CPUSeparateRoundingDifferenceCount","maxCPUSeparateRoundingDifference")}|{"output":str(args.output)}))


if __name__=="__main__":main()
