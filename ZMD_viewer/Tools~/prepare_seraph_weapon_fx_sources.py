"""Stage the audited Seraph weapon display effects for a local Viewer probe.

The weapon effects are six particle-only prefabs referenced by the original
Animator state behaviours.  They have no EffectAnimation clip or mesh stream,
so this tool records their native ParticleSystem payloads, material identities,
and exact delay/duration settings without pretending to publish a Viewer cue.
All output is restricted to the ignored local Unity asset directory and
existing differing files are never overwritten.
"""
from __future__ import annotations

import argparse
from collections import defaultdict
import hashlib
import json
from pathlib import Path
from typing import Any


SUPPORTED_NATIVE = {"ParticleSystem", "ParticleSystemRenderer"}


def read(path: Path) -> Any:
    return json.loads(path.read_text(encoding="utf-8-sig"))


def digest(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def identity_key(value: dict[str, Any]) -> str:
    return str(value["key"])


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--weapon-evidence", required=True, type=Path,
                        help="weapon-fx-prefab-evidence directory")
    parser.add_argument("--sequence", required=True, type=Path,
                        help="complete-fx-sequence.json")
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()

    repo = Path(__file__).resolve().parents[2]
    allowed = (repo / "Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal").resolve()
    output = args.output.resolve()
    if not output.is_relative_to(allowed) or output == allowed:
        parser.error("--output must be below the sole ignored Unity project's local assets")
    for ancestor in (output, *output.parents):
        is_junction = getattr(ancestor, "is_junction", lambda: False)
        if ancestor.exists() and (ancestor.is_symlink() or is_junction()):
            parser.error("Refusing a symlink/junction output ancestor")

    evidence_dir = args.weapon_evidence.resolve()
    evidence_path = evidence_dir / "prefab-evidence.json"
    sequence_path = args.sequence.resolve()
    if not evidence_path.is_file() or not sequence_path.is_file():
        parser.error("weapon evidence and sequence files must exist")
    evidence = read(evidence_path)
    sequence = read(sequence_path)
    if evidence.get("schema") != "endfield-prefab-evidence-v1" or evidence.get("failures"):
        raise ValueError("weapon prefab evidence has an unexpected schema or failures")
    expected_roots = {
        "P_fxui_wpn_misc_0011_01_overview_end_01",
        "P_fxui_wpn_misc_0011_01_overview_fromEquip_end_01",
        "P_fxui_wpn_misc_0011_01_overview_start_01",
        "P_fxui_wpn_overview_funnel_end_04",
        "P_fxui_wpn_overview_funnel_fromEquip_end_04",
        "P_fxui_wpn_overview_funnel_start_04",
    }
    roots = evidence.get("roots", [])
    if {r["name"] for r in roots} != expected_roots or len(roots) != 6:
        raise ValueError("require the six audited Seraph weapon effect roots")
    if sequence.get("schema") != "endfield-seraph-exact-fx-sequence-v1":
        raise ValueError("unexpected exact Seraph sequence schema")

    records = {identity_key(o["identity"]): o for o in evidence["objects"]}
    bodies = {
        key: read(evidence_dir / record["tree"])
        for key, record in records.items()
        if record.get("tree")
    }
    root_by_key = {r["key"]: r for r in roots}
    nodes_by_root: dict[str, list[dict[str, Any]]] = defaultdict(list)
    for node in evidence["nodes"]:
        nodes_by_root[node["root"]].append(node)

    outputs: dict[str, dict[str, Any]] = {}

    def write(name: str, value: Any) -> None:
        content = value if isinstance(value, bytes) else (
            json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False) + "\n"
        ).encode("utf-8")
        path = output / name
        if not path.resolve().is_relative_to(output):
            raise ValueError("output escaped the selected local asset directory")
        if path.exists() and path.read_bytes() != content:
            raise FileExistsError(f"refusing to overwrite differing file: {path}")
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(content)
        outputs[name] = {"bytes": len(content), "sha256": hashlib.sha256(content).hexdigest()}

    def pointer_template(value: Any, pointers: list[dict[str, Any]], lookup: dict[tuple[int, str], set[str]], path: str = "") -> Any:
        if isinstance(value, dict):
            if set(value) == {"m_FileID", "m_PathID"}:
                file_id = int(value["m_FileID"])
                path_id = str(value["m_PathID"])
                if path_id == "0":
                    return {"instanceID": 0}
                token = -1000000000 - len(pointers)
                targets = sorted(lookup.get((file_id, path_id), set()))
                pointers.append({"path": path, "token": token,
                                 "targetIdentity": targets[0] if len(targets) == 1 else "",
                                 "sourceFileId": file_id, "sourcePathId": path_id,
                                 "ambiguousTargets": targets if len(targets) != 1 else []})
                return {"instanceID": token}
            return {k: pointer_template(v, pointers, lookup, f"{path}.{k}")
                    for k, v in value.items()}
        if isinstance(value, list):
            return [pointer_template(v, pointers, lookup, f"{path}[{i}]")
                    for i, v in enumerate(value)]
        return value

    component_rows: list[dict[str, Any]] = []
    material_rows: dict[str, dict[str, Any]] = {}
    node_rows: list[dict[str, Any]] = []
    native_counts: dict[str, int] = defaultdict(int)
    unknown_pointers = 0

    for root in sorted(roots, key=lambda x: x["name"]):
        root_key = root["key"]
        for node in sorted(nodes_by_root[root_key], key=lambda x: (x["path"].count("/"), x["path"], x["identity"]["key"])):
            node_identity = identity_key(node["identity"])
            node_body = bodies[node_identity]
            node_rows.append({
                "root": root_key,
                "identity": node_identity,
                "transformIdentity": identity_key(node["transform"]),
                "name": node["identity"]["name"],
                "path": node["path"],
                "active": bool(node_body.get("m_IsActive", True)),
                "position": node.get("localPosition", [0, 0, 0]),
                "rotation": node.get("localRotation", [0, 0, 0, 1]),
                "scale": node.get("localScale", [1, 1, 1]),
            })
            for component in sorted(node["components"], key=lambda x: (x["type"], x["key"])):
                if component["type"] == "Transform":
                    continue
                component_key = component["key"]
                record = records[component_key]
                body = bodies[component_key]
                lookup: dict[tuple[int, str], set[str]] = defaultdict(set)
                for reference in record.get("references", []):
                    target = reference.get("target")
                    if reference.get("pathId") != "0" and target:
                        lookup[(int(reference.get("fileId", 0)), str(reference["pathId"]))].add(identity_key(target))
                pointers: list[dict[str, Any]] = []
                payload = {k: v for k, v in body.items() if k not in {"m_GameObject", "m_Script", "m_Name"}}
                serialized = pointer_template(payload, pointers, lookup)
                unknown_pointers += sum(1 for p in pointers if not p["targetIdentity"])
                supported = component["type"] in SUPPORTED_NATIVE
                if supported:
                    native_counts[component["type"]] += 1
                component_rows.append({
                    "identity": component_key,
                    "root": root_key,
                    "path": node["path"],
                    "type": component["type"],
                    "scriptClass": record.get("scriptClass") or "",
                    "nativeProbeSupported": supported,
                    "serializedTemplate": json.dumps(serialized, separators=(",", ":"), allow_nan=False),
                    "pointerTokens": pointers,
                    "enabledModules": [k for k, v in body.items() if isinstance(v, dict) and v.get("enabled") is True],
                })
                if component["type"] == "Material":
                    material_rows[component_key] = {"identity": record["identity"], "serialized": body,
                                                    "references": record.get("references", [])}

    # Material records are stored once even when multiple particle renderers use
    # the same source object; this keeps identity and provenance unambiguous.
    for record in evidence["objects"]:
        if record["identity"]["type"] != "Material":
            continue
        key = identity_key(record["identity"])
        material_rows[key] = {"identity": record["identity"], "serialized": bodies[key],
                              "references": record.get("references", [])}

    effect_settings = []
    for root in sorted(roots, key=lambda x: x["name"]):
        settings = []
        for component in evidence["nodes"]:
            if component["root"] != root["key"]:
                continue
            for c in component["components"]:
                if c["type"] != "MonoBehaviour":
                    continue
                rec = records[c["key"]]
                if rec.get("scriptClass") != "Beyond.Gameplay.EffectSetting":
                    continue
                body = bodies[c["key"]]
                settings.append({"identity": c["key"], "scriptClass": rec.get("scriptClass"),
                                 "effectLogicCfg": body.get("effectLogicCfg", {}),
                                 "serialized": body})
        effect_settings.append({"root": root["key"], "name": root["name"], "settings": settings})

    state_cues = []
    for mapping in sequence.get("stateEffectClipMappings", []):
        for behaviour in mapping.get("behaviours", []):
            effects = behaviour.get("fields", {}).get("_effects", [])
            if not effects:
                continue
            state_cues.append({"state": mapping.get("name", ""), "stateHash": mapping.get("hash", ""),
                               "layer": mapping.get("layer", 0), "behaviour": behaviour.get("identity", {}),
                               "scriptClass": behaviour.get("identity", {}).get("name", "AnimatorBehaviourPlayEffect"),
                               "effects": effects})

    write("source-reconstruction.json", {
        "schema": "endfield-fx-weapon-native-reconstruction-inputs-v1",
        "roots": [{"identity": r["key"], "name": r["name"]} for r in sorted(roots, key=lambda x: x["name"])],
        "nodes": node_rows,
        "components": component_rows,
        "effectSettings": effect_settings,
        "coordinateSpace": "Unmodified source prefab local TRS; actor mount-point basis is supplied by the state cue, not baked into the effect root.",
        "nativeShaderPortVerified": False,
        "sourceSchemaVersionMigrationVerified": False,
    })
    write("material-evidence.json", {
        "schema": "endfield-fx-weapon-material-evidence-v1",
        "materials": [material_rows[k] for k in sorted(material_rows)],
        "nativeShaderPortVerified": False,
        "texturePayloadContract": "Re-use the existing Seraph Effect texture registry only after source material slot identities are matched; this stage does not copy texture bytes.",
    })
    write("sequence-evidence.json", {
        "schema": "endfield-fx-weapon-sequence-evidence-v1",
        "stateCues": state_cues,
        "effectSettings": effect_settings,
        "weaponEffects": sequence.get("weaponEffects", []),
        "boundaries": [
            "Six roots are particle-only and contain no Animator or AnimationClip.",
            "EffectSetting delay/duration and state behaviour mount points are source evidence; runtime spawning remains an explicit Viewer adapter.",
            "Material shader port, particle schema migration, actor mount transform and full transition playback are not certified by staging.",
        ],
    })
    write("source-provenance.json", {
        "schema": "endfield-fx-weapon-local-source-staging-v1",
        "sources": [{"path": str(path), "sha256": digest(path)} for path in (evidence_path, sequence_path)],
        "files": outputs.copy(),
        "counts": {"roots": len(roots), "nodes": len(node_rows), "components": len(component_rows),
                   "nativeComponents": dict(sorted(native_counts.items())),
                   "materials": len(material_rows), "stateCues": len(state_cues),
                   "unknownPointerTokens": unknown_pointers},
    })
    print(json.dumps({"output": str(output), "roots": len(roots), "nodes": len(node_rows),
                      "nativeComponents": dict(sorted(native_counts.items())), "materials": len(material_rows),
                      "stateCues": len(state_cues), "unknownPointerTokens": unknown_pointers}, ensure_ascii=False))


if __name__ == "__main__":
    main()
