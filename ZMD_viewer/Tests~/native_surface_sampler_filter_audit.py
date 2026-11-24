#!/usr/bin/env python3
"""Recheck existing original/stock/runtime sampler evidence, without GPU work."""
from pathlib import Path
import argparse
import hashlib
import json
import UnityPy

from ardelia_captured_lighting_audit import need, one, proof
from outline_material_inputs_audit import CAPTURES, LINKS, PROJECT, read

REPO=Path(__file__).resolve().parents[2]
CALIBRATION=Path('D:/ZMD_unpack/work/cloth_cube_contract_bilinear_20261114/source-sampler-contract.json')
OUT=PROJECT/'TestResults/ArdeliaFurSource/native-surface-sampler-filter-audit.json'


def locked(record):
    p=Path(record['path'])
    need(p.exists(), 'Required primary sampler evidence missing: '+str(p))
    need(hashlib.sha256(p.read_bytes()).hexdigest().upper()==record['sha256'].upper(), 'Primary sampler evidence changed: '+str(p))
    return proof(p)


def run():
    calibration=read(CALIBRATION)
    need(calibration['passed'], 'Original selected sampler calibration failed')
    stock={key:locked(calibration[key]) for key in ['stockUnityBuild','stockBuilderSource','stockBundle','stockSource']}
    build=read(Path(calibration['stockUnityBuild']['path']))
    need(build['passed'] and build['unity']=='6000.3.15f1', 'Wrong stock Unity compiler calibration')
    bundle=UnityPy.load(calibration['stockBundle']['path'])
    shader=one((obj.read_typetree() for obj in bundle.objects if obj.type.name=='Shader'), 'One stock calibration shader required')
    encoded=shader['m_ParsedForm']['m_SubShaders'][0]['m_Passes'][0]['progFragment']['m_CommonParameters']['m_Samplers']
    need([x['sampler'] for x in encoded]==[84,85,86], 'Stock point/linear/trilinear codes changed')
    source_text=Path(calibration['stockSource']['path']).read_text(encoding='utf-8-sig')
    need(all('SamplerState sampler_'+name+';' in source_text for name in ['PointClamp','LinearClamp','TrilinearClamp']),
         'Stock sampler declarations changed')
    links=read(LINKS)
    pregp=PROJECT/'TestResults/ArdeliaFurSource/pregb-depth-order-source-manifest.json'
    pregb=read(pregp)
    need(pregb['passed'] and pregb['drawCount']==10, 'Ten original Ardelia PreGB draws required')
    source_shaders={x['path'].split('shader_inline_recovery_v1')[-1].replace('\\','/').split('/')[1]:Path(x['path'])
                    for x in pregb['sourceShaderLab']}
    selected=[]
    for draw in pregb['draws']:
        name=draw['sourceShader']
        metadata_path=source_shaders[name.replace('/','_')]
        metadata=read(metadata_path)
        for original in draw['sourceNativeLinks']:
            link=one((x for x in links['links'] if x['shader']==name and x['nativeEntry']==original['nativeEntry']),
                     'Exact PreGB native link missing')
            need(link['parameterEntry']==original['parameterEntry'] and link['passName']=='PreGBuffer', 'Original PreGB link changed')
            ref=one((x for x in links['reflections'] if x['shader']==name and x['entry']==original['parameterEntry']),
                    'Selected PreGB parameter missing')
            sampler=one((b for s in ref['descriptorSets'] for b in s['bindings']
                         if b['name']=='s_linear_repeat_sampler' and b['descriptorType']==0), 'Original repeat sampler missing')
            need(sampler['packedInfo']==0x10001 and (sampler['packedBinding']>>16)&255!=255,
                 'Selected PreGB repeat sampler is not active calibrated filter1/repeat0')
            program=metadata['m_SubShaders'][link['subshaderIndex']]['m_Passes'][link['passIndex']][link['metadataStage']]
            native=program['m_PlayerSubPrograms'][link['playerSlot']][link['playerRow']]
            need(native['m_BlobIndex']==link['nativeEntry'], 'Exact serialized row changed')
            common=program['m_CommonParameters']['m_Samplers']
            need(any(x['sampler']==1 for x in common), 'Original serialized static Repeat1 missing')
            selected.append({'event':draw['sourceEvent'],'shader':name,'native':link['nativeEntry'],
                'reflection':original['parameterEntry'],'reflectionSHA256':ref['sha256'],
                'serializedShader':proof(metadata_path),'descriptor':sampler,'commonStaticSamplers':common,
                'filterCode':sampler['packedInfo']&3,'wrapCodes':[(sampler['packedInfo']>>s)&3 for s in [2,4,6]]})
    # The Fur selected original adds VS s0 / PS s1 to the same encoded contract.
    fur_ref=one((x for x in links['reflections'] if x['shader']=='HGRP/CharacterNPR' and x['entry']==198), 'Ardelia Fur198 missing')
    fur_sampler=one((b for s in fur_ref['descriptorSets'] for b in s['bindings'] if b['name']=='s_linear_repeat_sampler'), 'Fur repeat missing')
    need(fur_sampler['packedInfo']==0x10001, 'Ardelia Fur filter contract changed')
    gpu_path=PROJECT/'TestResults/AkekuriFurNative/fur-sampling-gpu.json'
    gpu=read(gpu_path)
    need(gpu['passed'] and len(gpu['rows'])==11 and all(x['maxError']==0 for x in gpu['rows']), 'Current Viewer Fur sampler report failed')
    discrimination=[]
    for name,lod in [('point mip below half',1.25),('point mip above half',1.75),('fractional actor bias',2.65)]:
        row=one((x for x in gpu['rows'] if x['name']==name), 'Fractional mip control missing')
        actual=row['actual']['x'];trilinear=lod*16/255
        need(abs(actual-trilinear)>.015, 'Existing GPU result does not discriminate mip-point from trilinear')
        discrimination.append({'name':name,'effectiveLodFromFrozenHelper':lod,'actualR':actual,
            'expectedPointR':row['expected']['x'],'idealTrilinearCountermodelR':trilinear,'pointVsTrilinearSeparation':abs(actual-trilinear)})
    capture=one(CAPTURES.glob('FrameAnalysis-2026-11-16-025956-*'), 'Unique selected capture required')
    log=capture/'log.txt'
    live_created='CreateSamplerState(' in log.read_text(encoding='utf-8-sig')
    need(not live_created, 'A live sampler creation capture now exists; inspect it instead of assuming metadata')
    old_gpu=Path(calibration['independentLinearGpuProbe']['path'])
    return {'schema':'endfield-native-surface-sampler-filter-evidence-v1','passed':True,'GPUExecuted':False,
        'scope':'Read-only revalidation of original static sampler metadata, retained stock Unity bundle and prior actual Viewer mip-sentinel report. No new GPU, source live sampler descriptor, full-frame or current compiled-program identity claim.',
        'extractor':proof(Path(__file__)),'originalCalibrationReport':proof(CALIBRATION),'exactProgramLinks':proof(LINKS),
        'sourceContract':{'selectedPreGB':selected,'sourceDraws':10,'nativeLinkRows':len(selected),
            'ArdeliaFur198':fur_sampler,'authoredFilter':'MinMagLinearMipPoint','address':'Repeat',
            'proof':'Source static integer1 and descriptor packedInfo0x10001. Filter low2bits1 is independently calibrated against stock linear85 vs point84 vs trilinear86; repeat wraps are0 rather than clamp1.',
            'notFromTextureSettings':True},
        'stockCompiler':{'unity':'6000.3.15f1','primaryFiles':stock,'rereadBundleShaderName':shader['m_ParsedForm']['m_Name'],
            'rereadSamplerCodes':encoded,'calibrationMeaning':'Named inline PointClamp/LinearClamp/TrilinearClamp compile to84/85/86. The low filter code1 is not inferred from the word linear alone.'},
        'currentViewerGpu':{'report':proof(gpu_path),'cases':11,'maxError':0,'mipDiscrimination':discrimination,
            'helper':proof(REPO/'ZMD_viewer/Tests~/Editor/EndfieldFurSamplingProbe.cs'),
            'probeShader':proof(REPO/'ZMD_viewer/Tests~/Editor/EndfieldFurSamplingProbe.shader'),
            'meaning':'Production Fur sampling functions include actual NativeSampling and Unity GlobalSamplers sampler_LinearRepeat. Synthetic authored mip tags choose nearest single mip at fractionalLOD; spatial controls prove linear min/mag and Repeat seam. Texture objects intentionally use Trilinear/Clamp or Point/Clamp.',
            'boundary':'Existing report does not freeze a production shader/binary SHA. Current source references and old observed values are re-read, not silently promoted to a new run. Trilinear values here are an ideal countermodel, not new GPU draws.'},
        'currentProduction':{'nativeSampling':proof(REPO/'ZMD_URP/Runtime/Shaders/EndfieldNativeSampling.hlsl'),
            'globalSamplers':proof(PROJECT/'Library/PackageCache/com.unity.render-pipelines.core@648b47f96bf1/ShaderLibrary/GlobalSamplers.hlsl'),
            'finding':'No mip-filter gap found for the selected source code1 / current Unity sampler_LinearRepeat path. Core only declares the inline sampler; the stock bundle and actual fractional-mip GPU observations supply filter evidence.'},
        'remainingUnknowns':{'sourceCaptureLog':proof(log),'liveSamplerCreationDescriptorCaptured':live_created,
            'sourceLiveD3D11SamplerDescProven':False,
            'description':'Game captures export sampler handles, not D3D11_SAMPLER_DESC creation/readback. The defensible source claim is the recovered compiled static sampler contract. Do not label it an independently captured live device descriptor.',
            'historicalIndependentCubeGpuFileStillPresent':old_gpu.exists(),
            'oldPath':str(old_gpu),'historicalBoundary':'The old separate ZMD_URP UnityProject cube raw report has been deleted. Retained calibration JSON embeds its observation, but this audit does not treat the missing file as a rechecked primary source; current sole Viewer Fur report is the available GPU evidence.'},
        'runnerNamingTrap':'Historical native runner LinearRepeat/LinearClamp aliases used MinMagMipLinear. Explicit recovered MinMagLinearMipPoint states fixed earlier controls; never infer sampler filter from these old aliases.'}


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--output',type=Path,default=OUT);args=parser.parse_args()
    result=run();args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8')
    print(json.dumps({'passed':True,'sourceDraws':10,'sourceLinkRows':len(result['sourceContract']['selectedPreGB']),
        'sourceFilter':'MinMagLinearMipPointRepeat','currentViewerGpuCases':11,'liveSamplerDescriptorProven':False,'GPUExecuted':False}))


if __name__=='__main__':main()
