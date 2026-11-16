"""Build a local-only, exact LitEffect surface binding contract on the CPU.

This does not import materials, choose a lighting substitute, run Unity, or use
the GPU. Original identities/values remain in the specified ignored work file.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path
import re

import validate_endfield_liteffect as oracle

CHANNELS = {
    '_BaseColorMap':'RGBA: RGB albedo and A parallax mask',
    '_NormalMap':'R * A and G: signed XY; reconstruct Z before NormalScale',
    '_MROMap':'R metallic, G roughness, B occlusion, A selectable parallax mask',
    '_ParallaxMap':'G: radiance interpolation pattern after ray intersection',
    '_EmissiveMap':'R main emission and instance threshold; G/B/A channel emission',
    '_ParallaxMaskMap':'R: untransformed UV1 independent mask',
    '_ParallaxNoiseMap':'R: ray-march height; explicit gradients from UV0',
}
SHADER_IDENTITY = 'CAB-2c811ef28608ab220ecdb5c4e0629d2d:6428594484694422749'
IMPLICIT_CBUFFER_FIELDS = {
    '_EmissiveNoMapUseFresnel', '_EmissiveFresnelBias', '_EmissiveFresnelPower',
    '_EmissiveFresnelVertexG', '_EmissiveFresnelUseVertexNormal', '_EmissiveFresnelColor',
}


def build(audit_path, helper_path):
    audit=oracle.read(audit_path)
    shader=next(s for s in audit['shaderSources'] if s['identity']['name']=='HGRP/LitEffect')
    if shader['identity']['cab']+':'+shader['identity']['pathId']!=SHADER_IDENTITY:
        raise ValueError('Exact original LitEffect shader identity changed.')
    props={p['m_Name']:p for p in shader['propertyDefaults']['m_Props']}
    helper=helper_path.read_text(encoding='utf-8-sig')
    helper_fields=oracle.fields(helper)
    links={p['nativeEntry']:p for p in audit['links'] if p['shader']=='HGRP/LitEffect'}
    if set(links)!={229,232,288,334,337,393}:
        raise ValueError('Exact six original HGBuffer candidates changed.')
    sources={d['nativeEntry']:d for d in audit['decompiled']
        if d['shader']=='HGRP/LitEffect' and d['stage']=='pixel'}
    programs=[]
    for entry,link in sorted(links.items()):
        # Ordinary candidates use the same semantic expressions and texture
        # slots as their SRP peers, but keep their own original PS/hash/layout.
        symbol_entry=entry if entry in sources else {229:334,232:337,288:393}[entry]
        text=Path(sources[symbol_entry]['symbolOutput']).read_text(encoding='utf-8-sig')
        textures=dict((name,int(slot)) for name,slot in re.findall(
            r'Texture2D<float4>\s+(\w+)\s*:\s*register\(t(\d+)\)',text))
        samplers=dict((name,int(slot)) for name,slot in re.findall(
            r'SamplerState\s+(\w+)\s*:\s*register\(s(\d+)\)',text))
        if not textures or set(textures)!=set(samplers) or not set(textures)<=set(CHANNELS):
            raise ValueError(('Unexpected original PS texture/sampler semantics',entry))
        original=next(s for s in link['native']['dxbc'] if s['stage']=='pixel')
        if oracle.sha(original['path'])!=original['sha256']:
            raise ValueError('Original PS hash differs.')
        cb=next(b for b in link['reflection']['constantBuffers'] if b['name']=='UnityPerMaterial')
        params=[]
        for p in cb['parameters']:
            name=p['name']
            if name not in helper_fields:
                # VAT controls belong to the unimplemented original VS input
                # adapter, not to this PS surface helper.
                if entry not in (288,393):
                    raise ValueError(('Unmapped non-VAT material parameter',entry,name))
                continue
            prop=props.get(name)
            if prop is None and name.endswith('_ST'):
                prop=props.get(name[:-3])
            if prop is None:
                if name in IMPLICIT_CBUFFER_FIELDS:
                    params.append(dict(name=name,sourceByteOffset=p['byteOffset'],sourceMetadataType=p['type'],
                        uploadWireType='float32',helperField=name,helperType=helper_fields[name],
                        sourcePropertyType=None,sourcePropertyFlags=None,sourceDefault=[0, 0, 0, 0],
                        sourcePropertyPresent=False,sourceDefaultProvenance='Implicit native cbuffer zero; no serialized material property',
                        colorConversion='none',adapter='Keep zero unless a separately recovered native cbuffer value exists; do not invent a UI property.'))
                    continue
                raise ValueError(('Missing source property/default',entry,name))
            integer=p['type']==5
            if p['type'] not in (0,5) or integer!=(helper_fields[name]=='uint'):
                raise ValueError(('Source/helper parameter wire type differs',entry,name))
            params.append(dict(name=name,sourceByteOffset=p['byteOffset'],sourceMetadataType=p['type'],
                uploadWireType='uint32' if integer else 'float32',helperField=name,
                helperType=helper_fields[name],sourcePropertyType=prop['m_Type'],
                sourcePropertyFlags=prop['m_Flags'],sourceDefault=prop['m_DefValue'],sourcePropertyPresent=True,
                colorConversion='sRGB-to-linear RGB once; preserve alpha' if prop['m_Type']==0 else 'none',
                adapter=('Convert source numeric material value to integer before upload; source PS clamps at 20. '
                    'Do not bitcast Float32 material storage as integer or apply the source UI range as a new clamp.') if integer
                    else 'Copy by original uniform name; do not copy original cbuffer bytes into a new layout.'))
        programs.append(dict(nativeEntry=entry,parameterEntry=link['parameterEntry'],passName=link['passName'],
            keywords=link['native']['keywords'],originalPS=original,materialBufferBytes=cb['size'],
            materialParameters=params,unusedHelperFields=sorted(set(helper_fields)-{p['name'] for p in params}),
            textures=[dict(name=name,textureSlot=slot,samplerSlot=samplers[name],channels=CHANNELS[name],
                sourceDefault=props[name]['m_DefTexture']['m_DefaultName'],
                sampling='SampleGrad; UV0 coarse derivatives * GlobalMipBiasPow2' if name=='_ParallaxNoiseMap'
                    else 'SampleBias; original GlobalMipBias plus NormalBiasReverse only for NormalMap')
                for name,slot in sorted(textures.items(),key=lambda p:p[1])],
            runtimeGlobalKeywordSelectionVerified=False,originalVSOrVATVerified=False))
    materials={m['identity']:m for m in audit['materials'] if m['shader']['name']=='HGRP/LitEffect'}
    material_rows=[]
    for material in materials.values():
        assigned={t['slot']:t for t in material['textures']}
        candidate_entries=[c['nativeEntry'] for c in material['candidates']]
        consumed=set(t['name'] for p in programs if p['nativeEntry'] in candidate_entries for t in p['textures'])
        resolved=[]
        for name in sorted(consumed):
            binding=assigned.get(name)
            pointer=binding.get('identity') if binding else None
            if pointer is not None and not pointer.get('key'):
                raise ValueError('Unresolved nonnull exact texture pointer.')
            resolved.append(dict(name=name,identity=pointer,assigned=pointer is not None,
                sourceDefault=None if pointer is not None else props[name]['m_DefTexture']['m_DefaultName'],
                scale=binding.get('scale') if binding else dict(x=1,y=1),
                offset=binding.get('offset') if binding else dict(x=0,y=0),channels=CHANNELS[name]))
        material_rows.append(dict(name=material['name'],identity=material['identity'],keywords=material['keywords'],
            candidates=candidate_entries,sourceTree=material['sourceTree'],textures=resolved,
            authoredMarchCount=material['floats'].get('_ParallaxMarchNum',props['_ParallaxMarchNum']['m_DefValue'][0]),
            requiresOriginalVatVertexAdapter='_VAT_SOFTBODY' in material['keywords'],
            withheldUntilLightingAdapterReviewed=True,productionMaterialCreated=False))
    if len(material_rows)!=7:
        raise ValueError('Expected exactly seven unique exact LitEffect materials.')
    return dict(schema='endfield-liteffect-surface-bindings-v1',audit=str(audit_path),auditSHA256=oracle.sha(audit_path),
        helper=str(helper_path),helperSHA256=oracle.sha(helper_path),shaderIdentity=SHADER_IDENTITY,
        programs=programs,materials=material_rows,
        frames=dict(matrixAndViewport=['_InvViewProjMatrix','_ViewMatrix','_ScreenSize','unity_OrthoParams','_WorldSpaceCameraPos_Internal'],
            sourceGlobal=['_GlobalMipBias','_GlobalMipBiasPow2','_ExposureWithMiscParams.y','_VFXParams0','_VFXParams2'],
            sourcePerDraw=['ObjectToWorld row3.xyz: parallax random phase','unity_LODFade.yz: motion/TAA reset',
                'Float4x5_Param0.x / row11.x: emissive disable','Float4x5_Param2 / row13: emissive color override',
                'Float4x5_Param4 / row15: emissive albedo override'],
            inputVaryings=['source UV0/UV1','vertex normal and tangent handedness','vertex color G',
                'current/previous nonjitter clip XYW','SV_Position','SV_IsFrontFace','SRP instance index where applicable'],
            profile=['_UseSubsurfaceProfile','_TerrainSubsurfaceProfileInt (numeric float then source uint conversion)'],
            originalRuntimeValuesVerified=False),
        integration=dict(gbufferTargets=5,originalAttachmentFormatsVerified=False,
            target0IsFinalColor=False,originalDeferredConsumerImplemented=False,
            characterLightingSubstitutionAllowed=False,vatVertexAdapterImplemented=False,
            surfaceHelperNumericalEvidence='Separate immutable oracle manifests/results; this binding table alone proves no rendering parity.',
            sceneOrRuntimeModified=False))


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--audit',type=Path,default=oracle.DEFAULT_AUDIT)
    parser.add_argument('--helper',type=Path,default=oracle.DEFAULT_HELPER)
    parser.add_argument('--output',type=Path,required=True)
    args=parser.parse_args()
    contract=build(args.audit,args.helper)
    encoded=json.dumps(contract,ensure_ascii=False,indent=2,allow_nan=False)+'\n'
    if args.output.exists() and args.output.read_text(encoding='utf-8')!=encoded:
        raise ValueError('Refusing a changed existing binding contract; use a new evidence file.')
    args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(encoded,encoding='utf-8')
    if oracle.read(args.output)!=contract:
        raise ValueError('Binding contract readback differs.')
    print(json.dumps(dict(materials=len(contract['materials']),programs=len(contract['programs']),
        output=str(args.output),sha256=oracle.sha(args.output),gpuCreated=False,productionMaterialCreated=False)))


if __name__=='__main__':main()
