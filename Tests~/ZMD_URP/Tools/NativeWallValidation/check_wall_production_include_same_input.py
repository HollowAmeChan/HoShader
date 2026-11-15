"""CPU checker for source pins and original-native wall parity; no GPU calls.

Accepts an external frozen configuration. Raw captures/assets remain local inputs.
"""
from pathlib import Path
import argparse
import hashlib
import json
import re
import numpy as np

def pin(path):
    path=Path(path).resolve();raw=path.read_bytes()
    return dict(path=str(path),bytes=len(raw),sha256=hashlib.sha256(raw).hexdigest().upper())

def same_file(expected):
    actual=pin(expected['path'])
    assert actual==expected,'Pinned file changed: '+expected['path']
    return actual

def expand(path,visited=None):
    path=Path(path).resolve();visited=set()if visited is None else set(visited)
    assert path not in visited,'Cyclic include';visited.add(path)
    return re.sub(r'^\s*#include "([^"]+)"\s*$',lambda match:expand(path.parent/match[1],visited),path.read_text(encoding='utf-8'),flags=re.M)

def compare(actual_path,expected,width):
    actual=pin(actual_path);same_file(expected)
    a=np.fromfile(actual_path,dtype='<u4');b=np.fromfile(expected['path'],dtype='<u4');assert a.shape==b.shape
    indexes=np.flatnonzero(a!=b)
    return dict(actual=actual,expected=expected,words=len(a),differentWords=len(indexes),firstMismatches=[dict(index=int(i),x=int(i%width),y=int(i//width),actual=f'{int(a[i]):08X}',expected=f'{int(b[i]):08X}')for i in indexes[:24]])

def check(config_path,installed,actual):
    config_path=Path(config_path).resolve();config=json.loads(config_path.read_text(encoding='utf-8'));root=Path(config['project']);candidate=config_path.parent
    assert config['schema']=='endfield-wall-production-include-unity-same-input-config-v1'
    result=dict(schema='endfield-wall-production-include-same-input-cpu-check-v1',configuration=pin(config_path),mode='ACTUAL_WORD_AUDIT'if actual else'INSTALLED_PREFLIGHT'if installed else'CPU_PREFLIGHT',qualification='STRICT_PRODUCTION_INCLUDE_CURRENT_WALL_ONLY_NOT_LIVE_STATE_OR_FULL_SCENE_ACCEPTANCE',sourcePins=[],comparisons=[],missingOutputs=[],strictZeroTolerance=True,wholeSceneAccepted=False)
    all_pins=config['locked']+config['constants']+config['initialColors']+config['expected']+[config[k]for k in ['initialDepth','initialStencil','mainTexture','noiseTexture']]+config['productionIncludes']
    if installed or actual:all_pins+=config['installed']
    seen=set()
    for item in all_pins:
        if item['path']not in seen:result['sourcePins'].append(same_file(item));seen.add(item['path'])
    manifest=json.loads((candidate/'wall-production-include-install-manifest-v1.json').read_text(encoding='utf-8'))
    for item in manifest['files']:same_file(item['source'])
    package=Path(config['productionPackageRoot']);package_name=json.loads((package/'package.json').read_text(encoding='utf-8'))['name'];assert package_name=='com.hoshader.zmd-urp'
    dependency=json.loads((root/'Packages'/'manifest.json').read_text(encoding='utf-8'))['dependencies'][package_name]
    assert dependency.startswith('file:')and Path(dependency[5:]).resolve()==package.resolve()
    production_assets=config['productionIncludeAssets'];assert len(production_assets)==4
    expected_paths=[package/asset.removeprefix('Packages/'+package_name+'/')for asset in production_assets]
    assert [str(path.resolve())for path in expected_paths]==[item['path']for item in config['productionIncludes']]
    shader_source=next(item['source']['path']for item in manifest['files']if item['relativePath'].endswith('/WallProductionIncludeV1c.shader'))
    shader=Path(shader_source).read_text(encoding='utf-8');include='#include "'+config['productionIncludeAssets'][0]+'"'
    assert shader.count(include)==1 and shader.count('#include')==1 and 'cbuffer 'not in shader and 'static precise 'not in shader
    expanded=shader.replace(include,expand(expected_paths[0]))
    v1e=config['preciseInlineReference'];same_file(v1e)
    inline=Path(v1e['path']).read_text(encoding='utf-8').replace('WallPreciseSameInputV1e','WallProductionIncludeV1c')
    result['expandedActualProductionTreeEqualsPassedV1eInline']=expanded==inline
    assert result['expandedActualProductionTreeEqualsPassedV1eInline']
    previous=json.loads(Path(config['v1eConfiguration']['path']).read_text(encoding='utf-8'));same_file(config['v1eConfiguration'])
    keys=['constants','initialColors','initialDepth','initialStencil','expected','mainTexture','noiseTexture','meshAsset','invertCulling','width','height']
    result['v1eStrictSourceAndExpectedUnchanged']=all(config[key]==previous[key]for key in keys);assert result['v1eStrictSourceAndExpectedUnchanged']
    result['productionPackageRoot']=str(package.resolve());result['productionIncludes']=config['productionIncludes'];result['installedFilesChecked']=installed or actual
    if actual:
        output=Path(config['output']);receipt_path=output/'actual-receipt.json';receipt=json.loads(receipt_path.read_text(encoding='utf-8'));result['receipt']=pin(receipt_path)
        required=['passed','inputColorsExact','inputDepthStencilExact','seedSourceGpuRoundtripExact','seedDebugDepthWordsExact','sourceTextureCpuRoundtripExact','productionIncludeInputsExact','productionIncludeInputsExactAfterDraw']
        result['runtimeFlags']={key:receipt.get(key)for key in required};result['executedWallDraws']=receipt['executedWallDraws'];result['compilerMessages']=receipt['compilerMessages'];result['runtimeFailure']=receipt.get('failure');result['productionIncludeDependencies']=receipt.get('productionIncludeDependencies')
        rows=[('initial-hdr-r11.raw',config['initialColors'][0]),('initial-motion-r10.raw',config['initialColors'][1]),('initial-depth32.raw',config['initialDepth']),('initial-stencil32.raw',config['initialStencil']),('initial-seed-debug-depth-uint.raw',config['initialDepth']),('after-wall86-mrt0.raw',config['expected'][0]),('after-wall86-depth32.raw',config['expected'][1]),('after-wall86-stencil32.raw',config['expected'][2])]
        for name,expected in rows:
            path=output/name
            if path.exists():result['comparisons'].append(dict(name=name,**compare(path,expected,config['width'])))
            else:result['missingOutputs'].append(name)
        result['totalRawWordsCompared']=sum(row['words']for row in result['comparisons'])
        result['passed']=not result['missingOutputs']and all(row['differentWords']==0 for row in result['comparisons'])and all(result['runtimeFlags'].values())and result['executedWallDraws']==1 and result['compilerMessages']==[]
    else:result['passed']=True
    return result

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--config',required=True);parser.add_argument('--output',required=True);parser.add_argument('--installed',action='store_true');parser.add_argument('--actual',action='store_true');args=parser.parse_args()
    output=Path(args.output);assert not output.exists(),'Fresh checker output required'
    report=check(args.config,args.installed,args.actual);output.write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
    print(json.dumps(dict(report=pin(output),passed=report['passed'],mode=report['mode'],comparisons=[dict(name=row['name'],differentWords=row['differentWords'],words=row['words'])for row in report['comparisons']])))
    raise SystemExit(0 if report['passed']else 1)
