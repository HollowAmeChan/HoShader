"""Read-only Unity material/reference inventory. Requires PyYAML; never launches Unity.

Native AssetDatabase resolution remains required for binary/embedded materials,
stripped prefab instances, inherited material state and runtime-only references.
"""
from __future__ import annotations

import argparse
import csv
from collections import Counter, defaultdict
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import re
import subprocess
import zipfile

import yaml


class UnityLoader(getattr(yaml, "CSafeLoader", yaml.SafeLoader)):
    def construct_mapping(self, node, deep=False):
        result = super().construct_mapping(node, deep=deep)
        # Unity's typed string fields are strings even when their unquoted YAML
        # token resembles an integer/bool. Preserve names such as 001 and On.
        for key, value in node.value:
            if key.value in {"m_Name", "guid", "propertyPath", "attribute", "path", "identifier", "name"} and isinstance(value, yaml.ScalarNode):
                result[key.value] = value.value
            elif key.value == "stringTagMap" and isinstance(value, yaml.MappingNode):
                result[key.value] = {k.value: v.value for k, v in value.value if isinstance(v, yaml.ScalarNode)}
        return result


def load_yaml(text):
    return yaml.load(text, Loader=UnityLoader)

DOC = re.compile(r"^--- !u!(\d+) &(-?\d+)(?:\s+stripped)?\s*$")
GUID = re.compile(r"^guid:\s*([a-fA-F0-9]{32})\s*$", re.M)
PROP = re.compile(r'^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\("([^"\n]*)",\s*(Range\([^)]+\)|\w+)\)\s*=\s*([^\r\n]+)', re.M)
MATERIAL_PATH = re.compile(r"m_Materials\.Array\.data\[(\d+)\]$")
RENDERER_TYPES = {23: "MeshRenderer", 137: "SkinnedMeshRenderer"}
OBJECT_BUFFER_GROUP_SCRIPT = "3e7b9c2a5d8f4a61b0c4e7d9f2a58c77"


def enumerate_files(root: Path, patterns):
    args = ["rg", "--files"]
    for pattern in patterns:
        args += ["-g", pattern]
    result = subprocess.run(args, cwd=root, capture_output=True, check=False)
    if result.returncode not in (0, 1):
        raise RuntimeError(result.stderr.decode("utf-8", errors="replace"))
    return sorted(Path(s) for s in result.stdout.decode("utf-8").splitlines())


def enumerate_project_files(project, patterns):
    args = ["rg", "--files", "--no-ignore", "Assets", "Packages"]
    for pattern in patterns:
        args += ["-g", pattern]
    result = subprocess.run(args, cwd=project, capture_output=True)
    if result.returncode not in (0, 1):
        raise RuntimeError(result.stderr.decode("utf-8", errors="replace"))
    # Unity does not import dot/tilde folders, regardless of Git tracking.
    return sorted(Path(s) for s in result.stdout.decode("utf-8").splitlines()
                  if not any(part.startswith(".") or part.endswith("~") for part in Path(s).parts))


def digest(data: bytes):
    return hashlib.sha256(data).hexdigest()


def guid_of(path):
    if not path.is_file():
        return None
    match = GUID.search(path.read_text(encoding="utf-8-sig", errors="replace"))
    return match.group(1).lower() if match else None


def unity_documents(path: Path, wanted=None, mono_scripts=None):
    """Stream documents and parse only classes requested, skipping mesh/curve blobs."""
    current = None
    lines = []
    with path.open(encoding="utf-8-sig", errors="replace") as stream:
        for line in stream:
            match = DOC.match(line.rstrip("\r\n"))
            if match:
                if current is not None and lines:
                    chunk = "".join(lines)
                    if current[0] != 114 or mono_scripts is None or any(guid in chunk for guid in mono_scripts):
                        obj = load_yaml(chunk) or {}
                        yield current[0], current[1], next(iter(obj.values()), {})
                current = (int(match.group(1)), int(match.group(2)))
                lines = []
                if wanted is not None and current[0] not in wanted:
                    current = None
            elif current is not None:
                lines.append(line)
        if current is not None and lines:
            chunk = "".join(lines)
            if current[0] != 114 or mono_scripts is None or any(guid in chunk for guid in mono_scripts):
                obj = load_yaml(chunk) or {}
                yield current[0], current[1], next(iter(obj.values()), {})


def saved_map(values):
    result = {}
    for value in values or []:
        if isinstance(value, dict):
            result.update(value)
    return result


def parse_default(kind, raw):
    if kind in ("Color", "Vector"):
        return [float(x) for x in raw.strip().strip("()").split(",")]
    if kind in ("2D", "Cube", "3D", "2DArray", "CubeArray"):
        return {"builtinDefault": raw.split('"')[1] if '"' in raw else raw}
    try:
        return float(raw)
    except ValueError:
        return raw


def shader_registry(roots):
    registry = {}
    for root in roots:
        for relative in enumerate_files(root, ["*.shader"]):
            if any(part in ("Tests~", "Library", "PackageCache") for part in relative.parts):
                continue
            path = root / relative
            text = path.read_text(encoding="utf-8-sig", errors="replace")
            name = re.search(r'\bShader\s+"([^"]+)"', text)
            guid = guid_of(path.with_name(path.name + ".meta"))
            if name and guid:
                props = {}
                header = text.split("SubShader", 1)[0]
                for match in PROP.finditer(header):
                    prop, label, kind, raw = match.groups()
                    props[prop] = {"label": label, "type": kind, "default": parse_default(kind, raw), "defaultSource": raw.strip(),
                                   "attributes": re.findall(r'\[([^\]]+)\]', match.group(0)), "declaration": match.group(0).strip()}
                registry[guid] = {"name": name.group(1), "path": str(path), "sha256": digest(path.read_bytes()), "properties": props}
    return registry


def material_record(path, project, shaders):
    raw = path.read_bytes()
    document = next(unity_documents(path, {21}), None)
    if not document:
        return {"path": path.relative_to(project).as_posix(), "parseError": "No text Material document", "sha256": digest(raw)}
    _, file_id, value = document
    shader_ref = value.get("m_Shader", {})
    shader = shaders.get(shader_ref.get("guid", "").lower(), {})
    saved = value.get("m_SavedProperties", {})
    floats = saved_map(saved.get("m_Floats"))
    integers = saved_map(saved.get("m_Ints"))
    colors = saved_map(saved.get("m_Colors"))
    textures = saved_map(saved.get("m_TexEnvs"))
    all_saved = {**floats, **integers, **colors, **textures}
    properties = shader.get("properties", {})
    active = {name: all_saved[name] if name in all_saved else info["default"] for name, info in properties.items()}
    retired = sorted(set(all_saved) - set(properties)) if properties else []
    return {
        "path": path.relative_to(project).as_posix(), "name": value.get("m_Name"), "fileID": file_id,
        "guid": guid_of(path.with_name(path.name + ".meta")), "sha256": digest(raw),
        "metaSha256": digest(path.with_name(path.name + ".meta").read_bytes()) if path.with_name(path.name + ".meta").exists() else None,
        "shader": shader.get("name", "UNKNOWN"), "shaderReference": shader_ref,
        "source": shader.get("path"), "sourceSha256": shader.get("sha256"),
        "parent": value.get("m_Parent"), "queue": value.get("m_CustomRenderQueue"),
        "tags": value.get("stringTagMap") or {}, "disabledPasses": value.get("disabledShaderPasses") or [],
        "validKeywords": value.get("m_ValidKeywords") or [], "invalidKeywords": value.get("m_InvalidKeywords") or [],
        "instancing": value.get("m_EnableInstancingVariants"), "doubleSidedGI": value.get("m_DoubleSidedGI"),
        "lightmapFlags": value.get("m_LightmapFlags"), "savedFloats": floats, "savedInts": integers,
        "savedColors": colors, "savedTextures": textures, "effectiveDeclaredInputs": active,
        "undeclaredSavedProperties": retired,
    }


def scan_reference_file(path, project):
    docs = {file_id: (kind, data) for kind, file_id, data in unity_documents(path, {1, 4, 23, 137, 1001, 224, 114}, {OBJECT_BUFFER_GROUP_SCRIPT})}
    transforms = {int(value.get("m_GameObject", {}).get("fileID", 0)): (file_id, value) for file_id, (kind, value) in docs.items() if kind in (4, 224)}

    def object_path(go_id):
        names, seen = [], set()
        while go_id and go_id not in seen:
            seen.add(go_id)
            go = docs.get(go_id, (None, {}))[1]
            names.append(str(go.get("m_Name") or f"<stripped GameObject {go_id}>"))
            _, transform = transforms.get(go_id, (None, {}))
            parent_transform = int(transform.get("m_Father", {}).get("fileID", 0))
            go_id = int(docs.get(parent_transform, (None, {}))[1].get("m_GameObject", {}).get("fileID", 0))
        return "/".join(reversed(names))

    references, instances = [], []
    parts = []
    for group_id, (kind, group) in docs.items():
        if kind != 114 or (group.get("m_Script") or {}).get("guid") != OBJECT_BUFFER_GROUP_SCRIPT:
            continue
        for index, part in enumerate(group.get("parts") or []):
            parts.append({"groupFileID": group_id, "index": index, "name": part.get("name"), "tags": part.get("tags", 0),
                          "includeChildren": part.get("includeChildren", True), "renderers": part.get("renderers") or [],
                          "assignmentMode": group.get("assignmentMode"), "groupGameObject": group.get("m_GameObject")})

    def matching_parts(renderer_id, go_id):
        matched = []
        own_path = object_path(go_id)
        for part in parts:
            for reference in part["renderers"]:
                target = int(reference.get("fileID", 0))
                if target == 0 or reference.get("guid"):
                    continue  # External part members need native/prefab resolution.
                if target in (renderer_id, go_id):
                    matched.append({k: part[k] for k in ("groupFileID", "index", "name", "tags", "assignmentMode")})
                    break
                if part["includeChildren"] and target in docs and docs[target][0] == 1:
                    target_path = object_path(target)
                    if own_path.startswith(target_path + "/"):
                        matched.append({k: part[k] for k in ("groupFileID", "index", "name", "tags", "assignmentMode")})
                        break
        return matched
    for file_id, (kind, value) in docs.items():
        if kind in RENDERER_TYPES:
            go_id = int(value.get("m_GameObject", {}).get("fileID", 0))
            slots = value.get("m_Materials") or []
            for index, reference in enumerate(slots):
                references.append({"asset": path.relative_to(project).as_posix(), "kind": "renderer-slot",
                                   "rendererFileID": file_id, "rendererType": RENDERER_TYPES[kind],
                                   "gameObjectFileID": go_id, "objectPath": object_path(go_id),
                                   "slot": index, "slotCount": len(slots), "materialReference": reference,
                                   "hoPartCandidates": matching_parts(file_id, go_id),
                                   "prefabSourceObject": value.get("m_CorrespondingSourceObject")})
        elif kind == 1001:
            source = value.get("m_SourcePrefab") or {}
            modifications = (value.get("m_Modification") or {}).get("m_Modifications") or []
            instances.append({"asset": path.relative_to(project).as_posix(), "instanceFileID": file_id, "source": source})
            for modification in modifications:
                prop = modification.get("propertyPath", "")
                match = MATERIAL_PATH.fullmatch(prop)
                if match:
                    references.append({"asset": path.relative_to(project).as_posix(), "kind": "prefab-material-override",
                                       "instanceFileID": file_id, "sourcePrefab": source,
                                       "target": modification.get("target"), "slot": int(match.group(1)),
                                       "propertyPath": prop, "materialReference": modification.get("objectReference")})
    return references, instances


def read_model_remaps(path, project):
    data = load_yaml(path.read_text(encoding="utf-8-sig")) or {}
    guid = data.get("guid")
    importer_type = next((name for name in ("ModelImporter", "ScriptedImporter") if name in data), None)
    importer = data.get(importer_type) or {}
    source = str(path.relative_to(project)).replace("\\", "/")
    records = []
    external = importer.get("externalObjects") or []
    if isinstance(external, list):
        for value in external:
            first, second = value.get("first") or {}, value.get("second") or {}
            if first.get("type") == "UnityEngine:Material" or "Material" in str(first.get("type", "")):
                records.append({"asset": source, "kind": "model-material-remap", "sourceMaterial": first, "materialReference": second})
    settings = importer.get("materialSettings") or []
    profile = importer.get("materialProfile")
    return {"asset": source.removesuffix(".meta"), "guid": guid, "importer": importer_type,
            "importerScript": importer.get("script"), "serializedMaterialProfile": profile,
            "effectiveMaterialProfile": profile if profile is not None else 0 if source.lower().endswith(".pmx.meta") else None,
            "implicitLegacyPmxProfile": source.lower().endswith(".pmx.meta") and profile is None,
            "materialSettingsCount": len(settings), "externalMaterialRemaps": records,
            "hasExplicitMaterialSettings": bool(settings), "requiresNativeEmbeddedAudit": True}


def animation_bindings(project):
    expression = r"(?:attribute|propertyName):\s*(?:material\.|m_Materials(?:\.|:))"
    roots = [name for name in ("Assets", "Packages") if (project / name).is_dir()]
    result = subprocess.run(["rg", "-l", "-g", "*.anim", expression, *roots], cwd=project, capture_output=True)
    if result.returncode not in (0, 1):
        raise RuntimeError(result.stderr.decode("utf-8", errors="replace"))
    records = []
    # Only binding declarations are read, never the many baked keyframe arrays.
    for relative in result.stdout.decode("utf-8").splitlines():
        lines = (project / relative).read_text(encoding="utf-8-sig", errors="replace").splitlines()
        for index, line in enumerate(lines):
            match = re.match(r"\s*(?:attribute|propertyName):\s*((?:material\.|m_Materials\.).*)$", line)
            if match:
                context = "\n".join(lines[index:min(index + 9, len(lines))])
                path = re.search(r"^\s*path:\s*(.*)$", context, re.M)
                klass = re.search(r"^\s*classID:\s*(.*)$", context, re.M)
                records.append({"asset": relative.replace("\\", "/"), "line": index + 1, "property": match.group(1),
                                "objectPath": path.group(1) if path else None, "classID": klass.group(1) if klass else None})
    return records


def proposed_family(material, references):
    """Evidence is recorded, while role words alone always require review."""
    name = material.get("name") or ""
    role = name.casefold()
    reasons = []
    # Imported material role names describe authored slots; they are not proof
    # that every renderer named Body is skin (many have all material slots).
    eye = re.search(r"eye|iris|pupil|sclera|lash|brow|teeth|tongue|目|瞳|白目|まつ|睫|眉|歯|舌", role)
    hair = re.search(r"hair|髪|髮|发|頭髪|前髪|后发|後髪", role)
    skin = re.search(r"skin|face|head|body|肌|皮肤|皮膚|顔|颜|素体|頭|头|身体", role)
    # Separately modeled dedicated hair/eye nodes are useful corroboration;
    # multi-slot Body roots never assign a family by themselves.
    dedicated = [r.get("objectPath", "") for r in references if r.get("kind") == "renderer-slot" and r.get("slotCount") == 1]
    dedicated_hair = any(re.search(r"hair|髪|頭髪", p.casefold()) for p in dedicated)
    dedicated_eye = any(re.search(r"eye|iris|pupil|瞳|白目", p.casefold()) for p in dedicated)
    cloth = re.search(r"cloth|clothes|jacket|coat|pants|skirt|stocking|stoking|shoe|glove|addon|accessor|earring|glasses|legring|ropes|item|choker|belt|服|衣|裙|裤|襪|袜|靴|手袋|五色布|紐|饰|飾|配件|眼镜", role)
    dedicated_cloth = any(re.search(r"cloth|skirt|shoe|衣服|围裙|裙|袖子|臂环|手套|鞋", p.casefold()) for p in dedicated)
    part_tags = [int(part.get("tags") or 0) for ref in references if ref.get("slotCount") == 1 for part in ref.get("hoPartCandidates", [])]
    ho_hair = any(tag & 4 for tag in part_tags)
    ho_eye = any(tag & 8 for tag in part_tags)
    ho_skin = any(tag & (2 | 64) for tag in part_tags)
    if eye or dedicated_eye or ho_eye:
        family, shader = "Skin_URP", "HoShader/Eye URP"
        reasons.append("authored material role name suggests an ocular/facial detail" if eye else "dedicated single-slot eye node or Ho Eye tag")
    elif hair or dedicated_hair or ho_hair:
        family, shader = "Hair_URP", "HoShader/Hair URP"
        reasons.append("authored material role name suggests hair" if hair else "dedicated single-slot hair node or Ho FrontHair tag")
    elif cloth or dedicated_cloth:
        family, shader = "Cloth_URP", "HoShader/Cloth URP"
        reasons.append("authored cloth role or dedicated single-slot garment node; still requires role review")
    elif skin or ho_skin:
        family, shader = "Skin_URP", "HoShader/Skin URP"
        reasons.append("authored skin role or single-slot Ho Face/Body tag; generic multi-slot Body roots are ignored")
    elif references and all("/MMD场景/" in ref.get("asset", "") for ref in references):
        family, shader = "Environment_URP", "HoShader/Environment URP"
        reasons.append("all observed slots/remaps belong to environment stage assets; inspect test/prop intent before apply")
    else:
        # Scene props and accessories still require mesh/material inspection;
        # neither a translucent queue nor a filename decides Cloth/Environment.
        family, shader = None, None
        reasons.append("no sufficient family evidence; choose Cloth/Environment/other from actual slot usage")
    declared = material.get("effectiveDeclaredInputs") or {}
    active_special = {key: declared[key] for key in ("_UseSilk", "_UseSilk1", "_UseSkinSSS", "_HoTesionEnabled")
                      if isinstance(declared.get(key), (int, float)) and declared[key] != 0}
    if active_special:
        reasons.append("declared configured feature flags (other gates/producer availability still require review): " + ", ".join(active_special))
        silk_gates = all(isinstance(declared.get(key), (int, float)) and declared[key] > 0
                         for key in ("_UseSpecular", "_SpecularStrength", "_SilkStrength"))
        if not family and silk_gates and (active_special.get("_UseSilk") or active_special.get("_UseSilk1")):
            family, shader = "Cloth_URP", "HoShader/Cloth URP"
    original_roles = sorted({ref.get("sourceMaterial", {}).get("name", "") for ref in references if ref.get("kind") == "model-material-remap"} - {""})
    if original_roles:
        reasons.append("native model material remap names: " + ", ".join(original_roles))
    transparent = "Transparent" in material["shader"]
    cutout = "Cutout" in material["shader"]
    outline = "Outline" in material["shader"]
    gaps = []
    if shader == "HoShader/Skin URP" and cutout:
        gaps.append("main Skin shader is currently opaque; body cutout needs an explicit consumer implementation")
    if "TwoPassTransparent" in material["shader"]:
        gaps.append("two-pass transparent ordering is not equivalent to one alpha-blended pass")
    if outline and family == "Cloth_URP":
        gaps.append("legacy outline units and fixed-width behavior need conversion or a matching mode")
    conflict = bool((eye or dedicated_eye or ho_eye) and (hair or dedicated_hair or ho_hair))
    if conflict:
        gaps.append("conflicting ocular/hair role evidence; resolve the actual renderer/material slot")
    if (material.get("parent") or {}).get("fileID", 0):
        gaps.append("native inherited Material resolution required")
    if not references:
        gaps.append("no direct text Renderer slot found; may be embedded, indirect, unused or runtime-created")
    uses = [reference_role(ref) for ref in references]
    use_shaders = sorted({use["shader"] for use in uses if use["shader"]})
    if len(use_shaders) > 1:
        gaps.append("one material serves multiple renderer roles; review per-slot material variants instead of a global shader swap")
        conflict = True
        if skin and not cloth:
            family, shader = "Skin_URP", "HoShader/Skin URP"
    return {"family": family, "shader": shader, "surfaceMode": "Transparent" if transparent else "Cutout" if cutout else "Opaque",
            "outline": outline, "confidence": "provisional-conflicting-evidence" if conflict else "provisional-needs-role-review" if family else "unresolved",
            "evidence": reasons, "gaps": gaps, "perReferenceRoles": uses,
            "requiresPerSlotVariantReview": len(use_shaders) > 1, "readyToApply": False}


def reference_role(reference):
    result = {key: reference.get(key) for key in ("asset", "rendererFileID", "slot", "kind", "objectPath")}
    result.update({"shader": None, "evidence": []})
    if reference.get("kind") != "renderer-slot" or reference.get("slotCount") != 1:
        return result
    path = reference.get("objectPath", "").casefold()
    parts = defaultdict(list)
    for part in reference.get("hoPartCandidates") or []:
        parts[part["groupFileID"]].append(part)
    effective = [max(group, key=lambda part: part["index"]) if group[0].get("assignmentMode") == 1 else min(group, key=lambda part: part["index"]) for group in parts.values()]
    tags = [int(part.get("tags") or 0) for part in effective]
    if re.search(r"eye|iris|pupil|lash|brow|白目|瞳|睫|眉", path) or any(tag & 8 for tag in tags):
        result["shader"] = "HoShader/Eye URP"
    elif re.search(r"hair|髪|头发|侧发|后发|前发", path) or any(tag & 4 for tag in tags):
        result["shader"] = "HoShader/Hair URP"
    elif re.search(r"cloth|skirt|shoe|衣服|围裙|裙|袖子|臂环|手套|鞋|耳饰", path):
        result["shader"] = "HoShader/Cloth URP"
    elif any(tag & (2 | 64) for tag in tags):
        result["shader"] = "HoShader/Skin URP"
    if result["shader"]:
        result["evidence"] = ["single-slot renderer role words / effective serialized Ho part candidates; native group conflict resolution not yet applied"]
    return result


def backup_files(project, paths, output, filename):
    archive_path = output / filename
    contents = {}
    for relative in paths:
        path = project / relative
        if path.exists():
            contents[relative] = path.read_bytes()
    if archive_path.exists():
        with zipfile.ZipFile(archive_path) as archive:
            initial = {info.filename: digest(archive.read(info)) for info in archive.infolist()}
        current = {name: digest(data) for name, data in contents.items()}
        if initial != current:
            raise RuntimeError("Original backup exists and differs from current assets; use a new output directory.")
    else:
        with zipfile.ZipFile(archive_path, "x", zipfile.ZIP_DEFLATED) as archive:
            for relative, data in sorted(contents.items()):
                archive.writestr(relative, data)
    return {"path": str(archive_path), "sha256": digest(archive_path.read_bytes()), "files": len(contents),
            "assets": {name: digest(data) for name, data in sorted(contents.items())}}


def backup_candidates(project, candidates, output):
    return backup_files(project, [path for material in candidates for path in (material["path"], material["path"] + ".meta")], output, "lil-materials-original.zip")


def scan(project, shader_roots, output):
    output.mkdir(parents=True, exist_ok=True)
    shaders = shader_registry(shader_roots)
    project_files = lambda patterns: enumerate_project_files(project, patterns)
    materials = [material_record(project / path, project, shaders) for path in project_files(["*.mat"])]
    print(f"Parsed {len(materials)} material assets", flush=True)
    by_guid = {record["guid"]: record for record in materials if record.get("guid")}
    candidates = [record for record in materials if record.get("shader", "").startswith(("lilToon", "Hidden/lilToon"))]
    refs, prefab_instances, errors = [], [], []
    references_files = project_files(["*.unity", "*.prefab"])
    for index, relative in enumerate(references_files):
        try:
            found, instances = scan_reference_file(project / relative, project)
            refs.extend(found); prefab_instances.extend(instances)
        except (yaml.YAMLError, UnicodeError, ValueError) as error:
            errors.append({"path": relative.as_posix(), "error": str(error)[:500]})
        if (index + 1) % 40 == 0:
            print(f"Parsed {index + 1}/{len(references_files)} scene/prefab files", flush=True)
    models = []
    for relative in project_files(["*.fbx.meta", "*.FBX.meta", "*.pmx.meta", "*.obj.meta", "*.blend.meta"]):
        try:
            model = read_model_remaps(project / relative, project)
            models.append(model); refs.extend(model["externalMaterialRemaps"])
        except (yaml.YAMLError, UnicodeError, ValueError) as error:
            errors.append({"path": relative.as_posix(), "error": str(error)[:500]})
    by_material = defaultdict(list)
    for reference in refs:
        guid = (reference.get("materialReference") or {}).get("guid")
        if guid in by_guid:
            by_material[guid].append(reference)
    for material in candidates:
        material["references"] = by_material[material["guid"]]
        material["mapping"] = proposed_family(material, material["references"])
        # Resolve texture GUIDs to project paths without enumerating binary files.
    meta_index = {}
    for relative in project_files(["*.meta"]):
        guid = guid_of(project / relative)
        if guid:
            meta_index[guid] = relative.as_posix().removesuffix(".meta")
    for material in candidates:
        for texture in material["savedTextures"].values():
            reference = texture.get("m_Texture") or {}
            if reference.get("guid"):
                texture["resolvedPath"] = meta_index.get(reference["guid"])
    animations = animation_bindings(project)
    backup = backup_candidates(project, candidates, output)
    reference_paths = {ref["asset"] for material in candidates for ref in material["references"]}
    reference_paths.update(model["asset"] + ".meta" for model in models if model["implicitLegacyPmxProfile"])
    reference_paths.update(path + ".meta" for path in list(reference_paths) if not path.endswith(".meta"))
    reference_backup = backup_files(project, sorted(reference_paths), output, "lil-reference-assets-original.zip")
    unknown_refs = [reference for reference in refs if (reference.get("materialReference") or {}).get("guid")
                    and (reference.get("materialReference") or {})["guid"] not in by_guid]
    for reference in unknown_refs:
        target = meta_index.get(reference["materialReference"]["guid"])
        reference["resolvedAssetPath"] = target
        builtin = reference["materialReference"]["guid"] in {"0000000000000000f000000000000000", "0000000000000000e000000000000000"}
        reference["resolution"] = "builtin-material" if builtin else "embedded-model-material" if target and Path(target).suffix.lower() in (".fbx", ".pmx", ".glb", ".gltf", ".vrm", ".blend", ".obj") else "non-text-or-other-asset" if target else "guid-not-found-in-Assets-or-embedded-Packages"
    summary = {
        "materialFiles": len(materials), "remainingLilMaterials": len(candidates),
        "assetsMaterialFiles": sum(m["path"].startswith("Assets/") for m in materials),
        "packageMaterialFiles": sum(m["path"].startswith("Packages/") for m in materials),
        "assetsReferenceFiles": sum(path.parts[0] == "Assets" for path in references_files),
        "packageReferenceFiles": sum(path.parts[0] == "Packages" for path in references_files),
        "referenceFiles": len(references_files), "parsedRendererSlotReferences": sum(r["kind"] == "renderer-slot" for r in refs),
        "prefabMaterialOverrides": sum(r["kind"] == "prefab-material-override" for r in refs),
        "modelFiles": len(models), "modelMaterialRemaps": sum(r["kind"] == "model-material-remap" for r in refs),
        "implicitLegacyPmxImports": sum(m["implicitLegacyPmxProfile"] for m in models),
        "pmxImports": sum(m["asset"].lower().endswith(".pmx") for m in models),
        "nativeEmbeddedReferenceCandidates": sum(r["resolution"] == "embedded-model-material" for r in unknown_refs),
        "unresolvedMaterialReferenceRecords": len(unknown_refs),
        "unresolvedMaterialReferenceGuids": len({r["materialReference"]["guid"] for r in unknown_refs}),
        "missingMaterialGuidReferenceRecords": sum(r["resolution"] == "guid-not-found-in-Assets-or-embedded-Packages" for r in unknown_refs),
        "missingMaterialGuids": len({r["materialReference"]["guid"] for r in unknown_refs if r["resolution"] == "guid-not-found-in-Assets-or-embedded-Packages"}),
        "builtinMaterialReferenceRecords": sum(r["resolution"] == "builtin-material" for r in unknown_refs),
        "animationMaterialBindings": len(animations), "animationMaterialClips": len({r["asset"] for r in animations}),
        "lilMaterialsWithTextReferences": sum(bool(m["references"]) for m in candidates),
        "lilMaterialsWithDirectRendererSlots": sum(any(ref["kind"] == "renderer-slot" for ref in m["references"]) for m in candidates),
        "lilMaterialsWithHoPartCandidates": sum(any(ref.get("hoPartCandidates") for ref in m["references"]) for m in candidates),
        "provisionalFamilyCounts": dict(Counter(m["mapping"]["family"] or "UNRESOLVED" for m in candidates)),
        "readyToApply": 0, "parseErrors": len(errors),
        "sharedMaterialsNeedingPerSlotReview": sum(m["mapping"]["requiresPerSlotVariantReview"] for m in candidates),
    }
    report = {"schemaVersion": 1, "createdUtc": datetime.now(timezone.utc).isoformat(), "project": str(project),
              "method": "Read-only serialized source scan, not Unity AssetDatabase resolution", "summary": summary,
              "shaderCounts": dict(Counter(m.get("shader") for m in materials)), "backup": backup, "referenceBackup": reference_backup,
              "materials": candidates, "allMaterialHeaders": [{key: m.get(key) for key in ("path", "guid", "name", "shader", "shaderReference", "parent", "sha256")} for m in materials],
              "shaders": shaders, "animationMaterialBindings": animations, "models": models,
              "unresolvedMaterialReferences": unknown_refs, "prefabInstances": prefab_instances, "parseErrors": errors,
              "limitations": ["Binary FBX imported materials and native importer file IDs are not fully resolved.",
                              "Prefab source inheritance and runtime-created renderers/materials need native inspection.",
                              "Provisional name/slot evidence does not authorize an automatic family assignment.",
                              "No production asset was changed; original candidate bytes and meta GUIDs are backed up."]}
    target = output / "serialized-material-audit.json"
    target.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    rows = ["# Serialized material migration inventory", "", report["method"], "", "```json", json.dumps(summary, ensure_ascii=False, indent=2), "```", "",
            "All classifications are provisional. No entry is ready to apply; native reference resolution and role review remain required.", "",
            "| Material | Provisional target | Text references | Surface | Gaps |", "| --- | --- | ---: | --- | --- |"]
    for material in candidates:
        mapping = material["mapping"]
        rows.append(f"| {material['path']} | {mapping['shader'] or 'UNRESOLVED'} | {len(material['references'])} | {mapping['surfaceMode']} | {'; '.join(mapping['gaps'])} |")
    (output / "serialized-material-audit.md").write_text("\n".join(rows) + "\n", encoding="utf-8")
    with (output / "provisional-migration-map.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=["guid", "path", "sourceShader", "targetPackage", "targetShader", "surfaceMode", "outline", "confidence", "referenceCount", "sha256", "evidence", "gaps", "readyToApply"])
        writer.writeheader()
        for material in candidates:
            mapping = material["mapping"]
            writer.writerow({"guid": material["guid"], "path": material["path"], "sourceShader": material["shader"],
                             "targetPackage": mapping["family"], "targetShader": mapping["shader"],
                             "surfaceMode": mapping["surfaceMode"], "outline": mapping["outline"],
                             "confidence": mapping["confidence"], "referenceCount": len(material["references"]),
                             "sha256": material["sha256"], "evidence": "; ".join(mapping["evidence"]),
                             "gaps": "; ".join(mapping["gaps"]), "readyToApply": False})
    return summary


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", type=Path, required=True)
    parser.add_argument("--shader-root", type=Path, action="append", required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    project, output = args.project.resolve(), args.output.resolve()
    if output.is_relative_to(project):
        parser.error("Output and original backups must stay outside the production project.")
    print(json.dumps(scan(project, [p.resolve() for p in args.shader_root], output), ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
