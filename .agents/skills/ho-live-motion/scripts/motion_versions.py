"""Create-only motion candidates. A manifest is the last file, never a mutable 'current' pointer."""

import json
import os
from pathlib import Path
import tempfile

from motion_dynamics import file_in, inputs, read_json, verify_inputs
from motion_host import digest
from motion_probe import PREVIEW_FIELDS, fingerprint, parser as probe_parser, probe, runtime, show_data
from motion_timing import only, require


def write_new(path, data):
    payload = (json.dumps(data, ensure_ascii=False, allow_nan=False, indent=2) + "\n").encode()
    with path.open("xb") as f:
        f.write(payload)


def destination(root, name):
    path = (root / name).resolve()
    require(path != root and path.is_relative_to(root), "Choose a new output inside the workspace")
    require(not os.path.lexists(path) and not os.path.lexists(str(path) + ".meta"), f"Will not overwrite {path}")
    require("assets" not in (s.casefold() for s in path.parts), "Keep candidate data outside Unity Assets")
    return path


def files_in(folder):
    result = {}
    for f in sorted(folder.rglob("*")):
        require(not f.is_symlink() and f.resolve().is_relative_to(folder), "Unexpected link in candidate")
        if f.is_file():
            result[f.relative_to(folder).as_posix()] = digest(f)
    return result


def build_take(root, out, generate):
    dest = destination(root, out)
    dest.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix=".ho-take-", dir=dest.parent) as tmp:
        data = Path(tmp).resolve() / "data"
        data.mkdir()
        meta, checks = generate(data)
        checksums = files_in(data)
        verify_inputs(checks)
        sources = {p.relative_to(root).as_posix(): sha for p, sha in checks.items()}
        meta.update(version=1, inputs=sources, sha256=checksums, finalCastVerified=False)
        require(meta["file"] in checksums and meta["source"] in sources, "Missing candidate or source")
        require(checksums[meta["file"]] != sources[meta["source"]], "Output equals the original input")
        meta["id"] = fingerprint(meta)
        write_new(data.parent / "take.json", meta)
        # Exclusive mkdir also covers a second worker winning the same name during generation.
        dest.mkdir()
        try:
            data.rename(dest / "data")
            (data.parent / "take.json").rename(dest / "take.json")
        except BaseException:
            if not data.exists():
                (dest / "data").rename(data)
            dest.rmdir()
            raise
    return summary(dest / "take.json", meta)


def summary(path, meta):
    return dict(
        ok=True,
        id=meta["id"],
        take=str(path),
        action=meta["tool"],
        file=str(path.parent / "data" / meta["file"]),
        actor=meta["actor"],
        sha256=meta["sha256"][meta["file"]],
        verified=True,
        fullLength=meta["fullLength"],
        warnings=meta["warnings"],
        finalCastVerified=False,
    )


def check_take(root, path):
    path = file_in(root, path)
    meta = read_json(path)
    ident = meta.pop("id")
    require(meta.get("version") == 1 and fingerprint(meta) == ident, "Modified or invalid take manifest")
    meta["id"] = ident
    folder = path.parent / "data"
    require(not folder.is_symlink() and folder.resolve().is_relative_to(root), "Invalid candidate directory")
    require(files_in(folder) == meta["sha256"], "Candidate or evidence changed")
    verify_inputs({file_in(root, k): v for k, v in meta["inputs"].items()})
    return meta


def repeat_preview(root, args, show, approved):
    """Rebuild the invocation from data-only switches. The saved plan is never executed as a job."""
    require(
        approved.get("action") == "preview"
        and approved.get("readOnly") is True
        and approved.get("ok") is True
        and approved.get("candidate") is True
        and approved.get("sourceProxy", {}).get("audited") is True,
        "Expected an accepted preview candidate",
    )
    require(approved.get("showHash") == fingerprint(show), "Show changed or preview lacks --details")
    request = approved["request"]
    only(request, " ".join(PREVIEW_FIELDS), "preview request")
    argv = ["preview", str(file_in(root, args.show)), "--workspace", str(root), "--details"]
    for field, value in request.items():
        if field in ("seconds", "show_frames"):
            require(isinstance(value, list) and len(value) == 2, "Expected two time values")
        elif field in ("fast", "require_neighbours"):
            require(type(value) is bool, "Expected a preview flag")
        else:
            require(type(value) in (int, float, str), "Expected one scalar preview argument")
        if value is False:
            continue
        argv.append("--" + field.replace("_", "-"))
        if value is not True:
            argv.extend(str(x) for x in (value if isinstance(value, list) else [value]))
    try:
        p = probe_parser().parse_args(argv)
    except SystemExit:
        raise ValueError("Invalid preview arguments") from None
    require(Path(p.workspace) == root and Path(p.show) == file_in(root, args.show), "Preview path changed")
    p.config, p.dynamics = args.config, args.dynamics
    fresh = probe(p)
    require(fresh["ok"] and fresh["candidate"] and fresh["sourceProxy"]["audited"], "Preview no longer passes")
    require(approved["request"] == fresh["request"], "Preview switches changed")
    # Includes the exact tune winner, protected spans, pins, input order, metric window and pending warnings.
    for r in (approved, fresh):
        for key in ("elapsed_seconds", "compute_seconds"):
            r["preview"].pop(key, None)
    require(fingerprint(approved) == fingerprint(fresh), "Replayed preview differs from approval")
    return fresh


def verify_bundle(engine, bundle):
    result = engine._run("verify", dict(bundle=str(bundle)))
    require(
        result.get("verified") is True
        and result.get("changed") is True
        and Path(result["bundle"]).resolve() == bundle,
        "Unverified HoDynamics bundle",
    )
    return {k: result[k] for k in ("verified", "changed", "operation", "files")}


def apply_dynamics(root, args, data):
    show, _ = show_data(root, file_in(root, args.show))
    approved = read_json(file_in(root, args.preview))
    current = repeat_preview(root, args, show, approved)
    loc = current["location"]
    source, checks = inputs(root, show["takes"][loc["take"]])
    plan = current["plan"]
    engine = runtime(args)
    bundle = data / "bundle"
    result = engine._run("apply", dict(source, plan=plan, out=str(bundle)))
    verify_inputs(checks)
    require(result["verified"] is True and Path(result["bundle"]).resolve() == bundle, "Apply failed")
    for key in (
        "changed",
        "frames",
        "fps",
        "window",
        "actors",
        "warnings",
        "engine_version",
        "subframe_audit",
        "new_or_worse_proxy_pairs",
    ):
        require(result.get(key) == current["preview"].get(key), f"Apply no longer matches preview: {key}")
    verified = verify_bundle(engine, bundle)
    report = read_json(bundle / "report.json")
    require(
        report["action"] == "apply"
        and report["inputs"] == current["inputs"]
        and report["plan"] == plan == read_json(bundle / "recipe.json"),
        "Wrong bundle inputs or recipe",
    )
    who = loc["performer"]
    matches = [i for i, f in enumerate(report["inputs"]) if who in f["performers"]]
    require(len(matches) == 1 and len(report["outputs"]) == len(source["inputs"]), "Ambiguous output")
    index = matches[0]
    original = Path(source["inputs"][index])
    output = report["outputs"][index]
    check = output.get("check", {})
    require(not check.get("poor_fit"), "Poor Humanoid fit in the selected motion")
    if original.suffix.lower() == ".anim":
        require(
            check["frames"] == report["frames"]
            and check["root_leg_mm_max"] <= 0.02
            and check["protected_mm_max"] <= 0.02,
            "Written Humanoid output drifted",
        )
    require(
        output["file"] == original.name and digest(bundle / original.name) == output["sha256"], "Wrong output"
    )
    write_new(data / "preview.json", current)
    write_new(data / "integrity.json", verified)
    write_new(data / "show.json", show)
    return dict(
        tool="HoDynamics",
        actor=who,
        role=loc["spans"][0]["role"],
        source=original.relative_to(root).as_posix(),
        file="bundle/" + original.name,
        rigSha256=checks.get(Path(source["rig"])) if "rig" in source else None,
        fps=report["fps"],
        frames=report["frames"],
        editedFrames=loc["sourceFrames"],
        fullLength=True,
        warnings=current["warnings"],
        pending=current["pending"],
    ), checks
