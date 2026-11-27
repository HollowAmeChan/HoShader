#!/usr/bin/env python3
"""Read-only coverage guard for package-owned LWGUI bilingual display catalogues.

Shader names, property identifiers, groups, keywords, button commands and standard
Unity rendering enum symbols are not translation keys. Per-package catalogues may
retain deliberate identity translations for technical labels such as PBR or Cull.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path
import re

PACKAGES = (
    "Cloth_URP", "Hair_URP", "Skin_URP", "Skin_URP_Commercial",
    "Environment_URP", "Effect_URP", "Effect_BIRP", "Fur_URP",
)
CATALOG = "Editor/Localization/HoShader.zh-CN.json"
CJK = re.compile(r"[\u3400-\u9fff\uf900-\ufaff]")
QUOTED = r'"(?:\\.|[^"\\])*"'
ATTRIBUTE = r'\[(?:' + QUOTED + r'|[^\]"\\]|\\.)*\]'
PROPERTY = re.compile(
    r'(?P<attrs>(?:\s*' + ATTRIBUTE + r')*)\s*'
    r'(?P<name>[A-Za-z_]\w*)\s*\(\s*(?P<label>' + QUOTED + r')\s*,', re.S)
COMMENT_OR_STRING = re.compile(QUOTED + r'|//[^\r\n]*|/\*.*?\*/', re.S)


def strip_comments(text: str) -> str:
    return COMMENT_OR_STRING.sub(
        lambda match: match[0] if match[0].startswith('"') else
        ''.join('\n' if char == '\n' else ' ' for char in match[0]), text)


def block(text: str, brace: int) -> str:
    """Read balanced ShaderLab/C# braces, retaining quoted strings."""
    level, quoted, escaped = 0, False, False
    for index in range(brace, len(text)):
        char = text[index]
        if quoted:
            if escaped:
                escaped = False
            elif char == '\\':
                escaped = True
            elif char == '"':
                quoted = False
            continue
        if char == '"':
            quoted = True
        elif char == '{':
            level += 1
        elif char == '}':
            level -= 1
            if level == 0:
                return text[brace + 1:index]
    raise ValueError("unterminated source block")


def arguments(value: str) -> list[str]:
    """Split display attributes without treating quoted commas as separators."""
    parts, start, depth, quoted, escaped = [], 0, 0, False, False
    for index, char in enumerate(value):
        if quoted:
            if escaped:
                escaped = False
            elif char == '\\':
                escaped = True
            elif char == '"':
                quoted = False
        elif char == '"':
            quoted = True
        elif char in '({[':
            depth += 1
        elif char in ')}]':
            depth -= 1
        elif char == ',' and depth == 0:
            parts.append(value[start:index].strip())
            start = index + 1
    parts.append(value[start:].strip())
    return [json.loads(part) if part.startswith('"') else part for part in parts]


def properties(source: str) -> list[dict]:
    text = strip_comments(source)
    match = re.search(r'\bProperties\s*\{', text)
    if not match:
        raise ValueError("public shader has no Properties block")
    result = []
    for match in PROPERTY.finditer(block(text, match.end() - 1)):
        attrs = []
        for raw in re.findall(ATTRIBUTE, match['attrs']):
            parsed = re.fullmatch(r'\[\s*(\w+)(?:\s*\((.*)\))?\s*\]', raw, re.S)
            if not parsed:
                raise ValueError("unrecognised property attribute: " + raw)
            attrs.append((parsed[1], arguments(parsed[2]) if parsed[2] is not None else []))
        result.append({'name': match['name'], 'label': json.loads(match['label']), 'attrs': attrs})
    if not result:
        raise ValueError("public shader has no parsed material properties")
    return result


def custom_enums(package: Path) -> dict[str, tuple[str, ...]]:
    result = {}
    paths = [path for folder in ('Editor', 'Runtime') for path in (package / folder).rglob('*.cs')]
    for path in sorted(paths):
        text = strip_comments(path.read_text(encoding='utf-8-sig'))
        namespace = re.search(r'\bnamespace\s+([A-Za-z_][\w.]*)', text)
        for match in re.finditer(r'\benum\s+(\w+)(?:\s*:\s*[\w.]+)?\s*\{', text):
            members = []
            for member in arguments(block(text, match.end() - 1)):
                member = re.sub(ATTRIBUTE, '', member).strip()
                name = re.match(r'(\w+)\s*(?:=|$)', member)
                if name:
                    members.append(name[1].replace('_', ' '))
            values = tuple(members)
            result[match[1]] = values
            if namespace:
                result[namespace[1] + '.' + match[1]] = values
    return result


def requirements(source: str, enums: dict | None = None) -> tuple[dict[str, set[str]], int, list[str]]:
    rows = properties(source)
    enums = enums or {}
    required, errors, companions = {}, [], set()
    for row in rows:
        if any(kind in ('Hidden', 'HideInInspector') for kind, _ in row['attrs']):
            continue
        for kind, args in row['attrs']:
            if kind in ('Tex', 'Color'):
                companions.update(arg for arg in args[1:] if arg.startswith('_'))
    count = 0

    def add(value: str, reason: str):
        if value.strip() and value.strip() not in ('_', 'SpaceLine'):
            required.setdefault(value.strip(), set()).add(reason)

    for row in rows:
        hidden = any(kind in ('Hidden', 'HideInInspector') for kind, _ in row['attrs'])
        if hidden and row['name'] not in companions:
            continue
        count += 1
        kind_names = {kind for kind, _ in row['attrs']}
        if 'Button' in kind_names:
            parts = row['label'].split('@')
            if len(parts) < 2 or len(parts) % 2:
                errors.append(row['name'] + ': malformed Button name/command pairs')
            for name in parts[::2]:
                add(name, row['name'] + ' button')
        else:
            for index, value in enumerate(re.split(r'[#%]', row['label'])):
                add(value, row['name'] + (' label' if index == 0 else ' hint'))
        for kind, args in row['attrs']:
            reason = row['name'] + ' ' + kind
            if kind in ('Tooltip', 'Helpbox'):
                add(', '.join(args).replace('_', ' '), reason)
            elif kind == 'SubTitle' and len(args) > 1:
                add(args[1], reason)
            elif kind == 'Advanced' and args:
                add(args[0], reason)
            elif kind == 'PackedVector':
                for name in args[1::3]:
                    add(name.replace('_', ' '), reason)
            elif kind == 'SubEnum':
                if len(args) == 2:
                    enum_type = args[1]
                    if enum_type.startswith('UnityEngine.Rendering.'):
                        continue  # Deliberately unlocalised rendering vocabulary.
                    if enum_type not in enums:
                        errors.append(reason + ': unresolved custom enum ' + enum_type)
                    for name in enums.get(enum_type, ()):
                        add(name, reason)
                else:
                    for name in args[1::2]:
                        add(name.replace('_', ' '), reason)
            elif kind == 'KWEnum':
                # Optional group, then display-name/keyword pairs; identifiers are never keys.
                start = 1 if len(args) % 2 else 0
                for name in args[start::2]:
                    add(name.replace('_', ' '), reason)
    return required, count, errors


def catalogue(data: dict) -> tuple[dict, list[str]]:
    errors, entries = [], {}
    if not isinstance(data, dict) or not isinstance(data.get('entries'), list):
        return {}, ['catalogue must contain an entries array']
    for index, entry in enumerate(data['entries']):
        where = 'entry ' + str(index)
        if not isinstance(entry, dict):
            errors.append(where + ': expected an object')
            continue
        source = entry.get('source')
        translation = entry.get('translation')
        if not isinstance(source, str) or not source.strip():
            errors.append(where + ': blank or invalid source')
            continue
        if source != source.strip():
            errors.append(where + ': source has surrounding whitespace: ' + repr(source))
        if source in entries:
            errors.append('duplicate source: ' + source)
        entries[source] = entry
        if source.startswith(('C#:', 'URL:')) or '@C#:' in source or '@URL:' in source:
            errors.append('command identifiers are not display translation keys: ' + source)
        if not isinstance(translation, str) or not translation.strip():
            errors.append('blank or invalid translation: ' + source)
        english = entry.get('english')
        if english is not None and (not isinstance(english, str) or not english.strip()):
            errors.append('blank or invalid English override: ' + source)
        if CJK.search(source) and (not isinstance(english, str) or not english.strip() or CJK.search(english)):
            errors.append('Chinese source needs a non-Chinese English override: ' + source)
    return entries, errors


def check_package(package: Path) -> dict:
    report = {'package': package.name, 'shaders': 0, 'properties': 0, 'requiredTexts': 0,
              'catalogEntries': 0, 'errors': []}
    errors = report['errors']
    path = package / CATALOG
    try:
        entries, problems = catalogue(json.loads(path.read_text(encoding='utf-8-sig')))
        errors.extend(problems)
    except (OSError, ValueError) as error:
        entries = {}
        errors.append('cannot read ' + CATALOG + ': ' + str(error))
    report['catalogEntries'] = len(entries)
    enums = custom_enums(package)
    required = {}
    for path in sorted((package / 'Runtime').rglob('*.shader')):
        source = path.read_text(encoding='utf-8-sig')
        declaration = re.search(r'\bShader\s+"([^"]+)"', strip_comments(source))
        if not declaration or declaration[1].startswith('Hidden/'):
            continue
        report['shaders'] += 1
        try:
            texts, count, problems = requirements(source, enums)
            report['properties'] += count
            errors.extend(path.name + ': ' + problem for problem in problems)
            for value, reasons in texts.items():
                required.setdefault(value, set()).update(path.name + ': ' + reason for reason in reasons)
        except ValueError as error:
            errors.append(path.name + ': ' + str(error))
    if not report['shaders']:
        errors.append('no public runtime material shaders found')
    report['requiredTexts'] = len(required)
    for value in sorted(required):
        if value not in entries:
            errors.append('missing translation ' + repr(value) + ' (' + '; '.join(sorted(required[value])) + ')')
    return report


def check(root: Path) -> dict:
    reports = [check_package(root / package) for package in PACKAGES]
    errors = [report['package'] + ': ' + error for report in reports for error in report['errors']]
    return {'passed': not errors, 'packages': len(reports),
            **{key: sum(report[key] for report in reports) for key in ('shaders', 'properties', 'requiredTexts', 'catalogEntries')},
            'errors': errors, 'coverage': reports}


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--root', type=Path, default=Path(__file__).resolve().parents[2])
    result = check(parser.parse_args().root)
    print(json.dumps(result, ensure_ascii=False, indent=2))
    return 0 if result['passed'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
