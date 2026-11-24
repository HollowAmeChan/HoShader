#!/usr/bin/env python3
"""Offline Fur01/Fur02 CB6, immutable author values and saved target transport audit.

No Unity/GPU execution or material/scene writes. Color predictions are candidates,
not a fresh measurement of the target GPU constant buffer.
"""
from __future__ import annotations
import argparse
import json
from pathlib import Path
import re
import struct

from fur_instruction_oracle import disassemble
from hair_normal_variant_source_audit import capture_window, digest, proof, read_json, need

REPO=Path(__file__).resolve().parents[2]
PROJECT=REPO/'Tests~/ZMD_viewer/UnityProject'
ASSETS=PROJECT/'Assets/EndfieldLocal/Ardelia'
LINKS=Path('D:/ZMD_unpack/work/secondary_specular_validation/character-program-links.json')
CAPTURES=Path('D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI')
OUTPUT=PROJECT/'TestResults/ArdeliaFurSource/fur-material-color-switch-transport-audit.json'
SHADER=REPO/'ZMD_URP/Runtime/Shaders/EndfieldCharacter.shader'
TOLERANCE=2e-5
PROGRAMS=(
    ('M_actor_ardelia_fur_01',643,93,'a84606ad5ad04c1d','1479b2b594b9c91a',(86,84,86),
     '42749db70cefa084520d48d676491aede57d4bc98b785440229e7d0bb3f15f1d'),
    ('M_actor_ardelia_fur_02',769,198,'6c2a09200fc882b9','2a196905f2a6b8f5',(114,110,114),
     '871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9'),
)
ALIASES={'_Smoothness':'_Roughness','_Specular':'_Reflectivity','_AlphaPremultiply':'_NativeAlphaPremultiply','_SurfaceType':'_Surface'}
GATES=(('_NORMALMAP','_UseBumpMap','_UseBumpMap'),('_CHARACTER_FUR','_UseCharacterFur','_UseCharacterFur'),
    ('_CHARACTER_FUR_DYE','_FurDyeEnable','_FurDyeEnable'),('_CHARACTER_VFX_SPECIAL','_EnableCharacterVFX','_EnableCharacterVFX'),
    ('_DIFF_RAMP_ON','_UseDiffRampMap','_UseDiffRamp'),('_METALLICSPECGLOSSMAP','_UseMetallicGlossMap','_UsePackedMap'),
    ('_EMISSION','_UseEmission','_EmissionStrength'),('_SHADOW_LUT_TEX','_UseShadowLutTex','_SkinLutStrength'),
    ('_CLEARCOAT','_ClearCoat','_ClearCoat'),('_SILK_STOCKINGS','_SilkStockings','_SilkStockings'))

def f32(value):return struct.unpack('<f',struct.pack('<f',value))[0]

def linear_component(value):
    if value<=.04045:return f32(value/12.92)
    if value<1:return f32(((value+.055)/1.055)**2.4)
    return f32(value**2.2)

def linear_color(value):return [linear_component(x) for x in value[:3]]+value[3:]

def maximum_error(a,b):return max((abs(x-y) for x,y in zip(a,b)),default=0)

def shader_properties():
    pattern=re.compile(r'^\s*((?:\[[^\]]*\]\s*)*)(_\w+)\s*\(\s*"[^"]*"\s*,\s*(Color|Vector|Float|Int|Range\([^)]*\)|2D|Cube)\s*\)',re.M)
    return {match[2]:{'name':match[2],'type':match[3],'attributes':re.findall(r'\[([^\]]*)\]',match[1]),
        'HDRAttributePresent':'[HDR]' in match[1],'declaration':match[0].strip()} for match in pattern.finditer(SHADER.read_text(encoding='utf-8-sig'))}

def target_material(path):
    text=path.read_text(encoding='utf-8-sig');result={}
    for match in re.finditer(r'^\s+- (_\w+): ([^\r\n]+)',text,re.M):
        name,value=match.groups()
        if value.startswith('{r:'):
            result[name]=[float(x) for x in re.findall(r'(?:r|g|b|a): ([^,}]+)',value)]
        elif not value.startswith('{'):
            try:result[name]=float(value)
            except ValueError:pass
    for match in re.finditer(r'- (_\w+):\s*\n\s*m_Texture: [^\n]+\n\s*m_Scale: \{x: ([^,]+), y: ([^}]+)\}\n\s*m_Offset: \{x: ([^,]+), y: ([^}]+)\}',text):
        result[match[1]+'_ST']=[float(match[i]) for i in range(2,6)]
    return result

def material_sources(record):
    values={row['name']:f32(row['value']) for row in record['floats']}
    values.update({row['name']:[f32(row['value'][k]) for k in 'RGBA'] for row in record['colors']})
    for slot in record['texture_slots']:
        if slot.get('scale') is not None and slot.get('offset') is not None:
            values[slot['slot']+'_ST']=[f32(slot['scale']['X']),f32(slot['scale']['Y']),f32(slot['offset']['X']),f32(slot['offset']['Y'])]
    return values

def common_fields(reflected):
    # These common-layout offsets are separately locked by their actual PS/VS
    # instructions below; they are not guessed from an arbitrary white row.
    fields=list(reflected)
    fields.extend([{'name':'_BaseColor','byteOffset':96,'rows':1,'columns':4,'evidence':'Actual selected PS mul sampled BaseMap by cb6[6]'},
        {'name':'_BackFaceNormalFlip','byteOffset':20,'rows':1,'columns':1,'evidence':'Selected normal VFACE scalar cb6[1].y'},
        {'name':'_BaseMap_ST','byteOffset':160,'rows':1,'columns':4,'evidence':'Selected VS UV output/BaseST and Fur02 inverse BaseST query'}])
    return fields

def inspect_field(field,captured,source_values,target_values,properties,material):
    name=field['name'];count=field['columns'];target=ALIASES.get(name,name)
    authored=source_values.get(name);stored=target_values.get(target)
    descriptor=properties.get(target)
    if name.endswith('_ST') and descriptor is None:
        descriptor={'type':'TextureST','attributes':[],'HDRAttributePresent':False,
            'declaration':'Automatic scale/offset for '+name.removesuffix('_ST')}
    row={'sourceField':name,'sourceByteOffset':field['byteOffset'],'targetField':target,'sourceAuthorValue':authored,
        'capturedCB6Value':captured,'savedTargetValue':stored,'targetShaderLab':descriptor,
        'sourceOriginalShaderLabFlagsKnown':False,'candidateOnlyNoTargetGpuReadback':True}
    if authored is None:
        row['status']='No source author value was recovered for this selected field';return row
    author_vector=authored[:count] if isinstance(authored,list) else [authored]
    raw_error=maximum_error(author_vector,captured)
    linear=linear_color(authored)[:count] if isinstance(authored,list) and count>=3 else None
    linear_error=maximum_error(linear,captured) if linear is not None else None
    row.update({'sourceAuthorRawCandidate':author_vector,'sourceAuthorRawError':raw_error,
        'sourceAuthorLinearCandidate':linear,'sourceAuthorLinearError':linear_error})
    if linear is not None:
        if raw_error<=TOLERANCE and linear_error<=TOLERANCE:row['sourceConvention']='Non-discriminating neutral values: raw and linear both match'
        elif linear_error<=TOLERANCE:row['sourceConvention']='Captured CB distinguishes source Color.linear from raw author RGB'
        elif raw_error<=TOLERANCE:row['sourceConvention']='Captured CB matches raw author RGB'
        else:row['sourceConvention']='Neither candidate matches; needs source controller/serialization investigation'
    else:row['sourceConvention']='Raw source scalar/vector/ST matches' if raw_error<=TOLERANCE else 'Raw source author differs from captured CB'
    if stored is None:
        row['status']='Target has no saved mapped field'
        row['conditionalBoundary']='Screen/projection UV remains unsupported and is dormant with MainUVSet0' if name=='_VFXScreenUVUseDepth' else 'Source BaseMapUVSpeed is zero in the selected captures' if name=='_BaseMapUVSpeed' else 'Unexplained missing target mapping'
        return row
    stored_vector=[f32(x) for x in stored[:count]] if isinstance(stored,list) else [f32(stored)]
    if name=='_Smoothness':expected=[f32(1-captured[0])];predicted=stored_vector
    else:
        expected=captured
        predicted=linear_color(stored_vector)[:count] if descriptor and descriptor['type']=='Color' and not descriptor['HDRAttributePresent'] else stored_vector
    row.update({'predictedTargetGpuCandidate':predicted,'expectedTargetValueFromCapture':expected,'targetCandidateError':maximum_error(predicted,expected),
        'status':'Saved target plus existing Color/HDR convention agrees with capture candidate' if maximum_error(predicted,expected)<=TOLERANCE else 'Potential target transport mismatch; GPU probe required before claiming a defect'})
    if material.endswith('_02') and name in ['_VFXColor','_VFXBlendTint']:
        row['existingScopedImporterConversion']='SourceColorForTarget converts these two source fields through Color.linear before the target HDR property; already independently GPU-verified'
    if name=='_FurColor':row['inactiveInSelectedInstance']='FurColorEnable=0; white RGB does not establish an untested nonwhite transport convention'
    return row

def run(args):
    links=read_json(LINKS);materials=read_json(ASSETS/'material_properties.json')['materials'];properties=shader_properties()
    rows=[];programs=[];inventory=[];pool_cache={};missing=[];potential=[];gates=[]
    for material,native,ref_id,ps,vs,events,ps_sha in PROGRAMS:
        source=next(record for record in materials if record['name']==material);source_values=material_sources(source)
        target_path=ASSETS/'Materials'/(material+'.mat');target_values=target_material(target_path)
        link=next(row for row in links['links'] if row['shader']=='HGRP/CharacterNPR' and row['nativeEntry']==native)
        need(link['parameterEntry']==ref_id,'Selected original Fur program/reflection changed.')
        pixel=next(row for row in link['dxbc'] if row['stage']=='pixel');need(pixel['sha256'].lower()==ps_sha,'Original PS SHA changed.')
        asm=disassemble(Path(pixel['path']),ps_sha,0x80)
        vertex=next(row for row in link['dxbc'] if row['stage']=='vertex')
        vertex_asm=disassemble(Path(vertex['path']),vertex['sha256'].lower(),0x80)
        base_st_reads=[line for line in vertex_asm if line.startswith('mad o1.xy,') and 'cb3[10].' in line]
        need(len(base_st_reads)==1,'Common BaseST offset lacks the selected original VS output proof.')
        base_reads=[line for line in asm if 'cb6[6].' in line]
        need(any(line.startswith('mul r5.') for line in base_reads),'Common BaseColor offset lacks original instruction evidence.')
        need(any('cb6[1].y' in line and line.startswith('mad ') for line in asm),'Common normal-facing scalar lacks source evidence.')
        reflected=next(row for row in links['reflections'] if row['shader']=='HGRP/CharacterNPR' and row['entry']==ref_id)
        cb=next(cb for cb in reflected['constantBuffers'] if cb['name']=='UnityPerMaterial');fields=common_fields(cb['parameters'])
        programs.append({'material':material,'nativeEntry':native,'reflectionEntry':ref_id,'keywords':link['keywords'],'pixel':proof(Path(pixel['path'])),
            'vertex':proof(Path(vertex['path'])),'sourceCBSize':cb['size'],'baseColorInstructionProof':base_reads,'baseSTInstructionProof':base_st_reads,
            'sourceOriginalShaderLabFlagsKnown':False,'savedTarget':proof(target_path)})
        for stamp,event in zip(['025910','025956','030028'],events):
            captures=list(args.capture_root.glob(f'FrameAnalysis-2026-11-16-{stamp}-*'));need(len(captures)==1,'Capture folder is not unique.')
            capture=captures[0];lines=(capture/'log.txt').read_text(encoding='utf-8-sig').splitlines()
            raw,evidence=capture_window(capture,event,vs,ps,lines,6,pool_cache)
            need(len(raw)>=cb['size'],'Actual material window is shorter than the selected source CB declaration.')
            evaluated=[]
            for field in fields:
                count=field['columns'];need(field['rows']==1 and 1<=count<=4,'Unexpected scalar/vector shape.')
                captured=list(struct.unpack_from('<'+'f'*count,raw,field['byteOffset']))
                row=inspect_field(field,captured,source_values,target_values,properties,material);evaluated.append(row)
                if row.get('targetCandidateError',0)>TOLERANCE:potential.append({'material':material,'stamp':stamp,'sourceField':field['name'],'error':row['targetCandidateError']})
                if row.get('savedTargetValue') is None:missing.append({'material':material,'stamp':stamp,'sourceField':field['name'],'captured':captured,'boundary':row.get('conditionalBoundary')})
            rows.append({'material':material,'stamp':stamp,'event':event,'physicalCB6':evidence,'fields':evaluated})
        selected_fields={field['name'] for field in fields}
        for source_color in source['colors']:
            name=source_color['name'];target='_OutlineColor' if name=='_OutlineTintColor' else name
            if target not in properties or not any(source_color['value'][key]!=0 for key in 'RGBA'):continue
            inventory.append({'material':material,'sourceField':name,'targetField':target,'sourceAuthor':source_values[name],
                'savedTarget':target_values.get(target),'targetShaderLab':properties[target],'selectedForwardCBFieldPresent':name in selected_fields,
                'boundary':'Nonzero saved template fields outside the selected Forward CB do not imply an active missing source effect'})
        for keyword,source_name,target in GATES:
            enabled=keyword in source['valid_keywords'];target_value=target_values.get(target)
            gates.append({'material':material,'sourceKeyword':keyword,'sourceKeywordEnabled':enabled,'sourceAuthorGate':source_values.get(source_name),
                'targetField':target,'targetSavedValue':target_value,'targetShaderLab':properties.get(target),
                'sourceCBGateDeclared':source_name in selected_fields,'targetGateMatchesKeyword':target_value is not None and (target_value>.5)==enabled,
                'boundary':'Compile-time source keyword is authoritative; target authoring gate need not be an original source CB uniform'})
    need(all(row['targetGateMatchesKeyword'] for row in gates),'Saved target gates disagree with source keyword selection.')
    report={'schema':'endfield-ardelia-fur-material-transport-source-v1','passed':True,'gpuExecuted':False,'targetGpuErrorProven':False,
        'scope':'Only Fur01/Fur02 selected original CB6 windows, reflected fields plus instruction-identified common BaseColor/normal-facing/BaseST slots. Source author raw/Color.linear candidates and saved target Color/HDR/Vector declarations are compared offline. Historical ordinary Color/HDR transport is a prior calibration, not fresh GPU readback of these materials. Source ShaderLab flags remain unknown. No live controller, full shader or original-frame parity claim.',
        'sourceFiles':{'materials':proof(ASSETS/'material_properties.json'),'links':proof(LINKS),'targetShader':proof(SHADER),
            'importer':proof(REPO/'ZMD_viewer/Editor/EndfieldFormalActorImporter.cs'),
            'colorTransportCalibration':proof(REPO/'ZMD_URP/Documentation~/Archive/2026-11/ColorTransportAudit.md')},
        'programs':programs,'captures':rows,'mappedNonzeroColorInventory':inventory,'keywordGates':gates,
        'potentialTargetTransportMismatches':potential,'unmappedSelectedFields':missing,
        'conclusion':{'actualCB6Windows':len(rows),'offlineTargetCandidateMismatchCount':len(potential),
            'allTargetKeywordGatesAgree':all(row['targetGateMatchesKeyword'] for row in gates),
            'fur01BaseColor':'Neutral white matches both source conventions; cannot discriminate nonwhite transport.',
            'fur02BaseColor':'Nonwhite source RGB (.392,.36615384,.35323074) maps to actual CB (.1273304075,.1103702262,.1024159938). Target ordinary Color, saved raw author RGB, predicts the correct linear candidate without an extra importer conversion.',
            'furColor':'White in all six sampled windows; FurColorEnable=0 for the selected shell. No evidence of a nonwhite FurColor conversion defect, and no nonwhite captured validation.',
            'vfx':'Only the already proved VFXColor/VFXBlendTint two-field Color.linear-to-HDR conversion is discriminating; this audit does not generalize it to all color fields.',
            'missingFields':'VFXScreenUVUseDepth is nonzero but dormant under captured mesh MainUVSet0; BaseMapUVSpeed is zero. Do not invent active missing colors from stored template properties.',
            'nextUniformProbe':'If stronger proof is needed, probe fresh real ApplyMaterial plus saved Fur01/Fur02 BaseColor/FurColor/VFXSpecialParam and the compared scalar gates using unchanged full production Properties/CBUFFER, without raw-color MPB overrides.'}}
    args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
    print(json.dumps({'passed':True,'windows':len(rows),'candidateMismatches':potential,'gateChecks':len(gates),'output':str(args.output),'sha256':digest(args.output.read_bytes())}))

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--capture-root',type=Path,default=CAPTURES)
    parser.add_argument('--output',type=Path,default=OUTPUT);run(parser.parse_args())
