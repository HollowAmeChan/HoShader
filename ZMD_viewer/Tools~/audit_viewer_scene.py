#!/usr/bin/env python3
"""Audit saved actor registrations without starting or modifying Unity.

This checks serialized references and motion publication metadata only. Unity's
IsAvailable/camera-feature contracts and rendering still require Editor validation.
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

ENDMINISTRATOR = "chr_0003_endminf"
SCENE = "Assets/EndfieldPreview/EndministratorPreview.unity"
DOCUMENT = re.compile(r"^--- !u!(\d+) &(-?\d+)(?: stripped)?\r?$", re.MULTILINE)


def documents(text: str) -> dict[int, tuple[int, str]]:
    headers = list(DOCUMENT.finditer(text))
    return {
        int(header[2]): (int(header[1]), text[header.end():headers[index + 1].start() if index + 1 < len(headers) else len(text)])
        for index, header in enumerate(headers)
    }


def reference(text: str, field: str, indent: int) -> dict[str, str]:
    found = re.search(rf"^ {{{indent}}}{re.escape(field)}:\s*\{{([^}}]*)\}}", text, re.MULTILINE)
    if not found:
        return {}
    return dict(re.findall(r"(\w+):\s*([^,}]+)", found[1]))


def file_id(ref: dict[str, str]) -> int:
    return int(ref.get("fileID", "0"))


def text_field(text: str, field: str, indent: int = 2) -> str:
    found = re.search(rf"^ {{{indent}}}{re.escape(field)}:\s*([^\r\n]*)", text, re.MULTILINE)
    return found[1].strip().strip("\"'") if found else ""


def asset_guids(project: Path, suffix: str) -> dict[str, Path]:
    assets: dict[str, Path] = {}
    for meta in (project / "Assets").rglob("*" + suffix + ".meta"):
        found = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", meta.read_text(encoding="utf-8-sig"), re.MULTILINE)
        if found:
            if found[1] in assets:
                raise ValueError("Duplicate asset GUID: " + found[1])
            assets[found[1]] = meta.with_suffix("")
    return assets


def audit(project: Path, scene: Path, expected_actors: int | None = None) -> dict:
    report = {
        "schema": "zmd-viewer-saved-scene-audit-v1",
        "scope": "Offline serialized registrations/references and published motion metadata; not Unity runtime or render parity.",
        "project": str(project), "scene": str(scene), "expectedActors": expected_actors,
        "sceneActorCount": 0, "selectedCharacter": -1, "actors": [], "errors": [], "passed": False,
    }
    errors = report["errors"]
    objects = documents(scene.read_text(encoding="utf-8-sig"))
    viewers = [body for _, body in objects.values() if re.search(
        r"^  m_EditorClassIdentifier:.*::HoShader\.ZMD\.Viewer\.EndfieldViewerController\s*$", body, re.MULTILINE)]
    if len(viewers) != 1:
        errors.append(f"Expected exactly one saved viewer controller, found {len(viewers)}.")
        return report
    viewer = viewers[0]
    selection = text_field(viewer, "selectedCharacter")
    report["selectedCharacter"] = int(selection) if selection else -1
    found = re.search(r"^  characters:\s*\r?\n(.*?)(?=^  [^-\s]|\Z)", viewer, re.MULTILINE | re.DOTALL)
    entries = re.findall(r"^  - definition:.*?(?=^  - definition:|\Z)", found[1], re.MULTILINE | re.DOTALL) if found else []
    report["sceneActorCount"] = len(entries)
    if not entries or (expected_actors is not None and len(entries) != expected_actors):
        errors.append(f"Saved actor count {len(entries)} does not match expected {expected_actors if expected_actors is not None else 'at least 1'}.")
    if not 0 <= report["selectedCharacter"] < len(entries):
        errors.append("Saved selectedCharacter is outside the registered actor array.")
    profiles, clips = asset_guids(project, ".asset"), asset_guids(project, ".anim")
    cameras: list[int] = []
    ids: list[str] = []
    for index, entry in enumerate(entries):
        actor = {"index": index, "characterId": "", "profile": "", "motions": 0, "verifiedMotions": 0,
                 "root": 0, "animator": 0, "controls": 0, "camera": 0}
        report["actors"].append(actor)
        profile_guid = reference(entry.replace("  - definition:", "    definition:", 1), "definition", 4).get("guid")
        path = profiles.get(profile_guid)
        if path is None:
            errors.append(f"Actor {index}: definition asset GUID does not resolve.")
            continue
        actor["profile"] = str(path.relative_to(project))
        profile = path.read_text(encoding="utf-8-sig")
        actor["characterId"] = text_field(profile, "characterId")
        ids.append(actor["characterId"])
        if not actor["characterId"]:
            errors.append(f"Actor {index}: empty character identity.")
        motions = re.findall(r"^  - id:.*?(?=^  - id:|\Z)", profile, re.MULTILINE | re.DOTALL)
        actor["motions"] = len(motions)
        motion_ids: set[str] = set()
        for motion in motions:
            motion_id = re.search(r"^  - id:\s*(.*)$", motion, re.MULTILINE)[1].strip()
            if not motion_id or motion_id in motion_ids:
                errors.append(f"Actor {index}: empty or duplicate motion identity {motion_id!r}.")
            motion_ids.add(motion_id)
            clip = reference(motion, "clip", 4)
            verified = bool(re.search(r"^    bindingStatus:\s*['\"]?verified", motion, re.MULTILINE))
            resolved = file_id(clip) != 0 and clip.get("guid") in clips
            if verified and resolved:
                actor["verifiedMotions"] += 1
            elif verified:
                errors.append(f"Actor {index}: verified motion {motion_id} has an unresolved clip.")
        for name, unity_type in (("root", 1), ("animator", 95), ("controls", 114)):
            actor[name] = file_id(reference(entry, name, 4))
            if actor[name] not in objects or objects[actor[name]][0] != unity_type:
                errors.append(f"Actor {index}: {name} does not resolve to the expected scene object type.")
        controls = objects.get(actor["controls"], (0, ""))[1]
        if file_id(reference(controls, "animator", 2)) != actor["animator"]:
            errors.append(f"Actor {index}: controls animator differs from its registration.")
        actor["camera"] = file_id(reference(controls, "previewCamera", 2))
        if actor["camera"] not in objects or objects[actor["camera"]][0] != 20:
            errors.append(f"Actor {index}: preview camera does not resolve.")
        cameras.append(actor["camera"])
        if not text_field(entry, "renderContractEvidence", 4):
            errors.append(f"Actor {index}: render contract evidence is missing.")
        if actor["verifiedMotions"] == 0:
            errors.append(f"Actor {index}: no published verified motions.")
    if len(ids) != len(set(ids)):
        errors.append("Duplicate registered character identities.")
    if len(cameras) != len(set(cameras)):
        errors.append("Registered actors share a character-specific camera.")
    endministrator = [actor for actor in report["actors"] if actor["characterId"] == ENDMINISTRATOR]
    if len(endministrator) != 1 or endministrator[0]["verifiedMotions"] != 24:
        errors.append("Expected exactly one Endministrator registration with all 24 verified motions.")
    report["passed"] = not errors
    return report


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", type=Path, default=Path(__file__).resolve().parents[2] / "Tests~" / "ZMD_viewer" / "UnityProject")
    parser.add_argument("--scene", type=Path, default=Path(SCENE))
    parser.add_argument("--expected-actors", type=int, help="Explicit expected saved registration count, e.g. 2 after Seraph registration.")
    parser.add_argument("--report", type=Path, help="Optional JSON report path outside the distributable package.")
    args = parser.parse_args()
    project = args.project.resolve()
    scene = args.scene.resolve() if args.scene.is_absolute() else project / args.scene
    try:
        result = audit(project, scene, args.expected_actors)
    except (OSError, ValueError, KeyError) as error:
        result = {"schema": "zmd-viewer-saved-scene-audit-v1", "passed": False, "errors": [str(error)]}
    output = json.dumps(result, ensure_ascii=False, indent=2)
    if args.report:
        args.report.parent.mkdir(parents=True, exist_ok=True)
        args.report.write_text(output + "\n", encoding="utf-8")
    print(output)
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    sys.exit(main())
