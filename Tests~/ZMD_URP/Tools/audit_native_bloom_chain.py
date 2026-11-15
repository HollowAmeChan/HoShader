"""Independent file-only audit of frozen native Bloom chain and optional Unity raw results."""
from __future__ import annotations
import argparse
import csv
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import numpy as np

ROOT=Path(__file__).resolve().parents[1] / "Research" / "NativeBloomChain_20261115"

def sha(path):
    with Path(path).open('rb') as stream: return hashlib.file_digest(stream,'sha256').hexdigest().upper()

def identity(path):
    path=Path(path).resolve()
    return dict(path=str(path),sha256=sha(path))

def read(path): return json.loads(Path(path).read_text(encoding='utf-8-sig'))

def verify_references(document, found):
    if isinstance(document,dict):
        if 'path' in document and 'sha256' in document:
            p=Path(document['path']); assert sha(p)==document['sha256'],str(p)
            found[str(p.resolve())]=document['sha256']
        for v in document.values(): verify_references(v,found)
    elif isinstance(document,list):
        for v in document: verify_references(v,found)

def decode_r11(path):
    words=np.fromfile(path,dtype='<u4')
    values=np.empty((len(words),3),dtype='<f4')
    for c,shift,bits in ((0,0,6),(1,11,6),(2,22,5)):
        lane=(words>>shift)&((1<<(bits+5))-1); mantissa=lane&((1<<bits)-1); exponent=lane>>bits
        x=np.ldexp(1+mantissa.astype(np.float64)/(1<<bits),exponent.astype(np.int32)-15)
        sub=exponent==0; x[sub]=np.ldexp(mantissa[sub].astype(np.float64),-14-bits)
        x[(exponent==31)&(mantissa==0)]=np.inf; x[(exponent==31)&(mantissa!=0)]=np.nan
        values[:,c]=x
    return values.reshape(-1)

def inspect_compare(observed,expected_path,packed):
    assert sha(observed['actualRaw'])==observed['actualSha256']
    actual_raw=np.fromfile(observed['actualRaw'],dtype=np.uint8); expected_raw=np.fromfile(expected_path,dtype=np.uint8)
    assert actual_raw.shape==expected_raw.shape
    xor=np.bitwise_xor(actual_raw,expected_raw)
    assert sha(observed['xorRaw'])==observed['xorSha256'] and np.array_equal(xor,np.fromfile(observed['xorRaw'],dtype=np.uint8))
    actual=decode_r11(observed['actualRaw']) if packed else np.fromfile(observed['actualRaw'],dtype='<f4')
    expected=decode_r11(expected_path) if packed else np.fromfile(expected_path,dtype='<f4')
    error=np.abs(actual.astype(np.float64)-expected.astype(np.float64))
    finite=np.isfinite(actual)&np.isfinite(expected)
    allowance=float(np.float32(2e-5))+float(np.float32(2e-5))*np.abs(expected.astype(np.float64))
    difference=np.subtract(actual,expected,dtype=np.float32)
    saved_difference=np.fromfile(observed['differenceRaw'],dtype='<f4')
    assert sha(observed['differenceRaw'])==observed['differenceSha256']
    assert np.array_equal(difference.view(np.uint32),saved_difference.view(np.uint32))
    counts=dict(comparedComponents=len(actual),changedComponents=int(np.count_nonzero(actual.view(np.uint32)!=expected.view(np.uint32))),
                failedComponents=int(np.count_nonzero(~finite|(error>allowance))),nonfiniteComponents=int(np.count_nonzero(~finite)),
                mismatchedRawBytes=int(np.count_nonzero(xor)),mismatchedRawTexels=int(np.count_nonzero(np.any(xor.reshape(-1,4 if packed else 16),axis=1))))
    for name,value in counts.items(): assert observed[name]==value,(observed['name'],name,value,observed[name])
    assert observed['readbackDone'] and not observed['readbackError']
    assert observed['readbackWidth']==observed['width'] and observed['readbackHeight']==observed['height'] and observed['readbackDepth']==observed['readbackLayerCount']==1
    assert observed['readbackLayerDataSize']==len(actual_raw)
    assert observed['maximumAbsoluteError']==float(error.max())
    positions=np.flatnonzero(actual.view(np.uint32)!=expected.view(np.uint32))[:256]
    with Path(observed['firstDifferencesCsv']).open(newline='',encoding='utf-8') as stream: rows=list(csv.DictReader(stream))
    assert len(rows)==len(positions)
    components=3 if packed else 4
    for row,index in zip(rows,positions):
        pixel=int(index)//components
        assert (int(row['x']),int(row['y']),int(row['channel']))==(pixel%observed['width'],pixel//observed['width'],int(index)%components)
        assert float(row['actual'])==float(actual[index]) and float(row['expected'])==float(expected[index])
        assert float(row['absoluteError'])==float(error[index]) and float(row['allowance'])==float(allowance[index])
    passed=counts['failedComponents']==0 and counts['nonfiniteComponents']==0 and (not packed or counts['mismatchedRawBytes']==0)
    assert observed['passed']==passed and observed['rawExactlyEqual']==(counts['mismatchedRawBytes']==0)
    return dict(name=observed['name'],passed=passed,maximumAbsoluteError=float(error.max()),**counts)

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--manifest',type=Path,default=ROOT/'fixtures-camera065825-v1/native-bloom-chain-fixtures.json')
    parser.add_argument('--unity-report',type=Path)
    parser.add_argument('--output',type=Path,required=True)
    args=parser.parse_args(); destination=args.output.resolve()
    assert destination.is_relative_to(ROOT) and destination!=ROOT and not destination.exists()
    manifest=read(args.manifest); assert manifest['schema']=='endfield-native-bloom-chain-fixtures-v1'
    references={}; verify_references(manifest,references)
    spec=read(manifest['spec']['path']); verify_references(spec,references)
    assert len(spec['stages'])==len(manifest['stages'])==17 and len(manifest['consumers'])==2
    source=np.fromfile(manifest['source']['path'],dtype='<f2'); assert source.size==2560*1600*4 and np.isfinite(source).all()
    stages=[]
    for declared,fixture in zip(spec['stages'],manifest['stages']):
        original_input=read(fixture['originalInput']['path']); original_report=read(fixture['originalReport']['path'])
        assert original_report['passed'] and original_report['executionSucceeded'] and original_report['originalComputeShaderUnchanged'] and not original_report['shaderBytesModified']
        assert original_report['inputSha256']==fixture['originalInput']['sha256'] and original_report['shader']['sha256']==declared['program']['sha256']
        actual=decode_r11(fixture['expectedRaw']['path']); diagnostic=np.fromfile(fixture['expectedDecoded']['path'],dtype='<f4')
        assert np.array_equal(actual.view(np.uint32),diagnostic.view(np.uint32)) and np.isfinite(actual).all()
        assert actual.size==declared['width']*declared['height']*3
        for slot,edge in enumerate((declared['input0'],declared['input1'])):
            if edge==-2: continue
            expected=manifest['source'] if edge==-1 else manifest['stages'][edge]['output']
            binding=next(t for t in original_input['textures'] if t['slot']==slot)
            assert binding['sha256']==expected['sha256'] and binding['format']==expected['format']
            actual_binding=next(t for t in original_report['actualSrvTextures'] if t['slot']==slot)
            assert actual_binding['sha256']==expected['sha256'] and actual_binding['resource']['format']==expected['format']
        stages.append(dict(index=declared['index'],label=declared['label'],output=fixture['expectedRaw'],components=int(actual.size),minimum=float(actual.min()),maximum=float(actual.max())))
    consumers=[]
    for fixture in manifest['consumers']:
        report=read(fixture['originalReport']['path']); assert report['passed'] and report['originalPixelShaderUnchanged']
        expected=np.fromfile(fixture['expectedRaw']['path'],dtype='<f4'); assert expected.size==2560*1600*4 and np.isfinite(expected).all()
        consumers.append(dict(candidate=fixture['candidate'],output=fixture['expectedRaw'],minimum=float(expected.min()),maximum=float(expected.max())))
    document=dict(schema='endfield-native-bloom-chain-offline-audit-v1',createdUtc=datetime.now(timezone.utc).isoformat(),
                  manifest=identity(args.manifest),spec=manifest['spec'],auditScript=identity(Path(__file__)),
                  scope='File-only independent identity/packing/boundary audit; no Unity, game or new GPU execution.',
                  referenceFilesVerified=len(references),references=[dict(path=p,sha256=h) for p,h in references.items()],
                  originalStages=stages,originalConsumers=consumers,unityValidated=False)
    if 'computeBuildSourceSnapshot' in manifest:
        mapping=read(manifest['computeBuildSourceSnapshot']['path']); build=read(mapping['originalBuildIdentity']['path'])
        assert mapping['gitCommit']=='cfba4222463f873eed184b8205976820e19d10ad' and len(mapping['entries'])==len(build['files'])==13
        for original in build['files']:
            entry=next(e for e in mapping['entries'] if e['original']['path']==original['path'])
            assert original['sha256']==entry['original']['sha256']==entry['snapshot']['sha256']==sha(entry['snapshot']['path'])
            assert entry['origin']==('ByteIdenticalRetainedBinary' if entry['relative'].startswith('bin/') else 'UnmodifiedGitBlob')
        document['historicalBuildMapping']=dict(identity=manifest['computeBuildSourceSnapshot'],verifiedEntries=13,sourceBlobs=10,binaries=3)
    if args.unity_report:
        report=read(args.unity_report); assert report['schema']=='endfield-native-bloom-chain-checks-v1'
        assert report['manifestSha256']==sha(args.manifest) and report['packedR11MustMatch'] and report['rowOrder']=='x-fast-y0-first-no-transform'
        assert np.float32(report['absoluteTolerance'])==np.float32(2e-5) and np.float32(report['relativeTolerance'])==np.float32(2e-5)
        assert len(report['stages'])==17 and len(report['consumers'])==2
        assert report['formalDispatches']==17 and report['formalDraws']==2 and report['verifiedTextureUploads']==3
        assert report['calibrationPassed'] and report['originalEvidenceVerified'] and report['sourceOriginVerified'] and report['packageFilesUnchanged']
        assert report['calibrationDispatches']==report['calibrationDraws']==1 and len(report['calibrations'])==2
        result_root=args.unity_report.parent
        for label,tex in [('source-half-upload',manifest['source']),*[("lut-half-upload-"+f['candidate'],f['lut']) for f in manifest['consumers']]]:
            assert sha(result_root/(label+'.rgba16f'))==tex['sha256']
        for marker in report['calibrations']:
            assert marker['passed'] and marker['failures']==0 and sha(marker['actualRaw'])==marker['actualSha256']
            yy,xx=np.indices((13,17))
            if marker['name']=='R11-marker':
                expected_marker=np.stack(((xx+1)*.03125,(yy+1)*.0625,((xx+3*yy)%7)*.125),axis=-1).astype('<f4').reshape(-1)
                actual_marker=decode_r11(marker['actualRaw'])
            else:
                expected_marker=np.stack((xx+.5,yy+.5,np.ones_like(xx),np.ones_like(xx)),axis=-1).astype('<f4').reshape(-1)
                actual_marker=np.fromfile(marker['actualRaw'],dtype='<f4')
            assert np.array_equal(expected_marker.view(np.uint32),actual_marker.view(np.uint32))
        comparisons=[inspect_compare(a,e['expectedRaw']['path'],True) for a,e in zip(report['stages'],manifest['stages'])]
        comparisons += [inspect_compare(a,e['expectedRaw']['path'],False) for a,e in zip(report['consumers'],manifest['consumers'])]
        document.update(unityReport=identity(args.unity_report),unityValidated=True,unityDeclaredPassed=report['passed'],unityComparisons=comparisons)
        assert report['passed']==all(c['passed'] for c in comparisons)
    destination.write_text(json.dumps(document,indent=2,allow_nan=False)+'\n',encoding='utf-8')
    print(json.dumps(dict(audit=identity(destination),referenceFilesVerified=len(references),unityValidated=document['unityValidated']),indent=2))

if __name__=='__main__':main()
