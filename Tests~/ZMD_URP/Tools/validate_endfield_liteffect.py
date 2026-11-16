"""Prepare an unchanged-DXBC five-MRT LitEffect surface oracle without a GPU.

Default: CPU compilation, source identity and constant-buffer byte checks only.
--execute: explicitly create an offscreen D3D11 device in the isolated runner.
No Unity process is started. All game bytecode and generated data stay in work/.
Original deferred lighting and VAT vertex animation are separate interfaces.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
from pathlib import Path
import re
import struct
import subprocess

import validate_endfield_refract as support

DEFAULT_AUDIT = support.DEFAULT_AUDIT
DEFAULT_RUNNER = support.DEFAULT_RUNNER
DEFAULT_HELPER = Path(__file__).resolve().parents[1] / 'Shaders/EndfieldLitEffectSurface.hlsl'
W, H = 32, 32
PROFILES = ['authored', 'surface-controls', 'march-three', 'march-capped', 'mask-map',
            'mask-channel', 'parallax-closed', 'ortho-backface', 'emissive-controls',
            'emissive-fresnel', 'motion-profile', 'parallax-hdr']
BOUNDARY = ('Unmodified original LitEffect HGBuffer PS DXBC versus an independent surface/parallax/emissive '
    'and five-MRT packing helper. Controlled interpolants, exact metadata offsets and typed raw cbuffer uploads, '
    'single-mip float synthetic material textures and original black defaults for absent parallax noise/mask. '
    'MRT0 is emitted radiance, not final lighting. No production edits, original VS/VAT/geometry/skinning, '
    'particle simulation, captured global-keyword selection, compressed texture/mip parity, blend/depth/stencil, '
    'original deferred-light consumer, scene integration or full-frame parity is certified.')
read, write, sha, lit = support.read, support.write, support.sha, support.lit


def fields(helper):
    body = helper.split('struct EndfieldLitEffectParameters', 1)[1].split('};', 1)[0]
    result = {}
    for typ, declaration in re.findall(r'\b(float4|float|uint)\s+([^;]+);', body):
        for name in declaration.split(','):
            name = name.strip()
            if not re.fullmatch(r'_[A-Za-z0-9_]+', name):
                raise ValueError(('Unsupported helper field declaration', name))
            result[name] = typ
    return result


def values(material, shader, profile):
    v = support.source_values(material, shader)
    # These globals are a declared controlled experiment, not recovered runtime
    # values. Source Color properties are linearized by metadata before any
    # synthetic upload-space overrides below.
    v.update(_GlobalMipBias=-0.47, _GlobalMipBiasPow2=2**-0.47,
        _VFXParams0=[0.23, -0.13, 0.31, 1.37], _VFXParams2=[0.1, -0.2, 2.7, 0.19],
        _WorldSpaceCameraPos_Internal=[0.17, -0.21, 3.4, 1],
        _ExposureWithMiscParams=[1, 1.23, 0, 0], unity_OrthoParams=[0, 0, 0, 0],
        _UseSubsurfaceProfile=0, _TerrainSubsurfaceProfileInt=0,
        unity_LODFade=[1000, 0.04, 0.02, 0], instanceIndex=0,
        objectTranslation=[0.13, -0.31, 0.21],
        instanceEmissiveColor=[0.41, 0.27, 0.59, 0],
        instanceEmissiveAlbedo=[1, 1, 1, 0], instanceEmissionDisable=0,
        vertexNormal=[0.07, 0.11, 0.991], tangent=[0.989, -0.03, -0.067, 1],
        vertexColorG=0.61, currentClip=[0.23, -0.17, 1.13], previousClip=[0.19, -0.11, 1.07])
    if profile != 'authored':
        v.update(_ParallaxAnimSpeed=1.7, _ParallaxAnimRandom=0.73,
            _ParallaxColor=[3.1, 1.9, 0.7, 1], _ParallaxColorDark=[0.17, 0.09, 0.23, 1],
            _ParallaxMinBrightness=0.23, _ParallaxFresnelStrength=2.7,
            _ParallaxIgnorePostExposure=0, _ParallaxCharPos=1,
            _ParallaxBrightOuterRadius=2.3, _ParallaxBrightInnerRadius=0.7,
            _ParallaxBrightStrength=0.41, _ParallaxNoiseMapTilling=1.3,
            _ParallaxTilling=2.7, _ParallaxMapUVType=0.23,
            _BaseColor=[0.73, 0.51, 0.87, 0.81], _BaseColorBrighterScale=1.13,
            _BaseColorTintCover=0.23, _BaseUVSet=0.31, _BasePbrMapUVSet=0.71,
            _BaseColorMap_ST=[1.17, 0.83, 0.13, -0.17], _NormalMap_ST=[0.91, 1.19, -0.07, 0.09],
            _NormalScale=0.63, _RoughnessMin=0.13, _RoughnessMax=0.87,
            _Metallic=0.61, _BaseTextureMapCount=1.67, _OcclusionStrength=0.47,
            _AntiFlicker=0.23, _TaauMaskModeValue=0.31)
    if profile == 'march-three':
        v.update(_ParallaxMarchNum=3, _ParallaxStrength=0.19, _ParallaxMapUVType=1)
    elif profile == 'march-capped':
        v.update(_ParallaxMarchNum=37, _ParallaxStrength=0.31, _ParallaxMapUVType=0)
    elif profile == 'mask-map':
        v.update(_UseParallaxMask=0.67, _BaseColor=[0.73, 0.51, 0.87, 0.43])
    elif profile == 'mask-channel':
        v.update(_UseParallaxMask=0, _ParallaxMaskChannel=1.63, _ParallaxMaskByLayerBlend=0.27)
    elif profile == 'parallax-closed':
        v.update(_UseParallaxMask=0, _ParallaxMaskByLayerBlend=1)
    elif profile == 'ortho-backface':
        v.update(unity_OrthoParams=[0, 0, 0, 1], _TwoSidedNormal=1,
            vertexNormal=[0.11, -0.93, 0.31], tangent=[0.97, 0.13, 0.09, -1])
    elif profile in ('emissive-controls', 'emissive-fresnel'):
        v.update(_EmissiveColor=[1.17, 0.73, 0.31, 1], _EmissiveColorG=[0.13, 0.47, 0.23, 1],
            _EmissiveColorB=[0.31, 0.17, 0.59, 1], _EmissiveColorA=[0.07, 0.11, 0.19, 1],
            _EmissiveType=0.63, _EmissiveUVSet=0.71, _EmissiveSpeed=[0.17, -0.21, 0, 0],
            _EmissiveMap_ST=[1.13, 0.87, -0.13, 0.07], _EmissiveRemap=1.31,
            _IgnorePostExposure=0.37, _AlbedoAffectEmissive=0.43, _EnableEmissiveAlbedo=0.61,
            instanceEmissiveColor=[0.27, 0.53, 0.89, 0.31],
            instanceEmissiveAlbedo=[0.71, 1.13, 0.43, 0.67], instanceEmissionDisable=0.19)
        if profile == 'emissive-fresnel':
            v.update(_EmissiveNoMapUseFresnel=1, _EmissiveFresnelBias=0.13,
                _EmissiveFresnelPower=2.3, _EmissiveFresnelVertexG=0.47,
                _EmissiveFresnelUseVertexNormal=0.31, _EmissiveFresnelColor=[0.53, 0.31, 0.17, 1])
    elif profile == 'motion-profile':
        v.update(instanceIndex=3, unity_LODFade=[1000, 0.21, 0.03, 0],
            _UseSubsurfaceProfile=1, _TerrainSubsurfaceProfileInt=11,
            currentClip=[-0.31, 0.27, 0.87], previousClip=[0.19, -0.13, 1.17])
    elif profile == 'parallax-hdr':
        v.update(_ParallaxColor=[7000, -3, 13000, 1], _ParallaxColorDark=[0.1, -1, 0.3, 1],
            _ParallaxIntensity=1.73, _ParallaxIgnorePostExposure=1, _ParallaxFresnelStrength=0.7)
    v['unity_ObjectToWorld'] = [1,0,0,0, 0,1,0,0, 0,0,1,0] + v['objectTranslation'] + [1]
    v['unity_Float4x5_Param0'] = [v['instanceEmissionDisable'], 0, 0, 0]
    v['unity_Float4x5_Param2'] = v['instanceEmissiveColor']
    v['unity_Float4x5_Param4'] = v['instanceEmissiveAlbedo']
    return v


def native_buffers(link, v, folder):
    reflection, common = link['reflection'], link['commonBuffers']
    cbs = {b['name']:b for b in reflection['constantBuffers']}
    result, proof = [], []
    seen = set()
    for ds in reflection['descriptorSets']:
        for binding in ds['bindings']:
            slot = (binding['packedBinding'] >> 16) & 255
            if binding['descriptorType'] != 6 or slot == 255:
                continue
            name = binding['name']
            if slot in seen:
                raise ValueError(('Duplicate PS cbuffer physical slot', slot))
            seen.add(slot)
            cb, shared = cbs.get(name, {}), common.get(name, {})
            size = max(cb.get('size',0), shared.get('size',0))
            if not size or size > 65536 or size % 16:
                raise ValueError(('Invalid exact cbuffer size', name, size))
            raw = bytearray(size)
            params = [(p['name'],p['byte_offset'],p['type']) for p in shared.get('parameters',[])]
            params += [(p['name'],p['byteOffset'],p['type']) for p in cb.get('parameters',[])]
            instance_base = 0
            if name == 'UnityInstancing_SRP_UnityPerDraw':
                if len(cb.get('structs',[])) != 1 or cb['structs'][0]['header'] != [0,256,256]:
                    raise ValueError('Original SRP draw-array stride/header changed.')
                params += [(p['name'],p['byteOffset'],p['type']) for p in cb['structs'][0]['parameters']]
                instance_base = v['instanceIndex'] * 256
            uploaded = []
            for key, offset, typ in dict(((p[0],p[1]),p) for p in params).values():
                if key not in v:
                    continue
                val = v[key] if isinstance(v[key],list) else [v[key]]
                code = 'I' if typ == 5 else 'f'
                if typ not in (0,5) or (typ == 5 and any(int(x)!=x or not 0<=x<=0xffffffff for x in val)):
                    raise ValueError(('Unsupported parameter wire type/value',key,typ,val))
                data = struct.pack('<'+code*len(val),*(int(x) if code=='I' else x for x in val))
                actual = offset + instance_base
                if actual < 0 or actual + len(data) > size:
                    raise ValueError(('Exact cbuffer field escaped allocation',name,key,actual))
                raw[actual:actual+len(data)] = data
                uploaded.append(dict(name=key, byteOffset=actual, sourceByteOffset=offset,
                    metadataType=typ, wireType='uint32' if code=='I' else 'float32',
                    values=list(struct.unpack('<'+code*len(val),data)), bytesHex=data.hex()))
            path = folder/f'PS-{slot}-{name}.raw'
            path.write_bytes(raw)
            result.append(dict(stage='PS',slot=slot,rawPath=str(path)))
            proof.append(dict(name=name,slot=slot,bytes=size,sha256=sha(path),fields=uploaded))
    write(folder/'cbuffer-upload-contract.json',dict(buffers=proof,
        integerMarchCountPreserved=any(p['name']=='_ParallaxMarchNum' and p['wireType']=='uint32'
            for b in proof for p in b['fields'])))
    if not any(p['name']=='_ParallaxMarchNum' and p['wireType']=='uint32' for b in proof for p in b['fields']):
        raise ValueError('Original uint ParallaxMarchNum field was not uploaded.')
    return result


def fixture_textures(folder, profile, emissive):
    slots = ['base','normal','mro','parallax'] + (['emissive'] if emissive else []) + ['mask','noise']
    result = []
    for slot, name in enumerate(slots):
        data = []
        for y in range(H):
            for x in range(W):
                u,w = (x+.5)/W,(y+.5)/H
                if name == 'base': c=[.17+.63*u, .23+.57*w, .11+.71*u*w, .19+.67*(.7*u+.3*w)]
                elif name == 'normal': c=[.43+.21*u, .37+.19*w, .7, .73+.21*w]
                elif name == 'mro': c=[.13+.69*u, .19+.67*w, .27+.59*u*w, .83-.61*u]
                elif name == 'parallax': c=[.11+.83*u, .13+.53*u+.29*w+.09*math.sin(13*u+7*w), .37+.41*w, 1]
                elif name == 'emissive': c=[.03+.81*u, .11+.67*w, .17+.59*u*w, .71-.43*w]
                elif name == 'mask': c=[0,0,0,0] if profile=='authored' else [.17+.61*u*w,.2,.3,1]
                else: c=[0,0,0,0] if profile=='authored' else [.13+.59*(.5+.5*math.sin(11*u+3*w)), .2,.3,1]
                data.extend(c)
        path = folder/f'{name}.rgba32f'
        path.write_bytes(struct.pack('<'+'f'*len(data),*data))
        result.append(dict(slot=slot,path=str(path),width=W,height=H,rowPitch=W*16,format='R32G32B32A32_Float'))
    return result


def varying_struct(srp):
    return '''struct Varyings {
float4 position : SV_Position;
float2 uv0 : TEXCOORD0;
float2 uv1 : TEXCOORD1;
float3 normal : TEXCOORD2;
float4 tangent : TEXCOORD3;
float4 color : TEXCOORD4;
float3 current : TEXCOORD5;
float3 previous : TEXCOORD6;
''' + ('nointerpolation uint instance : TEXCOORD7;\n' if srp else '') + '};\n'


def vertex_hlsl(srp,v):
    return varying_struct(srp)+'''Varyings VSMain(uint id : SV_VertexID) {
Varyings o;
float2 uv = float2((id << 1) & 2, id & 2);
o.position = float4(uv * float2(2,-2) + float2(-1,1), .37, 1);
o.uv0 = uv * float2(1.13,.91) + float2(-.07,.03);
o.uv1 = uv * float2(.73,1.27) + float2(.17,-.11);
''' + f'o.normal={lit(v["vertexNormal"])};o.tangent={lit(v["tangent"])};\n' \
        + f'o.color=float4(.43,{lit(v["vertexColorG"])},.57,.83);\n' \
        + f'o.current={lit(v["currentClip"])};o.previous={lit(v["previousClip"])};\n' \
        + (f'o.instance={v["instanceIndex"]}u;\n' if srp else '') + 'return o;}\n'


def helper_pixel(helper,srp,v,emissive):
    names = ['BASE','NORMAL','MRO','PARALLAX'] + (['EMISSIVE'] if emissive else []) + ['MASK','NOISE']
    prefix = ''
    for slot,name in enumerate(names):
        prefix += f'Texture2D<float4> Fixture{name} : register(t{slot});\nSamplerState Sampler{name} : register(s{slot});\n'
        method = 'SampleGrad' if name=='NOISE' else 'SampleBias'
        args = 'uv,dx,dy' if name=='NOISE' else 'uv,bias'
        prefix += f'#define ENDFIELD_LIT_SAMPLE_{name}({args}) Fixture{name}.{method}(Sampler{name},{args})\n'
    if not emissive:
        prefix += '#define ENDFIELD_LIT_SAMPLE_EMISSIVE(uv,bias) float4(0,0,0,0)\n'
    setup = 'EndfieldLitEffectParameters p=(EndfieldLitEffectParameters)0;\n'
    for name,typ in fields(helper).items():
        val = v.get(name,[0,0,0,0] if typ=='float4' else 0)
        setup += f'p.{name}=' + (str(int(val))+'u' if typ=='uint' else lit(val)) + ';\n'
    setup += 'EndfieldLitEffectFrame f=(EndfieldLitEffectFrame)0;\n'
    for target,source in [('inverseViewProjection','_InvViewProjMatrix'),('view','_ViewMatrix')]:
        setup += f'f.{target}=float4x4('+','.join(lit(x) for x in v[source])+');\n'
    for target,source in [('cameraPosition','_WorldSpaceCameraPos_Internal'),('screenSize','_ScreenSize'),
        ('vfxParams0','_VFXParams0'),('vfxParams2','_VFXParams2'),('globalMipBias','_GlobalMipBias'),
        ('globalMipBiasPow2','_GlobalMipBiasPow2'),('useSubsurfaceProfile','_UseSubsurfaceProfile'),
        ('subsurfaceProfile','_TerrainSubsurfaceProfileInt')]:
        setup += f'f.{target}={lit(v[source])};\n'
    setup += f'f.exposureY={lit(v["_ExposureWithMiscParams"][1])};f.orthographic={lit(v["unity_OrthoParams"][3])};\n'
    setup += '''EndfieldLitEffectInput i=(EndfieldLitEffectInput)0;
i.positionSS=a.position;i.uv0=a.uv0;i.uv1=a.uv1;i.vertexNormal=a.normal;
i.tangent=a.tangent;i.vertexColorG=a.color.g;i.currentClipXYW=a.current;i.previousClipXYW=a.previous;i.frontFace=frontFace;
'''
    for target,source in [('objectTranslation','objectTranslation'),('lodFade','unity_LODFade'),
        ('instanceEmissiveColor','instanceEmissiveColor'),('instanceEmissiveAlbedo','instanceEmissiveAlbedo'),
        ('instanceEmissionDisable','instanceEmissionDisable')]:
        setup += f'i.{target}={lit(v[source])};\n'
    return prefix + helper + '\n' + varying_struct(srp) + '''EndfieldLitEffectGBuffer PSMain(Varyings a, bool frontFace:SV_IsFrontFace) {
''' + setup + f'EndfieldLitEffectSurface s=EndfieldLitEffectEvaluate(i,p,f,{str(emissive).lower()});\n' \
        + 'return EndfieldLitEffectPackGBuffer(s,i,p,f);}\n'


def prepare(args):
    if args.output.exists() and any(args.output.iterdir()):
        raise ValueError('Require a fresh empty evidence directory.')
    audit = read(args.audit)
    shader = next(x for x in audit['shaderSources'] if x['identity']['name']=='HGRP/LitEffect')
    materials = {m['identity']:m for m in audit['materials'] if m['shader']['name']=='HGRP/LitEffect'}
    helper = args.helper.read_text(encoding='utf-8-sig')
    args.output.mkdir(parents=True,exist_ok=True)
    links = {l['nativeEntry']:l for l in audit['links'] if l['shader']=='HGRP/LitEffect'}
    originals={}
    for entry,link in links.items():
        source=next(x for x in link['native']['dxbc'] if x['stage']=='pixel')
        if sha(source['path'])!=source['sha256']:
            raise ValueError(('Original DXBC hash drift',entry))
        text=support.disassemble_cpu(source['path'])
        asm=args.output/f'original-{entry}.asm.txt';asm.write_text(text,encoding='utf-8')
        ins=support.signature(source['path']);outs=support.signature(source['path'],b'OSGN')
        if len(outs)!=5 or [x['index'] for x in outs]!=list(range(5)) or any(x['mask']!=15 for x in outs):
            raise ValueError(('Original is not the audited five-MRT HGBuffer',entry,outs))
        originals[entry]=dict(path=source['path'],sha256=source['sha256'],inputSignature=ins,
            outputSignature=outs,keywords=link['native']['keywords'],disassembly=str(asm),disassemblySHA256=sha(asm))
    rows=[]
    for material in materials.values():
        vat='_VAT_SOFTBODY' in material['keywords']
        if vat and not args.include_vat_pixel:
            continue
        for profile in PROFILES:
            for candidate in material['candidates']:
                entry=candidate['nativeEntry'];link=links[entry]
                srp='SRP_INSTANCING_ON' in link['native']['keywords']
                emissive='_EMISSIVE_MAP' in link['native']['keywords']
                v=values(material,shader,profile)
                folder=args.output/f'{len(rows):03d}-{entry}-{material["name"]}-{profile}'
                folder.mkdir()
                textures=fixture_textures(folder,profile,emissive)
                vertex=vertex_hlsl(srp,v);pixel=helper_pixel(helper,srp,v,emissive)
                vs=folder/'controlled-vertex.cpu.dxbc';ps=folder/'helper-pixel.cpu.dxbc'
                vs.write_bytes(support.compile_cpu(vertex,'VSMain','vs_5_0'))
                ps.write_bytes(support.compile_cpu(pixel,'PSMain','ps_5_0'))
                actual=support.signature(vs,b'OSGN')
                for wanted in originals[entry]['inputSignature']:
                    if not wanted['system'] and wanted['usedMask'] and not any(s['semantic']==wanted['semantic']
                        and s['index']==wanted['index'] and s['register']==wanted['register'] and s['type']==wanted['type']
                        and s['mask']&wanted['usedMask']==wanted['usedMask'] for s in actual):
                        raise ValueError(('Packed semantic mismatch',entry,wanted,actual))
                if len(support.signature(ps,b'OSGN'))!=5:
                    raise ValueError('The helper must retain all five MRTs.')
                shared=dict(width=W,height=H,targetFormat='R32G32B32A32_Float',renderTargets=5,
                    textures=textures,vertexHlsl=vertex,boundary=BOUNDARY,
                    frontCounterClockwise=profile=='ortho-backface',
                    samplers=[dict(slot=x['slot'],state='LinearRepeat') for x in textures])
                native=dict(shared,label=f'{entry}-{profile}-unmodified-original',output=str(folder/'native'),
                    pixelShader=originals[entry]['path'],pixelSha256=originals[entry]['sha256'],
                    constants=native_buffers(link,v,folder))
                reconstructed=dict(shared,label=f'{entry}-{profile}-independent-surface-helper',
                    output=str(folder/'helper'),pixelHlsl=pixel,constants=[])
                write(folder/'native.json',native);write(folder/'helper.json',reconstructed)
                write(folder/'upload-values.json',v)
                resources=support.hash_inputs(native)
                resources[str(folder/'cbuffer-upload-contract.json')]=sha(folder/'cbuffer-upload-contract.json')
                rows.append(dict(material=material['name'],identity=material['identity'],entry=entry,profile=profile,
                    vatPixelOnly=vat,native=str(folder/'native.json'),helper=str(folder/'helper.json'),
                    nativeInputSHA256=sha(folder/'native.json'),helperInputSHA256=sha(folder/'helper.json'),
                    resources=resources,cpuCompiled=True,packedSignatureValidated=True,typedCbufferBytesVerified=True))
    write(args.output/'manifest.json',dict(schema='endfield-liteffect-surface-oracle-prepared-v1',
        audit=str(args.audit),auditSHA256=sha(args.audit),helper=str(args.helper),helperSHA256=sha(args.helper),
        tool=str(Path(__file__).resolve()),toolSHA256=sha(__file__),
        supportTool=str(Path(support.__file__).resolve()),supportToolSHA256=sha(support.__file__),
        runner=str(args.runner),runnerSHA256=sha(args.runner),originals=originals,cases=rows,boundary=BOUNDARY,
        gpuCreated=False,cpuCompiledCases=len(rows),vatVertexAnimationVerified=False,
        originalDeferredLightingVerified=False,
        excludedMaterials=[dict(name=m['name'],identity=m['identity'],reason='VAT vertex adapter remains independent')
            for m in materials.values() if '_VAT_SOFTBODY' in m['keywords'] and not args.include_vat_pixel]))
    print(json.dumps(dict(prepared=len(rows),cpuCompiled=len(rows),gpuCreated=False)))


def compare(native,helper):
    rows=[]
    if len(native['renderTargets'])!=5 or len(helper['renderTargets'])!=5:
        raise ValueError('Five native and helper attachments required.')
    for target in range(5):
        nb=Path(native['renderTargets'][target]['path']).read_bytes()
        hb=Path(helper['renderTargets'][target]['path']).read_bytes()
        if len(nb)!=W*H*16 or len(hb)!=len(nb):
            raise ValueError('Unexpected MRT readback byte length.')
        n=struct.unpack('<'+'f'*(len(nb)//4),nb);h=struct.unpack('<'+'f'*(len(hb)//4),hb)
        failures=sum(not math.isfinite(x) or not math.isfinite(y) or abs(x-y)>3e-4+3e-5*abs(x)
            for x,y in zip(n,h))
        rows.append(dict(target=target,maxAbsoluteError=max(abs(x-y) for x,y in zip(n,h)),
            failingComponents=failures,passed=failures==0,nativeSHA256=hashlib.sha256(nb).hexdigest().upper(),
            helperSHA256=hashlib.sha256(hb).hexdigest().upper()))
    return rows


def execute(args):
    manifest_path=args.output/'manifest.json';manifest=read(manifest_path)
    if (args.output/'results.json').exists():
        raise ValueError('Refusing to overwrite an executed evidence result.')
    for name in ('audit','helper','tool','supportTool','runner'):
        if sha(manifest[name])!=manifest[name+'SHA256']:
            raise ValueError('Frozen source/tool hash changed: '+manifest[name])
    rows=[]
    for case in manifest['cases']:
        for key in ('native','helper'):
            if sha(case[key])!=case[key+'InputSHA256']:
                raise ValueError('Prepared input hash changed: '+case[key])
        for path,digest in case['resources'].items():
            if sha(path)!=digest:
                raise ValueError('Prepared resource hash changed: '+path)
        native=support.run_replay(args.runner,case['native'])
        helper=support.run_replay(args.runner,case['helper'])
        targets=compare(native,helper)
        row={k:case[k] for k in ('material','identity','entry','profile','native','helper','vatPixelOnly')}
        row.update(targets=targets,passed=all(t['passed'] for t in targets),
            originalPixelShaderUnchanged=native['originalPixelShaderUnchanged'],
            varyingSignatureValidated=native['varyingSignatureValidated'],adapter=native['adapter'])
        rows.append(row)
        write(args.output/'results.json',dict(schema='endfield-liteffect-surface-oracle-results-v1',
            passed=all(r['passed'] for r in rows),manifestSHA256=sha(manifest_path),rows=rows,boundary=BOUNDARY))
        print(json.dumps(dict(material=row['material'],entry=row['entry'],profile=row['profile'],
            errors=[t['maxAbsoluteError'] for t in targets],passed=row['passed'])),flush=True)
    if not all(r['passed'] for r in rows):
        raise SystemExit(1)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--audit',type=Path,default=DEFAULT_AUDIT)
    parser.add_argument('--helper',type=Path,default=DEFAULT_HELPER)
    parser.add_argument('--runner',type=Path,default=DEFAULT_RUNNER)
    parser.add_argument('--output',type=Path,required=True)
    parser.add_argument('--include-vat-pixel',action='store_true',help='PS only; never certifies original VAT VS')
    parser.add_argument('--execute',action='store_true',help='Creates GPU device; schedule an exclusive window first')
    args=parser.parse_args()
    if args.execute:execute(args)
    else:prepare(args)


if __name__=='__main__':main()
