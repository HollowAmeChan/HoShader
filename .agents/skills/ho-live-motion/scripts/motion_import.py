"""Archive the checked outputs of ho_motion.py edit/contact, without calling a second solver."""

from pathlib import Path
import math
import shutil

from motion_dynamics import file_in, read_json
from motion_host import digest
from motion_timing import name, number, require
from motion_versions import write_new


def collect(root, args, data):
    path = file_in(root, args.report)
    source = file_in(root, args.source)
    report = read_json(path)
    kind = report["action"]
    require(
        kind in ("edit", "contact") and report["ok"] is True and report["verified"] is True,
        "Expected an accepted edit or contact disk report",
    )
    archive = data / "bundle"
    archive.mkdir()
    checks = {}

    def remember(file, sha):
        require(digest(file) == sha, f"Input drift: {file.name}")
        checks[file] = sha

    # Only hashed siblings can enter the archive. Never follow a path from a copied report.
    def copy(key):
        filename = Path(report["files"][key]).name
        src = file_in(root, str(path.parent / filename))
        require(src.parent == path.parent and not (archive / filename).exists(), "Invalid or duplicate output")
        with src.open("rb") as f, (archive / filename).open("xb") as dest:
            shutil.copyfileobj(f, dest)
        require(digest(archive / filename) == report["sha256"][key], f"Output drift: {filename}")
        return filename

    write_new(data / "report.json", report)
    warnings = []
    pending = ["retarget", "contact", "costume", "stagePlayback"]
    if kind == "edit":
        require(
            report.get("changed") and number(report["maxChange"]) > 0 and number(report["maxOutside"]) == 0,
            "Edit is empty or changed protected samples",
        )
        remember(source, report["sourceSha256"])
        actor = name(args.actor, "source actor")
        clip = report["clip"]
        start, end = map(number, report["sourceRange"])
        out = copy("anim")
        plan = read_json(archive / copy("plan"))
        rate = number(clip["fps"])
        total = 1 + round(number(clip["seconds"]) * rate)
        full = abs(start) < 1e-5 and abs(end - number(clip["seconds"])) < 1e-5
        layers = [x for x in plan["layers"] if not x.get("muted")]
        require(layers, "Missing active layers")
        a = min(number(x["start"]) for x in layers)
        b = max(number(x["end"]) for x in layers)
        bounds = [max(0, math.floor(a * rate + 1e-4)), min(total - 1, math.ceil(b * rate - 1e-4))]
        rig = report.get("bindSha256")
        if rig:
            require(args.rig, "Supply the original --rig")
        if args.rig:
            ref = file_in(root, args.rig)
            rig = rig or digest(ref)
            remember(ref, rig)
    else:
        require(not args.rig, "Use the bind and model recorded in contact.json")
        require(
            report["met"] is True and report.get("playback", {}).get("met") is True,
            "Contact requires checks on the written animation",
        )
        for key in report["sha256"]:
            copy(key)
        stage = read_json(archive / "stage.json")
        plan = read_json(archive / "contact.json")
        selected = [s for s in stage["actors"] if s["actor"] == args.actor]
        require(len(selected) == 1 and stage["met"] is True, "Missing, ambiguous or unverified contact actor")
        selected = selected[0]
        actor = selected["actor"]
        require(
            set(report["input"]) == set(plan["actors"]) == {a["actor"] for a in stage["actors"]},
            "Contact roster changed",
        )
        for label, record in report["input"].items():
            spec = plan["actors"][label]
            for field in ("source", "model", "bind"):
                if field + "Sha256" in record:
                    member = file_in(root, str(path.parent / spec[field]))
                    remember(member, record[field + "Sha256"])
                    if field == "source" and label == actor:
                        require(source == member, "Contact source differs from the selected actor")
        # Keep a portable version of the input paths next to the original, checksummed export.
        for spec in plan["actors"].values():
            for field in ("source", "model", "bind"):
                if field in spec:
                    spec[field] = file_in(root, str(path.parent / spec[field])).relative_to(root).as_posix()
        write_new(data / "workspace-plan.json", plan)
        record = report["input"][actor]
        rig = record.get("bindSha256") or record.get("modelSha256")
        out = selected.get("human") or selected.get("generic") or selected["take"]
        require(out in report["sha256"] and report["files"][out] == out, "Missing contact take")
        rate, total = number(selected["fps"]), selected["samples"]
        bounds = [0, total - 1]
        clip = record.get("clip", {})
        full = (
            abs(number(clip.get("fps", 0)) - rate) < 1e-4
            and abs(number(clip.get("seconds", -1)) - number(selected["duration"])) < 1e-5
            and abs(number(record.get("sourceRange", [0])[0])) < 1e-5
        )
        if len(report["input"]) > 1:
            warnings.append("Group contact retained as one bundle. Do not detach a single participant.")
    require(
        type(total) is int and total > 0 and rate > 0 and 0 <= bounds[0] <= bounds[1] < total,
        "Invalid clip range",
    )
    if not full:
        warnings.append("Trimmed or resampled. Review only, no direct placement.")
    return dict(
        tool=kind,
        source=source.relative_to(root).as_posix(),
        actor=actor,
        file="bundle/" + out,
        rigSha256=rig,
        frames=total,
        fps=rate,
        editedFrames=bounds,
        fullLength=full,
        grouped=kind == "contact" and len(report["input"]) > 1,
        warnings=warnings,
        pending=pending,
    ), checks
