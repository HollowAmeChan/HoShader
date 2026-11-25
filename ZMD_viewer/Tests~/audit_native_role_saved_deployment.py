#!/usr/bin/env python3
"""Audit only source74 component/ten owner fields and original asset bytes."""
from __future__ import annotations
import argparse
import copy
import json
from pathlib import Path
from audit_native_pregb_saved_deployment import body, need, sha
from audit_opaque_outline_saved_deployment import documents, exactly_one, mono_components, script_guid
from audit_native_rim_depth_saved_deployment import collect_assets, ASSET_SCOPE

ROOT=Path(__file__).resolve().parents[2]
PROJECT=ROOT/'Tests~/ZMD_viewer/UnityProject'
OUTPUT=PROJECT/'TestResults/ArdeliaFurSource/RoleReceiver'
SCENE=PROJECT/'Assets/EndfieldPreview/EndministratorPreview.unity'
BASELINE='aad3ba5743c80ada0c3a68b46409f38775dfac6508edea28e3146fecfea3f77f'

def snapshot():
    raw=SCENE.read_bytes();docs,_=documents(raw)
    need(sha(raw)==BASELINE and len(docs)==884,'Require original884 baseline before deployment.')
    files,counts=collect_assets()
    value=dict(schema='endfield-native-role-assets-before-v1',passed=True,sceneSHA256=BASELINE,scope=ASSET_SCOPE,counts=counts,files=files)
    path=OUTPUT/'assets-before-deployment.json';text=json.dumps(value,ensure_ascii=False,indent=2)+'\n'
    if path.exists():need(path.read_text(encoding='utf-8-sig')==text,'Refuse to overwrite changed original asset snapshot.')
    else:path.write_text(text,encoding='utf-8')
    return dict(passed=True,action='snapshot',counts=counts,files=len(files))

def audit():
    before_raw=(OUTPUT/'scene-before-deployment.unity.txt').read_bytes();after_raw=SCENE.read_bytes()
    need(sha(before_raw)==BASELINE,'Wrong original scene backup.')
    before,old_headers=documents(before_raw);after,new_headers=documents(after_raw)
    need(len(before)==884 and len(after)==885 and set(before)<set(after),'Require exactly one new source74 component.')
    normal_guid=script_guid('ZMD_URP/Runtime/Universal/EndfieldNativePreGB.cs.meta')
    role_guid=script_guid('ZMD_URP/Runtime/Universal/EndfieldNativeRoleReceiver.cs.meta')
    depth_guid=script_guid('ZMD_URP/Runtime/Universal/EndfieldNativeRimDepth.cs.meta')
    normal_id,normal=exactly_one(mono_components(after,normal_guid),'Native PreGB identity')
    role_id,role=exactly_one(mono_components(after,role_guid),'Native Role identity')
    _,depth=exactly_one(mono_components(after,depth_guid),'Native Rim depth identity')
    need(role_id in set(after)-set(before) and after[role_id][0]==114,'New object is not only the explicit Role component.')
    camera_id=str(role['m_GameObject']['fileID'])
    need(normal['m_GameObject']==role['m_GameObject']==depth['m_GameObject'],'Role component belongs to a different camera.')
    for file_id,old in before.items():
        need(old_headers[file_id]==new_headers[file_id] and old[0]==after[file_id][0],'Old header/type changed.')
        a,b=copy.deepcopy(body(old)),copy.deepcopy(body(after[file_id]))
        if file_id==normal_id:
            aa=a['MonoBehaviour']['bindings'];bb=b['MonoBehaviour']['bindings']
            need(len(aa)==len(bb)==10,'Native binding count changed.')
            for i,(old_binding,new_binding) in enumerate(zip(aa,bb)):
                need(old_binding.get('packedOwner',0)==0 and new_binding.pop('packedOwner',None)==258,'Require only owner0->258 on ten bindings.')
                old_binding.pop('packedOwner',None)
                need(old_binding['sourceEvent']==40+i,'Original draw order changed.')
        if file_id==camera_id:
            ac=a['GameObject']['m_Component'];bc=b['GameObject']['m_Component']
            need(bc==ac+[{'component':{'fileID':int(role_id)}}],'Camera component order/pointers changed beyond appended native Role.')
            b['GameObject']['m_Component']=ac
        need(a==b,'Unrelated original object/field/reference changed: '+file_id)
    need(role['m_Enabled']==1 and role['subject']==normal['subject']==depth['subject'],'Wrong Role subject/enable.')
    need(role['sourceFrame']==depth['sourceFrame'] and role['sourceToWorld']==depth['sourceToWorld'],'Source map/publisher changed.')
    need('94d87a3e6a91c1df372b137c416b6a1de9cd7bddf1adcc35eac37f18a25d103e' in role['sourceEvidence'],'Missing source contract.')
    baseline=json.loads((OUTPUT/'assets-before-deployment.json').read_text(encoding='utf-8-sig'))
    files,counts=collect_assets()
    need(files==baseline['files'] and counts==baseline['counts'],'Original material/Mesh/model/metadata bytes changed.')
    result=dict(schema='endfield-native-role-saved-deployment-audit-v1',passed=True,beforeObjects=884,afterObjects=885,
        newRoleComponent=role_id,ownerFieldsChanged=10,unrelatedOriginalChanges=0,sourceMapAndPublisherExact=True,
        beforeSceneSHA256=BASELINE,afterSceneSHA256=sha(after_raw),assetScope=ASSET_SCOPE,assetCounts=counts,unchangedAssetFiles=len(files))
    (OUTPUT/'saved-deployment-source-audit.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    return result

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('action',choices=['snapshot','audit']);args=parser.parse_args()
    OUTPUT.mkdir(parents=True,exist_ok=True)
    print(json.dumps(snapshot() if args.action=='snapshot' else audit(),ensure_ascii=False))
