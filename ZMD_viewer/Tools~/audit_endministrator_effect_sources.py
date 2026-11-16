"""Summarize exact prefab/container and state-cue evidence without creating assets.

Raw TypeTrees and game payloads stay outside the package. Matching is exact;
similarly named or authored-but-unreferenced effects are never substituted.
Repeat --effect-evidence to merge independently extracted closures. Duplicate
identities and authored-container targets must agree exactly.
"""
from __future__ import annotations

import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import zlib


def read(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def insert_exact(mapping, key, value, label):
    if key in mapping and mapping[key] != value:
        raise ValueError(f"Conflicting {label}: {key}")
    mapping[key] = value


def clip_summary(obj, tree):
    muscle = tree.get("m_MuscleClip") or {}
    packed = (muscle.get("m_Clip") or {}).get("data") or {}
    streamed = packed.get("m_StreamedClip") or {}
    dense = packed.get("m_DenseClip") or {}
    constant = packed.get("m_ConstantClip") or {}
    bindings = tree.get("m_ClipBindingConstant") or {}
    explicit = ("m_RotationCurves", "m_CompressedRotationCurves", "m_EulerCurves",
                "m_PositionCurves", "m_ScaleCurves", "m_FloatCurves", "m_PPtrCurves")
    return {
        **obj["identity"], "sampleRate": tree.get("m_SampleRate"),
        "startTime": muscle.get("m_StartTime"), "stopTime": muscle.get("m_StopTime"),
        "explicitCurveCounts": {k: len(tree[k]) if isinstance(tree.get(k), list) else None for k in explicit},
        "nullOrMissingCurveFields": [k for k in explicit if tree.get(k) is None],
        "genericBindings": bindings.get("genericBindings"),
        "streamedCurveCount": streamed.get("curveCount"),
        "streamedDataWordCount": len(streamed["data"]) if isinstance(streamed.get("data"), list) else None,
        "denseCurveCount": dense.get("m_CurveCount"), "denseFrameCount": dense.get("m_FrameCount"),
        "constantValueCount": len(constant["data"]) if isinstance(constant.get("data"), list) else None,
        "curveStatus": "serialized-source-only-not-decoded-or-staged",
        "boundary": "Empty explicit arrays or null fields do not prove no animation. Packed generic/custom bindings require independent decoding and target resolution."
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--model-evidence", type=Path, required=True)
    parser.add_argument("--effect-evidence", type=Path, action="append", required=True,
                        help="repeat to merge exact closures; conflicting identities are rejected")
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    sources = []

    def load(folder, kind):
        manifest = folder / "prefab-evidence.json"
        data = read(manifest)
        if data["schema"] != "endfield-prefab-evidence-v1" or data["failures"]:
            raise ValueError("Require passing source evidence: " + str(manifest))
        records, trees = {}, {}
        for obj in data["objects"]:
            key = obj["identity"]["key"]
            if obj.get("error") or not obj.get("tree"):
                raise ValueError("Source object lacks a complete TypeTree: " + key)
            insert_exact(records, key, obj, "source object")
            insert_exact(trees, key, read(folder / obj["tree"]), "source TypeTree")
        source = {"kind": kind, "path": str(manifest.resolve()), "sha256": hashlib.sha256(manifest.read_bytes()).hexdigest()}
        sources.append(source)
        return data, records, trees, source

    model, model_records, model_trees, _ = load(args.model_evidence, "body-controller")
    records, trees, root_map, node_map, container_map, origins = {}, {}, {}, {}, {}, {}
    for folder in args.effect_evidence:
        data, new_records, new_trees, source = load(folder, "effect-closure")
        if "containers" not in data:
            raise ValueError("Rerun EndfieldPrefabEvidence with authored AssetBundle container export.")
        for key, obj in new_records.items():
            insert_exact(records, key, obj, "object identity")
            insert_exact(trees, key, new_trees[key], "object TypeTree")
        for root in data["roots"]:
            insert_exact(root_map, root["key"], root, "root identity")
            origins.setdefault(root["key"], set()).add(source["sha256"])
        for node in data["nodes"]:
            insert_exact(node_map, (node["root"], node["identity"]["key"]), node, "hierarchy node identity")
        for container in data["containers"]:
            path = container["path"].replace("\\", "/").casefold()
            # Imported FBX containers can legitimately expose several subassets
            # under one path. Runtime effect keys select authored prefab roots.
            if not path.endswith(".prefab"):
                continue
            target = container.get("target")
            if not container.get("resolved") or target is None:
                raise ValueError("Unresolved source container: " + container["path"])
            insert_exact(container_map, path, target, "authored container target")
    effects = {"roots": sorted(root_map.values(), key=lambda root: root["name"].casefold()),
               "nodes": list(node_map.values()), "objects": list(records.values())}
    roots = []
    exact = {}
    for root in effects["roots"]:
        key = root["key"]
        nodes = [n for n in effects["nodes"] if n["root"] == key]
        components = [(n, records[c["key"]]) for n in nodes for c in n["components"] if c["type"] != "Transform"]
        root_setting = []
        material_keys = set()
        scripts = Counter()
        animations, animators = [], []
        for node, obj in components:
            if obj["identity"]["type"] == "MonoBehaviour":
                scripts[obj.get("scriptClass") or "unresolved-script"] += 1
                if "effectLogicCfg" in trees[obj["identity"]["key"]]:
                    root_setting.append({"path": node["path"], "identity": obj["identity"]["key"],
                                         **trees[obj["identity"]["key"]]["effectLogicCfg"]})
                if obj.get("scriptClass") == "Beyond.Gameplay.EffectAnimation":
                    clips = {}
                    for field in ("startAnimationClip", "loopAnimationClip", "endAnimationClip"):
                        refs = [r for r in obj["references"] if r["field"] == field]
                        if len(refs) != 1 or not refs[0]["resolved"]:
                            raise ValueError("EffectAnimation clip pointer is unresolved or ambiguous: " + obj["identity"]["key"])
                        clips[field] = refs[0].get("target")
                    animations.append({"path": node["path"], "identity": obj["identity"]["key"], **clips})
            if obj["identity"]["type"] == "Animator":
                controllers = [r["target"] for r in obj["references"] if r.get("target")
                               and r["target"]["type"] in ("AnimatorController", "AnimatorOverrideController")]
                clips = {r["target"]["key"]: r["target"] for controller in controllers
                         for r in records[controller["key"]]["references"] if r.get("target") and r["target"]["type"] == "AnimationClip"}
                animators.append({"path": node["path"], "identity": obj["identity"]["key"],
                                  "controllers": controllers, "clips": list(clips.values())})
            for ref in obj["references"]:
                if (ref.get("target") or {}).get("type") == "Material":
                    material_keys.add(ref["target"]["key"])
        shaders = Counter()
        variants = Counter()
        for material_key in sorted(material_keys):
            material = records[material_key]
            shader = next((r["target"]["name"] for r in material["references"] if r["field"] == "m_Shader" and r.get("target")), "unresolved-shader")
            keywords = sorted(trees[material_key].get("m_ValidKeywords", []))
            shaders[shader] += 1
            variants[shader + " | " + ",".join(keywords)] += 1
        containers = sorted(path for path, target in container_map.items() if target["key"] == key and path.endswith(".prefab"))
        for container in containers:
            name = Path(container).stem.casefold()
            insert_exact(exact, name, key, "runtime prefab basename")
        roots.append({"name": root["name"], "identity": key, "bundle": root["bundle"], "containers": containers,
                      "evidenceSourceHashes": sorted(origins[key]),
                      "nodes": len(nodes), "components": dict(Counter(o["identity"]["type"] for _, o in components)),
                      "scripts": dict(scripts), "settings": root_setting, "materials": len(material_keys),
                      "effectAnimations": animations, "animators": animators,
                      "shaders": dict(shaders), "variants": dict(variants),
                      "migrationStatus": "not-staged", "viewerRegistered": False})

    controllers = [o for o in model["objects"] if o["identity"]["type"] == "AnimatorController"
                   and o["identity"]["name"] == "chr_0003_endminf_controller"]
    if len(controllers) != 1:
        raise ValueError("Require the exact Endministrator source controller.")
    controller = controllers[0]
    tree = model_trees[controller["identity"]["key"]]
    names = {}
    for name in tree["m_TOSData"]:
        insert_exact(names, zlib.crc32(name.encode()) & 0xffffffff, name, "controller state hash")
    desc = tree["m_StateMachineBehaviourVectorDescription"]
    cues = []
    for item in desc["m_StateMachineBehaviourRanges"]:
        state = names[item["Key"]["m_StateID"]]
        start, count = item["Value"]["m_StartIndex"], item["Value"]["m_Count"]
        for index in range(start, start + count):
            pointer = tree["m_StateMachineBehaviours"][desc["m_StateMachineBehaviourIndices"][index]]
            targets = {r["target"]["key"] for r in controller["references"] if r.get("target")
                       and r["fileId"] == pointer["m_FileID"] and r["pathId"] == str(pointer["m_PathID"])}
            if len(targets) != 1:
                raise ValueError("State behaviour pointer is unresolved or ambiguous.")
            identity = targets.pop()
            for effect in model_trees[identity].get("_effects", []):
                key = exact.get(effect["effectName"].casefold())
                cues.append({"sourceState": state, "behaviourIdentity": identity, **effect,
                             "exactPrefabIdentity": key, "viewerRegistered": False,
                             "status": "source-closure-available-not-staged" if key else "exact-prefab-closure-missing"})
    referenced = {c["exactPrefabIdentity"] for c in cues if c["exactPrefabIdentity"]}
    for root in roots:
        root["referencedByRecoveredBodyStates"] = root["identity"] in referenced
        path_counts = Counter(n["path"] for n in effects["nodes"] if n["root"] == root["identity"])
        root["duplicateRelativePaths"] = {path: count for path, count in path_counts.items() if count > 1}
    unresolved = [{"object": o["identity"]["key"], "field": r["field"], "fileId": r["fileId"], "pathId": r["pathId"]}
                  for o in effects["objects"] for r in o["references"] if not r["resolved"]]
    missing = sorted({c["effectName"] for c in cues if c["exactPrefabIdentity"] is None})
    clips = [clip_summary(obj, trees[key]) for key, obj in sorted(records.items()) if obj["identity"]["type"] == "AnimationClip"]
    for clip in clips:
        associations = []
        for root in roots:
            if not root["referencedByRecoveredBodyStates"]:
                continue
            for animation in root["effectAnimations"]:
                for field in ("startAnimationClip", "loopAnimationClip", "endAnimationClip"):
                    if (animation[field] or {}).get("key") == clip["key"]:
                        associations.append({"root": root["name"], "path": animation["path"], "source": "EffectAnimation." + field})
            for animator in root["animators"]:
                if any(target["key"] == clip["key"] for target in animator["clips"]):
                    associations.append({"root": root["name"], "path": animator["path"], "source": "Animator.controller-clip-reference"})
        clip["runtimeRootSourceReferences"] = associations
    document = {"schema": "zmd-endministrator-effect-cues-v3", "characterId": "chr_0003_endminf",
                "sourceBuild": "20261016_66da2b09", "sources": sources, "controllerIdentity": controller["identity"]["key"],
                "roots": roots, "cues": cues,
                "clips": clips,
                "unresolvedPointersInLoadedClosure": unresolved,
                "missingCuePrefabs": missing, "missingRuntimeNames": missing,
                "migrationStatus": "not-staged", "viewerRegistered": False,
                "boundary": "Exact authored-container matching only. Closed pointers and runtime names prove source discovery, not decoded curves, migrated particles/materials, original post effects, source time/attachment parity or Viewer/Player rendering. Null/partial curve data remains explicit; no Endministrator cue is registered."}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(document, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    print(json.dumps({"roots": len(roots), "referencedRoots": len(referenced), "cues": len(cues), "unresolvedPointers": len(unresolved),
                      "missingRuntimeNames": missing, "output": str(args.output)}, ensure_ascii=False))


if __name__ == "__main__":
    main()
