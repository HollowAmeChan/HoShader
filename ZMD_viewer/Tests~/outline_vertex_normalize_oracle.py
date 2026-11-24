#!/usr/bin/env python3
"""Independent original VS N/T normalization fixtures; no GPU/Unity/assets.

Run the exact four HEX instructions at each source N/T cutpoint. Input vectors
are post-transform source-domain injections, never claimed captured vertices.
Projected XY normalization is separately locked as dp2/rsq/mul without a floor.
"""
from __future__ import annotations
import argparse
import hashlib
import json
import math
from pathlib import Path
import struct

from ardelia_captured_lighting_audit import need, proof
from ardelia_outline_normal_producer_audit import shader
from fur_instruction_oracle import f32, bits, from_bits
from outline_material_inputs_audit import INDEX, PROJECT, read
from outline_prelight_oracle import OriginalSlice

OUTPUT=PROJECT/'TestResults/ArdeliaFurSource/outline-vertex-normalize-original-fixtures.json'
VARIANTS=(
    ('HairMasked','f3b955247775c7bf','4f58c14b26897fb5163ce70705e0b7f3b4e6c292154d56f83ae9e66c829d1061',226,233,278),
    ('ClothMasked','1041f0408b0e4fc3','4a70988e39fc49b5cb40c4cc462b9c24e219b38d0ed28476aba5f5c3f3d8e3ec',226,233,278),
    ('ClothUnmasked','303f45d5266d0369','8d1b5244a505182b1e5e1745cb7fb53b2368af989d86e851aa5e0dddd097f090',223,230,273),
)


def evidence(asm,first,count):
    selected=[x.strip()for x in asm[first-1:first-1+count]]
    return dict(firstDisassemblyLine=first,lastDisassemblyLine=first+count-1,
                instructionSHA256=hashlib.sha256('\n'.join(selected).encode()).hexdigest(),instructions=selected)


def vectors():
    root=f32(2**-63)
    return [(name,[f32(x)for x in vector])for name,vector in (
        ('zero',[0,0,0]),('negative-zero',[-0.,0.,-0.]),
        ('tiny-x',[1e-30,0,0]),('tiny-mixed',[1e-30,-2e-30,3e-30]),
        ('tiny-normal-components',[1e-37,2e-37,-3e-37]),
        ('subnormal-dot-not-subnormal-input',[1e-20,-2e-20,0]),
        ('below-floor-length',[1e-19,0,0]),('floor-sqrt-exact',[root,0,0]),
        ('floor-sqrt-adjacent-below',[from_bits(bits(root)-1),0,0]),
        ('floor-sqrt-adjacent-above',[from_bits(bits(root)+1),0,0]),
        ('unit-x',[1,0,0]),('unit-y',[0,1,0]),('unit-negative-z',[0,0,-1]),
        ('unit-mixed',[0,.6,.8]),('nonunit-mixed',[.4,1.2,1.6]),
        ('negative-mixed',[-1,-2,-3]),('large-finite-dot',[1e18,-2e18,3e18]),
        ('tangent-like',[-.8,.3,.7]))]


def run():
    index=read(INDEX);sources=[];fixtures=[];maximum=0.
    for label,runtime,sha,nline,tline,pline in VARIANTS:
        identity,asm=shader(index,runtime,sha)
        normal,tangent,projected=evidence(asm,nline,4),evidence(asm,tline,4),evidence(asm,pline,3)
        for item in (normal,tangent):
            need([s.split(' ',1)[0]for s in item['instructions']]==['dp3','max','rsq','mul'],'Source normalize operation order changed')
            need('l(0x00800000)'in item['instructions'][1],'Source N/T FLT_MIN floor changed')
        need([s.split(' ',1)[0]for s in projected['instructions']]==['dp2','rsq','mul'],'Projected XY no-floor kernel changed')
        sources.append(dict(name=label,sourceVS=identity,normal=normal,tangent=tangent,projectedXY=projected,
            postTransformInput='Normal r1.xyw, Tangent r0.xyz; input tangent handedness r0.w is outside the float3 normalization.',
            projectedXYUsesFloor=False))
        for name,raw in vectors():
            # No denormal component input is used: D3D operation-specific FTZ
            # transport is not silently replaced by Python gradual underflow.
            need(all(x==0 or abs(x)>=from_bits(0x00800000)for x in raw),'Fixture contains denormal source component input')
            n=OriginalSlice({'r1':[raw[0],raw[1],0,raw[2]],'r2':[0,0,0,0]}).run(normal['instructions'])
            t=OriginalSlice({'r0':[*raw,-1.],'r2':[0,0,0,0]}).run(tangent['instructions'])
            nn=[n.registers['r1'][i]for i in(0,1,3)];tt=t.registers['r0'][:3]
            need(nn==tt and t.registers['r0'][3]==-1.,'Original N/T kernels or tangent-W preservation differ')
            square=sum(x*x for x in raw);denominator=max(square,from_bits(0x00800000))
            reduction=[x/math.sqrt(denominator)for x in raw]
            error=max(abs(x-y)for x,y in zip(nn,reduction));maximum=max(maximum,error)
            need(all(math.isfinite(x)for x in nn)and error<3e-7,'Independent scalar normalization reduction failed')
            fixtures.append(dict(name=label+'/'+name,sourceVariant=label,sourceVS=runtime,input=raw,
                inputUInt32=[bits(x)for x in raw],expectedNormal=nn,expectedTangent=tt,
                expectedUInt32=[bits(x)for x in nn],independentDoubleReductionMaxError=error,
                sourceTangentHandednessPreserved=True))
    return dict(schema='endfield-outline-vertex-normalize-original-fixtures-v1',passed=True,
        scope='Independent original HEX-DXBC four-instruction pre-smooth world N/T normalization slices at three selected source VSs. Post-transform inputs are injected. Projected XY source is separately dp2/rsq/mul with no floor. No captured raw-transform/skin inputs, GPU/FMA/denormal-component FTZ/actual caller/raster or frame parity.',
        fixtureProducer=proof(Path(__file__)),instructionInterpreter=proof(Path(__file__).with_name('fur_instruction_oracle.py')),
        sources=sources,inputVectorsPerSource=len(vectors()),fixtureCount=len(fixtures),fixtures=fixtures,
        sourceFloorFloat=from_bits(0x00800000),sourceFloorUInt32=0x00800000,
        inputDenormalComponentsExcluded=True,projectedXYUsesFloor=False,
        maxIndependentDoubleReductionError=maximum,
        runtimeRequiredAPI='EndfieldOutlineNativeVertexNormalize(float3) = value * rsqrt(max(dot(value,value),asfloat(0x00800000))). Use for transformed N/T before smooth selection only; do not change projected XY normalization.')


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--output',type=Path,default=OUTPUT);args=parser.parse_args()
    report=run();args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,ensure_ascii=False,indent=2,allow_nan=False)+'\n',encoding='utf-8')
    print(json.dumps({k:report[k]for k in('passed','inputVectorsPerSource','fixtureCount','projectedXYUsesFloor','maxIndependentDoubleReductionError')}))


if __name__=='__main__':main()
