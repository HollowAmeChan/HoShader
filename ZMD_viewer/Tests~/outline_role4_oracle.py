#!/usr/bin/env python3
"""Ake Outline Role4 original-DXBC bias, projection and comparison-tap oracle.

The four hardware comparisons are intercepted. Expected tap coordinates come
from the exact original instruction slices, not the HLSL candidate. Their
actual D16 comparison values are supplied by the separate serial GPU helper.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
from pathlib import Path
import re
import struct

from fur_instruction_oracle import disassemble, f32
from fur_role_tent_oracle import RoleMachine, row_fixture
from outline_material_inputs_audit import ACTORS, CAPTURES, INDEX, LINKS, PROJECT, cbuffer, need, one, program, proof, read, resource, sampler

SHA = 'a89f16c20162ba015417fc0f9902de454d7366bc04b09b7370d2a9f9ecd048d5'
RUNTIME = '5c9fcb65273d35f5'
OUTPUT = PROJECT/'TestResults/AkekuriFurNative/outline-role4-original-fixtures.json'


def selected_slice(lines, first, last):
    original = [line.strip() for line in lines[first-1:last]]
    rewritten = [re.sub(r'cb5\[r(?:2\.x|5\.w) \+ (\d+)\]', lambda m: 'cb5['+m[1]+']', line) for line in original]
    rewritten = [line for line in rewritten if not line.startswith('ishl r5.w,')]
    return {'firstDisassemblyLine':first,'lastDisassemblyLine':last,
            'originalInstructionSHA256':hashlib.sha256('\n'.join(original).encode()).hexdigest(),
            'originalInstructions':original,'instructions':rewritten,
            'specialization':'Dynamic cb5 role references specialize to independently captured role0; only the integer matrix-index shift is removed. Float bias/projection/kernel instructions retain exact hex immediates and order.'}


def evaluate(fixture, bias, kernel, strength):
    item=dict(fixture)
    role_enabled=item.setdefault('roleEnabled',True)
    registers={'r2':[0,*item['positionWS']],'r5':[*item['normalWS'],0],
               'cb5[188]':[*item['bias'],0,0],'cb5[203]':[*item['lightRay'],0],
               'cb5[218]':item['tile'],'cb5[233]':item['atlasInfo'],'cb5[34]':[item['strength'],0,0,0]}
    for column in range(4):registers['cb5['+str(128+column)+']']=item['worldToShadowColumns'][column*4:column*4+4]
    state=RoleMachine(registers).run(bias['instructions'])
    coord=state.registers['r13'][:3];depth=state.registers['r3'][3]
    item['shadowCoord']=coord;item['compareDepth']=depth
    item['domainValid']=role_enabled and 0<coord[0]<1 and 0<coord[1]<1 and depth<1
    item['taps']=[]
    if item['domainValid']:
        result=RoleMachine(state.registers).run(kernel['instructions'])
        need(len(result.samples)==4,'Original Outline kernel no longer has four comparisons.')
        for index,tap in enumerate(result.samples):
            basis=RoleMachine(state.registers,basis=index).run(kernel['instructions'])
            weight=basis.registers['r2'][0]
            need(weight==.25,'Original four-tap basis weight differs.')
            item['taps'].append(dict(tap,weight=weight))
        raw=result.registers['r2'][0]
    else:raw=1.0
    item['expectedRawDiagnostic']=raw
    strengthened=RoleMachine({'r2':[raw,0,0,0],'cb5[34]':[item['strength'],0,0,0]}).run(strength['instructions'])
    item['expectedStrengthenedDiagnostic']=strengthened.registers['r2'][0]
    return item


def run(capture_root):
    source,hex_lines=program(read(INDEX),RUNTIME,SHA)
    bias=selected_slice(hex_lines,351,363);kernel=selected_slice(hex_lines,371,381);strength=selected_slice(hex_lines,613,614)
    need(bias['originalInstructions'][0]=='dp3 r3.w, r5.xyzx, cb5[r2.x + 203].xyzx'
         and bias['originalInstructions'][-1]=='max r3.w, r13.z, l(0x3c23d70a)','Original source bias cutpoints changed.')
    need(sum(line.startswith('sample_c_lz') for line in kernel['instructions'])==4
         and kernel['instructions'][-1]=='mul r2.x, r2.x, l(0x3e800000)','Original source comparison/average cutpoints changed.')
    need(strength['instructions']==['add r2.x, r2.x, l(0xbf800000)','mad r2.x, cb5[34].x, r2.x, l(0x3f800000)'],'Original source strength order changed.')
    links=read(LINKS)
    link=one((x for x in links['links'] if x['shader']=='HGRP/CharacterNPR_Hair' and x['nativeEntry']==523),'Exact native523 link missing.')
    need(link['passName']=='CharacterOutline' and link['parameterEntry']==453 and any(d['sha256'].lower()==SHA for d in link['dxbc']),'Exact Outline source/reflection association changed.')
    reflection=one((x for x in links['reflections'] if x['shader']=='HGRP/CharacterNPR_Hair' and x['entry']==453),'Original reflection453 missing.')
    comparison=one((x for s in reflection['descriptorSets'] for x in s['bindings'] if x['name']=='s_linear_clamp_compare_sampler'),'Original comparison sampler missing.')
    need(comparison['packedInfo']==65877,'Selected source comparison sampler metadata changed.')
    capture=one(capture_root.glob('FrameAnalysis-2026-11-16-031607-*'),'Unique actual Akekuri capture2 required.')
    lines=(capture/'log.txt').read_text(encoding='utf-8-sig').splitlines()
    instance,instance_proof=cbuffer(capture,lines,'PS',100,2,(130816,65536,'1ee5a2106c663ca0953b529b783af31c8cace404c3a551ba4566eb321314d128'))
    shadow,shadow_proof=cbuffer(capture,lines,'PS',100,5,(151040,6400,'461c11656e081a4ea24c99c20cb32ebd40966487a1f66c811fcd14e3af81fffe'))
    row=lambda index:list(struct.unpack_from('<4f',shadow,index*16))
    owner=struct.unpack_from('<I',instance,5*16+8)[0];selector=math.log2(owner)-8;selected=int(selector)
    need(owner==258 and selected==0 and 0<=selector<row(234)[2] and row(234)[2]==5,'Selected source role owner/count changed.')
    binding=resource(capture,lines,100,'PS',5,RUNTIME)
    need(binding['resourceHash']=='14555788' and binding['descriptor']['format']=='R16_TYPELESS'
         and [int(binding['descriptor'][k]) for k in ('width','height','mips')]==[4096,2048,1]
         and row(233)==[1/4096,1/2048,4096,2048],'Original role atlas dimensions/reciprocals changed.')
    identity=[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]
    fixtures=[]
    for x in (-.375,0,.375):
        for y in (-.375,0,.375):fixtures.append(row_fixture('fraction-'+str(x)+'-'+str(y),[(23+x)/64,(13+y)/32,.4],[0,1,0],identity))
    for name,position in [('outside-x0',[0,.5,.5]),('outside-x1',[1,.5,.5]),('outside-y0',[.5,0,.5]),
                          ('outside-y1',[.5,1,.5]),('outside-z1',[.5,.5,1]),('depth-clamp',[.5,.5,-.5]),('depth-near',[.5,.5,.01])]:
        fixtures.append(row_fixture(name,position,[0,1,0],identity))
    fixtures.append(row_fixture('nonidentity-tile',[.35,.65,.4],[0,1,0],identity,(.125,.125,.5,.5),strength=.4))
    fixtures.append(row_fixture('tile-edge-no-extra-clamp',[.0001,.0001,.4],[0,1,0],identity,(.125,.125,.5,.5),strength=.7))
    for name,normal,light in [('slope-bias',[.6,0,.8],[0,.6,.8]),('negative-dot-clamp',[0,-1,0],[0,1,0]),
                             ('upper-dot-clamp',[0,1,0],[0,1,0]),('raw-cutpoint-no-extra-normalize',[.3,0,.4],[0,.6,.8])]:
        fixtures.append(row_fixture(name,[.4,.5,.6],normal,identity,bias=(.02,.04),light=light,strength=.7))
    no_divide=identity.copy();no_divide[3]=.7;no_divide[7]=-.2;no_divide[15]=2
    fixtures.append(row_fixture('orthographic-shadow-no-perspective-divide',[.4,.5,.6],[0,1,0],no_divide))
    for value in (0,1.3):fixtures.append(row_fixture('strength-'+str(value),[.41,.52,.3],[0,1,0],identity,strength=value))
    for value in (1,.4):
        f=row_fixture('invalid-role-'+str(value),[.4,.5,.6],[0,1,0],identity,strength=value);f['roleEnabled']=False;fixtures.append(f)
    for index,position in enumerate(([-300,300,-300],[-300,301,-300],[-299.7,300.3,-300.2])):
        fixtures.append(row_fixture('capture-role0-'+str(index),position,[0,1,0],sum((row(n) for n in range(128,132)),[]),
                                    row(218),(int(row(233)[2]),int(row(233)[3])),row(188)[:2],row(203)[:3],row(34)[0]))
    fixtures=[evaluate(f,bias,kernel,strength) for f in fixtures]
    return {'schema':'endfield-outline-role4-original-taps-v1','passed':True,'GPUExecuted':False,
            'sourcePS':SHA,'sourceProgram':source,'nativeEntry':523,'reflectionEntry':453,'literalEncoding':'Exact hex float32 immediates',
            'sourceSlices':{'biasProjection':bias,'fourComparisons':kernel,'roleStrength':strength},
            'sourceSelection':{k:v for k,v in link.items() if k!='dxbc'},'sourceComparisonSampler':comparison,
            'capturedSourceData':{'capture':str(capture),'event':100,'log':proof(capture/'log.txt'),
                                  'physicalPSCB2':instance_proof,'physicalPSCB5':shadow_proof,'ownerWord':owner,'selectorMathLog2Minus8':selector,
                                  'selectedRole':selected,'roleCount':row(234)[2],'roleMatrixColumns':[row(n) for n in range(128,132)],
                                  'biasRow188':row(188),'lightRayRow203':row(203),'tileRow218':row(218),'atlasInfoRow233':row(233),
                                  'strengthRow34':row(34),'atlasBinding':binding,'samplerS2':sampler(lines,100,'PS',2)},
            'fixtures':fixtures,'fixtureCount':len(fixtures),
            'scope':'Ake transparent Outline only. Original role0 float instructions with intercepted comparisons. The separate GPU helper samples expected original tap UV/depth on its same synthetic physical D16 texture; no CPU PCF approximation. Bias input geometric normal is the upstream PS normalize(v3.xyz) cutpoint, not Outline smooth/raster or palette-radial main normal. A deliberately nonunit cutpoint is a synthetic no-extra-normalization control, not an actual captured-normal claim.',
            'boundaries':['CarrierAbsWS/current geometric normal must come from an independently verified live geometry adapter; source positions here are test vectors.',
                          'Captured ShadowData and atlas descriptor identify source inputs, not captured atlas pixel values; atlas sampling is tested on a synthetic D16 resource.',
                          'Source owner258/range/role0 is verified offline; the candidate receives an explicit already-validated role-enabled gate, not a new owner-index producer.',
                          'Raw4 has no strength. Exact source613/614 applies directional strength once later; CP1.z modifies sceneR only. No FurRole9/Gather16, Ardelia opaque RG, main or punctual pipeline parity claim.']}


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--capture-root',type=Path,default=CAPTURES)
    parser.add_argument('--output',type=Path,default=OUTPUT)
    args=parser.parse_args();result=run(args.capture_root)
    args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(result,indent=2,ensure_ascii=False,allow_nan=False)+'\n',encoding='utf-8')
    print(json.dumps({'passed':True,'fixtures':result['fixtureCount'],'sourcePS':result['sourcePS'],'output':str(args.output)}))
