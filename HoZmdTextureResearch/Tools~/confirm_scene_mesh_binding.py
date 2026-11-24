#!/usr/bin/env python3
"""Supplement a read-only Unity UV report with exact serialized scene bindings.

Requires PyYAML. Reads Unity text scene YAML and candidate asset .meta files;
never opens Unity or modifies a scene, material, mesh or input report. Both direct
SkinnedMeshRenderer documents and PrefabInstance overrides with a corresponding
class-137 stripped renderer are supported. Scene parent hierarchy is traced from
GO/Transform file IDs. A stripped imported-model renderer does not serialize its
source-internal GameObject/Transform chain: that limitation remains explicit.

The new report is written only under HoShader/Tests~/HoZmdTextureResearch/
LocalReports. Filename similarity is never binding evidence.
"""

from __future__ import annotations

import argparse
import copy
import hashlib
import json
import re
from datetime import datetime
from pathlib import Path

import yaml


PACKAGE = Path(__file__).resolve().parent.parent
PRIVATE_REPORTS = PACKAGE.parent / "Tests~" / "HoZmdTextureResearch" / "LocalReports"
DEFAULT_MESH = "S_actor_endminf_cloth_01_lod0"
DEFAULT_MATERIAL = "M_actor_endminf_cloth_01_ZMD"
DEFAULT_SCENE = "Assets/EndfieldPreview/EndministratorPreview.unity"
HEADER = re.compile(r"^--- !u!(\d+) &(-?\d+)( stripped)?\s*$", re.M)


class UniqueLoader(yaml.SafeLoader):
    pass


def unique_mapping(loader: UniqueLoader, node, deep=False):
    result = {}
    for key_node, value_node in node.value:
        key = loader.construct_object(key_node, deep=deep)
        if key in result:
            raise ValueError(f"Duplicate YAML key: {key}")
        result[key] = loader.construct_object(value_node, deep=deep)
    return result


UniqueLoader.add_constructor(yaml.resolver.BaseResolver.DEFAULT_MAPPING_TAG, unique_mapping)


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def read_json(path: Path) -> dict:
    return json.loads(path.read_text(encoding="utf-8-sig"))


def reference(value: dict | None) -> tuple[str, int]:
    value = value or {}
    return str(value.get("guid", "")).lower(), int(value.get("fileID", 0))


def documents(scene_text: str) -> dict[int, dict]:
    matches = list(HEADER.finditer(scene_text))
    result = {}
    for i, match in enumerate(matches):
        class_id, file_id = int(match.group(1)), int(match.group(2))
        if class_id not in (1, 4, 137, 224, 1001):
            continue
        body = scene_text[match.end():matches[i + 1].start() if i + 1 < len(matches) else len(scene_text)]
        parsed = yaml.load(body, Loader=UniqueLoader)
        if not isinstance(parsed, dict) or len(parsed) != 1:
            raise ValueError(f"Invalid Unity document {file_id}")
        if file_id in result:
            raise ValueError(f"Duplicate Unity file ID: {file_id}")
        result[file_id] = {"classId": class_id, "fileId": file_id, "stripped": bool(match.group(3)),
                           "type": next(iter(parsed)), "data": next(iter(parsed.values())) or {}}
    return result


def asset_identity(project: Path, asset_path: str, expected_guid: str, local_file_id: int) -> dict:
    path = (project / asset_path).resolve()
    if (project / "Assets").resolve() not in path.parents:
        raise ValueError(f"Asset is outside project Assets: {path}")
    meta = path.with_name(path.name + ".meta")
    match = re.search(r"^guid:\s*([0-9a-fA-F]{32})\s*$", meta.read_text(encoding="utf-8-sig"), re.M)
    if not match or match.group(1).lower() != expected_guid.lower():
        raise ValueError(f"Asset GUID mismatch: {path}")
    # The native mesh/material YAML header proves that the referenced local ID exists.
    with path.open("r", encoding="utf-8-sig") as stream:
        prefix = stream.read(1024)
    if not re.search(r"^--- !u!\d+ &" + str(local_file_id) + r"(?:\s|$)", prefix, re.M):
        raise ValueError(f"Asset does not contain the expected native local file ID {local_file_id}: {path}")
    return {"assetPath": asset_path, "guid": expected_guid.lower(), "localFileId": local_file_id,
            "assetSha256": sha(path), "metaSha256": sha(meta)}


def trace_hierarchy(docs: dict[int, dict], transform_id: int) -> dict:
    nodes, seen = [], set()
    while transform_id:
        if transform_id in seen:
            raise ValueError("Scene Transform parent cycle")
        seen.add(transform_id)
        transform = docs.get(transform_id)
        if not transform or transform["classId"] not in (4, 224):
            raise ValueError(f"Scene parent Transform is not present: {transform_id}")
        data = transform["data"]
        if transform["stripped"] or "m_GameObject" not in data:
            raise ValueError(f"Scene parent Transform is stripped; cannot prove the external hierarchy: {transform_id}")
        go_id = reference(data["m_GameObject"])[1]
        go = docs.get(go_id)
        if not go or go["classId"] != 1 or go["stripped"] or "m_Name" not in go["data"]:
            raise ValueError(f"Scene hierarchy GameObject is unavailable: {go_id}")
        components = [reference(x.get("component"))[1] for x in go["data"].get("m_Component") or []]
        if transform_id not in components:
            raise ValueError(f"GO/Transform component relationship is inconsistent: {go_id}/{transform_id}")
        nodes.append({"transformFileId": transform_id, "gameObjectFileId": go_id,
                      "name": str(go["data"]["m_Name"]), "activeSelf": bool(go["data"].get("m_IsActive", 1))})
        transform_id = reference(data.get("m_Father"))[1]
    nodes.reverse()
    return {"nodes": nodes, "path": "/".join(x["name"] for x in nodes), "status": "confirmed-scene-transform-chain"}


def modified_references(modifications: list[dict], target: tuple[str, int]) -> dict[str, tuple[str, int]]:
    values = {}
    for entry in modifications:
        if reference(entry.get("target")) != target:
            continue
        path = str(entry.get("propertyPath", ""))
        if path != "m_Mesh" and not re.fullmatch(r"m_Materials\.Array\.data\[\d+\]", path):
            continue
        value = reference(entry.get("objectReference"))
        if path in values and values[path] != value:
            raise ValueError(f"Conflicting overrides for target {target}, property {path}")
        values[path] = value
    return values


def find_scene_bindings(docs: dict[int, dict], mesh_ref: tuple[str, int], material_ref: tuple[str, int],
                        scene_path: str, mesh: dict, material: dict) -> list[dict]:
    found = []
    for renderer_id, renderer in docs.items():
        if renderer["classId"] != 137:
            continue
        data = renderer["data"]
        if not renderer["stripped"]:
            if reference(data.get("m_Mesh")) != mesh_ref:
                continue
            materials = data.get("m_Materials") or []
            matched_slots = [i for i, m in enumerate(materials) if reference(m) == material_ref]
            if not matched_slots:
                continue
            go_id = reference(data.get("m_GameObject"))[1]
            go = docs.get(go_id)
            if not go or go["classId"] != 1:
                raise ValueError("Direct scene renderer has no GameObject")
            component_ids = [reference(x.get("component"))[1] for x in go["data"].get("m_Component") or []]
            if renderer_id not in component_ids:
                raise ValueError("Direct renderer is absent from its GameObject component list")
            transforms = [c for c in component_ids if docs.get(c, {}).get("classId") in (4, 224)]
            if len(transforms) != 1:
                raise ValueError("Direct renderer GameObject does not have exactly one Transform")
            hierarchy = trace_hierarchy(docs, transforms[0])
            evidence = {"bindingKind": "direct-scene-renderer-yaml", "sceneRendererFileId": renderer_id,
                        "hierarchy": hierarchy, "hierarchyUnavailable": False,
                        "sourceInternalHierarchyStatus": "complete-in-scene-yaml"}
            hierarchy_path = hierarchy["path"]
        else:
            instance_id = reference(data.get("m_PrefabInstance"))[1]
            instance = docs.get(instance_id)
            if not instance or instance["classId"] != 1001:
                continue
            target = reference(data.get("m_CorrespondingSourceObject"))
            source_prefab = reference(instance["data"].get("m_SourcePrefab"))
            if not target[0] or target[0] != source_prefab[0]:
                raise ValueError("Stripped renderer source does not match its PrefabInstance source GUID")
            modification = instance["data"].get("m_Modification") or {}
            overrides = modified_references(modification.get("m_Modifications") or [], target)
            if overrides.get("m_Mesh") != mesh_ref:
                continue
            matched_slots = [int(re.search(r"\[(\d+)\]", key).group(1)) for key, value in overrides.items()
                             if key.startswith("m_Materials.") and value == material_ref]
            if not matched_slots:
                continue
            removed = modification.get("m_RemovedComponents") or []
            if any(reference(x) == target for x in removed):
                raise ValueError("Matched renderer was removed by the prefab instance")
            parent = reference(modification.get("m_TransformParent"))[1]
            hierarchy = trace_hierarchy(docs, parent)
            # No scene m_GameObject exists on an imported-model stripped component.
            # Identity remains exact; do not invent source node names to fill the gap.
            hierarchy_path = hierarchy["path"]
            evidence = {"bindingKind": "prefab-instance-overrides-plus-class137-stripped-renderer", "sceneRendererFileId": renderer_id,
                        "prefabInstanceFileId": instance_id, "sourceRendererGuid": target[0], "sourceRendererFileId": target[1],
                        "hierarchy": hierarchy,
                        "hierarchyUnavailable": True,
                        "sourceInternalHierarchyStatus": "unavailable-in-stripped-imported-model-scene-yaml",
                        "sourceInternalHierarchyNote": "The exact class-137 stripped renderer and both binding overrides are verified. The scene omits that renderer's source GameObject/Transform chain; only its scene instance parent hierarchy is serialized and proven."}
        found.append({"prefabPath": "", "scenePath": scene_path, "sourceType": "serialized-scene-yaml",
                      "hierarchyPath": hierarchy_path, "rendererType": "SkinnedMeshRenderer",
                      "hierarchyPathScope": "external-scene-parent-only" if renderer["stripped"] else "complete-scene-object-path",
                      "sceneParentHierarchy": hierarchy,
                      "meshName": mesh["meshName"], "meshAssetPath": mesh["meshAssetPath"],
                      "meshGuid": mesh_ref[0], "meshLocalFileId": mesh_ref[1],
                      "materialSlots": [{"slot": slot, "materialName": material["materialName"],
                                         "materialAssetPath": material["materialAssetPath"], "materialGuid": material_ref[0],
                                         "materialLocalFileId": material_ref[1]} for slot in sorted(matched_slots)],
                      "sceneYamlEvidence": evidence})
    return found


def self_test() -> None:
    values = modified_references([{"target": {"guid": "a", "fileID": 7}, "propertyPath": "m_Mesh",
                                   "objectReference": {"guid": "b", "fileID": 43}}], ("a", 7))
    assert values["m_Mesh"] == ("b", 43)
    assert not modified_references([{"target": {"guid": "a", "fileID": 8}, "propertyPath": "m_Mesh",
                                     "objectReference": {"guid": "b", "fileID": 43}}], ("a", 7))
    try:
        yaml.load("x: 1\nx: 2", Loader=UniqueLoader)
    except ValueError:
        pass
    else:
        raise AssertionError("Ambiguous YAML keys were accepted")
    print(json.dumps({"selfTest": "PASS", "checks": ["exact override target", "different target rejected", "duplicate YAML key rejected"]}))


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bindings", type=Path)
    parser.add_argument("--scene", default=DEFAULT_SCENE, help="scene path relative to report projectRoot")
    parser.add_argument("--mesh", default=DEFAULT_MESH)
    parser.add_argument("--material", default=DEFAULT_MATERIAL)
    parser.add_argument("--output", type=Path, help="new JSON beneath Tests~/HoZmdTextureResearch/LocalReports")
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()
    if args.self_test:
        self_test()
        return 0
    if not args.bindings or not args.output:
        parser.error("--bindings and --output are required")
    original_path, output = args.bindings.resolve(), args.output.resolve()
    if PRIVATE_REPORTS.resolve() not in output.parents or output.exists():
        raise ValueError("Choose a new output JSON beneath Tests~/HoZmdTextureResearch/LocalReports; never overwrite evidence.")
    original = read_json(original_path)
    if original.get("schema") != "hozmd-reference-uv-export-v1":
        raise ValueError("Unsupported input report schema")
    result = copy.deepcopy(original)
    candidates = [m for m in result.get("meshes") or [] if m.get("meshName") == args.mesh]
    if len(candidates) != 1:
        raise ValueError("Expected exactly one named candidate mesh in the input report")
    mesh = candidates[0]
    materials = [m for m in mesh.get("materials") or [] if m.get("materialName") == args.material]
    if len(materials) != 1:
        raise ValueError("Expected exactly one named candidate material; its GUID/asset header will be checked")
    material = materials[0]
    project = Path(original["projectRoot"]).resolve()
    scene = (project / args.scene).resolve()
    if (project / "Assets").resolve() not in scene.parents:
        raise ValueError("Scene escapes project Assets")
    watched = [original_path, scene, project / mesh["meshAssetPath"], project / material["materialAssetPath"]]
    hashes_before = {p: sha(p) for p in watched}
    mesh_identity = asset_identity(project, mesh["meshAssetPath"], mesh["meshGuid"], int(mesh["meshLocalFileId"]))
    material_identity = asset_identity(project, material["materialAssetPath"], material["materialGuid"], int(material["materialLocalFileId"]))
    if material_identity["assetSha256"].lower() != material["sourceFileSha256"].lower():
        raise ValueError("Candidate material changed after the Unity export")
    docs = documents(scene.read_text(encoding="utf-8-sig"))
    scene_asset_path = scene.relative_to(project).as_posix()
    renderers = find_scene_bindings(docs, (mesh["meshGuid"].lower(), int(mesh["meshLocalFileId"])),
                                   (material["materialGuid"].lower(), int(material["materialLocalFileId"])),
                                   scene_asset_path, mesh, material)
    if not renderers:
        raise ValueError("No exact scene SkinnedMeshRenderer binding to both candidate mesh and material was proven")
    mesh["association"] = {"status": "confirmed-exact-mesh-asset-id",
                           "explanation": "Exact serialized scene mesh GUID/local file ID and material GUID/local ID/slot verified; see sceneBindingSupplement. Source-internal hierarchy may be unavailable on stripped imported-model nodes and is never inferred from names.",
                           "renderers": renderers}
    material.setdefault("bindingEvidence", []).append("Serialized scene association verified by confirm_scene_mesh_binding.py; scene SHA256 " + hashes_before[scene])
    provenance = {"schema": "hozmd-scene-binding-supplement-v1", "createdAt": datetime.now().astimezone().isoformat(),
                  "originalReport": str(original_path), "originalReportSha256": hashes_before[original_path],
                  "sceneAssetPath": scene_asset_path, "sceneAbsolutePath": str(scene), "sceneSha256": hashes_before[scene],
                  "meshIdentity": mesh_identity, "materialIdentity": material_identity,
                  "rendererMatches": len(renderers), "candidateNamesAreOnlySelectors": True,
                  "bindingProof": "Scene class-137 renderer (direct or stripped) plus exact mesh/material GUID+fileID and serialized material slot; GO/Transform external scene hierarchy is traced by file IDs.",
                  "tool": {"name": "confirm_scene_mesh_binding.py", "scriptSha256": sha(Path(__file__)), "pyyaml": yaml.__version__},
                  "sourceFilesUnchanged": True}
    result["sceneBindingSupplement"] = provenance
    result["sourceExportStatusBeforeSupplement"] = original.get("status")
    result["status"] = "PASS" if all(m.get("association", {}).get("status") == "confirmed-exact-mesh-asset-id" and m.get("uv0Status") == "complete" for m in result["meshes"]) else "PARTIAL"
    for path, digest in hashes_before.items():
        if sha(path) != digest:
            raise RuntimeError(f"Source changed while confirming scene binding: {path}")
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"status": result["status"], "output": str(output), "sha256": sha(output),
                      "sceneSha256": hashes_before[scene], "rendererMatches": len(renderers),
                      "hierarchyStatus": [r["sceneYamlEvidence"]["sourceInternalHierarchyStatus"] for r in renderers]}, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
