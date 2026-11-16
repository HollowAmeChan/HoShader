"""Compare the production Silk helper against exact-symbol native PS slices.

This compiles two controlled compute wrappers, not original game bytecode.
The native source stays local. It must have the exact native696 identity.
No Unity, live process, capture or material asset is modified.
"""
from __future__ import annotations
import argparse
import ctypes as C
import hashlib
import json
import math
from pathlib import Path
import random
import struct
import subprocess

ROOT=Path(__file__).resolve().parents[3]
HELPER=ROOT/'ZMD_URP/Runtime/Shaders/EndfieldSilk.hlsl'
PS_SHA='4D824BF8B7339CC1D12449C4EA9CC52082A1B6AEBDCA948D467E0EA17D58D245'
EXACT_SYMBOL_SHA='C5E47616AFBB8CB77BA15F51BCE2C5C8DB70EB19B07B27DC5A295E6CDDDA26A5'

def sha(data):return hashlib.sha256(data).hexdigest().upper()

def compile_shader(source: str):
    dll=C.WinDLL('d3dcompiler_47.dll')
    compile=dll.D3DCompile
    compile.argtypes=[C.c_void_p,C.c_size_t,C.c_char_p,C.c_void_p,C.c_void_p,C.c_char_p,C.c_char_p,C.c_uint,C.c_uint,C.POINTER(C.c_void_p),C.POINTER(C.c_void_p)]
    compile.restype=C.c_long
    def bytes_of(blob):
        if not blob.value:return b''
        vt=C.cast(blob,C.POINTER(C.POINTER(C.c_void_p))).contents
        pointer=C.WINFUNCTYPE(C.c_void_p,C.c_void_p)(vt[3])(blob)
        size=C.WINFUNCTYPE(C.c_size_t,C.c_void_p)(vt[4])(blob)
        result=C.string_at(pointer,size)
        C.WINFUNCTYPE(C.c_ulong,C.c_void_p)(vt[2])(blob)
        return result
    data=source.encode('utf-8');code=C.c_void_p();errors=C.c_void_p()
    hr=compile(data,len(data),b'SilkControlledKernel',None,None,b'main',b'cs_5_0',1<<11,0,C.byref(code),C.byref(errors))
    bytecode=bytes_of(code);log=bytes_of(errors).decode('utf-8','replace')
    if hr<0:raise RuntimeError(log)
    return bytecode,log

def span(source,start,end):
    a=source.index(start);b=source.index(end,a)
    return source[a:b]

def wrapper(source,count):
    # Keep source expression spelling and order in the reference. Only replace
    # the one texture query with the explicit controlled RGBA input sample.
    material=span(source,'    float _763 =','    float _3124;')
    material=material.replace('_SilkStockingsMask.SampleBias(s_linear_repeat_sampler, float2(TEXCOORD.x, TEXCOORD.y), _GlobalMipBias)','mask')
    assert '.Sample' not in material
    tangent=span(source,'    float _485 =','    uint _511 =')
    tangent=tangent.replace('TEXCOORD_3.x','inputT.x').replace('TEXCOORD_3.y','inputT.y').replace('TEXCOORD_3.z','inputT.z')
    axes=span(source,'    float _3441 =','    float _3457 =')
    lobe=span(source,'    float _3956 =','    float _4033 =')
    lobe='\n'.join(line for line in lobe.splitlines() if not line.lstrip().startswith('float _4010 ='))
    lobe=lobe.replace('TEXCOORD_3.w','inputT.w')
    declarations='''
static float4 _SilkStockingsDryColor,_SilkStockingsWetColor,_SilkStockingsColor;
static float _SilkStockingsMinAffect,_SilkStockingsMaxAffect,_SilkStockingsAnisoDirection;
static float _SilkStockingsSpecularInt,_SilkStockingsSpecularFalloff,_SilkStockingsSpecularMinAtMinWetness;
static float _SilkStockingsSpecularValue,_SilkStockingsAdvance;
Texture2D<float4> Cases:register(t0);
'''
    for i in range(8):declarations+=f'RWTexture2D<float4> Out{i}:register(u{i});\n'
    ref='''
void Reference(float4 sample,float4 _BaseColor,float3 shadow,float roughness,float3 n,float4 inputT,
    float3 view,float3 clothHalf,float wetness,float4 mask,out float4 r0,out float4 r1,out float4 r2,out float4 r3)
{
    float _256=sample.a,_283=sample.a*_BaseColor.a,_280=sample.r*_BaseColor.r,_281=sample.g*_BaseColor.g,_282=sample.b*_BaseColor.b;
    float _403=shadow.r,_404=shadow.g,_405=shadow.b,_272=roughness,_587=wetness;
    float _448=n.x,_449=n.y,_450=n.z,_194=view.x,_195=view.y,_196=view.z;
    float _3938=clothHalf.x,_3939=clothHalf.y,_3940=clothHalf.z;
    float _3130=n.x,_3131=n.y,_3134=n.z;
'''+tangent+material+'''
    float _3421=_1238;
'''+axes+lobe+'''
    r0=float4(_1302,_1303,_1304,_1238);
    r1=float4(_1319,_1320,_1321,_1235);
    r2=float4(_1236,_1237,_4019,0);
    r3=float4(_506,_504,_505,0);
}
'''
    caller=f'''
[numthreads(64,1,1)]void main(uint3 id:SV_DispatchThreadID)
{{
    if(id.x>={count})return;
    float4 p[14];
    [unroll]for(uint i=0;i<14;i++)p[i]=Cases.Load(int3(i,id.x,0));
    _SilkStockingsDryColor=p[7];_SilkStockingsWetColor=p[8];_SilkStockingsColor=p[9];
    _SilkStockingsMinAffect=p[10].x;_SilkStockingsMaxAffect=p[10].y;_SilkStockingsAnisoDirection=p[10].z;_SilkStockingsSpecularInt=p[10].w;
    _SilkStockingsSpecularFalloff=p[11].x;_SilkStockingsSpecularMinAtMinWetness=p[11].y;_SilkStockingsSpecularValue=p[11].z;_SilkStockingsAdvance=p[11].w;
    EndfieldSilkMaterial s=EndfieldNativeSilkMaterial(p[0],p[1],p[2].rgb,p[13].x,dot(p[3].xyz,p[5].xyz),p[13].y,p[12]);
    float3 t=EndfieldNativeSilkTangent(p[3].xyz,p[4].xyz);
    float lobe=EndfieldNativeSilkAnisotropicLobe(p[3].xyz,t,p[4].w,p[5].xyz,p[6].xyz,s.roughness,s.anisotropy,s.viewOpacity,s.specularIntensity);
    float4 r0,r1,r2,r3;
    Reference(p[0],p[1],p[2].rgb,p[13].x,p[3].xyz,p[4],p[5].xyz,p[6].xyz,p[13].y,p[12],r0,r1,r2,r3);
    uint2 uv=uint2(id.x,0);
    Out0[uv]=float4(s.albedo,s.roughness);Out1[uv]=float4(s.shadowAlbedo,s.anisotropy);
    Out2[uv]=float4(s.viewOpacity,s.specularIntensity,lobe,0);Out3[uv]=float4(t,0);
    Out4[uv]=r0;Out5[uv]=r1;Out6[uv]=r2;Out7[uv]=r3;
}}
'''
    return declarations+HELPER.read_text(encoding='utf-8-sig')+ref+caller

def fixtures():
    rng=random.Random(696134)
    def vector():
        p=[rng.uniform(-1,1) for _ in range(3)];length=math.sqrt(sum(x*x for x in p));return [x/length for x in p]
    rows=[]
    for i in range(1024):
        base=[rng.random() for _ in range(4)]
        color=[rng.uniform(.05,1.3) for _ in range(4)]
        n=vector();t=vector();v=vector();h=vector()
        rows.append([base,color,[rng.random() for _ in range(3)]+[0],n+[0],t+[1 if i%2 else -1],v+[0],h+[0],
                     [rng.uniform(.1,1.8) for _ in range(3)]+[1],[rng.uniform(.1,1.8) for _ in range(3)]+[1],
                     [rng.random() for _ in range(4)],[0,.9,rng.uniform(-.8,.8),rng.uniform(0,2)],
                     [rng.choice([0,.25,1,2]),rng.uniform(0,1.2),rng.uniform(-.5,2.5),i%2],
                     [rng.random() for _ in range(4)],[rng.choice([0,.001,.05,.3,.7,1]),rng.choice([0,.25,.6,1]),0,0]])
    # Material capture values and explicit alpha/view/grazing boundaries.
    for i in range(64):
        angle=(i%8)/7*1.5
        rows[i][0][3]=[0,.01,.5,1][i%4];rows[i][1]=[1,1,1,1]
        rows[i][3]=[0,0,1,0];rows[i][4]=[1,.2,.1,1 if i%2 else -1]
        rows[i][5]=[math.sin(angle),0,math.cos(angle),0];rows[i][6]=rows[i][5][:]
        rows[i][7]=rows[i][8]=[1,1,1,1];rows[i][9]=[.03071344,.03071344,.03310476,1]
        rows[i][10]=[0,.9,-.04,.2];rows[i][11]=[0,1,1.7,0];rows[i][13][1]=0
    # NDF's exact equal numerator/denominator branch.
    rows[64][3]=rows[64][5]=rows[64][6]=[0,0,1,0]
    rows[64][4]=[1,0,0,1];rows[64][0][3]=0;rows[64][9][3]=1
    rows[64][10][2]=0;rows[64][11][3]=0;rows[64][13]=[1,0,0,0]
    return rows

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--native-symbols',required=True,type=Path)
    p.add_argument('--symbol-audit',required=True,type=Path)
    p.add_argument('--oracle',required=True,type=Path)
    p.add_argument('--output',required=True,type=Path)
    a=p.parse_args();a.output=a.output.resolve();a.output.mkdir(exist_ok=False,parents=True)
    audit=json.loads(a.symbol_audit.read_text(encoding='utf-8'))
    link=audit['link'];assert link['nativeEntry']==696 and link['parameterEntry']==134 and not audit['unresolved']
    assert any(d['sha256']==PS_SHA and d['stage']=='pixel' for d in link['dxbc'])
    assert sha(a.native_symbols.read_bytes())==EXACT_SYMBOL_SHA, 'Native exact-symbol source identity changed'
    source=a.native_symbols.read_text(encoding='utf-8')
    assert '// EXACT serialized ForwardLit LOD600 native696 -> parameter134' in source
    rows=fixtures();hlsl=wrapper(source,len(rows));bytecode,log=compile_shader(hlsl)
    (a.output/'controlled.hlsl').write_text(hlsl,encoding='utf-8');(a.output/'controlled.dxbc').write_bytes(bytecode)
    data=b''.join(struct.pack('<4f',*field) for row in rows for field in row)
    (a.output/'cases.raw').write_bytes(data)
    manifest={'schema':'endfield-native-compute-input-v1','label':'Controlled Silk material/tangent/aniso comparison',
              'provenance':'Self-compiled controlled compute, production helper versus exact-symbol native696 expression slices; explicit synthetic samples. Not original game compute/pixels or full PS parity.',
              'output':str(a.output/'gpu'),'shader':{'path':str(a.output/'controlled.dxbc'),'sha256':sha(bytecode)},
              'constants':[],'textures':[{'slot':0,'path':str(a.output/'cases.raw'),'sha256':sha(data),'format':'R32G32B32A32_Float','width':14,'height':len(rows),'rowPitch':14*16}],
              'samplers':[],'outputs':[{'slot':i,'width':len(rows),'height':1,'format':'R32G32B32A32_Float','initialization':'NaN'} for i in range(8)],
              'dispatch':{'x':(len(rows)+63)//64,'y':1,'z':1}}
    path=a.output/'input.json';path.write_text(json.dumps(manifest,indent=2),encoding='utf-8')
    run=subprocess.run([str(a.oracle),str(path)],capture_output=True,text=True,encoding='utf-8',errors='replace')
    (a.output/'oracle-stdout.json').write_text(run.stdout,encoding='utf-8')
    if run.returncode:raise RuntimeError(run.stdout+run.stderr)
    results=[]
    for i in range(4):
        actual=struct.unpack('<'+'f'*(len(rows)*4),(a.output/f'gpu/u{i}.raw').read_bytes())
        reference=struct.unpack('<'+'f'*(len(rows)*4),(a.output/f'gpu/u{i+4}.raw').read_bytes())
        failures=[];max_error=0
        for offset,(x,y) in enumerate(zip(actual,reference)):
            error=abs(x-y);max_error=max(max_error,error)
            if not math.isfinite(x) or not math.isfinite(y) or error>2e-5+abs(y)*2e-5:failures.append({'case':offset//4,'channel':offset%4,'actual':x,'reference':y,'error':error})
        results.append({'output':i,'referenceOutput':i+4,'maxAbsoluteError':max_error,'failures':failures[:20],'failureCount':len(failures)})
    report={'schema':'endfield-silk-controlled-kernel-v1','passed':all(not r['failureCount'] for r in results),'cases':len(rows),'scalarsCompared':len(rows)*16,
            'originalComputeShaderExecuted':False,'selfCompiledControlledWrapper':True,
            'oracleGenericIdentityCaution':'The frozen replay runner uses generic original-shader labels for all caller-supplied DXBC. This fixture is explicitly self-compiled; those inherited labels do not establish original-game execution.',
            'helper':str(HELPER),'helperSHA256':sha(HELPER.read_bytes()),'nativePSSHA256':PS_SHA,'nativeSymbolSourceSHA256':sha(a.native_symbols.read_bytes()),'symbolAuditSHA256':sha(a.symbol_audit.read_bytes()),
            'compilerLog':log,'oracleSHA256':sha(a.oracle.read_bytes()),'results':results,
            'boundary':'Self-compiled controlled expression-slice comparison on D3D11. No unmodified original PS dispatch, Unity production caller, texture sampling, saved material, original geometry or image acceptance.'}
    (a.output/'report.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(json.dumps(report,indent=2));return 0 if report['passed'] else 1

if __name__=='__main__':raise SystemExit(main())
