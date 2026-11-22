"""Stage the audited Yvonne source set into the ignored Unity project.

The unpack workspace is the source of truth. This command copies the model,
all exported texture payloads, and an explicit small motion set. It never
copies from the older ``YF`` export and refuses to overwrite differing local
files, so reruns are safe while Unity is closed.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import shutil
from pathlib import Path


DEFAULT_MOTIONS = (
    "A_actor_yvonne_ui_overview_start_01",
    "A_actor_yvonne_ui_overview_start_loop",
    "A_actor_yvonne_ui_relax_loop",
    "A_actor_yvonne_ui_relax_sp_01",
    "A_actor_yvonne_ui_relax_sp_02",
    "A_actor_yvonne_ui_overview_to_equip",
    "A_actor_yvonne_ui_overview_to_equip_loop",
    "A_actor_yvonne_ui_equip_to_overview",
    "A_actor_yvonne_ui_overview_to_skill",
    "A_actor_yvonne_ui_overview_to_skill_loop",
    "A_actor_yvonne_ui_skill_to_overview",
    "A_actor_yvonne_ui_overview_to_weapon",
    "A_actor_yvonne_ui_overview_to_weapon_loop",
    "A_actor_yvonne_ui_weapon_to_overview",
    "A_actor_yvonne_gacha",
    "A_actor_yvonne_uiteam_idle_01",
    "A_actor_yvonne_uiteam_idle_02",
    "A_actor_yvonne_uiteam_idle_03",
    "A_actor_yvonne_uiteam_idle_04",
)


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def read_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--workspace", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--motion", action="append", dest="motions")
    parser.add_argument("--materials-only", action="store_true",
                        help="Stage source material inputs in an existing actor directory.")
    parser.add_argument("--original-textures", type=Path,
                        help="Directory containing the verified payload and resource settings manifests.")
    parser.add_argument("--material-headers", type=Path,
                        help="Same-build header probe report, used to restore serialized material keywords.")
    args = parser.parse_args()

    repo = Path(__file__).resolve().parents[2]
    allowed = (repo / "Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal").resolve()
    output = args.output.resolve()
    if output == allowed or not output.is_relative_to(allowed):
        parser.error("Output must be an actor subdirectory in the ignored Unity project.")
    for ancestor in (args.output, *args.output.parents):
        is_junction = getattr(ancestor, "is_junction", lambda: False)()
        if ancestor.exists() and (ancestor.is_symlink() or is_junction):
            parser.error("Refusing a symlink/junction output ancestor.")

    workspace = args.workspace.resolve()
    model_dir = workspace / "assets/model"
    motion_dir = workspace / "assets/animations"
    model_report_path = model_dir / "model_export_report.json"
    animation_report_path = workspace / "reports/animation_export.json"
    workspace_manifest_path = workspace / "workspace.json"
    required_files = [model_report_path, workspace_manifest_path]
    if not args.materials_only:
        required_files.append(animation_report_path)
    if args.material_headers and not args.original_textures:
        parser.error("--material-headers requires --original-textures.")
    for required in required_files:
        if not required.is_file():
            raise FileNotFoundError(required)

    model_report = read_json(model_report_path)
    animation_report = {} if args.materials_only else read_json(animation_report_path)
    workspace_manifest = read_json(workspace_manifest_path)
    if model_report.get("matching_root_count") != 1 or model_report.get("viable_root_count") != 1:
        raise ValueError("Yvonne model export does not have one verified root.")
    character = workspace_manifest.get("character", {})
    expected_identity = {
        "id": "yvonne",
        "build_id": "20260711_22ed0593",
        "model_root_name": "chr_0017_yvonne_uimodel",
        "model_path_id": 9040000568069456470,
    }
    if any(character.get(key) != value for key, value in expected_identity.items()):
        raise ValueError("Yvonne workspace identity does not match the audited build and model root.")
    if model_report.get("root_name") != expected_identity["model_root_name"]:
        raise ValueError("Yvonne model report root name differs from the workspace contract.")
    if model_report.get("requested_path_id") != expected_identity["model_path_id"]:
        raise ValueError("Yvonne model report PathID differs from the workspace contract.")
    if animation_report.get("failed_clip_count"):
        raise ValueError("Yvonne animation export contains failed clips.")
    if animation_report.get("exported_clip_count") != animation_report.get("selected_clip_count"):
        raise ValueError("Yvonne animation export is incomplete.")

    staged = []

    def copy_file(source: Path, relative: str) -> None:
        target = output / relative
        if not target.resolve().is_relative_to(output):
            raise ValueError("Staged relative path escaped actor root")
        source_hash = sha256(source)
        if target.exists():
            if sha256(target) != source_hash:
                raise FileExistsError(f"Differing existing asset is preserved: {target}")
        else:
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(source, target)
        staged.append({"source": str(source), "asset": relative, "sha256": source_hash, "bytes": source.stat().st_size})

    # Keep the model export provenance and every exported texture in one actor root.
    # The report points at the source bundle; the generated FBX is the actual model payload.
    if not args.materials_only:
        fbx_candidates = sorted(model_dir.glob("*.fbx"))
        if len(fbx_candidates) != 1:
            raise ValueError(f"Expected one Yvonne FBX, found {len(fbx_candidates)}")
        copy_file(fbx_candidates[0], "model.fbx")
    for name in ("model_export_report.json", "materials.json", "material_properties.json",
                 "materialized_flow_report.json", "avatar_retarget.json"):
        source = model_dir / name
        if source.is_file():
            copy_file(source, name)
    for image in sorted(model_dir.glob("*.png")):
        copy_file(image, "Textures/" + image.name)

    selected = [] if args.materials_only else list(args.motions or DEFAULT_MOTIONS)
    exports = {entry["m_Name"]: entry for entry in animation_report.get("exports", [])}
    motion_entries = []
    for name in selected:
        entry = exports.get(name)
        if entry is None:
            raise ValueError(f"Missing audited Yvonne motion: {name}")
        if entry.get("unknown_paths"):
            raise ValueError(f"Motion has unresolved paths: {name}")
        source = Path(entry["output"])
        if not source.is_file():
            # Reports are portable only inside the same unpack workspace. Resolve by basename
            # when a report was moved without changing its audited clip identity.
            candidates = list(motion_dir.glob(name + "_*.anim"))
            if len(candidates) != 1:
                raise FileNotFoundError(source)
            source = candidates[0]
        relative = "RawMotions/" + source.name
        copy_file(source, relative)
        motion_entries.append({"name": name, "asset": relative, "pathId": str(entry["m_PathID"]),
                               "sourceAssetFile": entry["source_asset_file"],
                               "sourceBundle": entry["source_bundle"],
                               "sha256": sha256(source), "bytes": source.stat().st_size})

    def write_json(relative: str, value) -> None:
        target = output / relative
        content = (json.dumps(value, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
        if target.exists() and read_json(target) != value:
            raise FileExistsError(f"Differing existing sidecar is preserved: {target}")
        if target.exists():
            return
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(content)

    renderer_records = model_report.get("selected", {}).get("renderers") or []
    if len(renderer_records) != 12:
        raise ValueError(f"Expected 12 source Yvonne renderers, found {len(renderer_records)}")
    renderer_slots = []
    for renderer in renderer_records:
        path = renderer.get("path", "")
        prefix = expected_identity["model_root_name"] + "/"
        if renderer.get("type") != "SkinnedMeshRenderer" or not path.startswith(prefix):
            raise ValueError(f"Renderer is outside the audited Yvonne skinned root: {path}")
        materials = renderer.get("materials") or []
        material_names = [material.get("target_name") for material in materials]
        if not material_names or any(not name for name in material_names):
            raise ValueError(f"Renderer has an unresolved source material slot: {path}")
        if any(not material.get("resolved") for material in materials):
            raise ValueError(f"Renderer has an unresolved source material pointer: {path}")
        renderer_slots.append({
            "name": path.rsplit("/", 1)[-1],
            "path": path,
            "enabled": True,
            "activeSelf": True,
            "materials": material_names,
        })

    names = [renderer["name"] for renderer in renderer_slots]
    if len(set(names)) != len(names):
        raise ValueError("Yvonne renderer names are not unique in the source model report.")
    slot_count = sum(len(renderer["materials"]) for renderer in renderer_slots)
    if slot_count != 14:
        raise ValueError(f"Expected 14 source material slots, found {slot_count}")
    expected_multi_slot_renderers = {
        "S_actor_yvonne_eyeshadow_01_lod0": [
            "M_eyewhiteshadow_common_01", "M_eyeshadow_common_02"],
        "S_actor_yvonne_hair_01_lod0": [
            "M_actor_yvonne_hair_01", "M_actor_yvonne_hairt_01"],
    }
    actual_multi_slot_renderers = {
        renderer["name"]: renderer["materials"]
        for renderer in renderer_slots if len(renderer["materials"]) > 1
    }
    if actual_multi_slot_renderers != expected_multi_slot_renderers:
        raise ValueError("Yvonne multi-slot renderer names or material order differ from the audited source contract.")

    write_json("renderer-material-slots.json", {
        "schema": "endfield-yvonne-renderer-material-slots-v1",
        "characterId": "chr_0017_yvonne",
        "sourceBuild": character["build_id"],
        "rootName": model_report["root_name"],
        "rootPathId": str(model_report["requested_path_id"]),
        "sourceReport": str(model_report_path),
        "sourceReportSha256": sha256(model_report_path),
        "rendererCount": len(renderer_slots),
        "slotCount": slot_count,
        "renderers": renderer_slots,
        "scope": "Renderer names and ordered material slots are copied from the current build model export report. enabled and activeSelf are true for the selected display model. The body preview disables the source VFX renderer separately.",
    })
    if args.original_textures:
        raw = args.original_textures.resolve()
        payloads = read_json(raw / "unity_texture_payloads.json")
        settings = read_json(raw / "unity_resource_settings.json")
        if (payloads["sourceBuild"] != character["build_id"]
                or settings["sourceBuild"] != character["build_id"]
                or payloads["failures"] != 0
                or payloads["exported"] != len(payloads["textures"])):
            raise ValueError("Original texture set does not match the build or contains incomplete payloads.")
        if args.material_headers:
            headers = read_json(args.material_headers)
            if headers.get("schema") != "endfield-texture-material-headers-v1":
                raise ValueError("Unexpected material header report schema.")
            materials = {item["name"]: item for item in read_json(model_dir / "material_properties.json")["materials"]}
            for state in settings["materials"]:
                source = materials[state["name"]]
                matches = [header for header in headers["objects"]
                           if header.get("type") == "Material" and header.get("name") == state["name"]
                           and header.get("cab") == source["source_asset_file"]
                           and header.get("path_id") == source["path_id"]]
                if len(matches) != 1 or matches[0]["custom_render_queue"] != state["renderQueue"]:
                    raise ValueError(f"Source header identity or queue mismatch: {state['name']}")
                state["valid_keywords"] = matches[0]["valid_keywords"]
        for payload in payloads["textures"]:
            relative = Path(payload["relativePath"])
            source = (raw / relative).resolve()
            if not source.is_relative_to(raw / "RawTextures") or sha256(source).lower() != payload["sha256"].lower():
                raise ValueError(f"Original texture payload failed verification: {relative}")
            copy_file(source, "OriginalTextures/" + relative.as_posix())
        copy_file(raw / "unity_texture_payloads.json", "OriginalTextures/unity_texture_payloads.json")
        write_json("OriginalTextures/unity_resource_settings.json", settings)
    if args.materials_only:
        print(json.dumps({"actor": "chr_0017_yvonne", "stagedFiles": len(staged),
                          "rendererSlots": slot_count, "output": str(output)}, ensure_ascii=False))
        return
    write_json("source-hierarchy.json", {
        "schema": "endfield-yvonne-source-hierarchy-v1",
        "characterId": "chr_0017_yvonne",
        "rootName": model_report["root_name"],
        "rootPathId": model_report["requested_path_id"],
        "meshCount": model_report["selected"]["mesh_count"],
        "boneBindingCount": model_report["selected"]["bone_binding_count"],
        "materialCount": model_report["selected"]["material_count"],
        "textureCount": model_report["selected"]["texture_count"],
        "morphCount": model_report["selected"]["morph_count"],
        "meshes": model_report["selected"]["meshes"],
    })
    write_json("motion-manifest.json", {
        "schema": "endfield-yvonne-motion-staging-v1",
        "sourceReport": str(animation_report_path),
        "sourceReportSha256": sha256(animation_report_path),
        "selectedCount": len(motion_entries),
        "availableExportedCount": animation_report["exported_clip_count"],
        "excludedEffectClipCount": animation_report["excluded_clip_count"],
        "motions": motion_entries,
        "scope": "Audited original-source clips staged for Viewer import; IK, MC1, Timeline and effect timing remain separate runtime inputs.",
    })
    write_json("attachment-manifest.json", {
        "schema": "endfield-yvonne-attachment-staging-v1",
        "characterId": "chr_0017_yvonne",
        "attachments": workspace_manifest.get("assets", {}).get("attachments", []),
        "scope": "Attachment contract only; widget mesh/materials are staged separately when explicitly enabled.",
    })
    write_json("source-provenance.json", {
        "schema": "endfield-yvonne-source-staging-v1",
        "workspace": str(workspace),
        "workspaceManifestSha256": sha256(workspace_manifest_path),
        "modelReportSha256": sha256(model_report_path),
        "animationReportSha256": sha256(animation_report_path),
        "files": staged,
        "motionCount": len(motion_entries),
        "scope": "Current unpack build 20260711_22ed0593 only. Older YF exports are intentionally excluded.",
    })
    print(json.dumps({"actor": "chr_0017_yvonne", "stagedFiles": len(staged),
                      "motions": len(motion_entries), "output": str(output)}, ensure_ascii=False))


if __name__ == "__main__":
    main()
