#!/usr/bin/env python3
"""Read-only two-material source tint opt-in audit; no scene changes."""
import copy
import json
from pathlib import Path
from audit_native_pregb_saved_deployment import body, chunks, need, sha

ROOT=Path(__file__).resolve().parents[2]
PROJECT=ROOT/'Tests~/ZMD_viewer/UnityProject'
OUTPUT=PROJECT/'TestResults/ArdeliaFurSource/RimTint'
SCENE=PROJECT/'Assets/EndfieldPreview/EndministratorPreview.unity'

def run():
    deployment=json.loads((OUTPUT/'material-deployment.json').read_text(encoding='utf-8-sig'))
    inventory=json.loads((OUTPUT/'materials-before-sha.json').read_text(encoding='utf-8-sig'))
    need(deployment['saved'] and len(deployment['changedMaterials'])==2,'Wrong deployment inventory.')
    changed=[]
    for relative,expected in inventory.items():
        target=PROJECT/relative.replace('\\','/')
        need(target.is_file(),'Material or meta was deleted.')
        if sha(target.read_bytes())!=expected:changed.append(target.resolve())
    paths=[PROJECT/path for path in deployment['changedMaterials']]
    need(set(changed)=={p.resolve() for p in paths},'Unrelated material/meta byte changes.')
    need(len(list((PROJECT/'Assets').rglob('*.mat')))*2==len(inventory),'Material file inventory changed.')
    for path in paths:
        before=(OUTPUT/(path.stem+'-before.mat.txt')).read_bytes();after=path.read_bytes()
        a=copy.deepcopy(body(chunks(before)['2100000'])['Material']);b=copy.deepcopy(body(chunks(after)['2100000'])['Material'])
        def remove_flag(material):
            values=material['m_SavedProperties']['m_Floats'];found=[x['_NativeRimTintSource'] for x in values if '_NativeRimTintSource' in x]
            need(len(found)<=1,'Duplicate source tint flag.')
            material['m_SavedProperties']['m_Floats']=[x for x in values if '_NativeRimTintSource' not in x]
            return found[0] if found else 0
        need(remove_flag(a)==0 and remove_flag(b)==1,'Source tint flag did not change0->1.')
        need(a==b,'Unrelated material fields/textures/keywords/refs changed: '+path.name)
    need(sha(SCENE.read_bytes())==deployment['sceneSHA256'],'Scene bytes changed.')
    result=dict(schema='endfield-native-rim-tint-material-audit-v1',passed=True,materialCount=len(inventory)//2,
        changedMaterials=2,changedFlag='_NativeRimTintSource0->1',unrelatedMaterialFieldChanges=0,unchangedMetaFiles=len(inventory)//2,
        sceneSHA256=sha(SCENE.read_bytes()),scope='Serialized material fields and material/meta inventory only; no Unity/GPU/full-source-frame parity claim.')
    (OUTPUT/'saved-material-source-audit.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    return result

if __name__=='__main__':print(json.dumps(run(),ensure_ascii=False))
