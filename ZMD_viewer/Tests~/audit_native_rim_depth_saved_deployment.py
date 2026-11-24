#!/usr/bin/env python3
"""Audit the one-component native Rim-depth deployment without Unity/GPU.

First run ``snapshot-assets`` while the original baseline scene is still on
disk. Then the default ``audit`` verifies that only the new camera component
and its appended PPtr were saved, and that the explicitly scoped original
material/mesh/model assets and their metadata are byte-identical.
"""
from __future__ import annotations

import argparse
import copy
import json
from pathlib import Path
import re
import struct

from audit_native_pregb_saved_deployment import body, need, sha
from audit_opaque_outline_saved_deployment import (
    documents, exactly_one, f32bits, matrix, mono_components, pptrs, script_guid,
)

REPO=Path(__file__).resolve().parents[2]
PROJECT=REPO/'Tests~/ZMD_viewer/UnityProject'
ASSETS=PROJECT/'Assets'
RESULT=PROJECT/'TestResults/ArdeliaFurSource/StageDepth'
SCENE=PROJECT/'Assets/EndfieldPreview/EndministratorPreview.unity'
BASELINE_SHA='acedc3af87bcef58f7f6c4bfc18acd2b927f90be4719799d4069da71c1f64bf4'
BASELINE_OBJECTS=883
CONTRACTS={
    'hull':('TestResults/ArdeliaFurSource/depth-only-outline-source-contract.json',
            '8cf37389b1c48626a83b3b18e47736f32332c12e260e377dfb4f9127e2bfa873'),
    'stage':('TestResults/ArdeliaFurSource/StageDepth/stage53-54-depth-asset-contract.json',
             '642c31672f942115409ae1dbe8c00b20f3b4d5b0ecb15223f5c0cfdb9ded8dfe'),
    'copy':('TestResults/ArdeliaFurSource/outline-scene-depth-copy-source-audit.json',
            'b12b74701e9a8afd4d0459db4d696a6740670f4a6ce06a39cba4e99bbef2df8c'),
}
MODEL_SUFFIXES={'.fbx','.obj','.gltf','.glb','.dae','.blend'}
ASSET_SCOPE='Assets/**/*.mat, serialized Unity Mesh(!u!43) .asset files, model source .fbx/.obj/.gltf/.glb/.dae/.blend, and each selected file\'s .meta. Texture payloads, scripts/shaders, Library and other asset types are outside this byte-preservation assertion.'


def file_proof(path):
    # Stream model/mesh files; never copy an asset or load texture GB into RAM.
    import hashlib
    digest=hashlib.sha256();size=0
    with path.open('rb')as stream:
        while block:=stream.read(1024*1024):digest.update(block);size+=len(block)
    return dict(path=str(path),bytes=size,sha256=digest.hexdigest())


def serialized_mesh(path):
    with path.open('rb')as stream:
        first=stream.read(8192)
        if re.search(rb'(?m)^--- !u!43 &',first):return True
        main=re.search(rb'(?m)^--- !u!(\d+) &',first)
        # Ordinary exported Texture2D assets are single-document texture
        # payloads, not model containers. Avoid scanning their huge hex lines.
        if main and int(main[1])==28:return False
        previous=first[-32:]
        while block:=stream.read(65536):
            if re.search(rb'(?m)^--- !u!43 &',previous+block):return True
            previous=block[-32:]
    return False


def collect_assets():
    selected={};counts={'material':0,'serializedMesh':0,'modelSource':0,'meta':0}
    for path in sorted(ASSETS.rglob('*')):
        if not path.is_file():continue
        suffix=path.suffix.lower();kind=None
        if suffix=='.mat':kind='material'
        elif suffix in MODEL_SUFFIXES:kind='modelSource'
        elif suffix=='.asset'and serialized_mesh(path):kind='serializedMesh'
        if kind is None:continue
        relative=path.relative_to(PROJECT).as_posix()
        selected[relative]=dict(kind=kind,**file_proof(path));counts[kind]+=1
        meta=path.with_suffix(path.suffix+'.meta')
        need(meta.is_file(),'Selected original asset has no .meta: '+relative)
        selected[meta.relative_to(PROJECT).as_posix()]=dict(kind='meta',**file_proof(meta));counts['meta']+=1
    return dict(sorted(selected.items())),counts


def snapshot_assets(scene,output):
    raw=scene.read_bytes();docs,_=documents(raw)
    need(sha(raw)==BASELINE_SHA and len(docs)==BASELINE_OBJECTS,
         'Snapshot must precede deployment and read the authorized original scene883 baseline.')
    guid=script_guid('ZMD_URP/Runtime/Universal/EndfieldNativeRimDepth.cs.meta')
    need(not list(mono_components(docs,guid)),'Baseline already contains native Rim depth.')
    entries,counts=collect_assets()
    result=dict(schema='endfield-native-rim-depth-assets-before-v1',passed=True,scope=ASSET_SCOPE,
                beforeSceneSHA256=sha(raw),beforeSceneObjects=len(docs),counts=counts,files=entries)
    text=json.dumps(result,ensure_ascii=False,indent=2)+'\n'
    if output.exists():
        # A before fixture is immutable. Re-running may confirm equality, never
        # silently bless new asset bytes by replacing the original snapshot.
        need(output.read_text(encoding='utf-8-sig')==text,'Existing before-assets snapshot differs; it was not overwritten.')
    else:
        output.parent.mkdir(parents=True,exist_ok=True);output.write_text(text,encoding='utf-8')
    return dict(passed=True,action='snapshot-assets',sceneSHA256=sha(raw),counts=counts,
                snapshot=str(output),snapshotSHA256=sha(output.read_bytes()),scope=ASSET_SCOPE)


def check_asset_inventory(path):
    raw=path.read_bytes();before=json.loads(raw.decode('utf-8-sig'))
    need(before['schema']=='endfield-native-rim-depth-assets-before-v1'and before['passed']
         and before['beforeSceneSHA256']==BASELINE_SHA and before['beforeSceneObjects']==BASELINE_OBJECTS
         and before['scope']==ASSET_SCOPE,'Missing/wrong original before-assets snapshot.')
    after,counts=collect_assets();original=before['files']
    added=sorted(set(after)-set(original));removed=sorted(set(original)-set(after))
    changed=[p for p in sorted(set(original)&set(after))
             if any(original[p][key]!=after[p][key]for key in('kind','bytes','sha256'))]
    result=dict(scope=ASSET_SCOPE,snapshot=str(path),snapshotSHA256=sha(raw),beforeCounts=before['counts'],
                afterCounts=counts,originalFilesChecked=len(original),addedFiles=added,removedFiles=removed,changedFiles=changed)
    need(not added and not removed and not changed,'Original material/mesh/model scoped asset bytes changed: '+str((added+removed+changed)[:12]))
    return result


def locked_contract(key):
    relative,expected=CONTRACTS[key];path=PROJECT/relative;raw=path.read_bytes()
    need(sha(raw)==expected,'Frozen source contract changed: '+key)
    doc=json.loads(raw.decode('utf-8-sig'));need(doc['passed'],'Source contract is not passing: '+key)
    return doc,dict(path=str(path),sha256=sha(raw),bytes=len(raw))


def check_proof(item):
    path=Path(item.get('resolvedPath')or item['path']);actual=file_proof(path)
    need(actual['bytes']==item['bytes']and actual['sha256']==item['sha256'].lower(),
         'Frozen source/original asset proof changed: '+str(path))
    return actual


def source_identity(vs,ps):
    return 'VS'+vs['runtimeHash']+'/PS'+ps['runtimeHash']+'; PS DXBC '+ps['source']['sha256']


def equal_matrix(saved,expected,message):
    actual=matrix(saved)
    need(len(expected)==4 and all(len(row)==4 for row in expected),'Source matrix shape changed.')
    need(all(f32bits(actual[r][c])==f32bits(expected[r][c])for r in range(4)for c in range(4)),message)
    return [f32bits(actual[r][c])for r in range(4)for c in range(4)]


def run(before,scene,asset_inventory):
    report=dict(schema='endfield-native-rim-depth-saved-deployment-source-v1',passed=False,
        scope='Static saved deployment only: exactly one camera component/PPtr, no other original-object semantics or PPtrs changed, no scoped material/mesh/model asset byte changes; frozen source50..54 bindings and float32 coordinate maps persisted. No Unity/GPU, saved-reopen render or original-frame parity is asserted by this audit.',
        before=str(before),scene=str(scene),errors=[],newGPUExecuted=False)
    try:
        original,actual=before.read_bytes(),scene.read_bytes();a,ah=documents(original);b,bh=documents(actual)
        report.update(beforeSHA256=sha(original),sceneSHA256=sha(actual),beforeObjects=len(a),afterObjects=len(b))
        need(sha(original)==BASELINE_SHA and len(a)==BASELINE_OBJECTS,'Wrong original before-scene baseline SHA/count.')
        added=[i for i in b if i not in a];removed=[i for i in a if i not in b]
        report.update(addedObjectIDs=added,deletedObjectIDs=removed)
        need(not removed and len(added)==1 and len(b)==BASELINE_OBJECTS+1,'Only one new component and no removed identities are allowed.')
        rim_guid=script_guid('ZMD_URP/Runtime/Universal/EndfieldNativeRimDepth.cs.meta')
        need(not list(mono_components(a,rim_guid)),'Before scene already contains native Rim depth.')
        component_id,component=exactly_one(mono_components(b,rim_guid),'Require one native Rim depth component')
        need(added==[component_id]and b[component_id][0]==114 and bh[component_id]=='','The sole new serialized object is not a full Rim-depth component.')
        camera_id=str(component['m_GameObject']['fileID'])
        need(camera_id in a and a[camera_id][0]==1,'Native depth must use an existing camera GameObject.')
        old_camera=copy.deepcopy(body(a[camera_id])['GameObject']);new_camera=copy.deepcopy(body(b[camera_id])['GameObject'])
        need(old_camera['m_Name']=='Ardelia material preview camera','Wrong camera/actor selected.')
        old_list,new_list=old_camera.pop('m_Component'),new_camera.pop('m_Component')
        need(old_camera==new_camera and new_list==old_list+[{'component':{'fileID':int(component_id)}}],
             'Only the new component PPtr may be appended to the original Ardelia camera.')
        camera_components={str(x['component']['fileID'])for x in old_list}
        need(any(a[i][0]==20 for i in camera_components),'Original camera component missing.')
        pre_id,pre=exactly_one(((i,c)for i,c in mono_components(a,
            script_guid('ZMD_URP/Runtime/Universal/EndfieldNativePreGB.cs.meta'))
            if str(c['m_GameObject']['fileID'])==camera_id),'Require same-camera original native PreGB')
        opaque_id,opaque=exactly_one(((i,c)for i,c in mono_components(a,
            script_guid('ZMD_URP/Runtime/Universal/EndfieldNativeOpaqueOutline.cs.meta'))
            if str(c['m_GameObject']['fileID'])==camera_id),'Require same-camera original opaque Outline')
        need(component['m_Enabled']==pre['m_Enabled']==opaque['m_Enabled']==1
             and component['subject']==pre['subject']==opaque['subject']and len(pre['bindings'])==10,
             'New source depth must retain the same enabled original actor subject as PreGB/opaque Outline.')
        subject_id=str(component['subject']['fileID']);need(subject_id in a and a[subject_id][0]==4,'Subject is not an original Transform PPtr.')
        changed,unrelated,changed_pptrs=[],[],[];pptr_locations=0
        for key,value in a.items():
            need(value[0]==b[key][0]and ah[key]==bh[key],'Original object class/stripped identity changed: '+key)
            old,new=body(value),body(b[key]);pptr_locations+=len(pptrs(old))
            if value!=b[key]:changed.append(key)
            if key!=camera_id:
                if old!=new:unrelated.append(key)
                if pptrs(old)!=pptrs(new):changed_pptrs.append(key)
        report.update(rawChangedExistingObjectIDs=changed,unrelatedSemanticChangedObjectIDs=unrelated,
            unrelatedPPtrChangedObjectIDs=changed_pptrs,originalPPtrLocationsChecked=pptr_locations)
        need(not unrelated and not changed_pptrs,'Unrelated original scene-object/PPtr changes: '+str((unrelated+changed_pptrs)[:12]))
        hull,hp=locked_contract('hull');stage,sp=locked_contract('stage');copy_,cp=locked_contract('copy')
        report['frozenContracts']={'hull':hp,'stage':sp,'copy':cp}
        need(hull['schema']=='endfield-ardelia-depth-only-outline-source-v1'and len(hull['draws'])==3
             and stage['schema']=='endfield-ardelia-stage53-54-depth-asset-contract-v1'and len(stage['draws'])==2
             and stage['existingAssetsOnly']and not stage['newMeshAssetsCreated'],'Wrong frozen source geometry contract.')
        need(copy_['schema']=='endfield-ardelia-outline-scene-depth-copy-source-v1'
             and copy_['complete55Through58HasNoDSVWrite']and copy_['destinationHasOneProducer58AndNoLaterWrite']
             and copy_['camera']['allSixPhysicalCameraWindowsByteExact'],'Original source58 dependency contract is incomplete.')
        source_map=stage['sourceToPreview'];publisher=source_map['punctualPublisher'];frame_id=str(component['sourceFrame']['fileID'])
        need(frame_id==str(publisher['componentFileID'])and frame_id in a and a[frame_id][0]==114,
             'SourceFrame does not retain the original Ardelia Punctual publisher PPtr.')
        frame=body(a[frame_id])['MonoBehaviour']
        need(frame['m_Script']['guid']==source_map['scriptGUID']==script_guid('ZMD_URP/Runtime/EndfieldPunctualPublisher.cs.meta')
             and str(frame['m_GameObject']['fileID'])==str(publisher['gameObjectFileID'])
             and frame['sourceEvidence'].startswith('Ardelia capture2 025956'),'SourceFrame is not the original audited actor publisher.')
        need(component['sourceToWorld']==frame['sourceToWorld']==opaque['sourceToWorld'],'Native source map differs from unchanged lights/opaque fog map.')
        map_bits=equal_matrix(component['sourceToWorld'],publisher['sourceToPreview'],'Source map float32 differs from independent frozen stage coordinate audit.')
        need(all(value in component['sourceEvidence']for value in(hp['sha256'],sp['sha256'],cp['sha256'])),
             'New component provenance does not retain all three frozen source contracts.')
        bindings=component['hulls'];need(len(bindings)==3,'Exactly three source hull bindings are required.')
        hull_checks=[]
        for index,(binding,source)in enumerate(zip(bindings,hull['draws'])):
            event=50+index;reference=exactly_one((x for x in pre['bindings']if x['sourceEvent']==47+index),'Original PreGB hull binding missing')
            need(binding['sourceEvent']==source['sourceEvent']==event and binding['materialSlot']==reference['materialSlot']==source['targetMaterialSlot']==0,
                 'Source hull order/slot mismatch.')
            need(binding['renderer']==reference['renderer']and binding['material']==reference['material']
                 and binding['material']=={'fileID':2100000,'guid':source['targetMaterialGUID'],'type':2},'Source hull renderer/material PPtrs differ from original PreGB47..49.')
            renderer_id=str(binding['renderer']['fileID']);need(renderer_id in a and a[renderer_id][0]==137,'Hull renderer lost original scene identity.')
            need(binding['renderer']in frame['targetRenderers'],'SourceFrame no longer owns the selected hull renderer.')
            need(binding['sourceProgram']==source_identity(source['sourceVS'],source['sourcePS']),'Wrong source depth-hull VS/PS identity string.')
            material=check_proof(source['currentTargetMaterial']);meta=Path(material['path']+'.meta')
            need(exactly_one(re.findall(r'^guid: (\w+)$',meta.read_text(encoding='utf-8-sig'),re.M),'Hull material GUID')==source['targetMaterialGUID'],
                 'Canonical source hull material GUID changed.')
            hull_checks.append(dict(event=event,rendererID=renderer_id,materialGUID=source['targetMaterialGUID'],
                slot=0,sourceProgram=binding['sourceProgram'],materialSHA256=material['sha256']))
        stages=component['stage'];need(len(stages)==2,'Exactly two original source stages are required.')
        stage_checks=[]
        for index,(binding,source)in enumerate(zip(stages,stage['draws'])):
            event=53+index;saved=source['savedUnityMesh']
            need(binding['sourceEvent']==source['event']==event and saved['exactAllPositionBits']and saved['exactAllIndexBits'],'Source stage order/mesh qualification changed.')
            need(binding['mesh']=={'fileID':saved['fileID'],'guid':saved['guid'],'type':2},'Source stage Mesh GUID/fileID changed.')
            need(binding['sourceProgram']==source_identity(source['originalVS']['vertexProgram'],source['originalVS']['pixelProgram']),
                 'Source stage VS/PS identity string changed.')
            bits=equal_matrix(binding['sourceObjectToWorld'],source['sourceObjectToWorld'],'Source stage ObjectToWorld float32 differs from original contract.')
            mesh_proof=check_proof(saved['asset']);check_proof(saved['meta'])
            meta_path=Path(saved['meta'].get('resolvedPath')or saved['meta']['path'])
            need(exactly_one(re.findall(r'^guid: (\w+)$',meta_path.read_text(encoding='utf-8-sig'),re.M),'Stage Mesh meta GUID')==saved['guid'],'Stage mesh asset metadata GUID changed.')
            # Independently compare the persisted matrix to original physical
            # column-major PerDraw bytes, not just an installer-generated value.
            window=source['actualObjectCB'];pool=Path(window['pool']['resolvedPath'])
            with pool.open('rb')as stream:stream.seek(window['offsetBytes']);raw=stream.read(window['lengthBytes'])
            need(sha(raw)==window['windowSHA256'],'Original source stage object window changed.')
            original_bits=[raw[c*16+r*4:c*16+r*4+4].hex()for r in range(4)for c in range(4)]
            need(bits==original_bits,'Saved stage matrix does not preserve all original PerDraw float32 bits.')
            stage_checks.append(dict(event=event,meshGUID=saved['guid'],meshSHA256=mesh_proof['sha256'],
                sourceProgram=binding['sourceProgram'],matrixFloat32ValuesVerified=16,sourceObjectWindowSHA256=window['windowSHA256']))
        inventory=check_asset_inventory(asset_inventory)
        report.update(passed=True,componentID=component_id,cameraGameObjectID=camera_id,subjectID=subject_id,
            originalPreGBComponentID=pre_id,originalOpaqueOutlineComponentID=opaque_id,sourceFrameID=frame_id,
            oldObjectSemanticChangesExcludingAllowedCameraPointer=0,oldObjectPPtrChangesExcludingAllowedCameraPointer=0,
            allowedCameraComponentPointerAdditions=1,sourceMapFloat32ValuesVerified=len(map_bits),hulls=hull_checks,stages=stage_checks,
            stageMatrixFloat32ValuesVerified=32,assetPersistence=inventory)
    except Exception as error:report['errors'].append(str(error))
    return report


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('action',nargs='?',choices=('audit','snapshot-assets'),default='audit')
    parser.add_argument('--before',type=Path,default=RESULT/'scene-before-deployment.unity.txt')
    parser.add_argument('--scene',type=Path,default=SCENE)
    parser.add_argument('--asset-inventory',type=Path,default=RESULT/'assets-before-deployment.json')
    parser.add_argument('--output',type=Path,default=RESULT/'saved-deployment-source-audit.json')
    args=parser.parse_args()
    if args.action=='snapshot-assets':
        need(not args.asset_inventory.resolve().is_relative_to(ASSETS.resolve()),'Snapshot must remain outside Assets.')
        need(args.asset_inventory.resolve()not in{args.scene.resolve(),args.before.resolve()},'Snapshot output overlaps scene/before fixture.')
        print(json.dumps(snapshot_assets(args.scene,args.asset_inventory),ensure_ascii=False));return 0
    inputs=[args.before,args.scene,args.asset_inventory]+[PROJECT/path for path,_ in CONTRACTS.values()]
    need(args.output.resolve()not in{p.resolve()for p in inputs}and not args.output.resolve().is_relative_to(ASSETS.resolve()),
         'Audit output overlaps an input or enters Unity Assets.')
    report=run(args.before,args.scene,args.asset_inventory)
    args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    keys=('passed','beforeObjects','afterObjects','addedObjectIDs','deletedObjectIDs','unrelatedSemanticChangedObjectIDs',
          'unrelatedPPtrChangedObjectIDs','sourceMapFloat32ValuesVerified','stageMatrixFloat32ValuesVerified','errors')
    print(json.dumps({key:report.get(key)for key in keys},ensure_ascii=False))
    return 0 if report['passed']else 1


if __name__=='__main__':raise SystemExit(main())
