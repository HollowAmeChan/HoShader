"""HoLive motion lookup and optional, read-only HoDynamics previews."""

import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys

from motion_host import settings, local_path
from motion_timing import locate, name, number, only, require
from motion_dynamics import (
    Dynamics,
    file_in,
    inputs,
    inspect,
    map_recipe,
    read_json,
    selection_plan,
    try_preview,
    validate_goals,
    verify_inputs,
)


def catalog_source(root, row):
    """Use a delivery index as provenance. Its actor order belongs to the original recipe."""
    only(row, "catalog take order actors clips recipe contacts", "catalog take")
    catalog = read_json(file_in(root, row["catalog"]))
    match = [x for x in catalog["takes"] if x["take"] == row["take"]]
    require(len(match) == 1, "Missing or duplicate catalog take")
    entry = match[0]
    require(entry.get("approved_for_workflow", True) is True, "Select an approved catalog take")
    cast = entry["actors"]
    labels = [a["name"] for a in cast]
    require([a["id"] for a in cast] == list(range(1, len(cast) + 1)), "Unknown original cast order")
    if "order" in row:
        order = row["order"]
        require(
            isinstance(order, list) and sorted(order) == sorted(labels), "Expected all catalog NPZ performers"
        )
        files = [cast[labels.index(x)]["rig"] for x in order]
    else:
        files = [entry["glb"]]
    return dict(
        row,
        roster=labels,
        frames=catalog["samples"],
        fps=catalog["fps"],
        inputs=files,
        catalogFbx={a["name"]: a["fbx"]["sha256"] for a in cast if "fbx" in a},
        catalogMeta={a["name"]: a["fbx_meta"]["sha256"] for a in cast if "fbx_meta" in a},
    )


def show_data(root, path):
    show = read_json(file_in(root, str(path)))
    only(show, "version sections clock takes parts cast snapshot", "show")
    require(type(show.get("version")) is int and show["version"] == 1, "Expected show version 1")
    if "snapshot" in show:
        require("parts" not in show, "Choose snapshot or parts")
        shot = read_json(file_in(root, show["snapshot"]))
        require(shot["version"] == 1, "Unsupported snapshot version")
        show["parts"] = shot["parts"]
    aliases = {}
    for key, take in show.setdefault("takes", {}).items():
        name(key, "take ID")
        if "catalog" in take:
            take = show["takes"][key] = catalog_source(root, take)
        else:
            only(
                take,
                "fps frames actors clips roster inputs animation inputFps armature rig recipe contacts",
                "take",
            )
        actors = take["actors"]
        require(
            isinstance(actors, dict)
            and actors
            and all(name(k, "role") and name(v, "performer") for k, v in actors.items()),
            "Expected a role to source actor map",
        )
        require(len(set(actors.values())) == len(actors), "Two roles cannot silently edit the same performer")
        clips = take.get("clips", [key])
        require(isinstance(clips, (list, dict)) and clips, "Expected clip identifiers")
        for clip in clips:
            require(name(clip, "clip") not in aliases, f"Ambiguous source for {clip}")
            if isinstance(clips, dict):
                ref = clips[clip]
                only(ref, "performer sha256 metaSha256", "clip provenance")
                require(ref["performer"] in actors.values(), "Unknown bound source performer")
                for field in ("sha256", "metaSha256"):
                    if field in ref:
                        require(
                            len(ref[field]) == 64 and all(c in "0123456789abcdef" for c in ref[field]),
                            "Expected a lowercase SHA-256 for the linked asset",
                        )
            aliases[clip] = key
    return show, aliases


def fingerprint(data):
    return hashlib.sha256(
        json.dumps(data, sort_keys=True, separators=(",", ":"), allow_nan=False, ensure_ascii=False).encode()
    ).hexdigest()


def source_context(location, roster):
    """A source-only collision comparison needs every named partner in sync throughout."""
    issues = set(location["blocked"])
    missing = set()
    if not roster:
        issues.add("unknown_roster")
    elif len(roster) < 2:
        issues.add("single_performer")
    for span in location["spans"]:
        cast = [span, *span["neighbours"]]
        performers = set()
        for row in cast:
            issues.update(row.get("review", []))
            if not row.get("actor"):
                issues.add("unbound_actor")
            part = row["main"][0]
            if part.get("capturedPath") is False:
                issues.add("travel_not_captured")
            if part.get("take") == location.get("take") and part.get("performer"):
                performers.add(part["performer"])
        missing.update(set(roster or []) - performers)
    if missing:
        issues.add("incomplete_cast")
    return dict(
        scope="source_skeletons_only",
        aligned=not issues,
        issues=sorted(issues),
        missingPerformers=sorted(missing),
        audited=False,
    )


def set_context(report, roster):
    status = source_context(report["location"], roster)
    report["sourceProxy"] = status
    if not status["aligned"] and "neighbourMotionMismatch" not in report["pending"]:
        report["pending"].append("neighbourMotionMismatch")
    elif status["aligned"] and "neighbourMotionMismatch" in report["pending"]:
        report["pending"].remove("neighbourMotionMismatch")


def neighbours_unavailable(report, args):
    return args.require_neighbours and not report["sourceProxy"]["aligned"]


def probe(args):
    if args.action == "doctor":
        from motion_capture import installation
        cfg = settings(args.config)
        if args.flowhmr:
            cfg["flowhmr"] = args.flowhmr
        result = runtime(args).doctor(cfg)
        result["flowhmr"] = installation(cfg)
        return result
    path = local_path(args.show) if hasattr(args, "show") else None
    root = local_path(args.workspace) if args.workspace else path.parent if path else Path.cwd().resolve()
    if args.action == "inspect":
        source, checks = inputs(
            root,
            {
                k: v
                for k, v in vars(args).items()
                if k in ("inputs", "rig", "animation", "armature", "inputFps") and v is not None
            },
        )
        info = inspect(runtime(args), source, checks)
        verify_inputs(checks)
        return dict(info, readOnly=True)

    show, aliases = show_data(root, path)
    loc = locate(show, args, aliases)
    report = dict(
        ok=True,
        readOnly=True,
        action=args.action,
        location=loc,
        candidate=False,
        finalCastVerified=False,
        pending=["retarget", "contact", "costume", "stagePlayback"],
    )
    if "take" not in loc:
        set_context(report, None)
        return dict(report, reason="ambiguous_source", ok=args.action == "locate")
    take = show["takes"][loc["take"]]
    recipe, contacts, labels = map_recipe(root, take)
    labels.update(take["actors"].values())
    if "roster" in take:
        require(labels <= set(take["roster"]), "Actor missing from original roster")
    report.update(
        originalRoster=take.get("roster"),
        contacts=contacts,
        roles=take["actors"],
        recipeHash=fingerprint(recipe),
        protections=len(recipe.get("protect", [])),
        pins=recipe.get("pins", []),
    )
    if args.details:
        report["mappedRecipe"] = recipe
    if "layers" in recipe:
        loc["blocked"].append("layered_recipe")
    set_context(report, take.get("roster"))
    if args.action == "locate":
        return report
    if loc["blocked"]:
        return dict(report, reason="ambiguous_source", ok=False)
    if take.get("roster") and neighbours_unavailable(report, args):
        return dict(report, reason="neighbours_unavailable", ok=False)
    require(args.frame is None, "Use a time interval to preview. --frame is for locating a single sample")
    validate_goals(args)
    plan = selection_plan(recipe, loc, args.side, args.fast)
    source, checks = inputs(root, take)
    rig_sha = loc["spans"][0]["main"][0].get("rigSha256")
    if rig_sha:
        require("rig" in source and checks[Path(source["rig"])] == rig_sha, "Reference rig hash mismatch")
    engine = runtime(args)
    info = inspect(engine, source, checks, plan.get("mapping"))
    order = [a["actor"] for a in info["actors"]]
    require(labels <= set(order), "Missing a performer required by the cast, guards or contacts")
    if "roster" in take:
        require(set(take["roster"]) == set(order), "Performer set differs from the original roster")
    for a in info["actors"]:
        require(
            take["frames"] == a["frames"] and abs(number(take["fps"]) - a["fps"]) < 1.0e-4,
            "Source clock differs from the manifest",
        )
    report.update(
        engine=info["engine_version"],
        inputs=info["inputs"],
        currentRoster=order,
        sourceActorIndex=order.index(loc["performer"]) + 1,
    )
    set_context(report, order)
    if neighbours_unavailable(report, args):
        return dict(report, reason="neighbours_unavailable", ok=False)
    if args.details:
        report["inspect"] = info["actors"]
        # Keep reproducible selection + controls, never local executables or output paths.
        report["showHash"] = fingerprint(show)
        report["request"] = {
            key: value for key, value in vars(args).items() if key in PREVIEW_FIELDS and value is not None
        }
    try:
        result = try_preview(engine, source, info, plan, args)
    finally:
        verify_inputs(checks)
    report.update(result)
    audit = result.get("preview", {}).get("subframe_audit") or {}
    report["sourceProxy"]["audited"] = (
        audit.get("actors") == len(order)
        and audit.get("steps") == 8
        and audit.get("intermediate_times_checked", 0) > 0
    )
    report["ok"] = report["candidate"] or report["reason"] == "baseline"
    if report["warnings"] or len(order) < 2:
        report["pending"].append("reviewWarningsAndNeighbours")
    return report


def runtime(args):
    cfg = settings(args.config)
    if args.dynamics:
        cfg["dynamics"] = args.dynamics
    return Dynamics(cfg)


PREVIEW_FIELDS = (
    "role",
    "slot",
    "seconds",
    "show_frames",
    "section",
    "occurrence",
    "side",
    "preset",
    "fast",
    "require_neighbours",
    "sweep_pct",
    "speed_pct",
    "max_mm",
    "tries",
)


def parser():
    p = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    sub = p.add_subparsers(required=True, dest="action")
    for command in ("doctor", "inspect", "locate", "preview"):
        q = sub.add_parser(command, allow_abbrev=False)
        if command != "locate":
            q.add_argument("--config", help="Local HoLive Motion config file")
            q.add_argument("--dynamics", help="Trusted unpacked HoDynamics directory")
        if command == "doctor":
            q.add_argument("--flowhmr", help="Trusted FlowHMR-Windows directory")
            continue
        q.add_argument(
            "--workspace", help="Root for all project data. Defaults to show directory, or cwd for inspect"
        )
        if command == "inspect":
            q.add_argument("inputs", nargs="+")
            q.add_argument("--rig")
            q.add_argument("--animation", type=int)
            q.add_argument("--armature")
            q.add_argument("--input-fps", dest="inputFps", type=number, help="Only for an NPZ without a clock")
            continue
        q.add_argument("show")
        q.add_argument("--details", action="store_true", help="Include full remapped plans")
        actor = q.add_mutually_exclusive_group(required=True)
        actor.add_argument("--role", help="Stable choreography slot name")
        actor.add_argument("--slot", type=int, help="Zero-based stage slot from an explicit cast link")
        window = q.add_mutually_exclusive_group(required=True)
        window.add_argument("--seconds", nargs=2, metavar=("START", "END"), help="Show seconds [start,end)")
        window.add_argument(
            "--show-frames", nargs=2, type=int, metavar=("START", "END"), help="Show frames [start,end)"
        )
        window.add_argument("--section")
        q.add_argument("--occurrence", type=int, help="One-based section occurrence")
        if command == "locate":
            window.add_argument("--frame", type=int, help="A single show frame at clock.fps")
        else:
            q.set_defaults(frame=None)
            q.add_argument("--side", choices=["L", "R", "LR"], required=True, help="Performer's own side")
            q.add_argument("--preset", choices="wide punch stage lift calm soften neutral".split())
            q.add_argument("--fast", action="store_true", help="Use short-window statistics")
            q.add_argument(
                "--require-neighbours",
                action="store_true",
                help="Require a complete synchronized multi-performer source before preview",
            )
            q.add_argument("--sweep-pct", type=number)
            q.add_argument("--speed-pct", type=number)
            q.add_argument("--max-mm", type=number)
            q.add_argument("--tries", type=int)
    return p


def main():
    args = parser().parse_args()
    try:
        result = probe(args)
        output = json.dumps(result, ensure_ascii=False, allow_nan=False)
    except (
        ValueError,
        TypeError,
        KeyError,
        AttributeError,
        IndexError,
        OverflowError,
        OSError,
        subprocess.TimeoutExpired,
    ) as ex:
        result = dict(ok=False, readOnly=True, action=args.action, candidate=False, error=str(ex))
        output = json.dumps(result, ensure_ascii=False)
    sys.stdout.buffer.write((output + "\n").encode("utf-8"))
    return 0 if result["ok"] else 1


if __name__ == "__main__":
    sys.exit(main())
