"""Incrementally stage exact, resolved actor motions in the sole local project."""
from __future__ import annotations
import argparse
import hashlib
import json
from pathlib import Path
import shutil


def sha(path: Path) -> str:
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--report', required=True, type=Path)
    parser.add_argument('--prefix', required=True)
    parser.add_argument('--actor-root', required=True, type=Path)
    args = parser.parse_args()
    allowed = Path(__file__).resolve().parents[2] / 'Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal'
    root = args.actor_root.resolve()
    if root == allowed.resolve() or not root.is_relative_to(allowed.resolve()):
        parser.error('Use an actor subdirectory in the sole local project.')
    for path in [args.actor_root, *args.actor_root.parents]:
        if path.exists() and (path.is_symlink() or path.is_junction()):
            parser.error('Refusing a linked output ancestor.')
    data = json.loads(args.report.read_text(encoding='utf-8-sig'))
    if data['failed_clip_count'] or data['exported_clip_count'] != len(data['exports']):
        raise ValueError('Require a completed original motion export.')
    entries = []
    names = set()
    for item in data['exports']:
        name = item['m_Name']
        if not name.startswith(args.prefix):
            continue
        if item['unknown_paths'] or name in names or '/' in name or '\\' in name:
            raise ValueError('Unresolved/ambiguous actor motion: ' + name)
        names.add(name)
        source = Path(item['output'])
        digest = sha(source)
        destination = root / 'RawMotions' / (name + '.anim')
        if destination.exists() and sha(destination) != digest:
            raise FileExistsError('Preserve differing existing source: ' + str(destination))
        entries.append({'name': name, 'source': str(source.resolve()), 'pathId': str(item['m_PathID']),
                        'cab': item['source_asset_file'], 'bundle': item['source_bundle'],
                        'sha256': digest, 'bytes': source.stat().st_size,
                        'asset': 'RawMotions/' + destination.name})
    if not entries:
        raise ValueError('No exact standalone actor motions selected.')
    manifest = {'schema': 'endfield-local-native-motion-staging-v1', 'report': str(args.report.resolve()),
                'reportSha256': sha(args.report), 'prefix': args.prefix,
                'scope': 'Resolved original-source inventory only. No Unity motion is declared playable by staging.',
                'motions': sorted(entries, key=lambda x: x['name'])}
    manifest_bytes = (json.dumps(manifest, ensure_ascii=False, indent=2) + '\n').encode('utf-8')
    target = root / 'raw-motion-provenance.json'
    if target.exists() and target.read_bytes() != manifest_bytes:
        raise FileExistsError('A different motion inventory is already staged; review it explicitly before replacing.')
    for entry in entries:
        destination = root / entry['asset']
        destination.parent.mkdir(parents=True, exist_ok=True)
        if not destination.exists():
            shutil.copyfile(entry['source'], destination)
    target.write_bytes(manifest_bytes)
    print(json.dumps({'stagedMotions': len(entries), 'bytes': sum(e['bytes'] for e in entries), 'actorRoot': str(root)}))


if __name__ == '__main__':
    main()
