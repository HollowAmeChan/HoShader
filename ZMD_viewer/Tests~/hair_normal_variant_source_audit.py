#!/usr/bin/env python3
"""Offline exact-program Hair N/split-HN selection audit. No Unity, GPU or asset writes."""
from __future__ import annotations
import argparse
import hashlib
import itertools
import json
from pathlib import Path
import re
import shlex
import struct

from fur_instruction_oracle import SliceMachine, disassemble, source_slice
from fur_resident_hash_audit import crc32c
from ardelia_fur_sampler_residency_audit import command

REPO=Path(__file__).resolve().parents[2]
PROJECT=REPO/'Tests~/ZMD_viewer/UnityProject'
LINKS=Path('D:/ZMD_unpack/work/secondary_specular_validation/character-program-links.json')
RUNTIME=Path('D:/ZMD_unpack/work/live_capture_20261114/capture-shader-identity-20261115/original-shader-fnv64-index.json')
CAPTURES=Path('D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI')
SOURCE=Path('D:/ZMD_unpack/work/ardelia_20261122/original-textures')
OUTPUT=PROJECT/'TestResults/ArdeliaFurSource/hair-normal-variant-source-audit.json'
PROGRAMS=(
    ('hair01','M_actor_ardelia_hair_01',220,46,'b84f4d70ba795ada599a0f78ca4f60c6d1efa39f2974e293d2d694e7222e5cee',18,'_SplitNormalMap','T_actor_ardelia_hair_01_HN',2),
    ('hairt01','M_actor_ardelia_hairt_01',226,49,'3c4801003b96b35faeb31ffc4961213d984921f98d2dae908d0511a43c438542',20,'_SplitNormalMap','T_actor_ardelia_hair_01_HN',1),
    ('hair02','M_actor_ardelia_hair_02',228,51,'9cf86c5a71031e5be383269c88b422e00f77f7f4235113dd56e1ae577f8a8483',20,'_BumpMap','T_actor_ardelia_hair_01_N',1),
)

def need(value,message):
    if not value:raise ValueError(message)

def digest(data):return hashlib.sha256(data).hexdigest()

def proof(path):
    raw=path.read_bytes()
    return {'path':str(path),'resolvedPath':str(path.resolve()),'bytes':len(raw),'sha256':digest(raw)}

def read_json(path):return json.loads(path.read_text(encoding='utf-8-sig'))

def selected_programs(links,runtime):
    result=[]
    for label,material,native,reflection,ps_sha,slot,source_slot,texture,sampler in PROGRAMS:
        link=next(row for row in links['links'] if row['shader']=='HGRP/CharacterNPR_Hair' and row['nativeEntry']==native)
        need(link['parameterEntry']==reflection and link['passName']=='ForwardLit','Exact original Hair program/reflection association changed.')
        ref=next(row for row in links['reflections'] if row['shader']==link['shader'] and row['entry']==reflection)
        bound={b['name']:b for section in ref['descriptorSets'] if section['name']=='PerMaterial' for b in section['bindings']}
        need(source_slot in bound and (bound[source_slot]['packedBinding']>>16)&255==slot,'Selected normal texture binding changed.')
        other='_BumpMap' if source_slot=='_SplitNormalMap' else '_SplitNormalMap'
        need(other not in bound,'The selected program unexpectedly declares both alternative normal textures.')
        original=next(row for row in link['dxbc'] if row['stage']=='pixel')
        need(original['sha256'].lower()==ps_sha,'Original selected PS SHA changed.')
        ps_path=Path(original['path']);asm=disassemble(ps_path,ps_sha,0x80)
        sample=next(line for line in asm if line.startswith('sample_b_') and f' t{slot}.' in line)
        need(f', s{sampler}, cb1[26].x' in sample,'Normal sample no longer uses exact source SampleBias/sampler.')
        sampler_ref=next(b for section in ref['descriptorSets'] for b in section['bindings'] if b['name']=='s_linear_repeat_sampler')
        need(sampler_ref['packedInfo']==65537 and (sampler_ref['packedBinding']>>16)&255==sampler,'Expected calibrated MinMagLinearMipPoint/Repeat sampler.')
        vs=next(row for row in link['dxbc'] if row['stage']=='vertex')
        vertex=disassemble(Path(vs['path']),vs['sha256'].lower(),0x80)
        uv=[line for line in vertex if line.startswith('mad o1.xy,')]
        need(uv==['mad o1.xy, v1.xyxx, cb3[10].xyxx, cb3[10].zwzz'],'Normal coordinates are not the audited shared BaseST output.')
        bitangent=source_slice(asm,'mul r12.xyz, v3.zxyz, v4.yzxy','mul r12.xyz, r12.xyzx, v4.wwww')
        if label=='hair02':
            decode=source_slice(asm,sample,'mul r13.xy, r13.xyxx, cb6[0].wwww')
            combine=source_slice(asm,'mul r13.yzw, r12.xxyz, r13.yyyy','mul r15.xyz, r4.wwww, r13.xyzx')
            need(any(line=='mul r13.x, r13.x, r13.z' for line in decode['instructions']),'The ordinary N variant no longer decodes R*A.')
            final='r15';factor='r4.w';spec=None
        else:
            decode=source_slice(asm,sample,'mul r14.xyz, r3.wwww, r14.xyzx')
            combine=source_slice(asm,'mul r13.yzw, r12.xxyz, r13.yyyy','mul r16.xyz, r3.zzzz, r13.xyzx')
            final='r16';factor='r3.z';spec='r14'
            need('_SPECULAR_NORMALMAP' in link['keywords'],'The split normal variant gate changed.')
        row={'label':label,'material':material,'nativeEntry':native,'reflectionEntry':reflection,'keywords':link['keywords'],
            'runtimePS':next(r['runtimeHash'] for r in runtime if r['stage']=='ps' and r['sha256']==ps_sha),
            'runtimeVS':next(r['runtimeHash'] for r in runtime if r['stage']=='vs' and r['sha256']==vs['sha256'].lower()),
            'pixel':proof(ps_path),'vertex':proof(Path(vs['path'])),'slot':slot,'sourceSlot':source_slot,'sourceTexture':texture,
            'normalSample':sample,'sampler':sampler_ref,'samplerContract':'MinMagLinearMipPoint / Repeat',
            'uvInstruction':uv[0],'independentBumpOrSplitSTConsumed':False,
            'sourceSlices':{'rawBitangent':bitangent,'decodeAndSpecular':decode,'diffuseCombineAndFacing':combine},
            'diffuseOutputRegister':final,'specularOutputRegister':spec,'facingRegister':factor,
            'decodeContract':'RA then reconstruct Z before XY scale; one mapped front/back normal shared with specular' if label=='hair02'
                else 'RG diffuse and BA specular; reconstruct each Z before independent XY scales; specular not front/back flipped'}
        result.append(row)
    return result

def source_textures(root):
    manifest_path=root/'unity_texture_payloads.json';settings_path=root/'unity_resource_settings.json'
    manifest=read_json(manifest_path);settings={row['name']:row for row in read_json(settings_path)['textures']}
    result={};raws={}
    for name,fmt in [('T_actor_ardelia_hair_01_N','BC5'),('T_actor_ardelia_hair_01_HN','BC7')]:
        payload=next(row for row in manifest['textures'] if row['name']==name);path=(root/payload['relativePath']).resolve();raw=path.read_bytes()
        need(path.is_relative_to((root/'RawTextures').resolve()) and payload['format']==fmt,'Wrong original normal payload family/path.')
        need(payload['width']==payload['height']==2048 and payload['mipCount']==12 and not payload['sRGB'],'Normal dimensions/mips/color space differ.')
        need(len(raw)==payload['bytes'] and digest(raw)==payload['sha256'].lower(),'Original payload SHA/size changed.')
        end=0
        for index,mip in enumerate(payload['mips']):
            need(mip['level']==index and mip['offset']==end,'Original mip layout is not contiguous.');end+=mip['bytes']
            need(digest(raw[mip['offset']:end])==mip['sha256'].lower(),'Original mip payload SHA changed.')
        need(end==len(raw),'Bytes exist outside the original authored mip chain.')
        result[name]={'payload':proof(path),'manifestRecord':payload,'settings':settings[name],
            'gpuSampleDefaults':'BC5 exposes R,G,0,1; RA reduces to R because sampled A is one' if fmt=='BC5' else 'BC7 preserves all four split RG/BA channels'}
        raws[name]=raw
    return result,raws,{'manifest':proof(manifest_path),'settings':proof(settings_path)}

def capture_window(capture,event,vs,ps,lines,slot,cache):
    line,block=command(lines,event,'PSSetConstantBuffers1',slot)
    match=re.fullmatch(r'\s+\d+: resource=(0x[0-9a-fA-F]+) hash=([0-9a-f]{8}) first_constant=(\d+) num_constants=(\d+)',block[1])
    need(match is not None,'Missing exact dynamic constant-buffer window.')
    _,hash_,first,count=match.groups();first=int(first);count=int(count)
    paths=list(capture.glob(f'{event:06d}-ps-cb{slot}={hash_}-vs={vs}-ps={ps}.buf'));need(len(paths)==1,'Constant-buffer pool not unique.')
    path=paths[0];key=str(path.resolve())
    if key not in cache:cache[key]=path.read_bytes()
    raw=cache[key];window=raw[first*16:(first+count)*16]
    need(len(window)==count*16,'Source constant-buffer window exceeds physical pool.')
    return window,{'slot':slot,'line':line,'firstConstant':first,'numConstants':count,'physicalPool':proof(path),
        'byteOffset':first*16,'bytes':len(window),'sha256':digest(window)}

def capture_bindings(programs,textures,raws,capture_root):
    rows=[];crc_cache={};pool_cache={}
    for stamp in ['025910','025956','030028']:
        paths=list(capture_root.glob(f'FrameAnalysis-2026-11-16-{stamp}-*'));need(len(paths)==1,'Capture folder is not unique.')
        capture=paths[0];lines=(capture/'log.txt').read_text(encoding='utf-8-sig').splitlines()
        for program in programs:
            ps=program['runtimePS'];vs=program['runtimeVS'];slot=program['slot']
            files=list(capture.glob(f'*-ps-t{slot}=*-vs={vs}-ps={ps}.dsc'));need(len(files)==1,'Actual selected normal descriptor not unique.')
            path=files[0];match=re.fullmatch(r'(\d{6})-ps-t\d+=([0-9a-f]{8})-vs=.*',path.stem);event=int(match[1]);resource_hash=match[2]
            desc=dict(token.split('=',1) for token in shlex.split(path.read_text(encoding='utf-8').strip()))
            fmt=textures[program['sourceTexture']]['manifestRecord']['format']
            need(desc['format']==fmt+'_UNORM' and int(desc['width'])==int(desc['height'])==2048 and int(desc['mips'])==12,'Capture normal descriptor differs from the original N/HN payload.')
            resource_line,block=command(lines,event,'PSSetShaderResources',0)
            need(any(re.match(rf'\s+{slot}: .*hash={resource_hash}$',line) for line in block),'Descriptor is not independently present in the draw resource binding.')
            sampler_line,samplers=command(lines,event,'PSSetSamplers',0)
            selected_sampler=next(line for line in samplers if re.match(rf'\s+{(program["sampler"]["packedBinding"]>>16)&255}: handle=',line))
            window1,cb1=capture_window(capture,event,vs,ps,lines,1,pool_cache);window6,cb6=capture_window(capture,event,vs,ps,lines,6,pool_cache)
            bias=struct.unpack_from('<f',window1,26*16)[0];bump=struct.unpack_from('<f',window6,12)[0];backflip=struct.unpack_from('<f',window6,20)[0]
            base_st=list(struct.unpack_from('<4f',window6,160));need(bias==-1 and base_st==[1,1,0,0],'Actual source bias/BaseST changed.')
            source=textures[program['sourceTexture']];top=raws[program['sourceTexture']][:source['manifestRecord']['mips'][0]['bytes']]
            descriptor=struct.pack('<11I',2048,2048,12,1,83 if fmt=='BC5' else 98,1,0,0,8,0,0)
            crc_key=(program['sourceTexture'],descriptor)
            if crc_key not in crc_cache:crc_cache[crc_key]=f'{crc32c(descriptor,crc32c(top)):08x}'
            need(crc_cache[crc_key]==resource_hash,'Source top mip plus exact descriptor CRC32C differs from the captured creation hash.')
            rows.append({'stamp':stamp,'capture':str(capture),'event':event,'material':program['material'],'sourceSlot':program['sourceSlot'],
                'sourceTexture':program['sourceTexture'],'slot':slot,'resourceHash':resource_hash,'descriptor':desc,'descriptorProof':proof(path),
                'resourceLogLine':resource_line,'samplerLogLine':sampler_line,'samplerLogBinding':selected_sampler,
                'cb1':cb1,'cb6':cb6,'globalMipBias':bias,'bumpScale':bump,'backFaceNormalFlip':backflip,'baseST':base_st,
                'specScale':struct.unpack_from('<f',window6,196)[0] if program['sourceSlot']=='_SplitNormalMap' else None,
                'topMipPlusDescriptorCRC32C':crc_cache[crc_key],'sourceFirstMip':0,
                'capturedPixelPayloadPresent':any((capture/(path.stem+extension)).exists() for extension in ['.dds','.buf','.bin'])})
    return rows

def normal_fixtures(programs):
    fixtures=[]
    # Already-decoded RGBA injection. A!=1 in mode0 deliberately stresses the
    # source RA formula; real BC5 sampling supplies A=1, so this is not BC5 data.
    for mode,program in [(0,next(row for row in programs if row['label']=='hair02')),(1,next(row for row in programs if row['label']=='hairt01'))]:
        slices=program['sourceSlices'];factor_name,factor_lane=program['facingRegister'].split('.')
        combine=slices['diffuseCombineAndFacing']['instructions'];branch=next(i for i,line in enumerate(combine) if line.startswith('movc '))
        for (normal,tangent),sample,scale,(front,flip) in itertools.product(
            [([0,0,1],[1,0,0,1]),([.3,-.2,.7],[.8,.1,-.15,-1]),([-.2,.5,.4],[.3,.9,.2,.5])],
            [[.45,.61,.23,1],[.9,.2,.7,.35],[1,1,0,1]],(0,.54,1.3),[(True,0),(False,0),(False,.65)]):
            spec_scale=.77
            machine=SliceMachine({'v1':[.2,.4,0,0],'v3':[*normal,0],'v4':tangent,'cb1[26]':[-1,0,0,0],
                'cb6[0]':[0,0,0,scale],'cb6[1]':[0,flip,0,0],'cb6[12]':[0,spec_scale,0,0]}, {f't{program["slot"]}':sample})
            machine.run(slices['rawBitangent']['instructions']);machine.run(slices['decodeAndSpecular']['instructions'])
            expected_spec=machine.registers[program['specularOutputRegister']][:3] if mode else None
            machine.run(combine[:branch]);lane='xyzw'.index(factor_lane)
            if front:machine.registers[factor_name][lane]=1.0
            factor=machine.registers[factor_name][lane];machine.run(combine[branch+1:])
            diffuse=machine.registers[program['diffuseOutputRegister']][:3]
            fixtures.append({'mode':mode,'rawNormal':normal,'rawTangent':tangent,'sampleRGBA':sample,'bumpScale':scale,'specScale':spec_scale,
                'frontBackFactor':factor,'expectedDiffuse':diffuse,'expectedSpecular':expected_spec if mode else diffuse,
                'sourcePS_SHA256':program['pixel']['sha256'],'syntheticAlphaStress':mode==0 and sample[3]!=1})
    return fixtures

def inventory():
    all_rows=[];collisions=[]
    for material_path in sorted((PROJECT/'Assets/EndfieldLocal').glob('*/material_properties.json')):
        root=material_path.parent;guids={}
        for meta in (root/'SourceTextures').glob('*.asset.meta'):
            match=re.search(r'^guid: (\w+)',meta.read_text(encoding='utf-8-sig'),re.M)
            if match:guids[match[1]]=meta.name.removesuffix('.asset.meta')
        for material in read_json(material_path).get('materials',[]):
            if material.get('shader_name')!='HGRP/CharacterNPR_Hair':continue
            keywords=material.get('valid_keywords')
            if keywords is None:continue
            slots={slot['slot']:slot for slot in material.get('texture_slots',[])}
            target=root/'Materials'/(material['name']+'.mat')
            if not target.exists():continue
            match=re.search(r'- _BumpMap:\s*m_Texture: \{[^\n]*guid: (\w+)',target.read_text(encoding='utf-8-sig'))
            current=guids.get(match[1]) if match else None
            expected_slot='_SplitNormalMap' if '_SPECULAR_NORMALMAP' in keywords else '_BumpMap'
            expected=slots.get(expected_slot,{}).get('texture_name')
            aliases=[{'sourceSlot':slot['slot'],'texture':slot.get('texture_name')} for slot in material.get('texture_slots',[])
                if slot['slot'] in ['_BumpMap','_SplitNormalMap','_NormalMap'] and slot.get('texture_name')]
            row={'actor':root.name,'material':material['name'],'sourceMaterial':proof(material_path),'targetMaterial':proof(target),'keywords':keywords,
                'normalEnabled':'_NORMALMAP' in keywords,'specularNormalEnabled':'_SPECULAR_NORMALMAP' in keywords,
                'expectedSourceSlot':expected_slot,'expectedSourceTexture':expected,'currentTargetTexture':current,'normalAliasAssignmentOrder':aliases,
                'differentExplicitNormalTextures':len({slot['texture'] for slot in aliases})>1,
                'activeTextureMismatch':bool('_NORMALMAP' in keywords and expected and current!=expected)}
            all_rows.append(row)
            if row['activeTextureMismatch']:collisions.append(row)
    return {'scope':'Saved staged material inventory using authoritative source material keywords; runtime PS/capture proof below applies specifically to Ardelia Hair01/HairT01/Hair02. Same-source duplicate aliases do not imply wrong pixels.',
        'materials':all_rows,'activeTextureMismatches':collisions}

def run(args):
    links=read_json(LINKS);runtime=read_json(RUNTIME);programs=selected_programs(links,runtime)
    textures,raws,source_proofs=source_textures(args.source_root)
    captures=capture_bindings(programs,textures,raws,args.capture_root)
    fixtures=normal_fixtures(programs);current=inventory()
    report={'schema':'endfield-hair-normal-variant-source-v1','passed':True,'gpuExecuted':False,
        'scope':'Hash-locked original selected Hair PS/VS disassembly, reflection texture identity, real CB binding windows, source mip payload hashes and capture descriptors/creation CRC32C. Source CPU float32 cutpoints inject decoded RGBA; not original GPU instruction execution, BC texture filtering, full shader or final image parity. CRC32C corroborates creation-time top mip only, not lower-mip/update byte identity.',
        'sourceFiles':{'links':proof(LINKS),'runtimeIndex':proof(RUNTIME),**source_proofs},'programs':programs,'textures':textures,'captureBindings':captures,
        'normalFixtures':fixtures,'normalFixtureModes':{'0':'ordinary source N / RA; real BC5 sampled A=1','1':'split HN / diffuse RG and specular BA'},
        'noMapBoundary':'No captured no-map program selected in these three draws. No matching Hair02 exact keyword set minus NORMALMAP is serialized in the selected build bank; no no-map oracle is invented.',
        'productionInventory':current,
        'productionFiles':{name:proof(REPO/name) for name in ['ZMD_viewer/Editor/EndfieldFormalActorImporter.cs','ZMD_URP/Runtime/Shaders/EndfieldHair.hlsl','ZMD_URP/Runtime/Shaders/EndfieldHairCore.hlsl']},
        'conclusion':{'sourceSelectionProven':True,'captureBindingCount':len(captures),'normalFixtureCount':len(fixtures),
            'knownActiveSavedTextureMismatchCount':len(current['activeTextureMismatches']),
            'ordinaryNormalSource':'_NORMALMAP without _SPECULAR_NORMALMAP uses _BumpMap RA, not dormant _SplitNormalMap; source BC5 N has A=1.',
            'splitNormalSource':'_NORMALMAP with _SPECULAR_NORMALMAP uses _SplitNormalMap RG/BA. Preserve distinct branch-specific source slot selection before copying into a single fixed target slot.',
            'productionConsumerGap':'EndfieldNativeHairSetup always reads primary XY as RG and specular BA; current ordinary BC5 RA numerically reduces to RG because A=1, but current importer incorrectly binds the different HN texture on Ardelia Hair02. A future non-BC5 ordinary normal must retain explicit R*A rather than assume A=1.',
            'notMissingStroke':'Both selected split and N variants omit STROKE_ON; assigned dormant Stroke texture must stay disabled.'}}
    args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
    print(json.dumps({'passed':True,'captureBindings':len(captures),'normalFixtures':len(fixtures),'activeTextureMismatches':[(r['actor'],r['material']) for r in current['activeTextureMismatches']],
        'output':str(args.output),'sha256':digest(args.output.read_bytes())}))

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--source-root',type=Path,default=SOURCE)
    parser.add_argument('--capture-root',type=Path,default=CAPTURES);parser.add_argument('--output',type=Path,default=OUTPUT);run(parser.parse_args())
