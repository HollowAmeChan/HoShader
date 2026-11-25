#!/usr/bin/env python3
"""Strict offline snapshot/audit of Rossi's two-scalar saved material update.

No Unity/GPU or asset writes. Snapshot all 377 materials, all Assets scenes and
all Assets .meta files before saving; then permit only Cloth03's absent-to-1
mode insertion and .35-to-1 ClothRsStrength edit. Its remaining bytes must match.
"""
from __future__ import annotations

import argparse
import base64
import hashlib
import json
from pathlib import Path
import re
import struct


REPO = Path(__file__).resolve().parents[2]
PROJECT = REPO / "Tests~/ZMD_viewer/UnityProject"
ASSETS = PROJECT / "Assets"
RESULT = PROJECT / "TestResults/RossiSpecRamp"
MATERIAL = "Assets/EndfieldLocal/Wulfa/Materials/M_actor_wulfa_cloth_03.mat"
SCENE = "Assets/EndfieldPreview/EndministratorPreview.unity"
SOURCE = Path("D:/ZMD_unpack/work/rossi_20261122/original-textures/unity_material_inputs.json")
SOURCE_SHA = "47dcc76c32ea21d2f7e845452423f54171c51746d5590a9f3a2781c75df55a3c"
SCOPE = "All Assets/**/*.mat (exactly377), all Assets/**/*.unity and all Assets/**/*.meta; inventory and bytes preserved except the two authorized target scalar lines. Textures, meshes, prefabs, package files and Library bytes are outside this assertion."


def need(value, message):
    if not value:
        raise ValueError(message)


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def proof(path):
    raw = path.read_bytes()
    return {"path": str(path.resolve()), "bytes": len(raw), "sha256": sha(raw)}


def f32bits(value):
    return struct.pack("<f", float(value)).hex()


def scalar_lines(raw, name):
    return list(re.finditer(rb"(?m)^    - " + re.escape(name.encode()) + rb": ([^\r\n]+)\r?\n", raw))


def single_scalar(raw, name, expected):
    matches = scalar_lines(raw, name)
    need(len(matches) == 1, "Expected exactly one saved float: " + name)
    need(f32bits(matches[0][1]) == f32bits(expected), "Unexpected saved float: " + name)
    return matches[0]


def source_contract():
    raw = SOURCE.read_bytes()
    need(sha(raw) == SOURCE_SHA, "Frozen original material DTO changed")
    matches = [item for item in json.loads(raw.decode("utf-8-sig"))["materials"] if item["name"] == "M_actor_wulfa_cloth_03"]
    need(len(matches) == 1, "Source Rossi Cloth03 material is not unique")
    material = matches[0]
    floats = {item["name"]: item["value"] for item in material["floats"]}
    texture = [item for item in material["textures"] if item["name"] == "_SpecRampMap"]
    need(material["shader"] == "HGRP/CharacterNPR" and "_SPEC_RAMP_ON" in material["keywords"]
         and floats["_SpecRampIridescentMode"] == 1 and len(texture) == 1
         and texture[0]["textureName"] == "T_actor_wulfa_cloth_03_RS", "Original active RS contract changed")
    return {"source": proof(SOURCE), "material": material["name"], "shader": material["shader"],
            "specRampKeywordEnabled": True, "sourceMode": 1, "sourceTexture": texture[0]["textureName"]}


def inventory():
    files = {}
    counts = {"material": 0, "scene": 0, "meta": 0}
    for path in sorted(ASSETS.rglob("*")):
        if not path.is_file():
            continue
        kind = {".mat": "material", ".unity": "scene", ".meta": "meta"}.get(path.suffix.lower())
        if kind is None:
            continue
        need(path.resolve().is_relative_to(ASSETS.resolve()), "Selected asset escaped the sole project's Assets")
        relative = path.relative_to(PROJECT).as_posix()
        files[relative] = {"kind": kind, **proof(path)}
        counts[kind] += 1
        if kind in ("material", "scene"):
            need(path.with_suffix(path.suffix + ".meta").is_file(), "Selected asset has no metadata: " + relative)
    need(counts["material"] == 377 and MATERIAL in files and SCENE in files, "Require the existing377-material original Viewer inventory")
    need(MATERIAL + ".meta" in files and SCENE + ".meta" in files, "Target/scene metadata missing")
    return files, counts


def output_path(path):
    path = path.resolve()
    need(path.is_relative_to((PROJECT / "TestResults").resolve()), "Audit outputs must stay in the sole project's TestResults")
    path.parent.mkdir(parents=True, exist_ok=True)
    return path


def snapshot_before(snapshot):
    contract = source_contract()
    files, counts = inventory()
    target = (PROJECT / MATERIAL).read_bytes()
    need(not scalar_lines(target, "_SpecRampIridescentMode"), "Baseline must precede the mode insertion")
    single_scalar(target, "_ClothRsStrength", .35)
    single_scalar(target, "_SpecRampStrength", 1)
    single_scalar(target, "_UseSpecRamp", 1)
    need(b"  m_Name: M_actor_wulfa_cloth_03\n" in target.replace(b"\r\n", b"\n"), "Wrong target material")
    record = {"schema": "endfield-spec-ramp-material-deployment-before-v1", "passed": True, "scope": SCOPE,
              "sourceContract": contract, "counts": counts, "files": files,
              "targetMaterial": MATERIAL, "targetOriginalBytesBase64": base64.b64encode(target).decode("ascii"),
              "authorizedTransition": {"_SpecRampIridescentMode": [None, 1], "_ClothRsStrength": [.35, 1]}}
    text = json.dumps(record, ensure_ascii=False, indent=2) + "\n"
    snapshot = output_path(snapshot)
    if snapshot.exists():
        need(snapshot.read_text(encoding="utf-8-sig") == text, "Existing immutable before snapshot differs; it was not overwritten")
    else:
        snapshot.write_text(text, encoding="utf-8")
    return {"passed": True, "action": "snapshot-before", "snapshot": proof(snapshot), "counts": counts,
            "sceneSHA256": files[SCENE]["sha256"], "targetSHA256": files[MATERIAL]["sha256"], "scope": SCOPE}


def audit_after(snapshot, output, allow_archived_probe=False):
    result = {"schema": "endfield-spec-ramp-material-deployment-after-v1", "passed": False,
              "scope": SCOPE, "renderingVerifiedByThisAudit": False, "errors": []}
    try:
        before = read(snapshot)
        need(before["schema"] == "endfield-spec-ramp-material-deployment-before-v1" and before["passed"]
             and before["scope"] == SCOPE and before["targetMaterial"] == MATERIAL,
             "Wrong before snapshot contract")
        result["snapshot"] = proof(snapshot)
        result["sourceContract"] = source_contract()
        need(before["sourceContract"] == result["sourceContract"], "Original source identity changed since snapshot")
        after, counts = inventory()
        old = before["files"]
        added, removed = sorted(set(after) - set(old)), sorted(set(old) - set(after))
        changed = [path for path in sorted(set(old) & set(after))
                   if any(old[path][field] != after[path][field] for field in ("kind", "bytes", "sha256"))]
        result.update(beforeCounts=before["counts"], afterCounts=counts, filesChecked=len(old),
                      addedFiles=added, removedFiles=removed, changedFiles=changed,
                      beforeSceneSHA256=old[SCENE]["sha256"], afterSceneSHA256=after[SCENE]["sha256"])
        if allow_archived_probe:
            diagnostic = "Assets/Editor/EndfieldSpecRampChecks.shader.meta"
            archive = RESULT / "DiagnosticShaderArchive/EndfieldSpecRampChecks.shader.meta"
            shader = archive.with_suffix("")
            need(removed == [diagnostic] and not added, "Only the explicitly archived probe metadata may leave Assets")
            need(archive.is_file() and sha(archive.read_bytes()) == old[diagnostic]["sha256"], "Archived probe metadata bytes differ from snapshot")
            need(shader.is_file() and sha(shader.read_bytes()) == "55e3ce0eacc77fef1438fd19511d31e6e3f38b2ab3e326031fb746704b02eca0",
                 "Archived diagnostic shader differs from its frozen production check")
            expected_counts = dict(before["counts"])
            expected_counts["meta"] -= 1
            need(expected_counts == counts, "Retained material/scene/meta inventory changed")
            result["archivedOwnedProbeMetadata"] = {"original": diagnostic, "archive": proof(archive), "shader": proof(shader)}
            result["scope"] += " Explicit --allow-archived-probe permits one named agent-owned diagnostic metadata relocation only, with original bytes verified in TestResults. All retained asset metadata remains byte-identical."
        else:
            need(before["counts"] == counts and not added and not removed, "Material/scene/meta inventory changed")
        need(changed == [MATERIAL], "Only the one Rossi material may change; observed: " + str(changed[:12]))
        original = base64.b64decode(before["targetOriginalBytesBase64"], validate=True)
        need(len(original) == old[MATERIAL]["bytes"] and sha(original) == old[MATERIAL]["sha256"], "Snapshot target bytes do not match its own proof")
        current = (PROJECT / MATERIAL).read_bytes()
        need(not scalar_lines(original, "_SpecRampIridescentMode"), "Before target already contains mode")
        old_strength = single_scalar(original, "_ClothRsStrength", .35)
        new_strength = single_scalar(current, "_ClothRsStrength", 1)
        new_mode = single_scalar(current, "_SpecRampIridescentMode", 1)
        # Normalize just the two authorized scalar-line edits. Every remaining
        # byte, including ordering, YAML identity, keyword, texture/ST, colors,
        # other floats, state and PPtrs, must remain the original target bytes.
        replacements = [(new_strength.start(), new_strength.end(), old_strength[0]),
                        (new_mode.start(), new_mode.end(), b"")]
        normalized = current
        for start, end, value in sorted(replacements, reverse=True):
            normalized = normalized[:start] + value + normalized[end:]
        need(normalized == original, "Target has an unrelated field, byte, formatting or property-order change")
        result.update(passed=True, targetMaterial=MATERIAL, beforeTarget=old[MATERIAL], afterTarget=after[MATERIAL],
                      changedProperties={"_SpecRampIridescentMode": [None, 1], "_ClothRsStrength": [.35, 1]},
                      targetBytesAfterRemovingAuthorizedEditsSHA256=sha(normalized),
                      unrelatedTargetBytesChanged=False, otherMaterialFilesUnchanged=counts["material"] - 1,
                      allSceneFilesByteIdentical=True, allMetadataFilesByteIdentical=True,
                      totalMetadataFilesChecked=counts["meta"], totalSceneFilesChecked=counts["scene"])
    except Exception as error:
        result["errors"].append(str(error))
    output = output_path(output)
    output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--snapshot-before", action="store_true")
    mode.add_argument("--audit-after", action="store_true")
    parser.add_argument("--snapshot", type=Path, default=RESULT / "material-deployment-before.json")
    parser.add_argument("--output", type=Path, default=RESULT / "material-deployment-audit.json")
    parser.add_argument("--allow-archived-probe", action="store_true", help="Permit only the named frozen test shader/meta moved to TestResults/DiagnosticShaderArchive")
    args = parser.parse_args()
    report = snapshot_before(args.snapshot) if args.snapshot_before else audit_after(args.snapshot, args.output, args.allow_archived_probe)
    keys = ("passed", "action", "snapshot", "counts", "sceneSHA256", "targetSHA256") if args.snapshot_before else (
        "passed", "beforeCounts", "afterCounts", "changedFiles", "changedProperties", "errors")
    print(json.dumps({key: report[key] for key in keys if key in report}, ensure_ascii=False, indent=2))
    if not report["passed"]:
        raise SystemExit(1)
