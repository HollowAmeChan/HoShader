#!/usr/bin/env python3
"""Read-only audit of the one-component Ardelia opaque Outline94 deployment.

The original disk scene and Hair01 material backups are immutable inputs. This
does not open Unity, repair YAML, render, or assert original-frame parity. Only
the requested JSON report is written; arbitrary old-object/PPtr edits fail.
"""
from __future__ import annotations

import argparse
import copy
import json
import math
from pathlib import Path
import re
import struct

from audit_native_pregb_saved_deployment import PATTERN, body, chunks, need, sha

REPO = Path(__file__).resolve().parents[2]
PROJECT = REPO / 'Tests~/ZMD_viewer/UnityProject'
RESULT = PROJECT / 'TestResults/ArdeliaFurSource/OpaqueOutline'
SCENE = PROJECT / 'Assets/EndfieldPreview/EndministratorPreview.unity'
MATERIAL = PROJECT / 'Assets/EndfieldLocal/Ardelia/Materials/M_actor_ardelia_hair_01.mat'
PREFAB = PROJECT / 'Assets/EndfieldLocal/Ardelia/ArdeliaFormal.prefab'
BASELINE_SHA = '9c2cda13f1c76a431913aa867a847b36992766ec0e121aac9eb591eda75ab4e0'
BASELINE_OBJECTS = 882
CONTRACT = PROJECT / 'TestResults/ArdeliaFurSource/outline-opaque-captured-branch-source-audit.json'
CONTRACT_SHA = '86668e1106bc82ba017fb05dedba3bec2098f4199971422bb3f7045b2dfb9c26'
LIGHTING_AUDIT = PROJECT / 'TestResults/ArdeliaFurSource/native-lighting-source-audit.json'
HAIR_GUID = '890313970b6012f4a8d4f17efdf9c121'
PROGRAM = '75576a00d3d97fdf'
GLOBALS_SHA = '7a61e51a10cf841ad787cd028e762982f7fea937b8c95988182062bf8130b6b6'


def exactly_one(values, message):
    values = list(values)
    need(len(values) == 1, message + f' (found {len(values)})')
    return values[0]


def script_guid(relative):
    text = (REPO / relative).read_text(encoding='utf-8-sig')
    return exactly_one(re.findall(r'^guid: (\w+)$', text, re.M), 'Script/asset GUID is not unique')


def documents(raw):
    result = chunks(raw)
    need(len(result) == len(list(PATTERN.finditer(raw.decode('utf-8-sig')))),
         'Duplicate serialized object IDs are not allowed.')
    # The borrowed parser intentionally drops the Unity document tag. Keep the
    # stripped flag independently, so changing a stripped PPtr identity fails.
    headers = dict(re.findall(r'^--- !u!\d+ &(-?\d+)( stripped)?\r?$', raw.decode('utf-8-sig'), re.M))
    need(set(headers) == set(result), 'Unparsed Unity YAML document header.')
    return result, headers


def mono_components(docs, guid):
    for file_id, value in docs.items():
        if value[0] == 114:
            item = body(value)['MonoBehaviour']
            if item.get('m_Script', {}).get('guid') == guid:
                yield file_id, item


def f32bits(value):
    value = float(value)
    need(math.isfinite(value), 'Nonfinite saved/source float.')
    return struct.pack('<f', value).hex()


def matrix(value):
    need(set(value) == {f'e{r}{c}' for r in range(4) for c in range(4)},
         'Source coordinate matrix must contain exactly sixteen elements.')
    return [[float(value[f'e{r}{c}']) for c in range(4)] for r in range(4)]


def pptrs(value, path=''):
    """Keep locations, not merely a multiset that could conceal retargeting."""
    found = {}
    if isinstance(value, dict):
        if 'fileID' in value:
            found[path] = value
        for key, item in value.items():
            found.update(pptrs(item, path + '/' + str(key)))
    elif isinstance(value, list):
        for index, item in enumerate(value):
            found.update(pptrs(item, path + '/' + str(index)))
    return found


def material_contract(before, after):
    old_raw, new_raw = before.read_bytes(), after.read_bytes()
    old_docs, old_headers = documents(old_raw)
    new_docs, new_headers = documents(new_raw)
    need(set(old_docs) == set(new_docs) and old_headers == new_headers,
         'Material document identities/stripped flags changed.')
    old_id = exactly_one(old_docs, 'Require one material YAML document')
    need(old_docs[old_id][0] == new_docs[old_id][0] == 21, 'Target must be a Unity Material.')
    old, new = copy.deepcopy(body(old_docs[old_id])), copy.deepcopy(body(new_docs[old_id]))
    need(old['Material']['m_Name'] == new['Material']['m_Name'] == 'M_actor_ardelia_hair_01',
         'The material backup/target is not Hair01.')
    old_floats = old['Material']['m_SavedProperties']['m_Floats']
    new_floats = new['Material']['m_SavedProperties']['m_Floats']
    a = exactly_one((x for x in old_floats if '_OutlineNative' in x), 'Backup native gate must be unique')
    b = exactly_one((x for x in new_floats if '_OutlineNative' in x), 'Saved native gate must be unique')
    need(float(a['_OutlineNative']) == 0 and float(b['_OutlineNative']) == 1,
         'Only the requested _OutlineNative 0-to-1 transition is accepted.')
    # Replacing this sole value makes every other existing material field,
    # keyword, scalar, texture/ST, color and PPtr subject to full equality.
    b['_OutlineNative'] = a['_OutlineNative']
    need(old == new, 'Hair01 contains an unrelated material semantic edit.')
    return {'before': str(before), 'material': str(after), 'beforeSHA256': sha(old_raw),
            'afterSHA256': sha(new_raw), 'changedProperties': {'_OutlineNative': [0, 1]},
            'otherMaterialSemanticChanges': 0, 'otherMaterialPPtrChanges': 0}


def run(before, scene, material_before, material, contract, lighting_audit):
    report = {
        'schema': 'endfield-opaque-outline-saved-deployment-source-v1', 'passed': False,
        'scope': 'Static saved YAML/GUID/PPtr/material and original source-input persistence only. '
                 'Exactly one Outline94 component and its camera pointer; no deleted objects or unrelated semantic edits. '
                 'No rendering, saved-reopen GPU, source stage50..58 replay or original-frame parity assertion.',
        'before': str(before), 'scene': str(scene), 'errors': [],
        'renderingVerifiedByThisAudit': False,
    }
    try:
        original, actual = before.read_bytes(), scene.read_bytes()
        a, ah = documents(original)
        b, bh = documents(actual)
        report.update(beforeSHA256=sha(original), sceneSHA256=sha(actual),
                      beforeObjects=len(a), afterObjects=len(b))
        need(sha(original) == BASELINE_SHA and len(a) == BASELINE_OBJECTS,
             'The immutable before-scene SHA/count differs from the authorized original disk baseline.')
        added, removed = [i for i in b if i not in a], [i for i in a if i not in b]
        report.update(addedObjectIDs=added, deletedObjectIDs=removed)
        need(not removed, 'Deployment removed original serialized object/PPtr identities.')
        need(len(b) == BASELINE_OBJECTS + 1 and len(added) == 1, 'Only one component may be added.')
        guid = script_guid('ZMD_URP/Runtime/Universal/EndfieldNativeOpaqueOutline.cs.meta')
        file_id, component = exactly_one(mono_components(b, guid), 'Require exactly one opaque Outline component')
        need(added == [file_id] and b[file_id][0] == 114 and bh[file_id] == '',
             'The sole new object must be the full native opaque Outline component.')
        need(not list(mono_components(a, guid)), 'Before scene already contained this caller.')
        camera_id = str(component['m_GameObject']['fileID'])
        need(camera_id in a and a[camera_id][0] == 1, 'The component must attach to an existing camera GameObject.')
        camera_before = body(a[camera_id])['GameObject']
        need(camera_before['m_Name'] == 'Ardelia material preview camera', 'Caller attached to the wrong actor camera.')
        old_camera = copy.deepcopy(camera_before)
        new_camera = copy.deepcopy(body(b[camera_id])['GameObject'])
        old_list, new_list = old_camera.pop('m_Component'), new_camera.pop('m_Component')
        need(old_camera == new_camera, 'Camera GameObject fields changed.')
        need(new_list == old_list + [{'component': {'fileID': int(file_id)}}],
             'Only one component PPtr may be appended to the original camera.')
        camera_components = {str(x['component']['fileID']) for x in old_list}
        need(any(a[i][0] == 20 for i in camera_components), 'Original GameObject has no Camera component.')
        _, normal = exactly_one(((i, c) for i, c in mono_components(a,
            script_guid('ZMD_URP/Runtime/Universal/EndfieldNativePreGB.cs.meta'))
            if str(c['m_GameObject']['fileID']) == camera_id), 'Require existing same-camera native PreGB')
        need(normal['m_Enabled'] == 1 and len(normal['bindings']) == 10,
             'Existing native PreGB must retain all ten source draws.')
        hair = exactly_one((x for x in normal['bindings'] if x['sourceEvent'] == 47), 'Hair source binding47 is missing')
        need(component['m_Enabled'] == 1 and component['subject'] == normal['subject'],
             'Outline must be enabled on the same original actor subject as native PreGB.')
        need(component['sourceRenderer'] == hair['renderer'] and component['materialSlot'] == hair['materialSlot'] == 0,
             'Outline must retain the source Hair01 renderer and slot0.')
        expected_material = {'fileID': 2100000, 'guid': HAIR_GUID, 'type': 2}
        need(component['sourceMaterial'] == hair['material'] == expected_material,
             'Outline/PreGB Hair01 material GUID or external PPtr changed.')
        need(component['sourceProgram'] == PROGRAM, 'Wrong source opaque Outline program.')
        material_guid = exactly_one(re.findall(r'^guid: (\w+)$',
            material.with_suffix(material.suffix + '.meta').read_text(encoding='utf-8-sig'), re.M), 'Material meta GUID')
        need(material_guid == HAIR_GUID, 'The canonical Hair01 material asset GUID changed.')

        # Correlate the retained scene stripped references with the formal asset,
        # rather than accepting a renderer name or a newly generated instance.
        subject_id, renderer_id = str(component['subject']['fileID']), str(component['sourceRenderer']['fileID'])
        need(a[subject_id][0] == 4 and a[renderer_id][0] == 137, 'Wrong subject/renderer serialized classes.')
        subject = body(a[subject_id])['Transform']
        renderer = body(a[renderer_id])['SkinnedMeshRenderer']
        prefab_guid = exactly_one(re.findall(r'^guid: (\w+)$',
            PREFAB.with_suffix('.prefab.meta').read_text(encoding='utf-8-sig'), re.M), 'Formal prefab GUID')
        need(subject['m_PrefabInstance'] == renderer['m_PrefabInstance']
             and subject['m_CorrespondingSourceObject']['guid'] == renderer['m_CorrespondingSourceObject']['guid'] == prefab_guid,
             'Subject and Hair01 renderer must retain the same original formal prefab instance.')
        prefab, _ = documents(PREFAB.read_bytes())
        asset_renderer = body(prefab[str(renderer['m_CorrespondingSourceObject']['fileID'])])['SkinnedMeshRenderer']
        asset_go = body(prefab[str(asset_renderer['m_GameObject']['fileID'])])['GameObject']
        need(asset_go['m_Name'] == 'S_actor_ardelia_hair_01_lod0'
             and asset_renderer['m_Materials'][0] == expected_material,
             'Source renderer PPtr does not resolve to formal Hair01 slot0.')

        raw_changed, unrelated, pptr_changed = [], [], []
        total_pptrs = 0
        for key, value in a.items():
            need(value[0] == b[key][0] and ah[key] == bh[key], 'Original object class/stripped identity changed: ' + key)
            old, new = body(value), body(b[key])
            total_pptrs += len(pptrs(old))
            if value != b[key]:
                raw_changed.append(key)
            if key != camera_id:
                if old != new:
                    unrelated.append(key)
                if pptrs(old) != pptrs(new):
                    pptr_changed.append(key)
        report.update(rawChangedExistingObjectIDs=raw_changed, unrelatedSemanticChangedObjectIDs=unrelated,
                      unrelatedPPtrChangedObjectIDs=pptr_changed, originalPPtrLocationsChecked=total_pptrs)
        need(not unrelated and not pptr_changed, 'Unrelated original-object or PPtr edits: ' + str((unrelated + pptr_changed)[:12]))

        source_raw = contract.read_bytes()
        need(sha(source_raw) == CONTRACT_SHA, 'Original opaque Outline source contract SHA changed; re-audit first.')
        source = json.loads(source_raw.decode('utf-8-sig'))
        need(source['passed'] and source['event'] == 94 and source['sourcePS']['runtimeHash'] == PROGRAM
             and source['sourceMaterialName'] == 'M_actor_ardelia_hair_01', 'Wrong original source branch contract.')
        window = exactly_one((x for x in source['physicalConstantWindows'] if x['slot'] == 1), 'Source Globals binding1')
        need((window['offsetBytes'], window['lengthBytes'], window['windowSHA256']) == (66048, 3328, GLOBALS_SHA),
             'Wrong source Globals physical window.')
        pool = Path(window['pool']['resolvedPath']).read_bytes()
        need(len(pool) == window['pool']['bytes'] and sha(pool) == window['pool']['sha256'], 'Original Globals pool identity changed.')
        globals_bytes = pool[66048:66048 + 3328]
        need(sha(globals_bytes) == GLOBALS_SHA, 'Original Globals window SHA mismatch.')
        fog = component['capturedFog']
        need(len(fog) == 17, 'All seventeen source fog rows71..87 must be persisted.')
        fog_bits = []
        for row in range(17):
            need(set(fog[row]) == set('xyzw'), 'Malformed saved fog row.')
            for column, axis in enumerate('xyzw'):
                expected = globals_bytes[(71 + row)*16 + column*4:(71 + row)*16 + column*4 + 4].hex()
                actual_bits = f32bits(fog[row][axis])
                need(actual_bits == expected, f'Saved fog float32 differs from source Globals row{71 + row}.{axis}.')
                fog_bits.append(actual_bits)
        need(float(fog[12]['z']) == 0, 'This no-volume Outline caller cannot publish an active scattering-volume branch.')
        need('physical byte66048/3328' in component['sourceFogEvidence'] and GLOBALS_SHA in component['sourceFogEvidence'],
             'Saved fog source evidence lost its original physical-window identity.')
        need(CONTRACT_SHA in component['sourceEvidence'] and 'source50..58 not replayed' in component['sourceEvidence'],
             'Saved caller must retain its exact source identity and explicit depth-adapter boundary.')

        _, punctual = exactly_one(((i, c) for i, c in mono_components(a,
            script_guid('ZMD_URP/Runtime/EndfieldPunctualPublisher.cs.meta'))
            if component['sourceRenderer'] in c.get('targetRenderers', [])), 'Require one original light publisher owning Hair01')
        need(punctual['sourceEvidence'].startswith('Ardelia capture2 025956'), 'Hair publisher is not the original Ardelia source contract.')
        need(component['sourceToWorld'] == punctual['sourceToWorld'], 'Outline source map differs from unchanged actor light publisher.')
        map_rows = matrix(component['sourceToWorld'])
        lighting_raw = lighting_audit.read_bytes()
        lighting = json.loads(lighting_raw.decode('utf-8-sig'))
        need(lighting['passed'], 'Independent original lighting/source coordinate audit is not passing.')
        expected_map = lighting['coordinateMap']['derivedMapForSavedPrefabRoot']
        map_error = max(abs(map_rows[r][c] - expected_map[r][c]) for r in range(4) for c in range(4))
        # Unity single-precision inversion/accumulation of the captured rotated
        # instance has ~1.5e-5 translation error relative to the double oracle.
        # Exact serialized equality with the unchanged owning publisher above
        # is the deployment check; this bounded comparison independently guards
        # against a shared wrong coordinate frame, not animation/frame parity.
        need(map_error <= 3e-5, 'Saved source map no longer matches the captured full-instance source frame.')
        material_report = material_contract(material_before, material)
        report.update(passed=True, cameraGameObjectID=camera_id, componentID=file_id,
                      subjectID=subject_id, rendererID=renderer_id, sourceMaterialGUID=HAIR_GUID,
                      materialSlot=0, sourceProgram=PROGRAM, originalObjectSemanticChanges=0,
                      allowedCameraPointerAdditions=1, originalObjectPPtrChanges=0,
                      sourceContractSHA256=sha(source_raw), sourceGlobalsWindowSHA256=GLOBALS_SHA,
                      sourceFogRowsVerified=17, sourceFogFloat32ValuesVerified=len(fog_bits),
                      sourceMapMatchesUnchangedPublisher=True, sourceMapVsIndependentAuditMaxError=map_error,
                      independentLightingAuditSHA256=sha(lighting_raw), material=material_report)
    except Exception as error:
        report['errors'].append(str(error))
    return report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--before', type=Path, default=RESULT / 'scene-before-deployment.unity.txt')
    parser.add_argument('--scene', type=Path, default=SCENE)
    parser.add_argument('--material-before', type=Path, default=RESULT / 'hair-before-deployment.mat.txt')
    parser.add_argument('--material', type=Path, default=MATERIAL)
    parser.add_argument('--contract', type=Path, default=CONTRACT)
    parser.add_argument('--lighting-audit', type=Path, default=LIGHTING_AUDIT)
    parser.add_argument('--output', type=Path, default=RESULT / 'saved-deployment-source-audit.json')
    args = parser.parse_args()
    # Never let a mistyped output path overwrite the scene, material or either
    # immutable before fixture. The default report stays outside Unity Assets.
    output = args.output.resolve()
    inputs = [args.before, args.scene, args.material_before, args.material, args.contract, args.lighting_audit, PREFAB]
    need(output not in {p.resolve() for p in inputs}, 'Report output overlaps an audit input.')
    report = run(args.before, args.scene, args.material_before, args.material, args.contract, args.lighting_audit)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    keys = ['passed', 'beforeObjects', 'afterObjects', 'addedObjectIDs', 'deletedObjectIDs',
            'unrelatedSemanticChangedObjectIDs', 'unrelatedPPtrChangedObjectIDs',
            'sourceFogRowsVerified', 'sourceMapMatchesUnchangedPublisher', 'errors']
    print(json.dumps({key: report.get(key) for key in keys}, ensure_ascii=False))
    return 0 if report['passed'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
