#!/usr/bin/env python3
"""Audit real unpack exporter output without claiming raw clips are playable."""
from __future__ import annotations

import argparse
from collections import Counter
import hashlib
import json
import math
from pathlib import Path
import re


def category(name: str) -> str:
    if "LookAtController" in name:
        return "ConstraintControl"
    if "_additive" in name or "onlycloth" in name or "_hair_" in name:
        return "SecondaryLayer"
    if "_to_" in name or name.endswith("_start") or name.endswith("_end"):
        return "Transition"
    for token, label in (("battle", "Battle"), ("uiteam", "Team"), ("relax", "Relax"),
                         ("weapon", "Weapon"), ("skill", "Skill"), ("equip", "Equipment"),
                         ("upgrade", "Upgrade"), ("walk", "Locomotion"), ("sprint", "Locomotion"),
                         ("run", "Locomotion"), ("ui_", "Overview")):
        if token in name:
            return label
    return "Other"


def inspect_clip(export: dict) -> dict:
    path = Path(export["output"])
    name = export["m_Name"]
    # Scan bounded byte blocks. C-level regex counting avoids interpreting the
    # hundreds of millions of ordinary YAML scalar lines in Python, and the
    # same pass computes the payload hash. A retained line tail prevents a
    # block boundary from hiding a curve, path, key or event record.
    digest = hashlib.sha256()
    paths: set[str] = set()
    unresolved_attributes: set[str] = set()
    curves = keys = values = 0
    duration = 0.0
    nonfinite = False
    last_nonempty = ""
    yaml_name = None
    events_seen = False
    event_fields: Counter = Counter()
    patterns = {
        "curve": re.compile(rb"(?m)^  - curve:"),
        "path": re.compile(rb"(?m)^    path:[ \t]*([^\r\n]*)"),
        "attribute": re.compile(rb"(?m)^    attribute:[ \t]*([^\r\n]*)"),
        "key": re.compile(rb"(?m)^        time:[ \t]*([^\r\n]+)"),
        "value": re.compile(rb"(?m)^        value:"),
        "name": re.compile(rb"(?m)^  m_Name:[ \t]*([^\r\n]*)"),
        "event": re.compile(rb"(?m)^(?:  - |    )(time|functionName|data|objectReferenceParameter|floatParameter|intParameter|messageOptions):"),
        "nonfinite": re.compile(rb":\s*(?:nan|[-+]?infinity)(?=\s|,|})", re.IGNORECASE),
    }
    with path.open("rb") as stream:
        pending = b""
        while True:
            block = stream.read(8 * 1024 * 1024)
            digest.update(block)
            data = pending + block
            if block:
                end = data.rfind(b"\n") + 1
                pending, data = data[end:], data[:end]
            else:
                pending = b""
            if data:
                stripped = data.rstrip()
                if stripped:
                    last_nonempty = stripped.rsplit(b"\n", 1)[-1].decode("utf-8-sig").strip()
                if yaml_name is None:
                    found = patterns["name"].search(data)
                    if found:
                        yaml_name = found[1].decode("utf-8-sig").strip().strip("\"'")
                curves += len(patterns["curve"].findall(data))
                values += len(patterns["value"].findall(data))
                for raw in patterns["path"].findall(data):
                    paths.add(raw.decode("utf-8-sig").strip().strip("\"'"))
                for raw in patterns["attribute"].findall(data):
                    attribute = raw.decode("utf-8-sig").strip().strip("\"'")
                    if attribute.startswith(("missed_", "script_", "typetree_")):
                        unresolved_attributes.add(attribute)
                times = patterns["key"].findall(data)
                keys += len(times)
                if times:
                    bound = max(map(float, times))
                    if math.isfinite(bound):
                        duration = max(duration, bound)
                    else:
                        nonfinite = True
                nonfinite |= patterns["nonfinite"].search(data) is not None
                if not events_seen:
                    event_start = data.find(b"  m_Events:")
                    event_data = data[event_start:] if event_start >= 0 else b""
                    events_seen = event_start >= 0
                else:
                    event_data = data
                for field in patterns["event"].findall(event_data):
                    event_fields[field.decode("ascii")] += 1
            if not block:
                break
    unresolved = sorted({p for p in paths if re.fullmatch(r"path_\d+", p)})
    problems = []
    if not curves or not keys:
        problems.append("empty-curves-or-keys")
    if keys != values:
        problems.append("key-value-count-mismatch")
    if unresolved:
        problems.append("unresolved-path-hashes")
    if unresolved_attributes:
        problems.append("unresolved-property-hashes")
    if nonfinite:
        problems.append("nonfinite-values")
    empty_events = last_nonempty == "m_Events: []"
    complete_events = bool(re.fullmatch(r"messageOptions: -?\d+", last_nonempty)) and event_fields["time"] > 0 \
        and len(set(event_fields.values())) == 1 and len(event_fields) == 7
    if not events_seen or not (empty_events or complete_events):
        problems.append("missing-exporter-terminal-footer")
    if yaml_name != name:
        problems.append("source-yaml-name-mismatch")
    return {
        "id": f"{export.get('source_asset_file')}:{export.get('m_PathID')}",
        "sourceName": name, "displayName": name, "category": category(name),
        "loop": bool(re.search(r"(?:loop|idle)", name, re.IGNORECASE)),
        "sourceBundle": export.get("source_bundle"), "sourceAssetFile": export.get("source_asset_file"),
        "sourcePathID": str(export.get("m_PathID")), "sourceClipPath": str(path.resolve()),
        "sha256": digest.hexdigest(), "bytes": path.stat().st_size,
        "curveCount": curves, "keyCount": keys, "uniquePathCount": len(set(paths)),
        "eventCount": event_fields["time"],
        "durationFromKeys": duration, "unresolvedPaths": unresolved,
        "unresolvedAttributes": sorted(unresolved_attributes),
        "extractionIssues": problems,
        "bindingStatus": "rejected-extraction" if problems else "extracted-needs-unity-bind-validation",
        "playable": False,
        "boundary": "Original source-rest transforms and FBX exported bind frames differ. Never apply raw local curves to the preview FBX or count extraction as successful playback.",
    }


def source_inventory(graph: dict, extracted: Path) -> tuple[list[dict], list[dict], list[str]]:
    """Associate an interrupted output with source identities, never infer completion.

    The graph is produced by the unpack workspace's existing original-file parser.
    This helper does not decode VFS, ACL, or rebuild original Transform paths.
    """
    records, present = [], []
    mapped_files: set[Path] = set()
    for item in graph["selected_clips"]:
        clip = item["clip"]
        # This is the established exporter's filename rule, not a name-based
        # character or rig compatibility heuristic.
        safe_name = re.sub(r'[<>:"/\\|?*\x00-\x1f]', "_", clip["name"])
        path = extracted / f"{safe_name}_{clip['path_id']}.anim"
        exists = path.is_file()
        record = {
            "sourceKey": clip["key"], "id": clip["key"], "sourceName": clip["name"],
            "sourcePathID": str(clip["path_id"]),
            "sourceAssetFile": clip["source_asset_file"], "sourceBundle": clip["source_bundle"],
            "containerPaths": item.get("container_paths", []),
            "category": category(clip["name"]),
            "rawExtractionStatus": "present-awaiting-structural-audit" if exists else "not-extracted",
            "playable": False,
        }
        records.append(record)
        if exists:
            mapped_files.add(path.resolve())
            present.append({"m_Name": clip["name"], "m_PathID": str(clip["path_id"]),
                            "source_asset_file": clip["source_asset_file"],
                            "source_bundle": clip["source_bundle"], "output": str(path.resolve())})
    unmapped = sorted(str(path.resolve()) for path in extracted.glob("*.anim") if path.resolve() not in mapped_files)
    return records, present, unmapped


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--export-report", type=Path)
    parser.add_argument("--source-graph", type=Path,
                        help="Existing EndfieldAnimationGraph JSON for source identity inventory")
    parser.add_argument("--extracted-directory", type=Path,
                        help="Audit interrupted outputs using the source graph; never reports a completed export")
    parser.add_argument("--character", required=True)
    parser.add_argument("--source-build", default="unspecified")
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    if not args.export_report and not (args.source_graph and args.extracted_directory):
        parser.error("Supply --export-report or both --source-graph and --extracted-directory")
    if args.export_report and args.extracted_directory:
        parser.error("Completed exporter reports and interrupted directories must be audited separately")
    inventory, unmapped = [], []
    if args.export_report:
        source = json.loads(args.export_report.read_text(encoding="utf-8-sig"))
        exports = source["exports"]
        if source.get("selected_clip_count") != len(exports) + source.get("failed_clip_count", 0):
            raise ValueError("Exporter terminal report does not account for every selected clip")
        status = "completed-export-with-rejections" if source.get("failed_clip_count", 0) else "completed-export"
    else:
        graph = json.loads(args.source_graph.read_text(encoding="utf-8-sig"))
        inventory, exports, unmapped = source_inventory(graph, args.extracted_directory)
        source = {"schema": graph.get("schema"), "bundle_file_count": graph.get("bundle_file_count")}
        status = "interrupted-export-inventory-only"
    entries = []
    for export in exports:
        try:
            entries.append(inspect_clip(export))
        except (OSError, UnicodeError, ValueError) as error:
            entries.append({"id": f"{export.get('source_asset_file')}:{export.get('m_PathID')}",
                            "sourceName": export["m_Name"], "sourcePathID": str(export["m_PathID"]),
                            "category": category(export["m_Name"]),
                            "sourceAssetFile": export.get("source_asset_file"), "sourceBundle": export.get("source_bundle"),
                            "sourceClipPath": export["output"], "playable": False,
                            "bindingStatus": "rejected-extraction", "extractionIssues": [str(error)]})
    by_identity = {(e.get("sourceAssetFile"), e["sourcePathID"]): e for e in entries}
    for record in inventory:
        entry = by_identity.get((record["sourceAssetFile"], record["sourcePathID"]))
        if entry:
            record["rawExtractionStatus"] = entry["bindingStatus"]
    counts = Counter(e["bindingStatus"] for e in entries)
    report = {
        "schema": "zmd-viewer-motion-catalog-v1", "characterToken": args.character,
        "sourceBuild": args.source_build,
        "sourceExportStatus": status,
        "sourceExportReport": str(args.export_report.resolve()) if args.export_report else None,
        "sourceExportReportSha256": hashlib.sha256(args.export_report.read_bytes()).hexdigest() if args.export_report else None,
        "sourceGraph": str(args.source_graph.resolve()) if args.source_graph else None,
        "sourceGraphSha256": hashlib.sha256(args.source_graph.read_bytes()).hexdigest() if args.source_graph else None,
        "sourceExporterSchema": source.get("schema"), "sourceBundleCount": source.get("bundle_file_count"),
        "terminalExportAccountingAvailable": bool(args.export_report),
        "exportedClipCount": len(entries),
        "failedClipCount": source.get("failed_clip_count", 0) if args.export_report else None,
        "playableClipCount": 0, "statusCounts": dict(counts),
        "categories": dict(Counter(e["category"] for e in entries)), "motions": entries,
        "sourceInventoryCount": len(inventory), "sourceInventory": inventory,
        "unmappedOutputFiles": unmapped,
    }
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"exported": len(entries), "statuses": dict(counts), "output": str(args.output.resolve())}))
    return 0 if entries else 1


if __name__ == "__main__":
    raise SystemExit(main())
