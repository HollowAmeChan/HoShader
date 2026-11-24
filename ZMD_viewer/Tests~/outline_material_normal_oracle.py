#!/usr/bin/env python3
"""Original Ardelia94 PS reprojection/ftou/one RG Load/oct expected fixtures.

Expected values execute hash-locked source instructions; supplied encoded RGBA
is an explicit texture cutpoint, not recovered GBuffer pixels. No GPU/Unity.
"""
from pathlib import Path
import argparse
import copy
import json
import math
import struct

from ardelia_captured_lighting_audit import need,one,proof
from ardelia_outline_normal_producer_audit import constant_window
from fur_instruction_oracle import bits,f32,from_bits,split_arguments
from outline_material_inputs_audit import CAPTURES,INDEX,PROJECT,program,read
from outline_prelight_oracle import OriginalSlice,slice_evidence

ROOT=Path(__file__).resolve().parents[2]
OUT=PROJECT/'TestResults/ArdeliaFurSource/OutlineNormalInputs/outline-normal-original-fixtures.json'
SPEC=PROJECT/'TestResults/ArdeliaFurSource/D3D11_3_FunctionalSpec.htm'


class FetchSlice(OriginalSlice):
    def __init__(self,registers,payload,dimensions):
        super().__init__(registers);self.payload=payload;self.dimensions=dimensions;self.loads=[]
    def run(self,instructions):
        for line in instructions:
            op,_,body=line.partition(' ');args=split_arguments(body)
            if op=='ftou':
                # D3D11.3 §22.13.4: clamp unsigned range, truncate, NaN0.
                values=self.read(args[1]);converted=[]
                for v in values:
                    u=0 if math.isnan(v) or v<0 else 0xffffffff if v>=0xffffffff else int(v)
                    converted.append(from_bits(u))
                self.write(args[0],converted)
            elif op.startswith('ld_indexable'):
                destination,coordinates,resource=args
                coord=[bits(v) for v in self.read(coordinates)[:3]]
                inbounds=coord[0]<self.dimensions[0] and coord[1]<self.dimensions[1] and coord[2]==0
                rgba=self.payload if inbounds else [0.,0.,0.,0.]
                _,_,swizzle=resource.partition('.')
                self.write(destination,[rgba['xyzw'.index(c)] for c in swizzle])
                self.loads.append({'pixel':coord[:2],'mip':coord[2],'inBounds':inbounds,'returnedRGBA':rgba})
            else:super().run([line])
        return self


def columns_to_rows(columns):return [columns[c][r] for r in range(4) for c in range(4)]


def run():
    ps,asm=program(read(INDEX),'75576a00d3d97fdf','ba531aa9a0bfb47310fa1a1ab793d6aa0381fdf39da7cbcc666cecca91739cbf')
    stages={name:slice_evidence(asm,a-1,b-1) for name,a,b in [
        ('carrierProjection',108,111),('jitterUvAndPixelFloat',112,117),('unsignedPixel',118,119),
        ('oneRGLoad',120,120),('XZYDecode',121,132)]}
    need(stages['oneRGLoad']['instructions']==['ld_indexable(texture2d)(float,float,float,float) r8.zw, r9.xyzz, t13.zwxy'],
         'Original RG Load/swizzle changed')
    capture=one(CAPTURES.glob('FrameAnalysis-2026-11-16-025956-*'),'Unique Ardelia capture2 required')
    lines=(capture/'log.txt').read_text(encoding='utf-8-sig').splitlines()
    transform,tp=constant_window(capture,lines,94,0,'75576a00d3d97fdf')
    globals_,gp=constant_window(capture,lines,94,1,'75576a00d3d97fdf')
    original_columns=[list(struct.unpack_from('<4f',transform,(32+c)*16)) for c in range(4)]
    source_screen=list(struct.unpack_from('<4f',globals_));source_jitter=list(struct.unpack_from('<4f',globals_,19*16))[2:]
    identity=[[1.,0,0,0],[0,1.,0,0],[0,0,1.,0],[0,0,0,1.]]
    varied_rows=[[1.3,.12,.025,-.13],[.04,-.9,.05,.1],[0,0,1,0],[.04,-.02,.3,1.2]]
    varied=[[f32(varied_rows[r][c]) for r in range(4)] for c in range(4)]
    cases=[]
    def case(name,carrier,columns=identity,screen=(16.,8.,.0625,.125),jitter=(0.,0.),rgba=(194/1023,481/1023,0.,2/3)):
        cases.append({'name':name,'carrier':[f32(v) for v in carrier],
            'matrixRowMajor':[f32(v) for v in columns_to_rows(columns)],'screen':[f32(v) for v in screen],
            'jitter':[f32(v) for v in jitter],'encodedRGBA':[f32(v) for v in rgba]})
    for i,(x,y) in enumerate([(0,0),(.31,.27),(-.63,.45),(.9,-.7),(-.9,-.9)]):
        # Explicit PS carrier cutpoints in front of this projection, not
        # claimed captured post-VS positions or absolute-instance coordinates.
        case('source-matrix-capture-jitter-'+str(i),[x,.3+y,-3.5],original_columns,source_screen,source_jitter)
        case('source-matrix-current-noTAA-'+str(i),[x,.3+y,-3.5],original_columns,source_screen)
    for name,carrier in [('center',[0,0,.3]),('top-left-center',[-.9375,.875,.2]),
        ('bottom-right-center',[.9375,-.875,.4]),('positive-frac-trunc',[.119,.277,.6]),
        ('left-edge-exact',[-1.,0,.2]),('right-edge-OOB',[1.,0,.2]),('top-edge-exact',[0,1.,.2]),
        ('bottom-edge-OOB',[0,-1.,.2]),('negative-u-ftou-clamps-zero',[-1.3,.25,.2]),
        ('negative-v-ftou-clamps-zero',[.25,1.4,.2]),('positive-u-Load-OOB',[1.4,.2,.3])]:case(name,carrier)
    case('synthetic-nonzero-jitter',[.2,-.4,.7],jitter=(.03125,-.0625))
    case('signed-XZY-negative-y-fold',[.1,.2,.3],rgba=(.93,.77,.125,.33333334))
    case('same-RG-BA-does-not-matter',[.1,.2,.3],rgba=(.93,.77,.99,1.))
    case('R10-flat-nearest-512',[.1,.2,.3],rgba=(512/1023,512/1023,0.,1.))
    case('XZY-positive-X-axis',[.1,.2,.3],rgba=(1.,.5,.17,.7))
    case('XZY-negative-Z-axis',[.1,.2,.3],rgba=(.5,0.,.2,0.))
    for i,carrier in enumerate([[.1,.2,.3],[-.1,.2,1.3],[.43,-.2,.9]]):case('nonunit-W-order-'+str(i),carrier,varied,jitter=(.0013,-.0004))
    for name,carrier in [('spatial-pixel-a',[-.63,.45,.2]),('spatial-pixel-b',[.72,-.61,.2]),('spatial-pixel-center',[0,0,.2])]:
        case(name,carrier);cases[-1]['spatialTexture']=True
    fixtures=[]
    for item in cases:
        columns=[[item['matrixRowMajor'][r*4+c] for r in range(4)] for c in range(4)]
        regs={'v2':[*(item['carrier']),0.], 'cb1[0]':item['screen'],'cb1[19]':[0.,0.,*item['jitter']]}
        regs.update({'cb0['+str(32+c)+']':col for c,col in enumerate(columns)})
        oracle=FetchSlice(regs,item['encodedRGBA'],item['screen'][:2])
        oracle.run(stages['carrierProjection']['instructions']);clip=oracle.registers['r9'][:3].copy()
        oracle.run(stages['jitterUvAndPixelFloat']['instructions']);pixel_float=oracle.registers['r8'][2:4].copy()
        uv=[oracle.registers['r9'][0],oracle.registers['r9'][2]]
        oracle.run(stages['unsignedPixel']['instructions']);pixel=[bits(v) for v in oracle.registers['r9'][:2]]
        if item.get('spatialTexture'):
            # Full authored16x8 image generated by the later GPU helper. Expected
            # source texel is selected by original ftou, not candidate HLSL.
            oracle.payload=[f32((17*pixel[0]+19)/1023),f32((41*pixel[1]+7)/1023),f32(.91),f32(1/3)]
            item['encodedRGBA']=oracle.payload.copy()
        oracle.run(stages['oneRGLoad']['instructions']);oracle.run(stages['XZYDecode']['instructions'])
        need(len(oracle.loads)==1,'Original source normal Load count changed')
        normal=oracle.registers['r10'][:3]
        adapter_valid=clip[2]>0 and all(0<=u<1 for u in uv) and all(0<=v<item['screen'][i] for i,v in enumerate(pixel_float))
        need(all(math.isfinite(x) for x in normal+clip+uv+pixel_float),'Fixture leaves finite original arithmetic domain')
        fixtures.append({**item,'expectedClipXYW':clip,'expectedUV':uv,'expectedPixelFloat':pixel_float,
            'expectedSourceUintPixel':pixel,'expectedSourceLoadInBounds':oracle.loads[0]['inBounds'],
            'expectedSourceReturnedRGBA':oracle.loads[0]['returnedRGBA'],'expectedSourceNormal':normal,
            'expectedAdapterCoordinatesValid':adapter_valid,
            'expectedAdapterUintPixel':pixel if adapter_valid else [0,0]})
    # These have no valid visible-carrier source domain. They test only the
    # additional current-viewer guard, without fabricating original PS output.
    guards=[{'name':'zero-W','carrier':[0,0,0],'matrixRowMajor':[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,0]},
            {'name':'behind-camera-W','carrier':[0,0,0],'matrixRowMajor':[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,-1]}]
    for guard in guards:guard.update(screen=[16,8,.0625,.125],jitter=[0,0],expectedAdapterCoordinatesValid=False)
    return {'schema':'endfield-outline-material-normal-original-fixtures-v1','passed':True,'GPUExecuted':False,
        'scope':'Original94 bounded PS arithmetic/ftou/one injected RG Load/XZY decode oracle. No source normal pixels, current-camera producer matrix transport, GPU instruction equivalence or frame parity.',
        'extractor':proof(Path(__file__)),'sourceProgram':ps,'sourceStages':stages,'transformCB':tp,'globalsCB':gp,
        'originalScreen':source_screen,'originalJitterZW':source_jitter,'spec':proof(SPEC),
        'sourceFtouContract':'D3D11.3 section22.13.4: clamp input to[0,UINT_MAX], truncate toward0, NaN0. Negative projected pixels therefore select edge0; above upper texture extent ld returns0 for defined RGBA channels per section22.4.1.',
        'adapterBoundary':'The candidate deliberately rejects negative UV, UV>=1, unknown coverage0 and invalid/behind W before texture access. This differs from source ftou edge0/OOBzero behavior and is an explicit current actor-only safety boundary, never a claim the original PS had these guards.',
        'normalSpace':'Decoded attachment normal is previewWS. Do not rotate SourceToPreview again; source fixtures themselves use sourceWS inputs only to execute original arithmetic.',
        'carrierOriginBoundary':'Captured cb0[32..35] has zero translation. Fixtures supply explicit visible PS-v2 cutpoints; they do not infer absolute world origin or captured post-VS positions from instance translation. Current owned producer/consumer consistently use previewWS and their own actual P*V.',
        'fixtures':fixtures,'guardFixtures':guards,'fixtureCount':len(fixtures),'guardCount':len(guards)}


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--output',type=Path,default=OUT);args=parser.parse_args()
    result=run();args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(json.dumps(result,indent=2,allow_nan=False)+'\n',encoding='utf-8')
    print(json.dumps({'passed':True,'fixtures':result['fixtureCount'],'guards':result['guardCount'],'GPUExecuted':False,'output':str(args.output)}))


if __name__=='__main__':main()
