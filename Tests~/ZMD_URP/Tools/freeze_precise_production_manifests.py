"""Append proven output-only precision provenance; never alter original expectations."""
from pathlib import Path
from datetime import datetime,timezone
import copy,hashlib,json

ROOT=Path(__file__).resolve().parents[1] / "Research" / "NativeBloomChain_20261115"
NEW_SHA='796A4FEFD473E65F432F885AC28856A9654E5FD1BB2FEC57755008D175E33898'
OLD_SHA='65670B94E6C75EBA98659FDFFBD8E5159F04F784BC47C59609E955A6644B5F42'

def sha(p):return hashlib.sha256(Path(p).read_bytes()).hexdigest().upper()
def identity(p):return dict(path=str(Path(p).resolve()),sha256=sha(p))
def read(p):return json.loads(Path(p).read_text(encoding='utf-8-sig'))
def write(p,j):
    with Path(p).open('x',encoding='utf-8') as stream:json.dump(j,stream,indent=2,allow_nan=False);stream.write('\n')

def main():
    chain=ROOT/'fixtures-camera065825-v1/native-bloom-chain-fixtures-historical-source-v2.json'
    controls=ROOT.parent/'NativeBloom_20261115/fixtures-v2/native-bloom-fixtures.json'
    probe=Path(r'D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeBloomPrecision-20261115-0728\native-bloom-precision-probe.json')
    assert sha(chain)=='A580BCE4F74ADF848F70D50860D523D11CF39BB29428EFCFAF5F198F9B6D6240'
    assert sha(controls)=='559ADBFF258B2F0C576B2B9F58C59C709FBD4A125DB28ADDE1A9D8200035CAA2'
    assert sha(probe)=='38B644D3BAE31A4D9D306E582DB8C9ADCCB40F93E21B58F87136D4ABF2639E06'
    p=read(probe);old=probe.parent/'production-baseline.compute.txt';clone=probe.parent/'precise-output-only.compute.txt'
    assert p['passed'] and p['baselineReproduced'] and p['preciseR11BitExact'] and p['preciseFP32BitExact'] and p['productionSourceUnchanged']
    assert sha(old)==OLD_SHA and sha(clone)==NEW_SHA
    assert clone.read_text().replace(p['preciseStoreStatement'],p['originalStoreStatement'])==old.read_text()
    previous_chain=read(chain);previous_controls=read(controls);production=Path(previous_chain['productionCompute']['path'])
    assert previous_chain['productionCompute']['sha256']==previous_controls['productionCompute']['sha256']==OLD_SHA and sha(production)==NEW_SHA
    assert production.read_bytes()==clone.read_bytes()
    proof=ROOT/'production-output-only-precision-proof-v1.json'
    write(proof,dict(schema='endfield-native-bloom-output-precision-edit-proof-v1',createdUtc=datetime.now(timezone.utc).isoformat(),
        preparationScript=identity(Path(__file__)),previousChainManifest=identity(chain),previousSixCaseManifest=identity(controls),
        precisionProbeReport=identity(probe),independentProbeAudit=identity(ROOT/'unity-precision-probe-independent-audit-0728-v1.json'),
        baselineSource=identity(old),precisionCloneSource=identity(clone),currentProductionCompute=identity(production),
        originalStoreStatement=p['originalStoreStatement'],preciseStoreStatement=p['preciseStoreStatement'],sourceInverseExactlyRestoresBaseline=True,
        priorNumericalFailure=identity(Path(r'D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeBloomChainNullSchema-20261115-0718\native-bloom-chain-checks.json')),
        boundary='The root applied exactly the independently GPU-proven temporary clone bytes as production. Only upsample final expression is assigned through one precise float4 variable; no arithmetic expression, inputs, CB, original programs, expected pixels, graph, post consumer or tolerance changed. The historical0728 precision probe intentionally pins the old65670B baseline and is not directly rerunnable against the new production baseline.'))
    destinations=[]
    for old_path,document,new_path in [(chain,previous_chain,chain.with_name('native-bloom-chain-fixtures-precise-output-v3.json')),
                                       (controls,previous_controls,ROOT/'native-bloom-six-controls-precise-output-v3.json')]:
        new=copy.deepcopy(document);new['productionCompute']=identity(production);new['previousFixtureManifest']=identity(old_path);new['precisionEditProof']=identity(proof)
        check=copy.deepcopy(new);check['productionCompute']=document['productionCompute'];del check['previousFixtureManifest'];del check['precisionEditProof'];assert check==document
        write(new_path,new);destinations.append(identity(new_path))
    print(json.dumps(dict(proof=identity(proof),manifests=destinations),indent=2))

if __name__=='__main__':main()
