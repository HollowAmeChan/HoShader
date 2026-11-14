"""Read-only audit of the supplied ENDMINF preview assets (no game assets copied)."""
from pathlib import Path
import argparse
import hashlib
import json
import re
import struct


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--source', default=r'D:\BaiduNetdiskDownload\女管42和伊冯解包动画\ENDMINF')
    parser.add_argument('--output', required=True)
    args = parser.parse_args()
    root = Path(args.source)
    guid_index = {}
    # The user-supplied pack shares several common textures across character folders.
    # Search siblings too, but keep their relative provenance instead of silently copying.
    for meta in root.parent.rglob('*.meta'):
        match = re.search(r'^guid: (\w+)', meta.read_text(encoding='utf-8-sig'), re.M)
        if match:
            import os
            guid_index[match.group(1)] = os.path.relpath(meta.with_suffix(''), root).replace('\\', '/')
    textures = []
    for path in sorted((root / 'Texture').glob('*.png')):
        data = path.read_bytes()
        width, height = struct.unpack('>II', data[16:24])
        textures.append(dict(path=str(path.relative_to(root)).replace('\\', '/'), width=width, height=height,
                             bytes=len(data), sha256=hashlib.sha256(data).hexdigest()))
    materials = []
    for path in sorted((root / 'Material').glob('*.mat')):
        content = path.read_text(encoding='utf-8-sig')
        refs = {}
        for match in re.finditer(r'^    - (\w+):\n        m_Texture: \{([^\n]+)\}', content, re.M):
            guid = re.search(r'guid: (\w+)', match.group(2))
            if guid:
                refs[match.group(1)] = dict(guid=guid.group(1), path=guid_index.get(guid.group(1)))
        floats_match = re.search(r'    m_Floats:\n(.*?)    m_Colors:', content, re.S)
        floats = {name: float(value) for name, value in re.findall(r'^    - (\w+): ([-+\d.eE]+)$', floats_match.group(1), re.M)} if floats_match else {}
        colors_match = re.search(r'    m_Colors:\n(.*?)(?:  m_BuildTextureStacks|\Z)', content, re.S)
        colors = {}
        if colors_match:
            for name, value in re.findall(r'^    - (\w+): \{([^}]+)\}', colors_match.group(1), re.M):
                colors[name] = {k: float(v) for k, v in re.findall(r'(\w): ([-+\d.eE]+)', value)}
        materials.append(dict(name=path.stem, path=str(path.relative_to(root)).replace('\\', '/'),
                              textures=refs, floats=floats, colors=colors))
    animation_meta = (root / 'Anim/chr_0003_endminf_uimodel.fbx.meta').read_text(encoding='utf-8-sig')
    clips = []
    for section in re.split(r'    - serializedVersion: 16\n', animation_meta)[1:]:
        clip = {}
        for key in ['name', 'takeName', 'internalID', 'firstFrame', 'lastFrame', 'loopTime']:
            match = re.search(r'^      ' + key + r': (.*)$', section, re.M)
            if match:
                clip[key] = match.group(1) if key in ['name', 'takeName'] else int(match.group(1))
        clips.append(clip)
    fbxs = []
    for path in [root / 'endminf.fbx', root / 'Anim/chr_0003_endminf_uimodel.fbx']:
        data = path.read_bytes()
        fbxs.append(dict(path=str(path.relative_to(root)).replace('\\', '/'), bytes=len(data),
                         sha256=hashlib.sha256(data).hexdigest(), binary_fbx=data.startswith(b'Kaydara FBX Binary')))
    unresolved = [dict(material=m['name'], property=k, guid=v['guid']) for m in materials for k, v in m['textures'].items() if not v['path']]
    report = dict(schema='zmd-endminf-source-audit-v1', source=str(root),
                  provenance='User-supplied 2025-03/04 export; not verified as the installed 2026 game build.',
                  fbxs=fbxs, textures=textures, materials=materials, clips=clips,
                  unresolved_texture_references=unresolved,
                  misleading_source_bindings=[
                      'Cloth _MainTex points to Laevatain diffuse; use the ENDMINF _BaseMap.',
                      'cloth_02 _EmissionTex points to Laevatain emission; do not assign to ENDMINF.',
                      'Source .meta clip ranges repeat end frame 601 for shorter takes; use actual FBX take ranges.'],
                  recommended_clip='A_actor_endminf_ui_overview_loop',
                  preview_contract={'model':'endminf.fbx', 'animation':'Anim/chr_0003_endminf_uimodel.fbx',
                                    'animation_type':'Generic (source ModelImporter animationType=2)',
                                    'root_motion_bone':'Root', 'source_metadata_preserved':True,
                                    'limitations':['Original shader implementations are absent from this asset pack.',
                                                   'Source material values are previous reconstruction settings, not game shader evidence.',
                                                   'Runtime IK, physics and Timeline are not reconstructed by FBX import.']})
    output = Path(args.output)
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    print(json.dumps(dict(output=str(output), textures=len(textures), materials=len(materials), clips=len(clips), unresolved=unresolved), ensure_ascii=False))


if __name__ == '__main__':
    main()
