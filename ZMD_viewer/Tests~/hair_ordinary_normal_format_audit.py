#!/usr/bin/env python3
"""Offline format boundary for ordinary, source-selected published Hair normals.

Reads source keywords, original payload manifests/bytes, saved raw Texture2D YAML
and material GUIDs. Does not run Unity, extract new resources or claim GPU parity.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
from pathlib import Path

REPOSITORY = Path(__file__).resolve().parents[2]
PROJECT = REPOSITORY / 'Tests~/ZMD_viewer/UnityProject'


def need(value, message):
    if not value:
        raise AssertionError(message)


def digest(data):
    return hashlib.sha256(data).hexdigest()


def proof(path):
    data = path.read_bytes()
    return {'path': str(path), 'bytes': len(data), 'sha256': digest(data)}


def read_json(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def field(text, name):
    match = re.search(r'^  ' + re.escape(name) + r': (\d+)\s*$', text, re.M)
    need(match is not None, 'Missing saved texture field: ' + name)
    return int(match[1])


def texture_evidence(root, name):
    manifest_path = root / 'OriginalTextures/unity_texture_payloads.json'
    manifest = read_json(manifest_path)
    entries = [row for row in manifest['textures'] if row['name'] == name]
    need(len(entries) == 1, 'Normal payload manifest record is not unique: ' + name)
    record = entries[0]
    need(record['status'] == 'exported', 'Unexported selected normal: ' + name)
    payload_path = manifest_path.parent / record['relativePath']
    payload = payload_path.read_bytes()
    need(len(payload) == record['bytes'] and digest(payload) == record['sha256'].lower(), 'Original normal payload SHA mismatch: ' + name)
    for mip in record['mips']:
        data = payload[mip['offset']:mip['offset'] + mip['bytes']]
        need(len(data) == mip['bytes'] and digest(data) == mip['sha256'].lower(), 'Original normal mip SHA mismatch: ' + name)

    asset_path = root / 'SourceTextures' / (name + '.asset')
    asset = asset_path.read_text(encoding='utf-8-sig')
    selected_fields = {key: field(asset, key) for key in (
        'm_Width', 'm_Height', 'm_TextureFormat', 'm_MipCount', 'm_ColorSpace', 'm_MipsStripped')}
    match = re.search(r'^  _typelessdata: ([0-9a-fA-F]+)\s*$', asset, re.M)
    need(match is not None, 'Saved normal has no inline raw payload: ' + name)
    loaded_payload = bytes.fromhex(match[1])
    need(loaded_payload == payload, 'Saved Texture2D payload differs from original: ' + name)
    need(selected_fields['m_Width'] == record['width'] and selected_fields['m_Height'] == record['height']
         and selected_fields['m_MipCount'] == record['mipCount'] and selected_fields['m_TextureFormat'] == record['formatId']
         and selected_fields['m_ColorSpace'] == int(record['sRGB']) and selected_fields['m_MipsStripped'] == 0,
         'Saved normal format/color-space/residency differs from original: ' + name)
    meta_path = Path(str(asset_path) + '.meta')
    match = re.search(r'^guid: (\w+)', meta_path.read_text(encoding='utf-8-sig'), re.M)
    need(match is not None, 'Missing raw normal asset GUID: ' + name)
    bc5 = record['format'] == 'BC5' and record['formatId'] == 27 and not record['sRGB']
    return {
        'actor': root.name, 'texture': name, 'manifest': proof(manifest_path),
        'sourcePayload': proof(payload_path), 'savedTextureAsset': proof(asset_path),
        'savedTextureMeta': proof(meta_path), 'guid': match[1],
        'sourceFormat': record['format'], 'sourceFormatId': record['formatId'],
        'sourceSRGB': record['sRGB'], 'sourceWidth': record['width'], 'sourceHeight': record['height'],
        'sourceMipCount': record['mipCount'], 'sourceCab': record['sourceCab'],
        'sourcePathId': record['sourcePathId'], 'savedFields': selected_fields,
        'allMipHashesVerified': True, 'savedPayloadByteExact': True,
        'bc5HardwareAlphaOneContract': bc5,
        'alphaReason': 'BC5_UNORM resource stores RG only; default missing A component reads 1. This is a resource-format boundary, not a new GPU readback.',
    }


def run(project):
    materials, textures, unknown_keywords = [], {}, []
    for material_path in sorted((project / 'Assets/EndfieldLocal').glob('*/material_properties.json')):
        root = material_path.parent
        for source in read_json(material_path).get('materials', []):
            if source.get('shader_name') != 'HGRP/CharacterNPR_Hair':
                continue
            target_path = root / 'Materials' / (source['name'] + '.mat')
            if not target_path.exists():
                continue
            keywords = source.get('valid_keywords')
            keyword_source_path = material_path
            inline_keywords = keywords is not None
            if keywords is None:
                # Same exact pre-ApplyMaterial precedence as the formal importer:
                # source.valid_keywords ??= renderState?.valid_keywords.
                settings_path = root / 'OriginalTextures/unity_resource_settings.json'
                if settings_path.exists():
                    matches = [entry for entry in read_json(settings_path).get('materials', []) if entry['name'] == source['name']]
                    need(len(matches) <= 1, 'Duplicate original material render states: ' + source['name'])
                    if matches:
                        keywords = matches[0].get('valid_keywords')
                        keyword_source_path = settings_path
            if keywords is None:
                unknown_keywords.append({'actor': root.name, 'material': source['name']})
                continue
            normal, split = '_NORMALMAP' in keywords, '_SPECULAR_NORMALMAP' in keywords
            row = {'actor': root.name, 'material': source['name'], 'normalEnabled': normal,
                   'specularNormalEnabled': split, 'ordinaryActive': normal and not split,
                   'sourceMaterial': proof(material_path), 'targetMaterial': proof(target_path),
                   'keywordsInlineInMaterialRecord': inline_keywords, 'keywordSource': proof(keyword_source_path)}
            if normal and not split:
                candidates = [slot for slot in source.get('texture_slots', []) if slot['slot'] == '_BumpMap']
                need(len(candidates) == 1 and candidates[0].get('texture_name'), 'Ordinary active normal lacks one exact source BumpMap: ' + source['name'])
                name = candidates[0]['texture_name']
                key = root.name + '/' + name
                if key not in textures:
                    textures[key] = texture_evidence(root, name)
                texture = textures[key]
                target = target_path.read_text(encoding='utf-8-sig')
                match = re.search(r'- _BumpMap:\s*m_Texture: \{[^\n]*guid: (\w+)', target)
                row.update({'sourceSlot': '_BumpMap', 'sourceTexture': name, 'textureEvidenceKey': key,
                            'savedTargetTextureGUID': match[1] if match else None,
                            'savedTargetSelectsSourceN': bool(match and match[1] == texture['guid'])})
            materials.append(row)
    ordinary = [row for row in materials if row['ordinaryActive']]
    non_bc5 = [key for key, texture in textures.items() if not texture['bc5HardwareAlphaOneContract']]
    need(materials and ordinary, 'No current published source Hair inventory was audited.')
    report = {
        'schema': 'endfield-hair-ordinary-normal-format-boundary-v1',
        'passed': not unknown_keywords and not non_bc5,
        'gpuExecuted': False, 'project': str(project),
        'publishedSourceHairMaterialCount': len(materials),
        'inlineSourceKeywordMaterialCount': sum(row['keywordsInlineInMaterialRecord'] for row in materials),
        'originalRenderStateKeywordFallbackMaterialCount': sum(not row['keywordsInlineInMaterialRecord'] for row in materials),
        'ordinaryNormalMaterialCount': len(ordinary), 'ordinaryNormalTextureCount': len(textures),
        'splitNormalMaterialCount': sum(row['normalEnabled'] and row['specularNormalEnabled'] for row in materials),
        'unknownSourceKeywordMaterials': unknown_keywords,
        'nonBC5OrdinaryNormalTextures': non_bc5,
        'materials': materials, 'ordinaryMaterials': ordinary, 'textures': textures,
        'scope': 'Current saved published source Hair inventory only. Source valid_keywords select ordinary BumpMap versus split HN. Original per-mip payload SHA and saved Texture2D inline data/format/residency are checked without Unity/GPU. Saved material GUID selection is reported separately because it may precede the current importer repair/reimport.',
        'conclusion': 'Every currently published ordinary active Hair normal uses BC5 Linear, so source R*A reduces to R with hardware A=1. No extra ordinary non-BC5 normal variant is required by this inventory. Do not generalize RG equivalence to future RGBA/BC7 ordinary normals: original source still requires R*A.',
        'boundaries': ['No new runtime-PS proof for Wulfa; this is a source-keyword and original-resource format audit.',
                       'No decode or scan of BC5 alpha is needed or meaningful: the resource has no stored A component.',
                       'Does not establish all material/pixel parity or guarantee future assets remain BC5.'],
    }
    return report


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--project', type=Path, default=PROJECT)
    parser.add_argument('--output', type=Path)
    args = parser.parse_args()
    result = run(args.project)
    output = args.output or args.project / 'TestResults/ArdeliaFurSource/hair-ordinary-normal-format-audit.json'
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps({key: result[key] for key in ('passed', 'publishedSourceHairMaterialCount', 'ordinaryNormalMaterialCount', 'ordinaryNormalTextureCount', 'nonBC5OrdinaryNormalTextures')}))
    need(result['passed'], 'At least one ordinary active Hair normal is outside the proven BC5/A=1 boundary.')
