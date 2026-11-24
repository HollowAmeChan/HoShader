"""Read saved Unity YAML only; never import/load/save a Unity asset or invoke GPU."""
from __future__ import annotations

import hashlib
import json
import re
from pathlib import Path

import yaml


REPO = Path(__file__).resolve().parents[2]
PROJECT = REPO / "Tests~/ZMD_viewer/UnityProject"
OUTPUT = PROJECT / "TestResults/AkekuriFurNative/NativeOutline/saved-deployment-source-audit.json"


def proof(path: Path) -> dict:
    raw = path.read_bytes()
    return {"path": str(path), "bytes": len(raw), "sha256": hashlib.sha256(raw).hexdigest()}


def docs(path: Path) -> dict[int, dict]:
    result = {}
    text = path.read_text(encoding="utf-8-sig")
    for match in re.finditer(r"^--- !u!(\d+) &(-?\d+)( stripped)?\n(.*?)(?=^--- |\Z)", text, re.M | re.S):
        parsed = yaml.safe_load(match[4])
        result[int(match[2])] = {"type": int(match[1]), "stripped": bool(match[3]), "data": next(iter(parsed.values()))}
    assert result, path
    return result


def single(path: Path) -> dict:
    data = docs(path)
    assert len(data) == 1, path
    return next(iter(data.values()))["data"]


def guid(path: Path) -> str:
    return re.search(r"^guid: ([0-9a-f]{32})$", Path(str(path) + ".meta").read_text(), re.M)[1]


def run() -> dict:
    scene_path = PROJECT / "Assets/EndfieldPreview/EndministratorPreview.unity"
    scene = docs(scene_path)
    gpu_path = OUTPUT.parent / "scene-deployment-gpu.json"
    gpu = json.loads(gpu_path.read_text(encoding="utf-8-sig"))
    assert gpu["passed"] and gpu["saved"]
    assert proof(scene_path)["sha256"] == gpu["sceneAfter"]

    overlays = [(key, value["data"]) for key, value in scene.items()
                if value["data"].get("m_EditorClassIdentifier", "").endswith(".EndfieldCharacterOverlay")
                and "Akekuri capture2 031607" in (value["data"].get("lateHairEvidence") or "")]
    assert len(overlays) == 1
    overlay_id, overlay = overlays[0]
    hair_id, slot, renderer_index = (overlay["lateHairRenderer"]["fileID"], overlay["lateHairMaterialSlot"], overlay["lateHairRendererIndex"])
    assert overlay["m_Enabled"] == overlay["visualEnabled"] == 1
    assert overlay["publishEarlyPreDepth"] == 0 and overlay["earlyPreDepthEvidence"]
    assert slot == 1 and renderer_index == 3
    hair = scene[hair_id]
    assert hair["type"] == 137 and hair["stripped"]
    source = hair["data"]["m_CorrespondingSourceObject"]
    prefab_path = PROJECT / "Assets/EndfieldLocal/Akekuri/AkekuriFormal.prefab"
    assert source["guid"] == guid(prefab_path)
    prefab = docs(prefab_path)
    source_hair_id = source["fileID"]
    source_hair = prefab[source_hair_id]["data"]
    assert source_hair["m_Enabled"] == 1
    source_hair_go_id = source_hair["m_GameObject"]["fileID"]
    source_hair_go = prefab[source_hair_go_id]["data"]
    instance = scene[hair["data"]["m_PrefabInstance"]["fileID"]]["data"]
    assert instance["m_SourcePrefab"]["guid"] == source["guid"]
    modifications = instance["m_Modification"]["m_Modifications"]

    def effective(source_id: int, property_path: str, fallback):
        overrides = [item for item in modifications if item["target"].get("guid") == source["guid"]
                     and item["target"]["fileID"] == source_id and item["propertyPath"] == property_path]
        assert len(overrides) <= 1, (source_id, property_path)
        return overrides[0]["value"] if overrides else fallback

    hair_layer = int(effective(source_hair_go_id, "m_Layer", source_hair_go["m_Layer"]))
    assert hair_layer == 10
    assert int(effective(source_hair_go_id, "m_IsActive", source_hair_go["m_IsActive"])) == 1
    # These source material slots are inherited; reject an unaccounted scene material override.
    assert not any(item["target"]["fileID"] == source_hair_id and item["propertyPath"].startswith("m_Materials") for item in modifications)
    materials = source_hair["m_Materials"]
    assert len(materials) == 2
    material_path = PROJECT / "Assets/EndfieldLocal/Akekuri/Materials/M_actor_karin_hairt_01.mat"
    assert materials[slot]["guid"] == guid(material_path)
    material = single(material_path)
    floats = {name: value for pair in material["m_SavedProperties"]["m_Floats"] for name, value in pair.items()}
    colors = {name: value for pair in material["m_SavedProperties"]["m_Colors"] for name, value in pair.items()}
    assert floats["_OutlineNative"] == floats["_LateHairOutlineNativeAlpha"] == 1
    assert floats["_OutlineTintEnable"] == 0
    assert all(value == 0 for value in colors["_OutlineTintColor"].values())
    disabled = {name.upper() for name in material["disabledShaderPasses"]}
    assert {"CHARACTEROUTLINE", "SRPDEFAULTUNLIT"} <= disabled
    assert "ENDFIELDLATEHAIROUTLINE" not in disabled and "FORWARDLIT" not in disabled
    shader_path = REPO / "ZMD_URP/Runtime/Shaders/EndfieldCharacter.shader"
    assert material["m_Shader"]["guid"] == guid(shader_path)
    assert 'Name "EndfieldLateHairOutline"' in shader_path.read_text(encoding="utf-8-sig")
    mesh_path = PROJECT / "Assets/EndfieldLocal/Akekuri/Meshes/S_actor_karin_hair_01_lod0.asset"
    assert source_hair["m_Mesh"]["guid"] == guid(mesh_path)
    mesh_header = mesh_path.read_text(encoding="utf-8-sig").split("  m_Shapes:", 1)[0]
    assert len(re.findall(r"^  - serializedVersion:", mesh_header, re.M)) == 1
    assert re.search(r"^    indexCount: 41901$", mesh_header, re.M)

    camera_go_id = overlay["m_GameObject"]["fileID"]
    camera_rows = [(key, value["data"]) for key, value in scene.items() if value["type"] == 20
                   and value["data"].get("m_GameObject", {}).get("fileID") == camera_go_id]
    camera_data_rows = [(key, value["data"]) for key, value in scene.items()
                        if value["data"].get("m_GameObject", {}).get("fileID") == camera_go_id
                        and "m_RendererIndex" in value["data"]]
    assert len(camera_rows) == len(camera_data_rows) == 1
    camera_id, camera = camera_rows[0]
    camera_data_id, camera_data = camera_data_rows[0]
    assert scene[camera_go_id]["data"]["m_IsActive"] == camera["m_Enabled"] == 1
    assert camera_data["m_RendererIndex"] == renderer_index
    layer_bit = 1 << hair_layer
    assert camera["m_CullingMask"]["m_Bits"] & layer_bit

    tags_path = PROJECT / "ProjectSettings/TagManager.asset"
    assert single(tags_path)["layers"][hair_layer] == "Endfield Akekuri Late Hair"
    graphics_path, quality_path = (PROJECT / "ProjectSettings/GraphicsSettings.asset", PROJECT / "ProjectSettings/QualitySettings.asset")
    graphics, quality = single(graphics_path), single(quality_path)
    quality_index = quality["m_CurrentQuality"]
    quality_pipeline = quality["m_QualitySettings"][quality_index]["customRenderPipeline"]
    effective_pipeline = quality_pipeline if quality_pipeline["fileID"] != 0 else graphics["m_CustomRenderPipeline"]
    pipeline_path = PROJECT / "Assets/EndfieldPreview/PreviewURP.asset"
    assert effective_pipeline["guid"] == guid(pipeline_path)
    pipeline = single(pipeline_path)
    ordered_path = PROJECT / "Assets/EndfieldPreview/Viewer/AkekuriRenderer.asset"
    assert pipeline["m_RendererDataList"][renderer_index]["guid"] == guid(ordered_path)
    assert sum(item.get("guid") == guid(ordered_path) for item in pipeline["m_RendererDataList"]) == 1
    ordered_docs = docs(ordered_path)
    ordered = ordered_docs[11400000]["data"]
    masks = {name: ordered[name]["m_Bits"] for name in ("m_PrepassLayerMask", "m_OpaqueLayerMask", "m_TransparentLayerMask")}
    assert masks["m_PrepassLayerMask"] & layer_bit and masks["m_OpaqueLayerMask"] & layer_bit
    assert masks["m_TransparentLayerMask"] & layer_bit == 0
    features = [ordered_docs[item["fileID"]]["data"] for item in ordered["m_RendererFeatures"]]
    overlay_features = [item for item in features if item.get("m_EditorClassIdentifier", "").endswith(".EndfieldCharacterOverlayRendererFeature")]
    assert len(overlay_features) == 1 and overlay_features[0]["m_Active"] == 1

    inputs = [scene_path, prefab_path, material_path, tags_path, graphics_path, quality_path, pipeline_path, ordered_path, shader_path, gpu_path]
    return {"schema": "endfield-akekuri-outline-saved-deployment-source-v1", "passed": True,
            "scope": "Offline saved YAML and exact GUID-chain persistence before root-owned reopen GPU verification; no Unity deserialization, rendering, pixel parity or pass-execution claim.",
            "sceneSHA256": proof(scene_path)["sha256"], "matchesSavedDeploymentGPUSceneAfter": True,
            "overlay": {"fileID": overlay_id, "enabled": True, "visualEnabled": True, "publishEarlyPreDepth": False,
                        "lateHairRenderer": hair_id, "lateHairMaterialSlot": slot, "lateHairRendererIndex": renderer_index, "bothEvidencePersisted": True},
            "hair": {"sourcePrefab": str(prefab_path), "sourceRendererFileID": source_hair_id,
                     "sourceGameObjectFileID": source_hair_go_id, "layer": hair_layer, "enabled": True, "gameObjectActive": True,
                     "meshSubmeshes": 1, "meshIndexCount": 41901, "materialSlots": 2, "slot1GUID": materials[slot]["guid"]},
            "material": {"path": str(material_path), "native": 1, "nativeAlpha": 1, "tintEnable": 0,
                         "lateOutlinePassNotDisabled": True, "forwardPassNotDisabled": True, "ordinaryOutlineDisabled": True,
                         "disabledPasses": sorted(disabled), "renderQueue": material["m_CustomRenderQueue"]},
            "camera": {"fileID": camera_id, "additionalDataFileID": camera_data_id, "gameObjectFileID": camera_go_id,
                       "enabled": True, "rendererIndex": renderer_index, "cullingMask": camera["m_CullingMask"]["m_Bits"], "includesHairLayer": True},
            "pipeline": {"currentQuality": quality_index, "path": str(pipeline_path), "rendererList": pipeline["m_RendererDataList"],
                         "orderedRendererIndex": renderer_index, "orderedRendererPath": str(ordered_path),
                         "orderedMasks": masks, "transparentExcludesHair": True, "prepassAndOpaqueRetainHair": True, "overlayFeatureActive": True},
            "inputs": [proof(path) for path in inputs]}


if __name__ == "__main__":
    report = run()
    OUTPUT.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"passed": report["passed"], "sceneSHA256": report["sceneSHA256"], "report": str(OUTPUT)}, ensure_ascii=False))
