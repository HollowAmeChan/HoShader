#!/usr/bin/env python3
"""Check HoPass encoding and the pipeline shader copies without writing files."""
from pathlib import Path
import argparse
import hashlib
import json
import re

HERE=Path(__file__).resolve().parent

def check(root,pipeline):
    root=root.resolve();pipeline=pipeline.resolve()
    manifest=json.loads((root/'Tools~/ShaderLibrary/manifest.json').read_text(encoding='utf-8-sig'))
    entry=next(e for e in manifest['entries'] if e['id']=='ho-pass.encoding')
    record=next(r for r in manifest['ownershipRecords'] if r['id']=='pipeline.ho-pass-wire-abi')
    external=record['externalMirror']
    assert record['automaticSync'] is False
    assert json.loads((pipeline/'package.json').read_text(encoding='utf-8-sig'))['name']==external['package'],'pipeline package identity drift'
    authority=root/entry['source']
    expected=authority.read_bytes()
    assert b'\r' not in expected,'encoding authority must use LF'
    assert b'#include' not in expected,'encoding must remain independent of pipeline/material resources'
    targets=[(root/m['package']/m['path'],m['guid']) for m in entry['mirrors']]
    targets.append((pipeline/external['path'],external['guid']))
    checked=[]
    for path,guid in targets:
        # This program never writes, creates directories, follows manifest commands or imports Unity.
        assert path.read_bytes()==expected,'encoding mirror drift: '+str(path)
        match=re.search(r'(?m)^guid:\s*([0-9a-f]{32})\s*$',Path(str(path)+'.meta').read_text(encoding='utf-8-sig'))
        assert match and match[1]==guid,'encoding asset identity drift: '+str(path)
        checked.append(str(path))
    copies = manifest['pipelineMirrors']
    if copies['package'] != external['package']:
        raise ValueError('pipeline manifest identities disagree')
    seen = set()
    for mirror in copies['files']:
        source = root / mirror['source']
        path = pipeline / mirror['path']
        if path in seen or not path.resolve().is_relative_to(pipeline):
            raise ValueError('duplicate or external shader target: ' + str(path))
        seen.add(path)
        if not source.is_file() or path.read_bytes() != source.read_bytes():
            raise ValueError('pipeline mirror drift: ' + str(path))
        meta = Path(str(path) + '.meta').read_text(encoding='utf-8-sig')
        match = re.search(r'(?m)^guid:\s*([0-9a-f]{32})\s*$', meta)
        if not match or match[1] != mirror['guid']:
            raise ValueError('pipeline asset identity drift: ' + str(path))
        if str(path) not in checked:
            checked.append(str(path))
    if pipeline / external['path'] not in seen or not seen:
        raise ValueError('pipeline encoding missing from inventory')
    for owner in manifest['ownershipRecords']:
        if owner.get('originRepository') != copies['root']:
            continue
        paths = list(owner.get('origins', []))
        if 'origin' in owner:
            paths.append(owner['origin'])
        for relative in paths:
            asset = pipeline / relative
            if not asset.resolve().is_relative_to(pipeline) or not asset.is_file():
                raise ValueError(f"{owner['id']} points to a missing or external file: {relative}")
    probe = root / 'Tools~/ShaderLibrary/tests/GPU/HoPassEncodingChecks.shader'
    include = f'#include "Packages/{copies["package"]}/{external["path"]}"'
    if not any(line.strip() == include for line in probe.read_text(encoding='utf-8-sig').splitlines()):
        raise ValueError('GPU probe must include the installed pipeline encoding file')
    return {'passed':True,'mode':'read-only','authority':str(authority),'sha256':hashlib.sha256(expected).hexdigest(),'mirrors':len(checked),'checked':checked}

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--root',type=Path,default=HERE.parents[1])
    parser.add_argument('--pipeline-root',type=Path)
    args=parser.parse_args()
    pipeline=args.pipeline_root or args.root/'HoUrpExtension'
    try: result=check(args.root,pipeline)
    except (AssertionError,OSError,KeyError,StopIteration,ValueError) as error:result={'passed':False,'error':str(error),'mode':'read-only'}
    print(json.dumps(result,indent=2))
    return 0 if result['passed'] else 1

if __name__=='__main__':raise SystemExit(main())
