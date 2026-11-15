"""Recover the exact old oracle source from Git, without touching its live worktree.

The existing build-identity bytes and original replay outputs stay unchanged.
Every recorded build file gets a byte-identical historical mapping, including
the three retained binary payloads. All Git source blobs must match directly;
no newline conversion, source reconstruction, or recompilation is performed.
"""
from datetime import datetime,timezone
import hashlib
import json
from pathlib import Path
import subprocess

ROOT=Path(__file__).resolve().parents[1] / "Research" / "NativeBloomChain_20261115"
BUILD=Path(r'D:\ZMD_unpack\tools\EndfieldNativeComputeReplay\evidence\tool-build-identity-shex-v1.json')
BUILD_SHA='F333B690F2C13F5BC8E97EC264873C535AF03DE20EE27580B93D22DA911CE437'
COMMIT='cfba4222463f873eed184b8205976820e19d10ad'
FIRST_FAILURE=Path(r'D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeBloomChain-20261115-0706\native-bloom-chain-checks.json')
FIRST_FAILURE_SHA='19D309F3D36E930D1324F639509FDBDABEBEFCBEC8B430DB5FC4DC757DACD69F'

def sha(path):return hashlib.sha256(Path(path).read_bytes()).hexdigest().upper()
def identity(path):return dict(path=str(Path(path).resolve()),sha256=sha(path))
def write(path,raw):
    path.parent.mkdir(parents=True,exist_ok=True)
    with path.open('xb') as stream:stream.write(raw)
def write_json(path,doc):write(path,(json.dumps(doc,indent=2,allow_nan=False)+'\n').encode('utf-8'))

def main():
    destination=ROOT/'HistoricalComputeOracleSnapshot'
    assert not destination.exists() and sha(BUILD)==BUILD_SHA and sha(FIRST_FAILURE)==FIRST_FAILURE_SHA
    first=json.loads(FIRST_FAILURE.read_text());assert not first['passed'] and first['formalDispatches']==first['formalDraws']==0
    build=json.loads(BUILD.read_text()); entries=[]
    for original in build['files']:
        relative=original['relative'].replace('\\','/')
        if relative.startswith('bin/'):
            raw=Path(original['path']).read_bytes();origin='ByteIdenticalRetainedBinary'
        else:
            raw=subprocess.check_output(['git','-C',r'D:\ZMD_unpack','show',COMMIT+':tools/EndfieldNativeComputeReplay/'+relative]);origin='UnmodifiedGitBlob'
        assert hashlib.sha256(raw).hexdigest().upper()==original['sha256'],relative
        target=destination/relative;write(target,raw)
        entries.append(dict(relative=relative,origin=origin,original=dict(path=original['path'],sha256=original['sha256']),snapshot=identity(target)))
    mapping=destination/'historical-build-map.json'
    write_json(mapping,dict(schema='endfield-native-compute-historical-build-snapshot-v1',createdUtc=datetime.now(timezone.utc).isoformat(),
        originalBuildIdentity=identity(BUILD),gitRepository=r'D:\ZMD_unpack',gitCommit=COMMIT,snapshotPreparationScript=identity(Path(__file__)),
        firstFailedUnityReport=identity(FIRST_FAILURE),boundary='Historical source map only. Current mutable R16-development source is not the old binary source. Exact original build identity and captured replay outputs remain untouched.',
        entries=entries))
    original_manifest=ROOT/'fixtures-camera065825-v1/native-bloom-chain-fixtures.json'
    manifest=json.loads(original_manifest.read_text());manifest['originalFixtureManifest']=identity(original_manifest)
    manifest['computeBuildSourceSnapshot']=identity(mapping)
    new_manifest=original_manifest.with_name('native-bloom-chain-fixtures-historical-source-v2.json')
    write_json(new_manifest,manifest)
    print(json.dumps(dict(mapping=identity(mapping),entries=len(entries),manifest=identity(new_manifest)),indent=2))

if __name__=='__main__':main()
