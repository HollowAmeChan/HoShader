"""Stage exact Endministrator effect sources in the sole ignored Unity project.

This is offline evidence transport, not a Unity import or a Viewer cue installer.
Hierarchy and pointer identities are preserved even when sibling names repeat.
Force fields, native trails and post effects remain explicitly unmigrated.
"""
from __future__ import annotations

import argparse
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys
import tempfile


EXPECTED_ROOTS = {
    "P_fxui_endminm003_overview_01", "P_fxui_endminm003_overview_02",
    "P_fxui_endminm003_overview_03", "P_fxui_endminm003_overview_04",
    "P_fxbat_endminf_relax_sp_03_ui", "P_fxui_wpn_overview_start_01",
    "P_fxui_wpn_overview_end_01", "P_fxui_wpn_overview_fromEquip_end_01",
}
PROBE_NATIVE = {"ParticleSystem", "ParticleSystemRenderer", "MeshFilter", "MeshRenderer"}


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def encoded(value):
    return (json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False) + "\n").encode("utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--effect-evidence", required=True, type=Path)
    parser.add_argument("--cue-audit", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    repo = Path(__file__).resolve().parents[2]
    allowed = (repo / "Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/Endministrator/Effects").resolve()
    for ancestor in (args.output, *args.output.parents):
        if ancestor.exists() and (ancestor.is_symlink() or getattr(ancestor, "is_junction", lambda: False)()):
            parser.error("Refusing a symlink/junction output ancestor.")
    output = args.output.resolve()
    if output == allowed or not output.is_relative_to(allowed):
        parser.error("Output must be below the sole ignored project's Endministrator/Effects directory.")
    evidence_path = args.effect_evidence / "prefab-evidence.json"
    source, audit = read(evidence_path), read(args.cue_audit)
    if source.get("schema") != "endfield-prefab-evidence-v1" or source.get("failures"):
        raise ValueError("Require passing exact prefab evidence.")
    if len(source["roots"]) != 8 or {root["name"] for root in source["roots"]} != EXPECTED_ROOTS:
        raise ValueError("Require exactly the eight runtime-referenced Endministrator roots.")
    if audit.get("schema") != "zmd-endministrator-effect-cues-v3" or audit.get("missingRuntimeNames"):
        raise ValueError("Require the exact complete runtime-name audit.")
    if not any(item["sha256"] == sha(evidence_path) for item in audit["sources"]):
        raise ValueError("Prefab evidence hash is not present in the cue audit.")
    root_keys = {root["key"] for root in source["roots"]}
    if {cue["exactPrefabIdentity"] for cue in audit["cues"]} != root_keys:
        raise ValueError("Cue audit and exact prefab roots disagree.")
    records = {obj["identity"]["key"]: obj for obj in source["objects"]}
    trees, source_hashes = {}, []
    for key, obj in records.items():
        if obj.get("error") or not obj.get("tree"):
            raise ValueError("Source object lacks a complete typed body: " + key)
        path = args.effect_evidence / obj["tree"]
        trees[key] = read(path)
        source_hashes.append({"identity": key, "path": str(path.resolve()), "sha256": sha(path)})
        if any(not ref["resolved"] for ref in obj["references"]):
            raise ValueError("Loaded source PPtr closure is incomplete: " + key)

    def pointer(record, field):
        refs = [ref for ref in record["references"] if ref["field"] == field]
        if len(refs) != 1 or not refs[0]["resolved"]:
            raise ValueError("Unresolved or ambiguous exact pointer: " + record["identity"]["key"] + "." + field)
        return refs[0].get("target")

    def template(record, value):
        lookup = defaultdict(set)
        for ref in record["references"]:
            if ref["pathId"] != "0" and ref.get("target"):
                lookup[(ref["fileId"], int(ref["pathId"]))].add(ref["target"]["key"])
        tokens = []

        def visit(item, path=""):
            if isinstance(item, dict):
                if set(item) == {"m_FileID", "m_PathID"}:
                    if item["m_PathID"] == 0:
                        return {"instanceID": 0}
                    targets = sorted(lookup[(item["m_FileID"], item["m_PathID"])])
                    if len(targets) != 1:
                        raise ValueError("Unresolved typed pointer: " + record["identity"]["key"] + path)
                    token = -1000000000 - len(tokens)
                    tokens.append({"path": path, "token": token, "targetIdentity": targets[0],
                                   "sourceFileId": item["m_FileID"], "sourcePathId": str(item["m_PathID"])})
                    return {"instanceID": token}
                return {key: visit(child, path + "." + key) for key, child in item.items()}
            if isinstance(item, list):
                return [visit(child, path + f"[{index}]") for index, child in enumerate(item)]
            return item

        return json.dumps(visit(value), separators=(",", ":"), allow_nan=False), tokens

    roots, nodes, components, settings, schedules, empty_animators = [], [], [], [], [], []
    for root in sorted(source["roots"], key=lambda row: row["name"]):
        root_nodes = [node for node in source["nodes"] if node["root"] == root["key"]]
        transforms = {node["transform"]["key"] for node in root_nodes}
        if len(transforms) != len(root_nodes):
            raise ValueError("Duplicate source Transform identity within one root.")
        containers = sorted({container["path"] for container in source["containers"]
                             if container.get("target") and container["target"]["key"] == root["key"]
                             and container["path"].endswith(".prefab")})
        if len(containers) != 1 or Path(containers[0]).stem.casefold() != root["name"].casefold():
            raise ValueError("The exact authored prefab path is absent or ambiguous: " + root["name"])
        roots.append({"identity": root["key"], "name": root["name"], "containers": containers})
        for node in root_nodes:
            transform_record = records[node["transform"]["key"]]
            parent = pointer(transform_record, "m_Father")
            parent_key = parent["key"] if parent else ""
            if parent_key and parent_key not in transforms:
                raise ValueError("Selected effect hierarchy has an external parent: " + node["identity"]["key"])
            sibling_index = 0
            if parent:
                parent_record = records[parent_key]
                child_refs = [ref for ref in parent_record["references"] if ref["field"] == "data" and ref["type"] == "Transform"]
                indices = [i for i, ref in enumerate(child_refs) if ref.get("target") and ref["target"]["key"] == node["transform"]["key"]]
                if len(indices) != 1:
                    raise ValueError("Source sibling ordering is not exact.")
                sibling_index = indices[0]
            go = trees[node["identity"]["key"]]
            nodes.append({"root": root["key"], "identity": node["identity"]["key"],
                          "transformIdentity": node["transform"]["key"], "parentTransformIdentity": parent_key,
                          "sourceSiblingIndex": sibling_index, "name": node["identity"]["name"], "path": node["path"],
                          "active": bool(go["m_IsActive"]), "layer": go.get("m_Layer"), "tag": go.get("m_Tag"),
                          "position": node["localPosition"], "rotation": node["localRotation"], "scale": node["localScale"]})
            for item in node["components"]:
                if item["type"] == "Transform":
                    continue
                record, body = records[item["key"]], trees[item["key"]]
                serialized, tokens = template(record, {k: v for k, v in body.items() if k not in ("m_GameObject", "m_Script")})
                components.append({"identity": item["key"], "root": root["key"], "nodeIdentity": node["identity"]["key"],
                                   "transformIdentity": node["transform"]["key"], "path": node["path"], "type": item["type"],
                                   "classId": item["classId"], "scriptClass": record.get("scriptClass") or "",
                                   "nativeProbeSupported": item["type"] in PROBE_NATIVE,
                                   "migrationStatus": "source-only-not-migrated", "serializedTemplate": serialized,
                                   "pointerTokens": tokens,
                                   "enabledModules": [k for k, v in body.items() if isinstance(v, dict) and v.get("enabled") is True]})
                if record.get("scriptClass") == "Beyond.Gameplay.EffectSetting":
                    settings.append({"root": root["key"], "path": node["path"], "nodeIdentity": node["identity"]["key"],
                                     "identity": item["key"], "effectLogicCfg": body["effectLogicCfg"]})
                if record.get("scriptClass") == "Beyond.Gameplay.EffectAnimation":
                    for field in ("startAnimationClip", "loopAnimationClip", "endAnimationClip"):
                        clip = pointer(record, field)
                        if clip:
                            schedules.append({"root": root["key"], "rootName": root["name"], "componentIdentity": item["key"],
                                              "scopeTransformIdentity": node["transform"]["key"], "relativeTo": node["path"],
                                              "source": "EffectAnimation." + field, "clipIdentity": clip})
                if item["type"] == "Animator":
                    controller = pointer(record, "m_Controller")
                    clips = [] if controller is None else [ref["target"] for ref in records[controller["key"]]["references"]
                                                          if ref.get("target") and ref["target"]["type"] == "AnimationClip"]
                    unique = {clip["key"]: clip for clip in clips}
                    if len(unique) > 1:
                        raise ValueError("A multi-clip Animator requires explicit state scheduling; refusing implicit playback.")
                    if not unique:
                        empty_animators.append({"root": root["key"], "path": node["path"], "identity": item["key"],
                                                "controllerIdentity": controller, "status": "no-clip-schedule-inferred"})
                    for clip in unique.values():
                        schedules.append({"root": root["key"], "rootName": root["name"], "componentIdentity": item["key"],
                                          "scopeTransformIdentity": node["transform"]["key"], "relativeTo": node["path"],
                                          "source": "Animator.single-controller-clip-reference", "controllerIdentity": controller,
                                          "clipIdentity": clip})

    payloads = {}

    def prepare(name, value):
        payloads[name] = value if isinstance(value, bytes) else encoded(value)

    extractor = Path(__file__).with_name("extract_effect_curve_channels.py")
    with tempfile.TemporaryDirectory(prefix="endmin-fx-curves-", dir=repo / "Tests~/ZMD_viewer") as scratch:
        for index, schedule in enumerate(schedules):
            clip = schedule["clipIdentity"]
            name = re.sub(r"[^a-zA-Z0-9_-]", "_", schedule["rootName"] + "-" + (schedule["relativeTo"] or "root") + "-" + clip["name"])
            relative = "Curves/" + name + ".json"
            temporary = Path(scratch) / (str(index) + ".json")
            subprocess.run([sys.executable, str(extractor), "--evidence", str(args.effect_evidence), "--clip", clip["name"],
                            "--root", schedule["root"], "--relative-to", schedule["relativeTo"], "--output", str(temporary)],
                           check=True, capture_output=True, text=True)
            document = read(temporary)
            if document["clipIdentity"]["key"] != clip["key"]:
                raise ValueError("Scoped channel export selected the wrong source clip.")
            prepare(relative, temporary.read_bytes())
            schedule.update({"curveAsset": relative, "bindingCount": document["bindingCount"],
                             "resolvedPaths": sum(binding["pathResolved"] for binding in document["bindings"]),
                             "resolvedTargetIdentities": sum(binding["targetIdentityResolved"] for binding in document["bindings"]),
                             "resolvedProperties": sum(bool(binding["property"]) for binding in document["bindings"]),
                             "duration": document["duration"], "playbackPolicyVerified": False,
                             "status": "source-reference-and-scope-only-not-installed"})
    used_clips = {schedule["clipIdentity"]["key"] for schedule in schedules}
    unused_clips = [{"identity": obj["identity"], "status": "loaded-without-runtime-root-scheduling-reference-do-not-play"}
                    for key, obj in records.items() if obj["identity"]["type"] == "AnimationClip" and key not in used_clips]
    materials = [{"identity": obj["identity"], "serialized": trees[key], "references": obj["references"]}
                 for key, obj in sorted(records.items()) if obj["identity"]["type"] == "Material"]
    unsupported = [{"identity": row["identity"], "root": row["root"], "path": row["path"],
                    "type": row["type"], "scriptClass": row["scriptClass"], "status": "not-migrated"}
                   for row in components if not row["nativeProbeSupported"]]
    prepare("source-reconstruction.json", {"schema": "endfield-endministrator-native-effect-sources-v1", "roots": roots,
            "nodes": nodes, "components": components, "effectSettings": settings,
            "parentingContract": "Use (root, transformIdentity) and exact parentTransformIdentity; paths can repeat and are never hierarchy keys.",
            "coordinateSpace": "Unmodified source prefab local TRS; no actor/weapon attachment basis is inferred.",
            "nativeShaderPortVerified": False, "sourceSchemaVersionMigrationVerified": False, "viewerRegistered": False})
    prepare("material-evidence.json", {"schema": "endfield-endministrator-effect-material-evidence-v1", "materials": materials,
            "nativeShaderPortVerified": False, "texturePayloadsStaged": False})
    prepare("sequence-evidence.json", {"schema": "endfield-endministrator-effect-sequence-sources-v1", "stateCues": audit["cues"],
            "clipSchedules": schedules, "unscheduledAnimators": empty_animators, "unusedClips": unused_clips,
            "effectSettings": settings, "unmigratedComponents": unsupported, "viewerRegistered": False,
            "boundaries": ["Source references and component lifetimes do not establish original nested Animator speed/state playback policy.",
                           "Force fields, VFXTrailRenderer, chromatic aberration and radial blur remain unmigrated.",
                           "Unknown properties and any duplicate target identity stay explicit in scoped curve channels.",
                           "The unused P_actor clip is not scheduled. Main character motions are unchanged.",
                           "No Unity component import, prefab, scene installation, material port or render verification is performed."]})
    prepare("source-object-hashes.json", {"schema": "endfield-endministrator-effect-object-hashes-v1", "objects": source_hashes})
    counts = {"roots": len(roots), "nodes": len(nodes), "components": dict(Counter(row["type"] for row in components)),
              "materials": len(materials), "clipSchedules": len(schedules), "unusedClips": len(unused_clips),
              "duplicateNodePaths": [{"root": root["identity"], "path": path, "count": count}
                                     for root in roots for path, count in Counter(node["path"] for node in nodes if node["root"] == root["identity"]).items() if count > 1],
              "parentPointersResolved": sum(bool(node["parentTransformIdentity"]) for node in nodes),
              "unresolvedPointerTokens": 0}
    prepare("source-provenance.json", {"schema": "endfield-endministrator-effect-staging-v1",
            "sources": [{"path": str(path.resolve()), "sha256": sha(path)} for path in (evidence_path, args.cue_audit, Path(__file__), extractor)],
            "files": {name: {"bytes": len(content), "sha256": hashlib.sha256(content).hexdigest()} for name, content in sorted(payloads.items())},
            "counts": counts, "viewerRegistered": False, "status": "offline-source-staging-only"})
    # Check every destination before any write, so a differing existing file
    # cannot leave a partially refreshed source set behind.
    for relative, content in payloads.items():
        destination = output / relative
        if not destination.resolve().is_relative_to(output):
            raise ValueError("Output escaped the selected local source directory.")
        if destination.exists() and destination.read_bytes() != content:
            raise FileExistsError("Differing existing source is preserved: " + str(destination))
    for relative, content in payloads.items():
        destination = output / relative
        destination.parent.mkdir(parents=True, exist_ok=True)
        if not destination.exists():
            destination.write_bytes(content)
    if any((output / name).read_bytes() != content for name, content in payloads.items()):
        raise IOError("Staged source read-back differed.")
    print(json.dumps({"output": str(output), "files": len(payloads), "counts": counts,
                      "scopedCurves": [{"root": s["rootName"], "relativeTo": s["relativeTo"], "clip": s["clipIdentity"]["name"],
                                        "bindings": s["bindingCount"], "paths": s["resolvedPaths"],
                                        "targets": s["resolvedTargetIdentities"], "properties": s["resolvedProperties"]} for s in schedules]}, ensure_ascii=False))


if __name__ == "__main__":
    main()
