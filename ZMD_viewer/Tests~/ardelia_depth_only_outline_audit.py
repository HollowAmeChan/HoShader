#!/usr/bin/env python3
"""Freeze original Ardelia expanded depth50..52 and post-skin reuse evidence.

Offline original HEX-DXBC/physical-CB/material/texture/serialized-asset audit.
No Unity, GPU, Runtime/Assets edits, posed skinning or raster parity claim.
Earlier source reports and fixtures are read as immutable evidence, not rewritten.
"""
from __future__ import annotations
import argparse
import copy
import hashlib
import json
from pathlib import Path
import re
import shlex
import struct

from ardelia_captured_lighting_audit import need, one, proof
from ardelia_hair_pregb_qualification_audit import ACTOR, floats, guid, texture_slot, texture_asset
from ardelia_outline_normal_producer_audit import commands, constant_window, nonempty_command, shader
from ardelia_outline_depth_producers_followup_audit import stage_window
from ardelia_outline_opaque_rim_audit import capture_index_slice
from ardelia_pregb_depth_order_audit import inherited
from fur_instruction_oracle import f32, bits
from fur_resident_hash_audit import source_payload, crc32c, desc_bytes, hex32
from outline_material_inputs_audit import CAPTURES, INDEX, LINKS, PROJECT, REPO, read, fnv0
from outline_prelight_oracle import OriginalSlice
from outline_vertex_oracle import execute, original_outputs, reduction

OUTPUT = PROJECT / 'TestResults/ArdeliaFurSource/depth-only-outline-source-contract.json'
ORDER = PROJECT / 'TestResults/ArdeliaFurSource/pregb-depth-order-source-manifest.json'
VERTEX_FIXTURES = PROJECT / 'TestResults/AkekuriFurNative/outline-vertex-oracle.json'
CANONICAL_VS = 'f3b955247775c7bf'
CANONICAL_SHA = '4f58c14b26897fb5163ce70705e0b7f3b4e6c292154d56f83ae9e66c829d1061'
VS_GLOBAL_HASH = '7a61e51a10cf841ad787cd028e762982f7fea937b8c95988182062bf8130b6b6'
VS_TRANSFORM_HASH = 'ccfd5c49bf30d0413cce25a224f5f20b20c9cc2f94bd921814c8f3afd3d143f9'
TARGETS = (
    dict(event=50, pre=47, material='M_actor_ardelia_hair_01', vs=CANONICAL_VS,
         vsha=CANONICAL_SHA, ps='31e969822a004ce4', psha='7acd3570fbc062198daab7ff297b397c31dae3a03db4c37ecce9f6cf2e1e9ed6',
         native=656, reflection=620, mask=True, averageOffset=224, widthOffset=208,
         cb=(455168,512,'474d6ab7324c287f038cdbc0afc79895525fcd0a15d474336222b5ad545d055d')),
    dict(event=51, pre=48, material='M_actor_ardelia_cloth_02', vs='1041f0408b0e4fc3',
         vsha='4a70988e39fc49b5cb40c4cc462b9c24e219b38d0ed28476aba5f5c3f3d8e3ec', ps='6ad403320174e5dc',
         psha='7b8e09b0e4bb3dc3316eba91dad37afa0bc583da6cc199d9467f22a8c5699aaa',
         native=1761, reflection=1728, mask=True, averageOffset=208, widthOffset=192,
         cb=(1094400,512,'416a08d54d5965248537e9b0b2eac126eee4d5b47f1940c6590846e021af71cd')),
    dict(event=52, pre=49, material='M_actor_ardelia_cloth_03', vs='303f45d5266d0369',
         vsha='8d1b5244a505182b1e5e1745cb7fb53b2368af989d86e851aa5e0dddd097f090', ps='6ad403320174e5dc',
         psha='7b8e09b0e4bb3dc3316eba91dad37afa0bc583da6cc199d9467f22a8c5699aaa',
         native=1754, reflection=1721, mask=False, averageOffset=208, widthOffset=192,
         cb=(3757824,512,'5616b45bb1b573bdbafbc8aed86399ddabc3c9680aa709dfc80a7b0194d806fb')),
)


def row(raw, index): return list(struct.unpack_from('<4f', raw, index*16))
def scalar(raw, offset): return struct.unpack_from('<f', raw, offset)[0]
def digest(raw): return hashlib.sha256(raw).hexdigest()
def text_slice(asm, first, last):
    selected=[s.strip() for s in asm[first-1:last]]
    return dict(firstDisassemblyLine=first,lastDisassemblyLine=last,instructions=selected,instructionSHA256=digest('\n'.join(selected).encode()))


def stage_resource(cap, lines, event, stage, slot, vs, ps):
    cmd=nonempty_command(lines,event,stage+'SetShaderResources',f'{slot}: view=')
    line=one((s for s in cmd['lines'] if re.match(rf'\s+{slot}: view=',s)),'Unique texture binding')
    match=re.fullmatch(rf'\s+{slot}: view=(0x[\da-fA-F]+) resource=(0x[\da-fA-F]+) hash=([\da-f]+)',line)
    need(match is not None,'Texture binding syntax changed')
    view,resource,hash32=match.groups()
    path=one(cap.glob(f'{event:06d}-{stage.lower()}-t{slot}={hash32}-vs={vs}-ps={ps}.dsc'),'Texture descriptor missing')
    descriptor=dict(x.split('=',1) for x in shlex.split(path.read_text(encoding='utf-8-sig')))
    return dict(stage=stage,slot=slot,view=view,resource=resource,creationHash=hash32,descriptor=descriptor,
                descriptorFile=proof(path),binding=cmd,capturedPixelsExported=False)


def texture_proof(binding, material, source_slot, target_slot, payloads):
    slot=one((x for x in material['texture_slots'] if x['slot']==source_slot),'Original material texture slot missing')
    result=dict(sourceSlot=source_slot,sourceDTO=slot,currentTargetSlot=target_slot,
                currentTarget=texture_slot((ACTOR/'Materials'/(material['name']+'.mat')).read_text(),target_slot),binding=binding)
    name=slot['texture_name']
    if name is None:
        need(slot['texture']['path_id']==0 and slot['shader_property']['default_texture']['name']=='white',
             'Unbound source slot is not the audited default-white case')
        need(result['currentTarget']['guid'] is None,'Source default-white slot now has an authored texture')
        result.update(qualification='Original material null/default-white and captured descriptor only; no captured texture pixels.',
                      capturedWhitePixelsProven=False)
        return result
    payload=one((x for x in payloads if x['name']==name),'Original compressed source payload missing')
    raw,payload_proof=source_payload(ACTOR/'OriginalTextures',payload)
    mip=payload['mips'][0]
    d=binding['descriptor']
    need([int(d[k])for k in ('width','height','mips')]==[payload['width'],payload['height'],len(payload['mips'])],
         'Captured source residency differs from this original full payload')
    crc=hex32(crc32c(desc_bytes(d),crc32c(raw[mip['offset']:mip['offset']+mip['bytes']])))
    need(crc==binding['creationHash'],'Original mip0 plus descriptor creation CRC mismatch')
    # The existing importer keeps formal compressed textures in OriginalTextures.
    candidates=list(ACTOR.rglob(name+'.asset'))
    tex=one(candidates,'Original formal texture asset missing/ambiguous')
    actual=texture_asset(tex)
    need(actual['payloadSHA256']==digest(raw) and actual['GUID']==result['currentTarget']['guid'],
         'Formal texture GUID/complete compressed payload differs from original source')
    result.update(sourcePayload=payload_proof,currentCompressedAsset=actual,firstSourceMip=0,
                  topMipDescriptorCRC32C=crc,qualification='Complete original source payload/current asset SHA and creation-hash corroboration; not captured pixel/update proof.')
    return result


def suffix(asm, average_offset):
    first=one((i for i,s in enumerate(asm)if s.strip()==f'lt r1.z, l(0x3f000000), cb3[{average_offset//16}].x'),'Geometry suffix start')
    last=one((i for i,s in enumerate(asm)if s.strip()=='mov o7.x, v8.x'),'Geometry suffix end')
    return first,last,[s.strip()for s in asm[first:last+1]]


def execute_variant(instructions, spec, f):
    n=f['normalWS'];st=f.get('baseST',[1.,1.,0.,0.]);uv=f.get('rawUV',[.123,.527])
    uv=[f32(uv[i]*st[i]+st[i+2])for i in range(2)]
    registers={'r0':f['tangentWS'],'r1':[n[0],n[1],0,n[2]],'r2':[*f['carrierWS'],0],
       'r3':f['clipXYWZ'],'r4':[*f['previousXYW'],0],'r6':[*uv,0,0],
       'v1':[*f.get('rawUV',[.123,.527]),0,0],'v4':[*f['smoothTS'],0,0],'v8':[0,0,0,0],
       f"cb3[{spec['averageOffset']//16}]":[f['averageNormal'],0,0,0],
       f"cb3[{spec['widthOffset']//16}]":[f['width'],f['offsetZ'],0,0],'cb3[10]':st,
       'cb0[9]':[0,f['pyy'],0,0],'cb0[10]':[0,0,f['pzz'],-1], 'cb0[11]':[0,0,f['pzw'],0],
       'cb1[1]':[*f['screen'],1/f['screen'][0],1/f['screen'][1]],'cb1[3]':[0,.1,f['far'],1/f['far']],
       'cb1[4]':[0,0,0,f['orthographic']],'cb1[19]':[0,0,*f['jitter']]}
    registers.update({f'cb0[{32+i}]':c for i,c in enumerate(f['vpColumns'])})
    out=execute(instructions,registers,f['maskRGBA'])
    return dict(positionCS=out['o0'],currentExpandedXYW=out['o5'][:3],previousExpandedXYW=out['o6'][:3],sharedUV=out['o1'][:2])


def geometry_fixtures(spec, asm, canonical, transform, globals_, material, frozen):
    first,last,instructions=suffix(asm,spec['averageOffset'])
    cases=[(x['name'],copy.deepcopy(x['input']))for x in frozen['productionGPUFixtures']+frozen['supplementaryGPUFixtures']]
    # One direct physical-CB input domain fixture per draw. Post-skin carrier,
    # normalized N/T and mask sample are deliberately injected, not fabricated
    # captured vertices or reconstructed posed raster coverage.
    f=copy.deepcopy(cases[0][1]);w=f32(4.8)
    f.update(pyy=row(transform,9)[1],pzz=row(transform,10)[2],pzw=row(transform,11)[2],
        vpColumns=[row(transform,i)for i in range(32,35)],screen=row(globals_,1)[:2],far=row(globals_,3)[2],
        orthographic=row(globals_,4)[3],jitter=row(globals_,19)[2:],width=scalar(material,spec['widthOffset']),
        offsetZ=scalar(material,spec['widthOffset']+4),averageNormal=scalar(material,spec['averageOffset']),
        baseST=row(material,10),rawUV=[.137,.527],maskRGBA=[.63,.28,.97,.13])
    f['clipXYWZ']=[.25,-.4,w,f32(f['pzw']-w*f['pzz'])]
    cases.append(('actual-source-CB-postskin-input-domain',f))
    output=[];maximum=0.;reduction_max=0.
    for name,f in cases:
        # No _OUTLINE_MASK bytecode means no sample and both factors exactly1;
        # a stale/authored texture must not turn this source variant into masked.
        if not spec['mask']:f['maskRGBA']=[1.,1.,0.,1.]
        actual=execute_variant(instructions,spec,f)
        expected=original_outputs(canonical,f)
        error=max(abs(x-y)for key in ('positionCS','currentExpandedXYW','previousExpandedXYW')for x,y in zip(actual[key],expected[key]))
        independent=reduction(f)
        independent_error=max(abs(x-y)for key in ('positionCS','currentExpandedXYW','previousExpandedXYW')for x,y in zip(actual[key],independent[key]))
        st=f.get('baseST',[1.,1.,0.,0.]);uv=f.get('rawUV',[.123,.527])
        need(actual['sharedUV']==[f32(uv[i]*st[i]+st[i+2])for i in range(2)],'Source shared UV is not BaseST exactly once')
        need(error<=3e-6 and independent_error<=3e-6,'Original variant geometry differs from canonical source kernel')
        maximum=max(maximum,error);reduction_max=max(reduction_max,independent_error)
        output.append(dict(name=name,input=f,expectedOriginalVS=actual,canonicalSourceMaxError=error,
                           independentDoubleReductionMaxError=independent_error))
    return dict(sourceSuffix=text_slice(asm,first+1,last+1),fixtureCount=len(output),
                canonicalSourceGeometryMaxError=maximum,independentReductionMaxError=reduction_max,fixtures=output,
                testedOutputs=['SV_Position.xyzw','currentExpandedXYW','previousExpandedXYW','sharedBaseUV'],
                scope='Independent original HEX suffix for each actual variant versus the original canonical kernel and a double reduction. Constant mask injection/post-skin inputs only; CPU float32 instruction model is not actual GPU/FMA, sampler, native skinning, raster or image parity.')


def clip_fixtures(asm, spec, material, globals_):
    need(len([s for s in asm if s.strip().startswith('discard_')])==1,'Unexpected source discard count')
    instructions=[s.strip()for s in asm[33:37]]
    need(instructions[0].startswith('sample_b_')and instructions[-1].startswith('discard_nz'),'Source clip slice moved')
    output=[]
    # Deliberately contradictory RGBA validates channel select; equality must
    # survive. Alpha scale controls are explicit source-domain parameter tests.
    for sample in ([.49,.99,.1,.99],[.5,0,.9,.5],[.51,.01,.8,.01],[0,1,1,1],[1,0,0,0]):
        for alpha in ([1.] if spec['event']==50 else [1.,.5,-.25]):
            regs={f'cb1[{i}]':row(material,i)for i in range(len(material)//16)}
            regs.update({'v1':[.137,.527,0,0],'cb0[26]':row(globals_,26)})
            if spec['event']!=50:regs['cb1[6]'][3]=f32(alpha)
            machine=OriginalSlice(regs,{'t0':sample}).run(instructions)
            threshold=scalar(material,192 if spec['event']==50 else 36)
            source_value=f32(sample[0]-threshold) if spec['event']==50 else f32(sample[3]*f32(alpha)-threshold)
            need(machine.discarded==(source_value<0),'Source strict-negative clip disagrees with independent scalar')
            need(machine.samples==[{'texture':'t0','uv':[f32(.137),f32(.527)]}],'Source clip did not consume the shared v1.xy UV')
            output.append(dict(sampleRGBA=sample,baseColorAlpha=f32(alpha),threshold=threshold,sourceSubtract=source_value,
                               expectedSurvives=not machine.discarded,sampleTrace=machine.samples))
    return dict(instructions=text_slice(asm,34,37),fixtureCount=len(output),fixtures=output,
        channel='R'if spec['event']==50 else 'A',sampleKind='SampleBias',sampler='s_linear_repeat_sampler',samplerRegister=0,
        sourceBias=scalar(globals_,416),UV='VS shared BaseST-transformed v1.xy; no additional texture ST in PS',
        predicate='discard(R-threshold<0)'if spec['event']==50 else 'discard(mad(A,BaseColor.a,-threshold)<0)',
        noSVDepth=True,PSOutput='Only SV_Target0=0; no normal MRT output. Existing actor-normal attachments must remain untouched.')


def run():
    cap=one(CAPTURES.glob('FrameAnalysis-2026-11-16-025956-*'),'Unique source capture2')
    log=cap/'log.txt';lines=log.read_text(encoding='utf-8-sig').splitlines()
    index,links=read(INDEX),read(LINKS)
    frozen=read(VERTEX_FIXTURES);need(frozen['status']=='PASS'and frozen['sourceVS_SHA256']==CANONICAL_SHA,'Original canonical fixtures changed')
    _,canonical_asm=shader(index,CANONICAL_VS,CANONICAL_SHA)
    _,_,canonical=suffix(canonical_asm,224)
    old=read(ORDER);oldrows={x['sourceEvent']:x for x in old['draws']}
    material_path=ACTOR/'material_properties.json';mats={m['name']:m for m in read(material_path)['materials']}
    payload_path=ACTOR/'OriginalTextures/unity_texture_payloads.json';payloads=read(payload_path)['textures']
    output=[]
    for spec in TARGETS:
        event=spec['event'];vs,ps=spec['vs'],spec['ps']
        need(inherited(lines,event,' VSSetShader(')['command'].endswith('hash='+vs)
             and inherited(lines,event,' PSSetShader(')['command'].endswith('hash='+ps),'Actual source pair changed')
        vp,va=shader(index,vs,spec['vsha']);pp,pa=shader(index,ps,spec['psha'])
        need(fnv0(Path(vp['source']['path']).read_bytes())==vs and fnv0(Path(pp['source']['path']).read_bytes())==ps,'Original FNV identities changed')
        link=one((x for x in links['links']if x['passName']=='DepthOnlyOutline'
            and all(any(d['sha256'].lower()==s for d in x['dxbc'])for s in(spec['vsha'],spec['psha']))),'Exact source pair link')
        need((link['nativeEntry'],link['parameterEntry'])==(spec['native'],spec['reflection']),'Native/reflection identities changed')
        reflection=one((x for x in links['reflections']if x['shader']==link['shader']and x['entry']==spec['reflection']),'Exact reflection')
        material=mats[spec['material']];scalars={x['name']:x['value']for x in material['floats']}
        need(('_OUTLINE_MASK'in link['keywords'])==spec['mask']==bool(scalars['_EnableOutlineMask']),'Outline mask source variant mismatch')
        need(('_DRAW_UNDER_BROW'in link['keywords'])==(event==50)and('_ALPHATEST_ON'in link['keywords'])==(event!=50),'Source clip keyword mismatch')
        shader_path=Path(vp['source']['path']).parent/'serialized_shader.json'
        state=read(shader_path)['m_SubShaders'][0]['m_Passes'][link['passIndex']]['m_State']
        need(state['m_Name']=='DepthOnlyOutline'and(state['zWrite']['val'],state['zTest']['val'],state['culling']['val'])==(1,4,1),'Source depth/cull state changed')
        ref=scalars[state['stencilRef']['name']];ds=inherited(lines,event,' OMSetDepthStencilState(')
        need(f'StencilRef:{int(ref)})'in ds['command'],'Actual source stencil ref changed')
        resolved=dict(zWrite=1,zTest=4,cull=1,stencilRef=ref,
            stencilReadMask=state['stencilReadMask']['val'],stencilWriteMask=state['stencilWriteMask']['val'],
            stencilCompare=state['stencilOp']['comp']['val'],stencilPass=state['stencilOp']['pass']['val'],
            stencilFail=state['stencilOp']['fail']['val'],stencilZFail=state['stencilOp']['zFail']['val'])
        windows={};raw={}
        for slot in range(4):raw[slot],windows[slot]=stage_window(cap,lines,event,'VS',slot,ps)
        need(windows[0]['windowSHA256']==VS_TRANSFORM_HASH and windows[1]['windowSHA256']==VS_GLOBAL_HASH,'Actual source camera differs from94')
        mr,mp=constant_window(cap,lines,event,1,ps);gr,gp=constant_window(cap,lines,event,0,ps)
        need((windows[3]['offsetBytes'],windows[3]['lengthBytes'],windows[3]['windowSHA256'])==spec['cb']
             and mr==raw[3]and gr==raw[1],'VS/PS source material/global windows differ')
        params=[]
        for name,offset,count in [('_BaseMap_ST',160,4),('_OutlineWidth',spec['widthOffset'],1),
             ('_OutlineOffsetZ',spec['widthOffset']+4,1),('_OutlineAverageNormal',spec['averageOffset'],1),
             ('_HairBrowMaskThreshold'if event==50 else'_AlphaClipThreshold',192 if event==50 else 36,1)]:
            values=list(struct.unpack_from('<'+str(count)+'f',mr,offset))
            if count==1:need(bits(values[0])==bits(scalars[name]),'Actual physical scalar differs from source material: '+name)
            params.append(dict(name=name,byteOffset=offset,float32=values,uint32=list(struct.unpack_from('<'+str(count)+'I',mr,offset))))
        if event!=50:params.append(dict(name='_BaseColor',byteOffset=96,float32=row(mr,6),uint32=list(struct.unpack_from('<4I',mr,96))))
        sampler=one((b for s in reflection['descriptorSets']for b in s['bindings']if b['name']=='s_linear_repeat_sampler'),'Repeat sampler')
        need((sampler['packedBinding']>>16)&255==0,'Source pixel sampler is not s0')
        if spec['mask']:need((sampler['packedBinding']>>24)&255==0,'Source vertex sampler is not s0')
        clip_binding=stage_resource(cap,lines,event,'PS',0,vs,ps)
        clip_texture=texture_proof(clip_binding,material,'_HairBrowMask'if event==50 else'_BaseMap',
                                   '_HairBrowMask'if event==50 else'_BaseMap',payloads)
        mask=None
        samples=[dict(line=i+1,instruction=s.strip())for i,s in enumerate(va)if s.strip().startswith('sample_')]
        if spec['mask']:
            need(len(samples)==1 and 'sample_l_'in samples[0]['instruction']and's0, l(0x00000000)'in samples[0]['instruction'],'Source mask not explicit LOD0')
            mask=texture_proof(stage_resource(cap,lines,event,'VS',1,vs,ps),material,'_OutlineMask','_OutlineMask',payloads)
        else:need(not samples,'Source no-mask VS unexpectedly samples texture')
        source_row=oldrows[spec['pre']];ib=capture_index_slice(cap,lines,event,vs,ps,source_row['indexCount'])
        need(ib['sliceSHA256']==source_row['indexSource']['sliceSHA256'],'Actual original mesh index sequence changed')
        target=ACTOR/'Materials'/(spec['material']+'.mat');text=target.read_text(encoding='utf-8-sig');tv=floats(text)
        need(guid(target.with_suffix('.mat.meta'))==source_row['targetMaterialGUID'],'Current formal material identity changed')
        target_values={n:tv.get(n)for n in ('_OutlineWidth','_OutlineOffsetZ','_OutlineAverageNormal','_OutlineMaskEnable',
            '_AlphaClip','_Cutoff','_HairDrawUnderBrow','_HairBrowMaskThreshold','_MaterialType','_PreZStencilRefOption')}
        expected={'_OutlineWidth':scalar(mr,spec['widthOffset']),'_OutlineOffsetZ':scalar(mr,spec['widthOffset']+4),
            '_OutlineAverageNormal':scalar(mr,spec['averageOffset']),'_OutlineMaskEnable':float(spec['mask'])}
        expected.update({'_HairDrawUnderBrow':1.,'_HairBrowMaskThreshold':.5}if event==50 else{'_AlphaClip':1.,'_Cutoff':.5})
        scalar_matches={name:target_values.get(name)is not None and bits(target_values[name])==bits(value)for name,value in expected.items()}
        geometry=geometry_fixtures(spec,va,canonical,raw[0],raw[1],mr,frozen)
        output.append(dict(sourceEvent=event,sourceMaterial=spec['material'],sourceShader=material['shader_name'],
            targetRendererName=source_row['targetRendererName'],targetMaterialSlot=0,targetMaterialGUID=source_row['targetMaterialGUID'],
            currentTargetMaterial=proof(target),currentTargetInputs=target_values,expectedTargetInputs=expected,
            currentTargetScalarMatches=scalar_matches,currentTargetScalarsReady=all(scalar_matches.values()),
            sourceVS=vp,sourcePS=pp,sourcePair=link,sourceReflection=reflection,
            sourceShaderLab=proof(shader_path),sourceFullDepthOnlyOutlineState=state,sourceResolvedState=resolved,
            actualStencilState=ds,actualRasterState=inherited(lines,event,' RSSetState('),
            sourceOriginalMaterial=material,physicalVSWindows=windows,physicalPSMaterial=mp,physicalPSGlobals=gp,
            consumedMaterialParameters=params,sourceVertexMaskReads=samples,sourceMask=mask,sourceClipTexture=clip_texture,
            sourceMaskChannels='R=XY expansion, G=masked depth offset; B/A unused'if spec['mask']else'No resource read; factors R=G=1 literal',
            sourceMaskUV='BaseMap_ST(v1.xy) exactly once; independent _OutlineMask_ST not read',
            sourceExplicitMaskLOD=0 if spec['mask']else None,sourceSampler=sampler,
            sourceIndexSlice=ib,exactIndicesMatchPreGBEvent=spec['pre'],geometry=geometry,clip=clip_fixtures(pa,spec,mr,gr),
            sourceVSCoreInputSlices=dict(currentCarrierProjection=text_slice(va,211 if event==52 else 213,219 if event==52 else 221),
                normalTangentNormalization=text_slice(va,220 if event==52 else 223,233 if event==52 else 236)),
            sourceVSOutputs=[dict(line=i+1,instruction=s.strip())for i,s in enumerate(va)if re.search(r'\bo[0156]\.',s)and not s.strip().startswith('dcl_')]))
    geometry_path=REPO/'ZMD_URP/Runtime/Shaders/EndfieldOutlineGeometry.hlsl'
    position_path=REPO/'ZMD_URP/Runtime/Shaders/EndfieldOutlineNative.hlsl'
    return dict(schema='endfield-ardelia-depth-only-outline-source-v1',passed=True,producer=proof(Path(__file__)),
        scope='Original capture2 expanded depth50..52 identity, physical inputs, exact clip/state and bounded source CPU post-skin geometry equivalence. Not original posed skinning, live sampler/raster coverage, source50..58 producer installation, GPU or whole-frame acceptance.',
        captureLog=proof(log),sourceMaterialDocument=proof(material_path),frozenTenDrawManifest=proof(ORDER),
        frozenCanonicalFixtures=proof(VERTEX_FIXTURES),sourceProgramLinks=proof(LINKS),sourcePayloadManifest=proof(payload_path),
        draws=output,sourceEvents=[50,51,52],geometryFixtureCount=sum(x['geometry']['fixtureCount']for x in output),
        clipFixtureCount=sum(x['clip']['fixtureCount']for x in output),
        runtimeGeometry=proof(geometry_path),runtimePositionCaller=proof(position_path),
        reuseDecision=dict(pureGeometryReusable=True,positionMaskUVReusable=True,noNewPostSkinExpansionMathRequired=True,
            sourceHairVSIdenticalToInstalledCanonical=True,
            keywordEvidence='Exact compiled native/reflection variant keyword metadata, not recovered HLSL #pragma text. Source _EnableOutline=1 while legacy _Outline=0; Cloth _EnableAlphaTest=1/_ALPHATEST_ON while source legacy _AlphaClip=0. Those legacy zeros must not disable this selected source pass.',
            clothDifference='Distinct register allocation and material ABI. Masked Cloth uses same source scalar operations with byte192/196/208 instead of Hair208/212/224. Unmasked Cloth removes SampleLevel and substitutes factors1; add versus mad(offset,1,base) is equivalent at this bounded kernel.',
            clipMustBeSelectedPerVariant=True,existingGenericShadowCasterNotEquivalent=True,
            preserveRawVSNormalSeparately='Mask/smooth raster normal must not replace the raw carrier geometric normal used by other consumers. Cloth source o3 happens to carry selected smooth normal; this depth PS never consumes o3.',
            sourceCarrierZAndW='OutputW=unexpanded carrierClip.w, perspectiveZ=w*mad(-w-.1*maskG*offsetZ,Pzz,Pzw)/(w+.1*maskG*offsetZ); orthoZ=carrierZ-.1*maskG*offsetZ/far. Signed Pyy/invlen/width minimum and no additional raster-normal normalization match canonical kernel.',
            sourceJitter='Source no-jitter carrier projection cb0[32..35] plus explicit -clipW*cb1[19].zw*(2,-2). Current caller must provide actual owned camera canonical signed projection and its own jitter; do not use source pixel jitter on another grid.'),
        minimalDeploymentGates=[
            'Exact ordered whitelist50/Hair01 slot0,51/Cloth02 slot0,52/Cloth03 slot0, original formal GUID/source program pair and actual selected current renderer. Do not generalize all Cloth/Hair or enable other actors.',
            'Use same source-cleared native PreGB40..49 DSV/order, then these three expanded draws without clearing/seeding/replacing normal coverage. Only depth/stencil updates; no normal MRT overwrite.',
            'CullFront, ZWrite1, source LEqual with correct API reverse-Z conversion. Hair Ref36 Read16 Write239 GreaterEqual Replace/Keep/Keep; Cloth Ref36 Read255 Write255 Always Replace/Keep/Keep. Fixed depth-pass CullFront must not inherit authored body _CullOff.',
            'Geometry normalized post-skin N/T and source TEXCOORD2.xy smooth encoding must be actual mesh/current pose inputs. Existing Unity skinned producer is a current-pose adapter; index identity does not prove source captured pose or floating skinning.',
            'Map each actual material Width/Offset/Average/Mask-enable and BaseST; LOD0 LinearRepeat maskRG for50/51, literal factors1/no sample for52. Do not use automatic/bias PS sampling for vertex mask or apply independent maskST.',
            'Hair50 strict BrowR-.5; Cloth51/52 strict mad(BaseMap.a,BaseColor.a,-.5). SampleBias source/current native bias via Repeat, shared BaseST UV. Equal threshold survives. Do not use Eye overlay classification, AlphaToCoverage, a multiplied2 alpha, or generic cutoff/alpha controls without locked mapping.',
            'Retain actual camera projection/orientation/no-jitter/manual-jitter/depth parameters through the whole50..58 chain. Replay independently locked53/54 then source58 point-clamp LOD0 snapshot to consumer t3; current preview camera-depth adapter remains separate until installed/validated.',
            'Serial original-Viewer actual GPU cutpoints and depth/stencil raster acceptance are required before producer readiness. Independent source TEXCOORD/float32 N/T transport and current camera signed Pyy remain explicit, not presumed from these CPU fixtures.'
        ],
        nextIndependentGPUFixtures=['All102 post-skin source variant fixtures including real material CB controls, positivePyy/ortho/tinyW/minimum width/mask factors, current+previousXYW and shared UV.',
            'Asymmetric spatial LinearRepeat LOD0 mask with contradictory RG channels/independent-ST sentinel; true current mesh smooth-normal and rawN/T versus captured attribute encoding.',
            'Hair R and Cloth A/MAD strict threshold equality and adjacent float controls, fractional BaseColor.a, negative alpha, explicit Bias/Repeat and source-default-white boundary.',
            'Seed source Eye52/Hair36 and Cloth36 depth/stencil states, preserve prior normal texture bytes; after50/51/52 R32 depth ownership controls plus53/54 occlusion and58 point-copy.',
            'Actual current Camera raster projection/depth grid and per-fragment SVW; no full captured-color image exists, so report current-adapter evidence and unresolved original-pose/pixel boundaries separately.'],
        readiness=dict(sourceIdentityAndInputsClosed=True,purePostSkinGeometryEquivalent=True,allCurrentScalarInputsReady=all(x['currentTargetScalarsReady']for x in output),
            sourceCapturedPoseParity=False,newGPUExecuted=False,sourceExpandedDepthProducerInstalled=False,source50Through58GridParity=False,wholeFrameReady=False))


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--output',type=Path,default=OUTPUT);args=parser.parse_args()
    report=run();args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,ensure_ascii=False,indent=2,allow_nan=False)+'\n',encoding='utf-8')
    print(json.dumps(dict(passed=report['passed'],events=report['sourceEvents'],geometryFixtures=report['geometryFixtureCount'],
        clipFixtures=report['clipFixtureCount'],readiness=report['readiness'],output=str(args.output)),ensure_ascii=False))


if __name__=='__main__':main()
