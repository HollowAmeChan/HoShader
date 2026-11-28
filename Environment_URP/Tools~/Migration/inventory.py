#!/usr/bin/env python3
"""Inventory project-owned environment materials without opening or modifying Unity."""
import argparse
import collections
import csv
import hashlib
import json
from pathlib import Path
import re

SHADERS = {
    "df12117ecd77c31469c224178886498e": "Opaque",
    "85d6126cae43b6847aff4b13f4adb8ec": "Cutout",
    "165365ab7100a044ca85fc8c33548a62": "Transparent",
    "efa77a80ca0344749b4f19fdd5891cbe": "Outline",
    "3b4aa19949601f046a20ca8bdaee929f": "CutoutOutline",
    "3c79b10c7e0b2784aaa4c2f8dd17d55e": "TransparentOutline",
    "6a77405f7dfdc1447af58854c7f43f39": "TwoPassTransparent",
    "8f010d0c968d7524e95365998a06165f": "SkySphere",
    "64b7d223ae0706843b709155ddf221e7": "GradientSky",
}
BUILTIN_GUID = "0000000000000000f000000000000000"
BUILTIN_SKIES = {103: "CubemapSky", 104: "SixSidedSky"}
SKIES = {"GradientSky", "SkySphere", *BUILTIN_SKIES.values()}
GENERIC = {"Opaque", "Cutout", "Transparent", "Outline", "CutoutOutline", "TransparentOutline"}
DESTINATIONS = {
    "Ho/Environment/URP/Lit": "EnvironmentSurface",
    "Ho/Environment/URP/Planar Probe Transparent": "EnvironmentTransparentPlanarProbe",
    "Ho/Environment/URP/Sky/Gradient": "EnvironmentGradientSky",
    "Ho/Environment/URP/Sky/Sphere": "EnvironmentSkySphere",
    "Ho/Environment/URP/Sky/Cubemap": "EnvironmentCubemapSky",
    "Ho/Environment/URP/Sky/6 Sided": "EnvironmentSixSidedSky",
}
STAGE_DIRECTORIES = {"MMD场景", "MMD动画场景", "HO静帧场景"}
PILOT_DIRECTORY = "花吐电気通用动画"
GUID = re.compile(rb"^guid:\s*([0-9a-f]{32})", re.M)
SHADER_REFERENCE = re.compile(rb"^[ \t]*m_Shader:[ \t]*\{fileID:[ \t]*(-?\d+),[ \t]*guid:[ \t]*([0-9a-f]{32})", re.M)
DEFAULT_SKYBOX_REFERENCE = re.compile(
    rb"^[ \t]*m_SkyboxMaterial:[ \t]*\{fileID:[ \t]*10304,[ \t]*guid:[ \t]*0000000000000000f000000000000000,"
    rb"[ \t]*type:[ \t]*0\}", re.M)
SHADER_NAME = re.compile(rb'^[ \t]*Shader[ \t]+"([^"]+)"', re.M)
ANIMATED_UV_PROPERTIES = (
    b"_MainTex_ScrollRotate", b"_Main2ndTex_ScrollRotate", b"_Main3rdTex_ScrollRotate", b"_EmissionMap_ScrollRotate",
)
NUMBER = re.compile(rb"[-+]?\d+(?:\.\d+)?(?:[eE][-+]?\d+)?")
REFERENCE = re.compile(rb"fileID:\s*(-?\d+),\s*guid:\s*([0-9a-f]{32})")
MATERIAL_PARENT = re.compile(
    rb"^[ \t]*m_Parent:[ \t]*\{fileID:[ \t]*-?[1-9]\d*,[ \t]*guid:[ \t]*([0-9a-f]{32})", re.M)
IMPORTER_SUFFIXES = (".gltf.meta", ".glb.meta", ".fbx.meta", ".obj.meta", ".blend.meta", ".vrm.meta", ".pmx.meta")
REFERENCE_SUFFIXES = (".unity", ".prefab", ".asset", ".anim", ".playable", ".controller", *IMPORTER_SUFFIXES)
EXOTIC = {
    "_UseBump2ndMap": "second normal",
    "_UseClippingCanceller": "clipping canceller",
    "_UseDither": "dither",
    "_UseEmission2nd": "second emission",
    "_UseGlitter": "glitter",
    "_UseHair": "hair lighting",
    "_UseMain2ndTex": "second base texture",
    "_UseMain3rdTex": "third base texture",
    "_UseMatCap": "MatCap",
    "_UseMatCap2nd": "second MatCap",
    "_UseParallax": "parallax",
    "_UsePOM": "parallax occlusion",
    "_UseRimShade": "rim shade",
    "_UseSSS": "SSS",
    "_AlphaMaskMode": "alpha mask operation",
    "_HoTesionEnabled": "geometry tension",
    "_HoSemanticMaskOn": "surface semantic mask",
    "_ReflectionCubeOverride": "custom cubemap override",
    "_Invisible": "shader visibility override",
}
KNOWN_FEATURE_KEYS = {
    "_UseAnisotropy", "_UseSSAO", "_UseBacklight", "_UseRim", "_UseBumpMap", "_UseShadow", "_UseReflection", "_UseEmission", "_UseEnvironmentLighting",
    "_UsePlanarReflection", "_UseRealtimeAO", "_UseAODarkening", "_UseScreenSpaceAO", "_UseOutline",
    "_UseTessellation", "_UseVertexColor",
} | EXOTIC.keys()
SCOPE_BLOCKERS = {
    ("shared-prop-candidate", "stage-surface"): "verify stage prop or character accessory",
    ("shared-prop-candidate", "character-accessory"): "verify stage prop or character accessory",
    ("environment-candidate", "scene-environment"): "verify environment use and character-scene ownership",
    ("sky", "scene-sky"): "sky material outside production stages with no static production reference",
    ("sky", "sky-sample"): "sky material outside production stages with no static production reference",
    ("stage-surface", "dormant-preview"): None,
}


def digest(data):
    return hashlib.sha256(data).hexdigest()


def within_stage(parts):
    return len(parts) > 3 and parts[1] == "00动画" and parts[2] in STAGE_DIRECTORIES


def floats(data):
    return {
        key.decode("ascii"): float(value)
        for key, value in re.findall(rb"^\s+- (_[\w]+): (-?\d+(?:\.\d+)?(?:[eE][-+]?\d+)?)\s*$", data, re.M)
    }


def destination_guids():
    runtime = Path(__file__).resolve().parents[2] / "Runtime"
    mappings = {}
    for shader in runtime.rglob("*.shader"):
        name = SHADER_NAME.search(shader.read_bytes())
        meta = shader.with_suffix(".shader.meta")
        if not name or not meta.is_file():
            continue
        profile = DESTINATIONS.get(name[1].decode("ascii", errors="replace"))
        guid = GUID.search(meta.read_bytes())
        if profile and guid:
            mappings[guid[1].decode("ascii")] = profile
    return mappings


def has_animated_uv(data):
    for key in ANIMATED_UV_PROPERTIES:
        vector = re.search(rb"^[ \t]*- " + key + rb":[ \t]*\{([^}]+)\}", data, re.M)
        if vector and any(float(part) != 0 for part in NUMBER.findall(vector[1])):
            return True
    return False


def inspect_material(path, project, migrated_shaders):
    asset_path = path.relative_to(project).as_posix()
    parts = path.relative_to(project).parts
    material = path.read_bytes()
    meta_path = path.with_suffix(".mat.meta")
    metadata = meta_path.read_bytes() if meta_path.is_file() else b""
    asset = GUID.search(metadata)
    shader = SHADER_REFERENCE.search(material)
    parent = MATERIAL_PARENT.search(material)
    guid = asset[1].decode("ascii") if asset else ""
    shader_file_id = int(shader[1]) if shader else 0
    shader_guid = shader[2].decode("ascii") if shader else ""
    if shader_guid == BUILTIN_GUID:
        source_profile = BUILTIN_SKIES.get(shader_file_id, "BuiltInUnsupported")
    else:
        source_profile = migrated_shaders.get(shader_guid) or SHADERS.get(shader_guid, "Other")
    values = floats(material)
    stage = within_stage(parts)
    pilot = stage and parts[2] == "MMD动画场景" and parts[3] == PILOT_DIRECTORY
    warnings = []
    blockers = []
    if source_profile in migrated_shaders.values():
        role = "migrated"
    elif (stage or path.stem in {"地板", "地面"}) and source_profile in GENERIC:
        role = "stage-surface" if stage else "environment-candidate"
        if not stage:
            blockers.append("verify environment use and character-scene ownership")
        if source_profile.endswith("Outline"):
            warnings.append("outline hull needs image review")
            if values.get("_OutlineVertexR2Width", 0) or values.get("_OutlineVectorScale", 0) and re.search(
                rb"- _OutlineVectorTex:\s+m_Texture:\s*\{fileID: (?!0\b)", material
            ):
                blockers.append("authored outline width/vector behavior")
        if values.get("_UsePlanarReflection", 0):
            warnings.append("transfer planar response to an explicit scene probe receiver binding")
        if values.get("_UseBacklight", 0):
            warnings.append("legacy backlight appearance and shadow visibility review")
        if values.get("_UseRim", 0):
            warnings.append("legacy rim appearance review")
        if values.get("_UseSSAO", 0):
            warnings.append("retired serialized SSAO flag; verify current ambient occlusion")
        if values.get("_UseAnisotropy", 0):
            if values.get("_Anisotropy2MatCap", 0) or values.get("_UseSilk", 0):
                blockers.append("anisotropy routes to an active shader feature")
            else:
                warnings.append("retired serialized anisotropy flag; verify current surface response")
        blockers.extend(label for key, label in EXOTIC.items() if values.get(key, 0))
        blockers.extend(
            "unknown active flag " + key
            for key, value in values.items()
            if value and key.startswith("_Use") and key not in KNOWN_FEATURE_KEYS
        )
        if values.get("_UseTessellation", 0) or values.get("_UseVertexColor", 0):
            blockers.append("nonstandard geometry or vertex coloring")
        if values.get("_AsUnlit", 0):
            blockers.append("unlit-lighting blend")
        path_lower = asset_path.lower()
        if any(name in path_lower for name in ("水面", "水纹", "water")):
            role = "water"
            warnings.append("visual review of water surface and reflection binding")
            if source_profile != "Opaque" or values.get("_Surface", 0):
                blockers.append("water uses transparency or a non-opaque source shader")
            if has_animated_uv(material):
                blockers.append("water has animated UV transforms")
            if values.get("_PlanarReflectionDistortion", 0):
                warnings.append("legacy serialized planar distortion has no destination control; compare current visible result")
        if "/WTD渲染图/ADDONS/" in asset_path:
            role = "shared-prop-candidate"
            blockers.append("verify stage prop or character accessory")
        if source_profile.startswith("Transparent"):
            warnings.append("transparent blend, sorting and caster review")
        if path.stem in {"局部斑驳遮片", "斑驳遮片"}:
            role = "shadow-caster"
            warnings.append("keep renderer ShadowsOnly/ShadowCaster behavior")
    elif source_profile in SKIES:
        role = "sky"
        warnings.append("review sky appearance in its scene and keep RenderSettings references")
    elif stage:
        role = "stage-specialty"
        blockers.append("unmapped source shader")
    elif path.stem in {"地板", "地面"}:
        role = "environment-candidate"
        blockers.append("verify environment use and character-scene ownership")
    else:
        role = "outside-stage"
    if role in {"stage-surface", "shadow-caster", "water", "sky", "environment-candidate"}:
        if not guid:
            blockers.append("missing .mat meta GUID")
        if parent:
            blockers.append("material variant needs inheritance-aware conversion")
    return {
        "path": asset_path,
        "guid": guid,
        "shaderGuid": shader_guid,
        "shaderFileId": shader_file_id,
        "parentGuid": parent[1].decode("ascii") if parent else "",
        "linkedVariant": False,
        "sourceProfile": source_profile,
        "sha256": digest(material),
        "metaSha256": digest(metadata),
        "role": role,
        "pilot": pilot,
        "approved": False,
        "warnings": warnings,
        "blockers": blockers,
        "references": [],
        "roleEvidence": [],
    }


def collect_references(assets, project, by_guid):
    importers = []
    implicit_skyboxes = []
    for path in assets.rglob("*"):
        lower = path.name.lower()
        if not lower.endswith(REFERENCE_SUFFIXES) or not path.is_file():
            continue
        data = path.read_bytes()
        if not data.startswith(b"%YAML") and not lower.endswith(".meta"):
            continue
        label = path.relative_to(project).as_posix()
        if lower.endswith(".unity") and DEFAULT_SKYBOX_REFERENCE.search(data):
            implicit_skyboxes.append(label)
        for guid in {guid for _, guid in REFERENCE.findall(data)}:
            if guid in by_guid:
                by_guid[guid]["references"].append(label)
        if lower.endswith(IMPORTER_SUFFIXES) and within_stage(path.relative_to(project).parts):
            remaps = re.findall(rb"second:\s*\{fileID:\s*(-?\d+),\s*guid:\s*([0-9a-f]{32})", data)
            materials = []
            for file_id, guid in remaps:
                if guid in by_guid or file_id == b"2100000":
                    materials.append({"fileId": int(file_id), "guid": guid.decode("ascii")})
            importers.append({
                "path": label,
                "materialRemaps": materials,
                "note": "Unity must check imported material subassets and implicit references",
            })
    return importers, sorted(implicit_skyboxes)


def load_role_evidence(path):
    if path is None:
        return {}
    data = json.loads(path.read_text(encoding="utf-8-sig"))
    if data.get("version") != 1 or not isinstance(data.get("materials"), list):
        raise ValueError("Expected role evidence version 1 with a materials list.")
    evidence = {}
    for item in data["materials"]:
        asset_path = item["path"]
        if asset_path in evidence:
            raise ValueError("Duplicate role evidence: " + asset_path)
        evidence[asset_path] = item
    return evidence


def apply_role_evidence(row, evidence):
    details = evidence.pop(row["path"], None)
    if details is None:
        return
    if details["guid"] != row["guid"] or not details["evidence"]:
        raise ValueError("Role evidence identifies another material: " + row["path"])
    row["roleEvidence"] = details["evidence"]
    if row["role"] == "migrated":
        return
    if details["sha256"] != row["sha256"]:
        raise ValueError("Role evidence refers to another material revision: " + row["path"])
    classification = (row["role"], details["role"])
    blocker = SCOPE_BLOCKERS.get(classification)
    if classification not in SCOPE_BLOCKERS or blocker and blocker not in row["blockers"]:
        raise ValueError("Role evidence does not match the material's current classification: " + row["path"])
    row["role"] = details["role"]
    if blocker:
        row["blockers"].remove(blocker)


def link_variant_units(rows, by_guid, selected_paths):
    linked = set()
    by_path = {row["path"]: row for row in rows}
    for path in selected_paths:
        child = by_path.get(path)
        parent = by_guid.get(child["parentGuid"].encode("ascii")) if child else None
        if (not child or not parent or child["role"] != "stage-surface" or parent["role"] != "stage-surface"
                or child["sourceProfile"] != parent["sourceProfile"] or parent["parentGuid"]):
            raise ValueError("Expected a direct, same-shader stage variant and source pair: " + path)

        child_blocker = "material variant needs inheritance-aware conversion"
        parent_blocker = "base of material variant " + path + "; migrate as a linked unit"
        if child["blockers"] != [child_blocker] or parent["blockers"] != [parent_blocker]:
            raise ValueError("The linked material pair has other blockers or variant dependencies: " + path)
        child["blockers"].remove(child_blocker)
        parent["blockers"].remove(parent_blocker)
        child["linkedVariant"] = True
        child["warnings"].append("compare inherited appearance and explicit material override after linked migration")
        linked.update((path, parent["path"]))
    return linked


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    parser.add_argument("output", type=Path, help="Output directory outside the audited project")
    parser.add_argument("--approve-pilot", action="store_true", help="Mark eligible pilot rows as approved for Unity apply")
    parser.add_argument("--approve-material", action="append", default=[], help="One exact Assets-relative .mat path")
    parser.add_argument("--approve-stage", action="append", default=[], help="One Assets-relative production stage directory")
    parser.add_argument("--approve-sky", action="store_true", help="Approve recognized production sky material assets")
    parser.add_argument("--approve-water", action="store_true", help="Approve eligible water materials for a separate visual review")
    parser.add_argument("--role-evidence", type=Path, help="Verified material role evidence for this project")
    parser.add_argument("--approve-scene-environment", action="store_true", help="Approve verified environment materials in character scenes")
    parser.add_argument("--approve-linked-variant", action="append", default=[], help="Approve one direct stage variant and its source together")
    arguments = parser.parse_args()
    project = arguments.project.resolve()
    output = arguments.output.resolve()
    assets = project / "Assets"
    if output == project or output.is_relative_to(project):
        parser.error("Output must be outside the project.")
    if not assets.is_dir():
        parser.error("Project has no Assets directory.")

    migrated_shaders = destination_guids()
    rows = [inspect_material(path, project, migrated_shaders) for path in sorted(assets.rglob("*.mat"))]
    by_guid = {}
    for row in rows:
        guid = row["guid"].encode("ascii")
        if guid and guid in by_guid:
            row["blockers"].append("duplicate material GUID")
            by_guid[guid]["blockers"].append("duplicate material GUID")
        if guid:
            by_guid[guid] = row
    for row in rows:
        parent = by_guid.get(row["parentGuid"].encode("ascii"))
        if parent is not None and row["role"] != "migrated":
            parent["blockers"].append("base of material variant " + row["path"] + "; migrate as a linked unit")
    try:
        linked_paths = link_variant_units(rows, by_guid, arguments.approve_linked_variant)
        role_evidence = load_role_evidence(arguments.role_evidence)
    except (OSError, ValueError, KeyError) as error:
        parser.error(str(error))

    importers, implicit_skyboxes = collect_references(assets, project, by_guid)
    approve = set(arguments.approve_material) | linked_paths
    stage_prefixes = tuple(value.rstrip("/") + "/" for value in arguments.approve_stage)
    unmatched_stages = set(stage_prefixes)
    for row in rows:
        row["references"].sort()
        stage_references = [ref for ref in row["references"] if within_stage(Path(ref).parts)]
        if row["role"] == "sky" and not within_stage(Path(row["path"]).parts) and not stage_references:
            row["blockers"].append("sky material outside production stages with no static production reference")
        try:
            apply_role_evidence(row, role_evidence)
        except (ValueError, KeyError) as error:
            parser.error(str(error))

        is_stage = row["role"] in {"stage-surface", "shadow-caster"}
        is_water = row["role"] == "water"
        is_sky = row["role"] == "sky"
        is_scene_environment = row["role"] in {"scene-environment", "scene-sky"}
        if (is_stage or is_water) and not row["pilot"] and not row["references"]:
            row["warnings"].append("no explicit serialized reference found; verify AssetDatabase dependencies")
        if any(not within_stage(Path(ref).parts) and ref.endswith((".unity", ".prefab")) for ref in row["references"]) and (is_stage or is_water):
            row["blockers"].append("scene or prefab also references this material outside the stage directories")
        requested = row["path"] in approve
        eligible = (is_stage or is_water or is_sky or is_scene_environment) and not row["blockers"]
        if requested:
            approve.remove(row["path"])
            if not eligible:
                parser.error("Ineligible material: " + row["path"] + " (" + ", ".join(row["blockers"]) + ")")

        batch_stage = is_stage and any(row["path"].startswith(prefix) for prefix in stage_prefixes)
        if eligible and batch_stage:
            unmatched_stages.difference_update(prefix for prefix in stage_prefixes if row["path"].startswith(prefix))
        row["approved"] = bool(eligible and (
            requested or batch_stage or arguments.approve_pilot and row["pilot"] and is_stage
            or arguments.approve_sky and is_sky or arguments.approve_water and is_water
            or arguments.approve_scene_environment and is_scene_environment
        ))
    if role_evidence:
        parser.error("Role evidence paths are missing: " + ", ".join(sorted(role_evidence)))
    if unmatched_stages:
        parser.error("No eligible stage surfaces for: " + ", ".join(sorted(unmatched_stages)))
    if approve:
        parser.error("Unknown exact material paths: " + ", ".join(sorted(approve)))

    output.mkdir(parents=True, exist_ok=True)
    plan = {
        "version": 1,
        "scanRoot": project.as_posix(),
        "summary": {
            "materialCount": len(rows),
            "approvals": sum(row["approved"] for row in rows),
            "roles": dict(collections.Counter(row["role"] for row in rows)),
        },
        "materials": rows,
        "stageImporters": importers,
        "implicitDefaultSkyboxReferences": implicit_skyboxes,
    }
    (output / "environment-materials.json").write_text(json.dumps(plan, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    with (output / "environment-materials.csv").open("w", newline="", encoding="utf-8-sig") as file:
        columns = tuple(rows[0]) if rows else ("path",)
        writer = csv.DictWriter(file, columns)
        writer.writeheader()
        writer.writerows({**row, **{key: "\n".join(row[key]) for key in ("references", "warnings", "blockers", "roleEvidence")}} for row in rows)
    print(json.dumps(plan["summary"], ensure_ascii=False))


if __name__ == "__main__":
    main()

