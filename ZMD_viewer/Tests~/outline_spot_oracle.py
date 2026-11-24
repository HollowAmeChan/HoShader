"""Original Ake Outline Spot9 projection/tap/fade oracle, with hardware comparisons intercepted."""
from __future__ import annotations
import argparse
import hashlib
import json
import math
from pathlib import Path
import struct

from fur_instruction_oracle import SliceMachine, bits, from_bits, f32, split_arguments
from outline_material_inputs_audit import CAPTURES, INDEX, LINKS, PROJECT, cbuffer, need, one, program, proof, read, resource, sampler

SHA='a89f16c20162ba015417fc0f9902de454d7366bc04b09b7370d2a9f9ecd048d5'
RUNTIME='5c9fcb65273d35f5'
OUTPUT=PROJECT/'TestResults/AkekuriFurNative/outline-spot-original-fixtures.json'
REPO=Path(__file__).resolve().parents[2]


class SpotMachine(SliceMachine):
    def __init__(self, registers, basis=None):
        super().__init__(registers)
        self.basis=basis
        self.mads={}

    def run(self,instructions):
        for line in instructions:
            opcode,_,arguments=line.partition(' ');args=split_arguments(arguments)
            if opcode.startswith('sample_c_lz'):
                index=len(self.samples);value=(1.0 if index==self.basis else 0.0) if self.basis is not None else (index+1)/16
                name,_,mask=args[1].partition('.');mask=mask or 'xyzw'
                provenance=[]
                for lane in mask[:2]:
                    a,b,c=self.mads[name]['xyzw'.index(lane)]
                    provenance.append({'center':a,'reciprocal':b,'offset':c,'sourceMAD':f32(a*b+c),
                                       'separateMulAdd':f32(f32(a*b)+c)})
                self.samples.append({'index':index,'uv':self.read(args[1])[:2],
                    'compareDepth':self.read(args[-1])[0],'diagnosticSample':value,'uvMADOperands':provenance})
                self.write(args[0],[value]*4);continue
            if opcode in ('or','ult','movc'):
                v=[self.read(arg) for arg in args[1:]]
                if opcode=='or':result=[from_bits(bits(v[0][i])|bits(v[1][i])) for i in range(4)]
                elif opcode=='ult':result=[from_bits(0xffffffff if bits(v[0][i])<bits(v[1][i]) else 0) for i in range(4)]
                else:result=[v[1][i] if bits(v[0][i])!=0 else v[2][i] for i in range(4)]
                self.write(args[0],result);continue
            if opcode=='mad':
                name,_,mask=args[0].partition('.');v=[self.read(arg) for arg in args[1:]]
                target=self.mads.setdefault(name,[None]*4)
                for lane in mask or 'xyzw':
                    i='xyzw'.index(lane);target[i]=(v[0][i],v[1][i],v[2][i])
            super().run([line])
        return self


def locked_slice(lines,first,last,*,after=0):
    a=next(index for index,line in enumerate(lines) if index>=after and line.strip().startswith(first))
    b=next(index for index in range(a,len(lines)) if lines[index].strip().startswith(last))
    original=[line.strip() for line in lines[a:b+1]]
    return {'firstDisassemblyLine':a+1,'lastDisassemblyLine':b+1,
        'originalInstructionSHA256':hashlib.sha256('\n'.join(original).encode()).hexdigest(),
        'originalInstructions':original,'instructions':original.copy()}


def fixture(name,position,normal,matrix,*,light=(.1,-.2,-.3),bias=(.02,.04,8,1),
            tile=(0,0,1,1),size=(64,32),slice=0):
    return {'name':name,'positionWS':position,'normalWS':normal,'receiverColumns':matrix,
        'lightPosition':list(light),'biasFade':list(bias),'tileMinMax':list(tile),
        'atlasInfo':[f32(1/size[0]),f32(1/size[1]),*size],'stableSlice':slice}


def evaluate(item,delta,bias,kernel,fade):
    registers={'r2':[0,*item['positionWS']],'r5':[*item['normalWS'],0],
        'r17':[item['biasFade'][0],0,item['biasFade'][1],0],
        'cb3[7]':[*item['lightPosition'],0]}
    for index in range(4):registers['r'+str(22+index)]=item['receiverColumns'][index*4:index*4+4]
    projected=SpotMachine(registers).run(delta['instructions']+bias['instructions'][:7])
    item['biasedWorld']=projected.registers['r19'][:3]
    projected.run(bias['instructions'][7:-1])
    item['projectedClip']=projected.registers['r19'].copy()
    projected.run(bias['instructions'][-1:])
    item['shadowCoord']=projected.registers['r19'][:3]
    prepared={**projected.registers,'r22':item['tileMinMax'],'r21':[0,0,0,0],
        'r14':[0,0,0,from_bits(0xffffffff)],'cb5[64]':item['atlasInfo'],'FixtureFade':item['biasFade']}
    result=SpotMachine(prepared).run(kernel['instructions'])
    need(len(result.samples)==9,'The original selected source does not contain nine Spot comparisons.')
    item['expectedFilteredDiagnostic']=result.registers['r15'][1]
    item['domainValid']=bits(result.registers['r16'][0])==0
    item['taps']=[]
    for index,tap in enumerate(result.samples):
        basis=SpotMachine(prepared,basis=index).run(kernel['instructions'])
        item['taps'].append(dict(tap,weight=basis.registers['r15'][1]))
    need(abs(sum(tap['weight'] for tap in item['taps'])-1)<2e-6,'Source tent weights do not sum to one.')
    result.run(fade['instructions']);item['expectedVisibilityDiagnostic']=result.registers['r14'][3]
    if not item['domainValid']:need(item['expectedVisibilityDiagnostic']==1,'Original invalid domain did not mask to1.')
    return item


def run():
    source,lines=program(read(INDEX),RUNTIME,SHA)
    link=one((x for x in read(LINKS)['links'] if x['shader']=='HGRP/CharacterNPR_Hair' and x['nativeEntry']==523),
             'Exact Akekuri native523 link is required.')
    need(link['parameterEntry']==453 and link['passName']=='CharacterOutline'
        and any(x['sha256'].lower()==SHA for x in link['dxbc']),'Selected original Outline/reflection identity differs.')
    delta=locked_slice(lines,'add r19.xyz, r2.yzwy, -cb3[r15.y + 6].xyzx','add r19.xyz, r2.yzwy, -cb3[r15.y + 6].xyzx',after=950)
    delta['instructions']=[line.replace('cb3[r15.y + 6]','cb3[7]') for line in delta['instructions']]
    bias=locked_slice(lines,'dp3 r16.x, r19.xyzx, r19.xyzx','div r19.xyz, r19.xyzx, r19.wwww',after=980)
    kernel=locked_slice(lines,'ge r21.yzw,','mad r15.y, r18.w, r19.z, r15.y',after=990)
    rewritten=[]
    for line in kernel['instructions']:
        if line.startswith('iadd r16.x, r21.x,'):continue
        if line.startswith('ld_raw_indexable'):
            need('r17.xz,' in line,'Unexpected raw read inside the selected kernel.')
            rewritten+=['mov r17.x, FixtureFade.z','mov r17.z, FixtureFade.w']
        else:rewritten.append(line)
    kernel['instructions']=rewritten
    fade=locked_slice(lines,'add r17.x, -r19.w, r17.x','mad r14.w, r14.w, r15.y,',after=1080)
    need(sum(line.startswith('sample_c_lz') for line in kernel['instructions'])==9,'Nine exact source sample instructions required.')
    need(bias['instructions'][7].startswith('mul r23.xyzw, r19.yyyy'),'Source receiver projection order changed.')
    capture=one(CAPTURES.glob('FrameAnalysis-2026-11-16-031607-*'),'One Akekuri capture2 required.')
    logs=(capture/'log.txt').read_text(encoding='utf-8-sig').splitlines()
    shadow,shadow_proof=cbuffer(capture,logs,'PS',100,5,(151040,6400,'461c11656e081a4ea24c99c20cb32ebd40966487a1f66c811fcd14e3af81fffe'))
    lights,light_proof=cbuffer(capture,logs,'PS',100,3,(21760,33024,'7dfce674a379f50c2e8479aea10fa724ec42032c5fbc19425c0507cb3b4b218f'))
    row=lambda data,index:list(struct.unpack_from('<4f',data,index*16))
    atlas_info=row(shadow,64);base=struct.unpack_from('<I',shadow,65*16)[0]
    need(base==178112 and atlas_info==[f32(1/6144),f32(1/4096),6144,4096],'Original Spot atlas/base differs.')
    atlas=resource(capture,logs,100,'PS',4,RUNTIME)
    need(atlas['resourceHash']=='971957c7' and atlas['descriptor']['format']=='R16_TYPELESS'
         and [int(atlas['descriptor'][k])for k in ('width','height','mips')]==[6144,4096,1],'Original Spot atlas descriptor differs.')
    identity=[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]
    items=[]
    for x in (-.375,0,.375):
        for y in (-.375,0,.375):items.append(fixture(f'fraction-{x}-{y}',[(23+x)/64,(13+y)/32,.4],[0,1,0],identity,bias=(0,0,8,1)))
    for name,point in [('x0',[0,.5,.5]),('x1',[1,.5,.5]),('y0',[.5,0,.5]),('y1',[.5,1,.5]),('z0',[.5,.5,0]),('z1',[.5,.5,1])]:
        items.append(fixture('outside-'+name,point,[0,1,0],identity,bias=(0,0,8,1)))
    for name,normal in [('unit',[.6,0,.8]),('synthetic-no-extra-normalize',[.3,0,.4])]:
        items.append(fixture('bias-'+name,[.42,.51,.43],normal,identity))
    matrix=[1.13,.07,.11,.03,-.09,.83,.05,-.02,.06,-.04,.71,.11,.08,.09,.12,1.07]
    for strength in (0,.35,1,1.3):
        items.append(fixture('projection-strength-'+str(strength),[.27,.44,.31],[.6,0,.8],matrix,
            bias=(.019,.037,1.2,strength),tile=(.125,.25,.75,.875),size=(6144,4096)))
    items.append(fixture('tile-edge-fade',[.00001,.00003,.4],[0,1,0],identity,bias=(0,0,8,.65),size=(6144,4096)))
    records=[];pool=capture/'deduped/73106706.buf'
    with pool.open('rb')as stream:
        for light_index,source_index,slice_id,digest in [(2,944,0,'67231ddc1838bc94d59bd2768c9200ecd95b04493d2444dba0d9a9be0bdca313'),
            (5,945,1,'0e17e4e4937078db0b9e88b23e53d43539a24451b0be92320df3be5419211944')]:
            offset=base+source_index*96;stream.seek(offset);record=stream.read(96)
            need(hashlib.sha256(record).hexdigest()==digest,'Original Spot receiver record changed.')
            light_row=6+light_index*8;kind=row(lights,light_row)[3]
            need(kind==0 and row(lights,light_row+3)[0]==source_index
                and struct.unpack_from('<I',lights,(light_row+3)*16+12)[0]==3,'Actual selected lights are not the two source Rim Spots.')
            records.append({'lightBufferIndex':light_index,'nativeShadowRecord':source_index,'stableSlice':slice_id,
                'pointOrSpotSourceType':kind,'sourceFadePredicate':'type0/Spot => true before OR of flags.bit1',
                'byteOffset':offset,'bytes':96,'sha256':digest,'receiverColumns':list(struct.unpack_from('<16f',record)),
                'biasFade':row(record,4),'tileMinMax':row(record,5),'position':row(lights,light_row+1)[:3]})
            for i,point in enumerate(([-300,300,-300],[-300,301,-300],[-299.7,300.3,-300.2])):
                items.append(fixture(f'capture-{source_index}-{i}',point,[0,1,0],list(struct.unpack_from('<16f',record)),
                    light=row(lights,light_row+1)[:3],bias=row(record,4),tile=row(record,5),size=(6144,4096),slice=slice_id))
    items=[evaluate(item,delta,bias,kernel,fade)for item in items]
    tap_differences=[{'fixture':item['name'],'tap':tap['index'],'axis':axis,**operands}
        for item in items for tap in item['taps']for axis,operands in enumerate(tap['uvMADOperands'])
        if operands['sourceMAD']!=operands['separateMulAdd']]
    gates=[]
    for request in (False,True):
        for valid in (False,True):
            for policy in (0,1,2):
                for present in (False,True):
                    resolved=request and valid and present and policy in (1,2)
                    gates.append({'requestShadow':request,'ownerValid':valid,'policy':policy,'slicePresent':present,
                        'expectedResolved':resolved,'expectedMode':'query-D16' if resolved and policy==1 else 'explicit-no-cast1' if resolved else 'unresolved-no-query'})
    return {'schema':'endfield-outline-spot9-original-fixtures-v1','passed':True,'GPUExecuted':False,
        'sourceProgram':source,'sourcePS':SHA,'nativeEntry':523,'reflectionEntry':453,'sourceNativeShadowRecords':[944,945],
        'sourceSlices':{'delta':delta,'biasProjection':bias,'nineTaps':kernel,'fadeStrength':fade},
        'specialization':'One source light/record at a time. Integer raw-buffer address/loads are omitted only where the exact96-byte record supplies injected bias/matrix/tile/fade. Source float instructions and nine sample coordinates retain original masks/swizzles/order and exact hex constants. Spot type0 fade predicate is true; point/cube variants are outside scope.',
        'capture':{'path':str(capture),'event':100,'physicalCB3':light_proof,'physicalCB5':shadow_proof,'recordPool':proof(pool),
            'recordBase':base,'atlasInfoRow64':atlas_info,'records':records,'atlas':atlas,'comparisonSamplerS2':sampler(logs,100,'PS',2)},
        'candidate':proof(REPO/'ZMD_viewer/Tests~/EndfieldOutlineSpotCandidate.hlsl'),
        'existingRuntimeKernel':proof(REPO/'ZMD_URP/Runtime/Shaders/EndfieldCharacterSpotShadowFilter.hlsl'),
        'fixtureCount':len(items),'fixtures':items,'callerGateFixtures':gates,
        'tapUVOrderAudit':{'comparison':'CPU float32 original MAD versus explicit rounded MUL then ADD, same captured original operands; not an actual existing-GPU error measurement.',
            'differingAxes':len(tap_differences),'maximumAbsDifference':max((abs(x['sourceMAD']-x['separateMulAdd'])for x in tap_differences),default=0),
            'examples':tap_differences[:16]},
        'boundaries':['Hardware comparison returns are intercepted synthetic basis/diagnostic values. Future GPU test must sample returned exact source UV/depth on the same real D16 resource as the candidate; no CPU bilinear PCF approximation or captured atlas pixels are claimed.',
            'CPU SM5 arithmetic interpretation does not claim GPU rsqrt/matrix bit identity or complete original PS. The candidate source order and physical-input provenance are tested separately from future GPU execution.',
            'Normal inputs are already PS-normalized geometric cutpoints. The nonunit synthetic control verifies absence of another normalization, not an actual captured nonunit normal.',
            'requestShadow=false intentionally does not return white. NPR1/3 without an actual source record must use the independently recovered palette-radial eligibility, while unavailable producer/policy remains unresolved.',
            'Exact independent Outline kernel leaves the already-accepted Runtime Fur/Forward function unchanged. Any later shared-kernel unification requires its own A/B regression.']}


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--output',type=Path,default=OUTPUT);args=parser.parse_args()
    result=run();args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(result,ensure_ascii=False,indent=2,allow_nan=False)+'\n',encoding='utf-8')
    print(json.dumps({'passed':True,'fixtures':result['fixtureCount'],'tapUVMadVsSeparateDifferentAxes':result['tapUVOrderAudit']['differingAxes'],
        'maxDifference':result['tapUVOrderAudit']['maximumAbsDifference'],'output':str(args.output)}))
