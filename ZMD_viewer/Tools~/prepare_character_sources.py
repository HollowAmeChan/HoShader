"""Stage audited actor-local assets in the sole, ignored Unity project.

Never creates a project, substitutes an actor, or overwrites differing files.
Original assets and reports stay outside the distributable UPM packages.
"""
from __future__ import annotations
import argparse
import hashlib
import json
from pathlib import Path
import shutil


def digest(path: Path) -> str:
    h = hashlib.sha256()
    with path.open('rb') as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b''):
            h.update(block)
    return h.hexdigest().lower()


def read(path: Path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def main() -> None:
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--character-id', required=True)
    p.add_argument('--model-export', required=True, type=Path)
    p.add_argument('--binding-export', required=True, type=Path)
    p.add_argument('--prefab-evidence', required=True, type=Path)
    p.add_argument('--motion-export', type=Path)
    p.add_argument('--motion', action='append', default=[])
    p.add_argument('--output', required=True, type=Path)
    a = p.parse_args()
    repo = Path(__file__).resolve().parents[2]
    allowed = (repo / 'Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal').resolve()
    out = a.output.resolve()
    if out == allowed or not out.is_relative_to(allowed):
        p.error('Output must be an actor subdirectory in the sole ignored project.')
    for ancestor in [a.output, *a.output.parents]:
        if ancestor.exists() and (ancestor.is_symlink() or ancestor.is_junction()):
            p.error('Refusing a symlink/junction output ancestor.')
    binding = read(a.binding_export / 'skin_binding_repair_report.json')
    evidence = read(a.prefab_evidence / 'prefab-evidence.json')
    if binding['status'] != 'passed' or not binding['validation']['passed'] or evidence['failures']:
        raise ValueError('Model binding and source hierarchy evidence must pass first.')
    fbx = Path(binding['export']['fbx'])
    if digest(fbx) != binding['export']['sha256'].lower():
        raise ValueError('FBX differs from the binding verification report.')
    roots = [r for r in evidence['roots'] if r['name'] == a.character_id + '_uimodel']
    if len(roots) != 1:
        raise ValueError('Require one exact character UI model root.')
    records = {o['identity']['key']: o for o in evidence['objects']}
    staged = []

    def copy(source: Path, relative: str):
        target = out / relative
        if not target.resolve().is_relative_to(out):
            raise ValueError('Source payload relative path escaped actor root.')
        sha = digest(source)
        if target.exists() and digest(target) != sha:
            raise FileExistsError('Differing existing asset is preserved: ' + str(target))
        target.parent.mkdir(parents=True, exist_ok=True)
        if not target.exists():
            shutil.copyfile(source, target)
        staged.append({'source': str(source.resolve()), 'asset': relative, 'sha256': sha})

    def write(relative: str, data):
        target = out / relative
        content = (json.dumps(data, ensure_ascii=False, indent=2) + '\n').encode('utf-8')
        if target.exists() and target.read_bytes() != content:
            raise FileExistsError('Differing existing sidecar is preserved: ' + str(target))
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(content)

    copy(fbx, 'model.fbx')
    for name in ['unity_material_inputs.json', 'unity_resource_settings.json', 'unity_texture_payloads.json']:
        copy(a.model_export / name, name)
    payloads = read(a.model_export / 'unity_texture_payloads.json')
    if payloads['failures']:
        raise ValueError('Original texture payload export has failures.')
    for t in payloads['textures']:
        if t['status'] == 'exported':
            copy(a.model_export / t['relativePath'], t['relativePath'])
    for image in sorted(a.model_export.glob('*.png')):
        copy(image, 'Textures/' + image.name)
    nodes, renderers = [], []
    for n in evidence['nodes']:
        if n['root'] != roots[0]['key']:
            continue
        nodes.append({'path': n['path'], 'name': n['identity']['name'],
                      'identity': n['identity']['key'], 'position': n['localPosition'],
                      'rotation': n['localRotation'], 'scale': n['localScale']})
        for c in n['components']:
            if c.get('type') != 'SkinnedMeshRenderer':
                continue
            record = records[c['key']]
            mats = [r['target']['name'] for r in record['references']
                    if r['type'].lstrip('$') == 'Material' and r['pathId'] != '0' and r['resolved']]
            renderers.append({'path': n['path'], 'name': n['identity']['name'], 'materials': mats})
    write('source-hierarchy.json', {'schema': 'endfield-actor-source-hierarchy-v1',
          'characterId': a.character_id, 'rootIdentity': roots[0]['key'], 'nodes': nodes, 'renderers': renderers})
    if a.motion:
        if not a.motion_export:
            p.error('--motion requires --motion-export.')
        report = read(a.motion_export / 'export_report.json')
        if report['failed_clip_count']:
            raise ValueError('Native motion export has failures.')
        for name in a.motion:
            found = [e for e in report['exports'] if e['m_Name'] == name]
            if len(found) != 1 or found[0]['unknown_paths']:
                raise ValueError('Missing, ambiguous or unresolved raw motion: ' + name)
            copy(Path(found[0]['output']), 'RawMotions/' + name + '.anim')
    write('model-provenance.json', {'schema': 'endfield-local-actor-staging-v1',
          'characterId': a.character_id, 'bindingReport': str((a.binding_export / 'skin_binding_repair_report.json').resolve()),
          'bindingReportSha256': digest(a.binding_export / 'skin_binding_repair_report.json'),
          'prefabEvidenceSha256': digest(a.prefab_evidence / 'prefab-evidence.json'), 'files': staged,
          'scope': 'Audited source staging only. Unity import, native-motion basis and render parity remain separate checks.'})
    print(json.dumps({'actor': a.character_id, 'stagedFiles': len(staged), 'nodes': len(nodes),
                      'renderers': len(renderers), 'output': str(out)}, ensure_ascii=False))


if __name__ == '__main__':
    main()
