#!/usr/bin/env python3
"""Read-only audit of the scoped Hair01 Forward material opt-in."""
from __future__ import annotations
import copy
import json
from pathlib import Path
from audit_native_pregb_saved_deployment import body, chunks, need, sha

ROOT=Path(__file__).resolve().parents[2]
PROJECT=ROOT/'Tests~/ZMD_viewer/UnityProject'
OUTPUT=PROJECT/'TestResults/ArdeliaFurSource/ForwardHairRim'
SCENE_SHA='aad3ba5743c80ada0c3a68b46409f38775dfac6508edea28e3146fecfea3f77f'

def run():
    deployment=json.loads((OUTPUT/'material-deployment.json').read_text(encoding='utf-8-sig'))
    manifest=json.loads((OUTPUT/'material-sha-before.json').read_text(encoding='utf-8-sig'))
    target=PROJECT/deployment['materialPath']
    before=(OUTPUT/'material-before-deployment.mat.txt').read_bytes()
    after=target.read_bytes()
    need(sha(before)==deployment['beforeMaterialSHA256'] and sha(after)==deployment['afterMaterialSHA256'],'Material deployment hashes changed.')
    old=body(chunks(before)['2100000'])['Material']
    new=body(chunks(after)['2100000'])['Material']
    need(old['m_Name']==new['m_Name']=='M_actor_ardelia_hair_01','Wrong material identity.')
    a,b=copy.deepcopy(old),copy.deepcopy(new)
    def remove_flag(material):
        values=material['m_SavedProperties']['m_Floats']
        entries=[entry for entry in values if '_NativeHairRimSource' in entry]
        need(len(entries)<=1,'Duplicate source consumer property.')
        material['m_SavedProperties']['m_Floats']=[entry for entry in values if '_NativeHairRimSource' not in entry]
        return entries[0]['_NativeHairRimSource'] if entries else 0
    need(remove_flag(a)==0 and remove_flag(b)==1,'Require exactly source flag0->1.')
    need(a==b,'Unrelated material fields, textures, keywords, render state or references changed.')
    changed=[]
    for relative,expected in manifest.items():
        path=PROJECT/relative.replace('\\','/')
        need(path.is_file(),'Deleted material '+relative)
        if sha(path.read_bytes())!=expected: changed.append(path.resolve())
    need(changed==[target.resolve()],'Unrelated material bytes changed.')
    need(len(list((PROJECT/'Assets').rglob('*.mat')))==len(manifest),'Material file inventory changed.')
    need(sha((PROJECT/'Assets/EndfieldPreview/EndministratorPreview.unity').read_bytes())==SCENE_SHA,'Saved scene changed.')
    return dict(schema='endfield-forward-hair-rim-saved-deployment-audit-v1',passed=True,
        scope='Only serialized Hair01 source flag0->1,377-material byte inventory and original scene SHA. No Unity/GPU or original-frame proof.',
        materials=len(manifest),changedMaterials=1,unrelatedMaterialFieldChanges=0,sceneSHA256=SCENE_SHA,
        beforeMaterialSHA256=sha(before),afterMaterialSHA256=sha(after))

if __name__=='__main__':
    report=run()
    (OUTPUT/'saved-material-audit.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    print(json.dumps(report,ensure_ascii=False))
