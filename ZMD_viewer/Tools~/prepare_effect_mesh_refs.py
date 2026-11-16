"""Resolve exact effect Mesh PPtrs for the existing EndfieldMeshStreams CLI.

The output is a local decoder input manifest, not a model/render verification.
Every selected component reference keeps its CAB/PathID and original bundle
hash. Identity-distinct meshes with equal names are never merged.
"""
from __future__ import annotations

import argparse
from collections import defaultdict
import hashlib
import json
from pathlib import Path


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest().upper()


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--evidence', type=Path, required=True)
    p.add_argument('--root', action='append', required=True, help='Exact source root name or CAB:PathID; repeat to combine roots.')
    p.add_argument('--output', type=Path, required=True)
    a = p.parse_args()
    if a.output.exists():
        p.error('Use a new decoder manifest; preserve earlier evidence.')
    manifest = a.evidence / 'prefab-evidence.json'
    doc = json.loads(manifest.read_text(encoding='utf-8-sig'))
    if doc.get('schema') != 'endfield-prefab-evidence-v1' or doc.get('failures'):
        p.error('Require passing exact prefab evidence.')
    roots = []
    for selector in a.root:
        found = [r for r in doc['roots'] if selector in (r['key'], r['name'])]
        if len(found) != 1:
            p.error('Root selector must identify one exact source root: ' + selector)
        if found[0]['key'] not in {r['key'] for r in roots}:
            roots.append(found[0])
    records = {obj['identity']['key']: obj for obj in doc['objects']}
    root_keys = {r['key'] for r in roots}
    uses, targets = defaultdict(list), {}
    for node in doc['nodes']:
        if node['root'] not in root_keys:
            continue
        for component in node['components']:
            for ref in records[component['key']]['references']:
                target = ref.get('target')
                if ref.get('type') != 'Mesh':
                    continue
                if int(ref['pathId']) == 0:
                    continue
                # Leaf Mesh bodies are intentionally outside prefab-evidence's
                # exported TypeTree inventory. The resolver still establishes
                # their exact CAB/PathID/type/bundle; the mesh decoder verifies
                # and reads that original object from the hashed bundle below.
                if not ref['resolved'] or not target or target['type'] != 'Mesh':
                    raise ValueError('Unresolved exact Mesh reference: ' + component['key'])
                if target['key'] != target['cab'] + ':' + str(target['pathId']):
                    raise ValueError('Inconsistent exact Mesh identity: ' + component['key'])
                targets[target['key']] = target
                uses[target['key']].append({'root': node['root'], 'node': node['identity']['key'],
                    'component': component['key'], 'path': node['path'], 'field': ref['field']})
    if not targets:
        p.error('No referenced original meshes in the selected roots.')
    bundles = defaultdict(list)
    for bundle in doc['bundles']:
        bundles[Path(bundle['path']).name.casefold()].append(bundle)
    references = []
    for identity, target in sorted(targets.items()):
        candidates = bundles[Path(target['bundle']).name.casefold()]
        if not candidates or len({b['sha256'].casefold() for b in candidates}) != 1:
            raise ValueError('Missing or conflicting exact source bundle: ' + target['bundle'])
        bundle = sorted(candidates, key=lambda b: b['path'])[0]
        path = Path(bundle['path'])
        if path.stat().st_size != bundle['bytes'] or sha(path).casefold() != bundle['sha256'].casefold():
            raise ValueError('Original source bundle hash mismatch: ' + str(path))
        references.append({'path': identity, 'sourceIdentity': identity, 'sourceUses': uses[identity],
            'sourceBundleSHA256': bundle['sha256'], 'mesh': {'resolved': True,
            'target_bundle': str(path.resolve()), 'target_asset_file': target['cab'], 'path_id': int(target['pathId'])}})
    result = {'schema': 'endfield-exact-effect-mesh-decoder-input-v1',
        'source': {'path': str(manifest.resolve()), 'sha256': sha(manifest)}, 'sourceRoots': roots,
        'boundary': 'Exact source Mesh decoder input only; no geometry conversion, Unity import or rendering is certified.',
        'selected': {'renderers': references}}
    a.output.parent.mkdir(parents=True, exist_ok=True)
    a.output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps({'output': str(a.output.resolve()), 'roots': len(roots), 'uniqueMeshes': len(references)}))


if __name__ == '__main__':
    main()
