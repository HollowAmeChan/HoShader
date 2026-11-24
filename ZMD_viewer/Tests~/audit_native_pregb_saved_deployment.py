#!/usr/bin/env python3
"""Check that the independent PreGB deployment preserves the canonical scene.

Read-only Unity YAML/GUID/material audit. No Unity/GPU or scene repair. In
particular, JSON round-trip equality is not accepted as scene PPtr evidence.
"""
from __future__ import annotations
import argparse
import hashlib
import json
from pathlib import Path
import re
import yaml

REPO=Path(__file__).resolve().parents[2]
PROJECT=REPO/'Tests~/ZMD_viewer/UnityProject'
RESULT=PROJECT/'TestResults/ArdeliaFurSource/NativePreGB'
PATTERN=re.compile(r'^--- !u!(\d+) &(-?\d+)(?: stripped)?\n([\s\S]*?)(?=^--- !u!|\Z)',re.M)

def chunks(raw:bytes)->dict[str,tuple[int,str]]:
    return {m[2]:(int(m[1]),m[3]) for m in PATTERN.finditer(raw.decode('utf-8-sig'))}
def body(value:tuple[int,str])->dict:
    return yaml.safe_load(value[1])
def sha(value:bytes)->str:
    return hashlib.sha256(value).hexdigest()
def need(condition:bool,message:str)->None:
    if not condition:raise ValueError(message)

def run(before:Path,scene:Path)->dict:
    report={'schema':'endfield-native-pregb-saved-deployment-source-v1','passed':False,
        'scope':'Static saved scene YAML/GUID and material persistence only. Require no deleted objects, no unrelated semantic edits and exactly one added native PreGB component. Rendering evidence is independent.',
        'before':str(before),'scene':str(scene),'errors':[]}
    try:
        original,actual=before.read_bytes(),scene.read_bytes();a,b=chunks(original),chunks(actual)
        report.update(beforeSHA256=sha(original),sceneSHA256=sha(actual),beforeObjects=len(a),afterObjects=len(b))
        added=[i for i in b if i not in a];removed=[i for i in a if i not in b]
        report['addedObjectIDs']=added;report['deletedObjectCount']=len(removed)
        need(not removed,'Deployment removed serialized objects/stripped reference identities: '+str(removed[:8]))
        meta=(REPO/'ZMD_URP/Runtime/Universal/EndfieldNativePreGB.cs.meta').read_text(encoding='utf-8-sig')
        guid=re.search(r'^guid: (\w+)',meta,re.M)[1]
        native=[(i,body(v)['MonoBehaviour'])for i,v in b.items() if v[0]==114 and guid in v[1]]
        need(len(native)==1,'Exactly one native PreGB component is required.')
        file_id,component=native[0];need(added==[file_id],'Unexpected added scene objects: '+str(added))
        camera_id=str(component['m_GameObject']['fileID']);report['cameraGameObjectID']=camera_id
        need(component['m_Enabled']==1 and component['sourceEvidence'] and component['subject']['fileID']!=0,'Missing enabled source owner/provenance.')
        need(str(component['subject']['fileID'])in a,'Subject must retain its original scene identity.')
        old_camera,new_camera=body(a[camera_id])['GameObject'],body(b[camera_id])['GameObject']
        old_list,new_list=old_camera.pop('m_Component'),new_camera.pop('m_Component')
        need(old_camera==new_camera,'Camera GameObject state changed.')
        need(new_list==old_list+[{'component':{'fileID':int(file_id)}}],'Only the native component pointer may be appended to camera.')
        raw_changed=[i for i in a if i in b and a[i]!=b[i]]
        semantic_changed=[i for i in raw_changed if i!=camera_id and body(a[i])!=body(b[i])]
        report['rawChangedExistingObjects']=len(raw_changed);report['unrelatedSemanticChangedObjectIDs']=semantic_changed
        need(not semantic_changed,'Unrelated scene state/reference changes: '+str(semantic_changed[:8]))
        bindings=component['bindings'];protocol=json.loads((PROJECT/'TestResults/ArdeliaFurSource/pregb-normal-mode-source-manifest.json').read_text(encoding='utf-8-sig'))
        need(len(bindings)==10,'Expected all ten source bindings.')
        for binding,row in zip(bindings,protocol['draws']):
            event=row['sourceEvent'];need(binding['sourceEvent']==event and binding['normalMode']==row['normalMode'],'Source normal order/mode changed.')
            need(binding['material']['guid']==row['targetMaterialGUID'],'Source material GUID changed.')
            need(str(binding['renderer']['fileID'])in b,'Source renderer PPtr missing.')
            material=PROJECT/'Assets/EndfieldLocal/Ardelia/Materials'/f"{row['sourceMaterial']}.mat"
            text=material.read_text(encoding='utf-8-sig')
            for prop,field in [('_NativePreGBNormalMode','normalMode'),('_NativePreGBClipMode','clipMode'),('_NativePreGBStencilRef','stencilRef'),('_NativePreGBStencilReadMask','stencilReadMask'),('_NativePreGBStencilWriteMask','stencilWriteMask'),('_NativePreGBStencilComp','stencilCompare')]:
                match=re.search(r'^\s*- '+re.escape(prop)+r': (.*)$',text,re.M)
                need(match is not None and float(match[1])==binding[field],f'Source material scalar mismatch: {event}/{prop}')
        report.update(passed=True,materialScalarContracts=60,normalModes=[r['normalMode']for r in bindings],sourceEvents=[r['sourceEvent']for r in bindings])
    except Exception as error:report['errors'].append(str(error))
    return report

def main()->int:
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--before',type=Path,default=RESULT/'scene-before-native-pregb.unity.txt')
    parser.add_argument('--scene',type=Path,default=PROJECT/'Assets/EndfieldPreview/EndministratorPreview.unity')
    parser.add_argument('--output',type=Path,default=RESULT/'saved-deployment-source-audit.json')
    args=parser.parse_args();report=run(args.before,args.scene);args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    print(json.dumps({k:report.get(k)for k in ['passed','beforeObjects','afterObjects','addedObjectIDs','deletedObjectCount','rawChangedExistingObjects','unrelatedSemanticChangedObjectIDs','materialScalarContracts','sceneSHA256','errors']}))
    return 0 if report['passed']else 1
if __name__=='__main__':raise SystemExit(main())
