"""Controlled pixel oracle for the audited Endministrator VFXRefract branches.

Default mode prepares and CPU-compiles fixtures without creating a GPU device.
--execute runs an already prepared manifest, checking every frozen input hash.
All original bytecode, game metadata and generated payloads stay outside Git.
The helper is independent of Unity and never samples its output attachment.
"""
from __future__ import annotations

import argparse
import ctypes
from ctypes import wintypes
import hashlib
import json
import math
from pathlib import Path
import re
import struct
import subprocess

DEFAULT_AUDIT = Path(r'D:\ZMD_unpack\work\viewer_endminf_20261116\material-shader-audit-20261116\exact-material-shader-audit.json')
DEFAULT_RUNNER = Path(r'D:\ZMD_unpack\tools\EndfieldNativeShaderReplay\bin\Release\net10.0-windows\EndfieldNativeShaderReplay.exe')
DEFAULT_HELPER = Path(__file__).resolve().parents[1] / 'Shaders/EndfieldRefractExpressions.hlsl'
BOUNDARY = ('Unmodified original PS DXBC versus independent test-helper pixel expressions. '
    'Controlled original PS input semantics, material properties, matrices and single-mip linear-float fixtures; '
    'separate nonlinear HDR scene-color SRV and separate output MRTs. '
    'No original VS/geometry/skinning, particle simulation, authored texture mips, blend/depth/stencil, '
    'capture global-keyword selection, RenderGraph ordering, live framebuffer or full-frame parity claim.')
PRODUCTION_BOUNDARY = BOUNDARY.replace('independent test-helper pixel expressions.',
    'the actual production expression include and its shared uniform-to-parameter mapping.').replace(
    'No original VS/geometry/skinning,',
    'The production URP vertex/raster/depth/snapshot wrapper is not exercised by this pixel fixture. No original VS/geometry/skinning,')
W, H = 32, 32
PROFILES = ['authored', 'uv-particle', 'normal-mask', 'fractional-controls', 'near-fade',
            'outside-screen', 'hdr-clamp', 'zero-strength', 'aux-open', 'aux-closed', 'lod-instance']


def read(path):
    return json.loads(Path(path).read_text(encoding='utf-8-sig'))


def write(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False) + '\n', encoding='utf-8')


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest().upper()


def lit(value):
    if isinstance(value, list):
        return f'float{len(value)}(' + ','.join(lit(x) for x in value) + ')'
    text = f'{float(value):.10g}'
    return text + ('f' if '.' in text or 'e' in text else '.0f')


def signature(path, tag=b'ISGN'):
    raw = Path(path).read_bytes()
    for i in range(struct.unpack_from('<I', raw, 28)[0]):
        offset = struct.unpack_from('<I', raw, 32 + i * 4)[0]
        if raw[offset:offset+4] != tag:
            continue
        data = raw[offset+8:offset+8+struct.unpack_from('<I', raw, offset+4)[0]]
        result = []
        for j in range(struct.unpack_from('<I', data)[0]):
            name, index, system, typ, register, mask, used = struct.unpack_from('<IIIIIBB', data, 8+j*24)
            result.append(dict(semantic=data[name:data.index(0, name)].decode('ascii'), index=index,
                system=system, type=typ, register=register, mask=mask, usedMask=used))
        return result
    raise ValueError('Missing DXBC signature ' + tag.decode())


def blob_bytes(blob):
    table = ctypes.cast(blob, ctypes.POINTER(ctypes.POINTER(ctypes.c_void_p))).contents
    get_pointer = ctypes.WINFUNCTYPE(ctypes.c_void_p, ctypes.c_void_p)(table[3])
    get_size = ctypes.WINFUNCTYPE(ctypes.c_size_t, ctypes.c_void_p)(table[4])
    return ctypes.string_at(get_pointer(blob), get_size(blob))


def release_blob(blob):
    if blob.value:
        table = ctypes.cast(blob, ctypes.POINTER(ctypes.POINTER(ctypes.c_void_p))).contents
        ctypes.WINFUNCTYPE(ctypes.c_ulong, ctypes.c_void_p)(table[2])(blob)


def compile_cpu(source, entry, profile):
    """D3DCompile is CPU-only; no D3D11CreateDevice or Unity process."""
    dll = ctypes.WinDLL('d3dcompiler_47.dll')
    fn = dll.D3DCompile
    fn.argtypes = [ctypes.c_void_p, ctypes.c_size_t, ctypes.c_char_p, ctypes.c_void_p,
        ctypes.c_void_p, ctypes.c_char_p, ctypes.c_char_p, wintypes.UINT, wintypes.UINT,
        ctypes.POINTER(ctypes.c_void_p), ctypes.POINTER(ctypes.c_void_p)]
    fn.restype = ctypes.c_long
    raw = source.encode('utf-8')
    code, errors = ctypes.c_void_p(), ctypes.c_void_p()
    try:
        hr = fn(raw, len(raw), b'RefractControlled.hlsl', None, None, entry.encode(), profile.encode(),
                (1 << 11) | (1 << 15), 0, ctypes.byref(code), ctypes.byref(errors))
        if hr < 0:
            raise RuntimeError(blob_bytes(errors).decode('utf-8', errors='replace') if errors.value else f'D3DCompile HRESULT {hr}')
        return blob_bytes(code)
    finally:
        release_blob(code)
        release_blob(errors)


def disassemble_cpu(path):
    dll = ctypes.WinDLL('d3dcompiler_47.dll')
    fn = dll.D3DDisassemble
    fn.argtypes = [ctypes.c_void_p, ctypes.c_size_t, wintypes.UINT, ctypes.c_char_p, ctypes.POINTER(ctypes.c_void_p)]
    fn.restype = ctypes.c_long
    raw = Path(path).read_bytes()
    output = ctypes.c_void_p()
    try:
        hr = fn(raw, len(raw), 0, None, ctypes.byref(output))
        if hr < 0:
            raise RuntimeError(f'D3DDisassemble HRESULT {hr}')
        return blob_bytes(output).decode('utf-8', errors='replace')
    finally:
        release_blob(output)


def source_values(material, shader):
    values = {}
    for prop in shader['propertyDefaults']['m_Props']:
        if prop['m_Type'] in (0, 1):
            values[prop['m_Name']] = prop['m_DefValue']
        elif prop['m_Type'] in (2, 3):
            values[prop['m_Name']] = prop['m_DefValue'][0]
        elif prop['m_Type'] == 4:
            values[prop['m_Name'] + '_ST'] = [1, 1, 0, 0]
    values.update(material['floats'])
    values.update({name: [color[k] for k in 'rgba'] for name, color in material['colors'].items()})
    for tex in material['textures']:
        values[tex['slot'] + '_ST'] = [tex['scale']['x'], tex['scale']['y'], tex['offset']['x'], tex['offset']['y']]
    # Unity's Color properties are uploaded linearly. All three authored colors
    # here are unit values; synthetic profiles are explicitly upload-space values.
    for prop in shader['propertyDefaults']['m_Props']:
        name = prop['m_Name']
        if prop['m_Type'] == 0:
            values[name] = [x / 12.92 if x <= .04045 else ((x+.055)/1.055)**2.4 for x in values[name][:3]] + values[name][3:]
    values.update(_ScreenSize=[W, H, 1/W, 1/H], _GlobalMipBias=-.73,
        _VFXParams0=[0, 0, 0, 1.37], unity_LODFade=[1000, .13, 0, 0], instanceIndex=0,
        _ViewMatrix=[1, 0, .17, 0, 0, 1, -.11, 0, 0, 0, 1.13, 0, 0, 0, .19, 1],
        _InvViewProjMatrix=[1.03, .07, .13, .03, -.08, .91, -.09, -.02, .05, -.04, 1.17, .07, .11, -.13, .23, 1.06])
    return values


def apply_profile(v, profile):
    if profile not in ('authored', 'white-default'):
        v.update(_RefractTexUVRotate=27.3, _RefractUVSpeed=[.071, -.13, .17, -.21],
            _RefractTex_ST=[.83, 1.17, .09, -.14], _Intensity=.73, _TintColorAlpha=1.21,
            _RefractDir=[.17, -.13, 0, 0], _DissolveUVRotate=-36.1,
            _DissolveUVSpeed=[-.13, .19, .4, -.3], _DissolveTex_ST=[1.21, .79, -.17, .11],
            _DissolveScheduleOffset=-.11, _DissolveEdgeSharp=3.7, _DissolveAffectBlend=1,
            _BlendTexUVRotate=17.9, _BlendTexUVSpeed=[-.083, .17, .21, -.09],
            _BlendTex_ST=[1.31, .91, -.08, .19], _BlendColor=[.73, 1.19, .42, .67],
            _BlendTexUseRefract=1, _UseBlendTexAsAlpha=0, _UseMainTexAsMask=1,
            _RBOffset=[23, -17, 0, 0], _GOffset=-1.7, _RBIntensity=1,
            _RBMainColorMask=[1, .17, .09, 1], _RBOffset1ColorMask=[.11, 1, .23, 1],
            _RBOffset2ColorMask=[.13, .19, 1, 1], _EnableTransparentMV=1)
    if profile == 'normal-mask':
        v.update(_RefractIsNormal=1, _Bi_Refract=1)
    if profile == 'fractional-controls':
        v.update(_RefractIsNormal=.37, _Bi_Refract=.63, _UseMainTexAsMask=.61,
            _UseBlendTexAsAlpha=.29, _DissolveAffectBlend=.63, _RBIntensity=.73,
            _BlendTexUseRefract=.43)
    if profile == 'near-fade':
        v.update(_UseNearCameraFade=1, _NearCameraFadeDistanceStart=.21,
            _NearCameraFadeDistanceEnd=.91, _NearCameraFadeDistanceStart2=1.31,
            _NearCameraFadeDistanceEnd2=.37)
    if profile == 'outside-screen':
        v.update(_RefractDir=[3.7, -2.9, 0, 0], _DissolveScheduleOffset=-.71,
            _RBOffset=[173, -139, 0, 0], _RefractIsNormal=1)
    if profile == 'zero-strength':
        v['_Intensity'] = 0
    if profile == 'aux-open':
        v.update(_DissolveScheduleOffset=-1.1, _DissolveAffectBlend=1, _UseBlendTexAsAlpha=1)
    if profile == 'aux-closed':
        v.update(_DissolveScheduleOffset=1.1, _DissolveAffectBlend=1, _UseBlendTexAsAlpha=1)
    if profile == 'lod-instance':
        v.update(unity_LODFade=[1000, .77, 0, 0], instanceIndex=3)


def native_buffers(link, v, folder):
    common = link['commonBuffers']
    reflection = link['reflection']
    cbs = {x['name']: x for x in reflection['constantBuffers']}
    values = dict(v)
    result = []
    for ds in reflection['descriptorSets']:
        for binding in ds['bindings']:
            slot = (binding['packedBinding'] >> 16) & 255
            if binding['descriptorType'] != 6 or slot == 255:
                continue
            name = binding['name']
            cb, shared = cbs.get(name, {}), common.get(name, {})
            size = max(cb.get('size', 0), shared.get('size', 0))
            if not size or size > 65536:
                raise ValueError(('Invalid cbuffer size', name, size))
            raw = bytearray(size)
            params = [(p['name'], p['byte_offset']) for p in shared.get('parameters', [])]
            params += [(p['name'], p['byteOffset']) for p in cb.get('parameters', [])]
            for key, offset in params:
                if key not in values:
                    continue
                val = values[key] if isinstance(values[key], list) else [values[key]]
                raw[offset:offset+4*len(val)] = struct.pack('<'+'f'*len(val), *val)
            if name == 'UnityInstancing_SRP_UnityPerDraw':
                offset = v['instanceIndex'] * 256 + 64
                raw[offset:offset+16] = struct.pack('<4f', *v['unity_LODFade'])
            path = folder / f'PS-{slot}-{name}.raw'
            path.write_bytes(raw)
            result.append(dict(stage='PS', slot=slot, rawPath=str(path)))
    return result


def fixture_textures(folder, profile, white_main):
    resources = []
    for slot in range(3):
        width, height = (64, 48) if slot == 2 else (32, 32)
        vals = []
        for y in range(height):
            for x in range(width):
                if slot == 2:
                    u, v = (x+.5)/width, (y+.5)/height
                    rgba = [.13 + 3.7*u + .41*math.sin(v*9.1), .21 + 2.3*v + .31*math.cos(u*7.9),
                        .37 + 2.1*u*v + .47*math.sin(u*5.3+v*8.7), .6+.2*u]
                    if profile == 'hdr-clamp':
                        rgba[:3] = [c * 490 - 510 for c in rgba[:3]]
                elif slot == 0 and white_main:
                    rgba = [1, 1, 1, 1]
                elif slot == 0:
                    rgba = [.49+.27*math.sin(x*.17)+.05*math.cos(y*.23),
                        .46+.31*math.cos(y*.19), .21+.017*x, .32+.014*y]
                else:
                    rgba = [.43+.31*math.cos(x*.21+y*.13), .39+.29*math.sin(y*.31),
                        .28+.013*x, .71-.011*y]
                vals.extend(rgba)
        path = folder / f'texture-{slot}.raw'
        path.write_bytes(struct.pack('<'+'f'*len(vals), *vals))
        resources.append(dict(slot=slot, path=str(path), width=width, height=height,
            rowPitch=width*16, format='R32G32B32A32_Float'))
    return resources


def varying_struct(entry):
    dissolve = entry in (189, 288)
    srp = entry in (288, 304)
    return ('struct FixtureVaryings{float4 position:SV_Position;'
        + ('float4 uv:TEXCOORD0;float4 particle:TEXCOORD1;' if dissolve else 'float2 uv:TEXCOORD0;float2 particle:TEXCOORD1;')
        + 'float4 color:TEXCOORD2;float3 current:TEXCOORD3;float3 previous:TEXCOORD4;'
        + ('nointerpolation uint instance:TEXCOORD5;' if srp else '') + '};\n')


def vertex_hlsl(entry, v, profile):
    dissolve = entry in (189, 288)
    srp = entry in (288, 304)
    uv = 'q' if profile == 'authored' else 'q*1.37-float2(.17,.11)'
    return varying_struct(entry) + ('FixtureVaryings VSMain(uint id:SV_VertexID){'
        'FixtureVaryings o=(FixtureVaryings)0;float2 q=float2((id<<1)&2,id&2);'
        'o.position=float4(q*float2(2,-2)+float2(-1,1),.23+.31*q.x,1);'
        + (f'o.uv=float4({uv},.27,.69);o.particle=float4(.31+.21*q.x,.47+.19*q.y,.29+.17*q.y,.73);' if dissolve
           else f'o.uv={uv};o.particle=float2(.31+.21*q.x,.47+.19*q.y);')
        + 'o.color=float4(.61,.79,.93,.84*(.4+.6*q.x));'
        'o.current=float3(q*.2-.1,.8+.2*q.x);o.previous=float3(q*.25-.07,.9+.1*q.y);'
        + (f'o.instance={v["instanceIndex"]}u;' if srp else '') + 'return o;}')


PARAMETERS = {
    'intensity':'_Intensity', 'tintAlpha':'_TintColorAlpha', 'biRefract':'_Bi_Refract', 'isNormal':'_RefractIsNormal',
    'direction':'_RefractDir', 'mainST':'_RefractTex_ST', 'mainSpeed':'_RefractUVSpeed',
    'mainRotation':'_RefractTexUVRotate', 'mipBias':'_GlobalMipBias', 'useNearFade':'_UseNearCameraFade',
    'fadeStart':'_NearCameraFadeDistanceStart', 'fadeEnd':'_NearCameraFadeDistanceEnd',
    'fadeStart2':'_NearCameraFadeDistanceStart2', 'fadeEnd2':'_NearCameraFadeDistanceEnd2',
    'dissolveOffset':'_DissolveScheduleOffset', 'dissolveSharpness':'_DissolveEdgeSharp',
    'dissolveAffectBlend':'_DissolveAffectBlend', 'useMainAsMask':'_UseMainTexAsMask',
    'useBlendAsAlpha':'_UseBlendTexAsAlpha', 'blendUseRefract':'_BlendTexUseRefract',
    'blendColor':'_BlendColor', 'gOffset':'_GOffset', 'rbIntensity':'_RBIntensity', 'rbOffset':'_RBOffset',
    'rbMainMask':'_RBMainColorMask', 'rbOffset1Mask':'_RBOffset1ColorMask', 'rbOffset2Mask':'_RBOffset2ColorMask',
    'surfaceType':'_SurfaceType', 'enableTransparentMV':'_EnableTransparentMV'}


def helper_pixel(helper, entry, v, production=False):
    dissolve = entry in (189, 288)
    sizes = {'direction':2, 'rbOffset':2, 'rbMainMask':3, 'rbOffset1Mask':3, 'rbOffset2Mask':3}
    assignments = []
    for member, key in PARAMETERS.items():
        val = v[key]
        if member in sizes:
            val = val[:sizes[member]]
        assignments.append(f'p.{member}={lit(val)};')
    aux = '_DissolveTex' if dissolve else '_BlendTex'
    assignments.extend([f'p.auxST={lit(v[aux+"_ST"])};',
        f'p.auxSpeed={lit(v["_DissolveUVSpeed" if dissolve else "_BlendTexUVSpeed"])};',
        f'p.auxRotation={lit(v["_DissolveUVRotate" if dissolve else "_BlendTexUVRotate"])};',
        f'p.time={lit(v["_VFXParams0"][3])};'])
    prefix = ''
    parameter_init = 'EndfieldRefractParameters p=(EndfieldRefractParameters)0;' + ''.join(assignments)
    if production:
        # The exact same mapper is called by the production Core. Inject the
        # original upload-space uniforms rather than duplicating its mapping.
        uniforms = {key:value for key, value in v.items() if key in PARAMETERS.values()}
        uniforms.pop('_GlobalMipBias', None)
        uniforms['_EffectGlobalMipBias'] = v['_GlobalMipBias']
        uniforms['_EffectTime'] = v['_VFXParams0'][3]
        for key in ('_DissolveTex_ST', '_DissolveUVSpeed', '_DissolveUVRotate',
                    '_BlendTex_ST', '_BlendTexUVSpeed', '_BlendTexUVRotate'):
            uniforms[key] = v[key]
        keyword = '_ENDFIELD_REFRACT_DISSOLVE' if dissolve else '_ENDFIELD_REFRACT_BLEND_RGB'
        prefix = '#define ENDFIELD_REFRACT_MATERIAL_PARAMETERS 1\n#define ' + keyword + ' 1\n'
        prefix += ''.join('#define ' + key + ' (' + lit(value) + ')\n' for key, value in sorted(uniforms.items()))
        parameter_init = 'EndfieldRefractParameters p=EndfieldRefractBuildParameters();'
    m = v['_InvViewProjMatrix']; view = v['_ViewMatrix']
    rows = [lit(m[i:i+4]) for i in range(0, 16, 4)] + [lit(view[i:i+4]) for i in range(0, 16, 4)]
    source = ('Texture2D<float4> FixtureMain:register(t0);Texture2D<float4> FixtureAux:register(t1);'
        'Texture2D<float4> FixtureScene:register(t2);SamplerState SceneSampler:register(s0);'
        'SamplerState MainSampler:register(s1);SamplerState AuxSampler:register(s2);'
        'float4 EndfieldRefractSampleMain(float2 uv,float b){return FixtureMain.SampleBias(MainSampler,uv,b);}'
        'float4 EndfieldRefractSampleAux(float2 uv,float b){return FixtureAux.SampleBias(AuxSampler,uv,b);}'
        'float4 EndfieldRefractSampleScene(float2 uv,float b){return FixtureScene.SampleBias(SceneSampler,uv,b);}\n'
        + prefix + helper + '\n' + varying_struct(entry)
        + 'struct FixtureOutput{float4 color:SV_Target0;float4 motion:SV_Target1;};'
        'FixtureOutput PSMain(FixtureVaryings f){' + parameter_init + 'EndfieldRefractPixelInput i=(EndfieldRefractPixelInput)0;'
        'i.uv=f.uv.xy;'
        + ('i.particle=f.particle.xyz;' if dissolve else 'i.particle=float3(f.particle,0);')
        + f'i.colorAlpha=f.color.a;i.lodFadeY={lit(v["unity_LODFade"][1])};'
        f'i.screenUV=f.position.xy*float2({lit(1/W)},{lit(1/H)});'
        'i.viewDistance=EndfieldRefractViewDistance(i.screenUV,f.position.z,' + ','.join(rows) + ');'
        'i.currentClipXYW=f.current;i.previousClipXYW=f.previous;'
        + 'EndfieldRefractPixelOutput result=' + ('EndfieldRefractDissolve' if dissolve else 'EndfieldRefractBlendRGB')
        + '(p,i);FixtureOutput o;o.color=result.color;o.motion=result.motion;return o;}')
    return source


def hash_inputs(inp):
    paths = [x['path'] for x in inp['textures']] + [x['rawPath'] for x in inp.get('constants', [])]
    if 'pixelShader' in inp:
        paths.append(inp['pixelShader'])
    return {p:sha(p) for p in paths}


def prepare(args):
    if args.output.exists() and any(args.output.iterdir()):
        raise ValueError('Prepare requires a new empty evidence directory; existing evidence is immutable.')
    audit = read(args.audit)
    shader = next(s for s in audit['shaderSources'] if s['identity']['name'] == 'HGRP/Effect/VFXRefract')
    materials = [m for m in audit['materials'] if m['shader']['name'] == shader['identity']['name']]
    helper = args.helper.read_text(encoding='utf-8-sig')
    production = args.production_expressions is not None
    boundary = PRODUCTION_BOUNDARY if production else BOUNDARY
    production_proof = {}
    if production:
        if 'EndfieldRefractBuildParameters' not in helper or 'ENDFIELD_REFRACT_MATERIAL_PARAMETERS' not in helper:
            raise ValueError('Production mode requires the actual shared uniform-to-parameter mapping.')
        core = args.production_core or args.helper.with_name('EndfieldRefractCore.hlsl')
        core_source = core.read_text(encoding='utf-8-sig')
        if ('#include "' + args.helper.name + '"') not in core_source or 'EndfieldRefractBuildParameters()' not in core_source:
            raise ValueError('Production Core does not include and call the selected production mapping.')
        production_proof = dict(productionCore=str(core), productionCoreSHA256=sha(core),
            productionParametersMapping=True, productionURPWrapperExercised=False)
    args.output.mkdir(parents=True, exist_ok=True)
    originals = {}
    for entry in (189, 205, 288, 304):
        link = next(l for l in audit['links'] if l['shader'] == shader['identity']['name'] and l['nativeEntry'] == entry)
        source = next(s for s in link['native']['dxbc'] if s['stage'] == 'pixel')
        if sha(source['path']) != source['sha256']:
            raise ValueError('Original pixel bytecode changed')
        disassembly = disassemble_cpu(source['path'])
        disassembly_path = args.output / f'original-{entry}.asm.txt'
        disassembly_path.write_text(disassembly, encoding='utf-8')
        originals[entry] = dict(path=source['path'], sha256=source['sha256'],
            keywords=link['native']['keywords'], signature=signature(source['path']),
            disassembly=str(disassembly_path), disassemblySHA256=sha(disassembly_path))
    rows = []
    for material in materials:
        profiles = PROFILES + (['white-default'] if material['name'] == 'M_fx_common_teleport_03' else [])
        for profile in profiles:
            for candidate in material['candidates']:
                entry = candidate['nativeEntry']
                link = next(l for l in audit['links'] if l['shader'] == shader['identity']['name'] and l['nativeEntry'] == entry)
                v = source_values(material, shader)
                apply_profile(v, profile)
                folder = args.output / f'{len(rows):03d}-{entry}-{material["name"]}-{profile}'
                folder.mkdir(exist_ok=True)
                textures = fixture_textures(folder, profile, profile == 'white-default')
                vertex = vertex_hlsl(entry, v, profile)
                helper_source = helper_pixel(helper, entry, v, production)
                # These compilations validate HLSL and packed semantic masks on CPU.
                cpu_vertex = folder / 'controlled-vertex.cpu.dxbc'
                cpu_vertex.write_bytes(compile_cpu(vertex, 'VSMain', 'vs_5_0'))
                cpu_pixel = folder / 'helper-pixel.cpu.dxbc'
                cpu_pixel.write_bytes(compile_cpu(helper_source, 'PSMain', 'ps_5_0'))
                actual_vs = signature(cpu_vertex, b'OSGN')
                for wanted in originals[entry]['signature']:
                    if not wanted['system'] and wanted['usedMask'] and not any(
                        s['semantic']==wanted['semantic'] and s['index']==wanted['index']
                        and s['register']==wanted['register'] and s['type']==wanted['type']
                        and s['mask'] & wanted['usedMask'] == wanted['usedMask'] for s in actual_vs):
                        raise ValueError(('Packed semantic mismatch', entry, wanted, actual_vs))
                common = dict(width=W, height=H, targetFormat='R32G32B32A32_Float',
                    renderTargets=2, textures=textures, vertexHlsl=vertex, boundary=boundary,
                    samplers=[dict(slot=0, state='LinearClamp'), dict(slot=1, state='LinearRepeat'), dict(slot=2, state='LinearRepeat')])
                original = dict(common, label=f'{entry}-{profile}-unmodified-original', output=str(folder/'native'),
                    pixelShader=originals[entry]['path'], pixelSha256=originals[entry]['sha256'],
                    constants=native_buffers(link, v, folder))
                label = 'production-expressions' if production else 'independent-helper'
                helper_input = dict(common, label=f'{entry}-{profile}-{label}', output=str(folder/'helper'),
                    pixelHlsl=helper_source, constants=[])
                write(folder/'native.json', original)
                write(folder/'helper.json', helper_input)
                write(folder/'upload-values.json', v)
                rows.append(dict(material=material['name'], identity=material['identity'], entry=entry,
                    profile=profile, native=str(folder/'native.json'), helper=str(folder/'helper.json'),
                    nativeInputSHA256=sha(folder/'native.json'), helperInputSHA256=sha(folder/'helper.json'),
                    resources=hash_inputs(original), cpuCompiled=True, packedSignatureValidated=True))
    write(args.output/'manifest.json', dict(schema='endfield-refract-pixel-oracle-prepared-v1',
        audit=str(args.audit), auditSHA256=sha(args.audit), helper=str(args.helper), helperSHA256=sha(args.helper),
        runner=str(args.runner), originals=originals, cases=rows, boundary=boundary,
        expressionRole='production-include-and-parameter-map' if production else 'independent-helper', **production_proof,
        gpuCreated=False, cpuCompiledCases=len(rows)))
    print(json.dumps(dict(prepared=len(rows), cpuCompiled=len(rows), gpuCreated=False)))


def run_replay(runner, path):
    inp = read(path)
    proc = subprocess.run([str(runner), str(path)], capture_output=True, text=True, encoding='utf-8', errors='replace')
    report_path = Path(inp['output'])/'replay-report.json'
    report = read(report_path) if report_path.exists() else {}
    if proc.returncode or not report.get('passed'):
        raise RuntimeError(report.get('error', proc.stderr + proc.stdout))
    return report


def compare(native, helper):
    rows = []
    for target in (0, 1):
        nb = Path(native['renderTargets'][target]['path']).read_bytes()
        hb = Path(helper['renderTargets'][target]['path']).read_bytes()
        n = struct.unpack('<'+'f'*(len(nb)//4), nb)
        h = struct.unpack('<'+'f'*(len(hb)//4), hb)
        errors = [abs(x-y) for x, y in zip(n, h)]
        failures = sum(not math.isfinite(y) or abs(x-y) > 3e-4+3e-5*abs(x) for x, y in zip(n, h))
        rows.append(dict(target=target, maxAbsoluteError=max(errors), failingComponents=failures,
            passed=failures==0, nativeSHA256=hashlib.sha256(nb).hexdigest().upper(), helperSHA256=hashlib.sha256(hb).hexdigest().upper()))
    return rows


def execute(args):
    manifest_path = args.output/'manifest.json'
    manifest = read(manifest_path)
    for path, digest in [(manifest['audit'], manifest['auditSHA256']), (manifest['helper'], manifest['helperSHA256'])]:
        if sha(path) != digest:
            raise ValueError('Prepared source changed; prepare a fresh evidence directory: '+path)
    if manifest.get('productionCore') and sha(manifest['productionCore']) != manifest['productionCoreSHA256']:
        raise ValueError('Prepared production Core changed; prepare a fresh evidence directory.')
    rows = []
    for case in manifest['cases']:
        for key in ('native', 'helper'):
            if sha(case[key]) != case[key+'InputSHA256']:
                raise ValueError('Prepared input changed: '+case[key])
        for path, digest in case['resources'].items():
            if sha(path) != digest:
                raise ValueError('Prepared resource changed: '+path)
        native = run_replay(args.runner, case['native'])
        helper = run_replay(args.runner, case['helper'])
        targets = compare(native, helper)
        row = {k:case[k] for k in ('material', 'identity', 'entry', 'profile', 'native', 'helper')}
        row.update(targets=targets, passed=all(t['passed'] for t in targets),
            originalPixelShaderUnchanged=native['originalPixelShaderUnchanged'],
            varyingSignatureValidated=native['varyingSignatureValidated'], adapter=native['adapter'])
        rows.append(row)
        write(args.output/'results.json', dict(schema='endfield-refract-pixel-oracle-v1',
            passed=all(r['passed'] for r in rows), manifestSHA256=sha(manifest_path),
            helperSHA256=manifest['helperSHA256'], rows=rows, boundary=manifest.get('boundary', BOUNDARY)))
        print(json.dumps(dict(material=row['material'],entry=row['entry'],profile=row['profile'],
            errors=[t['maxAbsoluteError'] for t in targets],passed=row['passed'])), flush=True)
    print(json.dumps(dict(executed=len(rows), passed=all(r['passed'] for r in rows))))
    if not all(r['passed'] for r in rows):
        raise SystemExit(1)


def supplement(args):
    """CPU-only cross-candidate and nonlinear-scene sensitivity read-back."""
    manifest_path = args.output/'manifest.json'
    manifest = read(manifest_path)
    results = read(args.output/'results.json')
    if results['manifestSHA256'] != sha(manifest_path) or not results['passed']:
        raise ValueError('A complete passing frozen oracle run is required.')
    grouped = {}
    for row in results['rows']:
        grouped.setdefault((row['material'], row['profile']), []).append(row)
    pairs = []
    for (material, profile), rows in grouped.items():
        rows.sort(key=lambda r:r['entry'])
        if len(rows) != 2:
            raise ValueError('Both exact global-keyword candidates must be present.')
        reports = [read(Path(read(r['native'])['output'])/'replay-report.json') for r in rows]
        targets = compare(*reports)
        pairs.append(dict(material=material, profile=profile, entries=[r['entry'] for r in rows],
            targets=targets, bitIdentical=all(t['nativeSHA256']==t['helperSHA256'] for t in targets)))
    sensitivity = []
    for row in results['rows']:
        if row['entry'] != 189 or row['profile'] not in ('uv-particle', 'normal-mask', 'fractional-controls', 'outside-screen', 'aux-open', 'aux-closed', 'zero-strength'):
            continue
        inp = read(row['native'])
        texture = next(t for t in inp['textures'] if t['slot'] == 2)
        data = Path(texture['path']).read_bytes()
        tex = struct.unpack('<'+'f'*(len(data)//4), data)
        output = Path(inp['output'])/'rt0.raw'
        data = output.read_bytes()
        pixels = struct.unpack('<'+'f'*(len(data)//4), data)
        changed, max_error = 0, 0.0
        tw, th = texture['width'], texture['height']
        def at(x, y, channel):
            return tex[(min(th-1, max(0,y))*tw+min(tw-1, max(0,x)))*4+channel]
        for y in range(H):
            for x in range(W):
                tx, ty = (x+.5)/W*tw-.5, (y+.5)/H*th-.5
                ix, iy, fx, fy = math.floor(tx), math.floor(ty), tx-math.floor(tx), ty-math.floor(ty)
                delta = 0
                for c in range(3):
                    top = at(ix,iy,c)*(1-fx)+at(ix+1,iy,c)*fx
                    bottom = at(ix,iy+1,c)*(1-fx)+at(ix+1,iy+1,c)*fx
                    baseline = min(1000,max(0,top*(1-fy)+bottom*fy))
                    delta = max(delta,abs(pixels[(y*W+x)*4+c]-baseline))
                changed += delta > 1e-4
                max_error = max(max_error,delta)
        sensitivity.append(dict(material=row['material'],profile=row['profile'],
            changedRGBPixelsVersusUndisplacedScene=changed,maxRGBDelta=max_error))
    report = dict(schema='endfield-refract-oracle-supplement-v1',gpuCreated=False,
        manifestSHA256=sha(manifest_path),resultsSHA256=sha(args.output/'results.json'),
        candidatePairs=pairs,allCandidatePairsBitIdentical=all(p['bitIdentical'] for p in pairs),
        sceneSensitivity=sensitivity,boundary=manifest.get('boundary', BOUNDARY))
    write(args.output/'supplement.json',report)
    print(json.dumps(dict(candidatePairs=len(pairs),allCandidatePairsBitIdentical=report['allCandidatePairsBitIdentical'],
        maxColorError=max(r['targets'][0]['maxAbsoluteError'] for r in results['rows']),
        maxMotionError=max(r['targets'][1]['maxAbsoluteError'] for r in results['rows']),
        sceneSensitivity=sensitivity,gpuCreated=False)))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--audit', type=Path, default=DEFAULT_AUDIT)
    parser.add_argument('--runner', type=Path, default=DEFAULT_RUNNER)
    expressions = parser.add_mutually_exclusive_group()
    expressions.add_argument('--helper', type=Path, default=DEFAULT_HELPER)
    expressions.add_argument('--production-expressions', type=Path,
        help='Validate the actual production include and its shared uniform-to-parameter mapping.')
    parser.add_argument('--production-core', type=Path,
        help='Production Core proof (defaults to the selected include sibling); requires --production-expressions.')
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--execute', action='store_true', help='Creates offscreen D3D11 devices; requires exclusive GPU window.')
    parser.add_argument('--summarize', action='store_true', help='CPU-only read-back of an already completed oracle run.')
    args = parser.parse_args()
    if args.production_core and not args.production_expressions:
        parser.error('--production-core requires --production-expressions.')
    if args.production_expressions:
        args.helper = args.production_expressions
    if args.execute and args.summarize:
        parser.error('Choose either --execute or --summarize.')
    if args.summarize:
        supplement(args)
    elif args.execute:
        execute(args)
    else:
        prepare(args)


if __name__ == '__main__':
    main()
