"""Read-only probes and local transport for an independently installed HoDynamics."""

from copy import deepcopy
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys

from motion_host import CORE, HERE, digest, local_path
from motion_timing import keys, name, number, only, require


def file_in(root, path):
    target = (root / name(path, "path")).resolve(strict=True)
    require(target.is_relative_to(root) and target.is_file(), f"Expected a file in the workspace: {path}")
    return target


def read_json(path):
    def unique(pairs):
        obj = dict(pairs)
        require(len(obj) == len(pairs), f"Duplicate JSON key in {path.name}")
        return obj

    return json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=unique)


class Dynamics:
    def __init__(self, cfg):
        self.home = local_path(cfg.get("dynamics") or HERE.parent / "references/HoDynamics")
        py = self.home / ".venv" / ("Scripts/python.exe" if os.name == "nt" else "bin/python")
        self.python = os.getenv("HODYNAMICS_PYTHON") or (str(py) if py.is_file() else sys.executable)
        self.timeout = number(cfg.get("timeout", 900))
        require(self.timeout > 0, "Need a positive timeout")
        self.env = dict(os.environ, PYTHONDONTWRITEBYTECODE="1", PYTHONUTF8="1")
        for tool, key in (("unity", "HO_UNITY"), ("blender", "HO_BLENDER")):
            if cfg.get(tool):
                self.env.setdefault(key, str(local_path(cfg[tool])))

    def call(self, op, **options):
        require(op in ("schema", "inspect", "tune", "preview"), "Only read-only commands are supported")
        require(
            not set(options)
            - {
                "inputs",
                "plan",
                "rig",
                "animation",
                "armature",
                "fps",
                "sweep_pct",
                "speed_pct",
                "max_mm",
                "tries",
            },
            "Unsupported option",
        )
        require("plan" not in options or isinstance(options["plan"], dict), "Expected an inline plan")
        return self._run(op, options)

    def _run(self, op, options):
        script = self.home / "dynamics.py"
        require(script.is_file(), "HoDynamics not found. Pass --dynamics DIR or set HOLIVE_MOTION_DYNAMICS")
        data = json.dumps(dict(cmd=op, **options), ensure_ascii=False, allow_nan=False).encode()
        p = subprocess.run(
            [self.python, "-B", str(script), "run", "-"],
            input=data,
            cwd=self.home,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            env=self.env,
            timeout=self.timeout,
            creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0),
        )
        try:
            result = json.loads(p.stdout.decode("utf-8-sig"))
        except (UnicodeError, json.JSONDecodeError):
            raise ValueError(
                f"HoDynamics {op} failed. Check Python, NumPy and SciPy. "
                + p.stderr.decode("utf-8", "replace")[-450:]
            ) from None
        require(isinstance(result, dict), "Invalid engine response")
        require(
            p.returncode == 0 and result.get("ok") is True,
            result.get("error", f"HoDynamics {op} failed ({p.returncode})"),
        )
        if op == "verify":
            require(result.get("operation") == "integrity", "Unexpected verification operation")
            return result
        require(
            result.get("version") == "1.0" and result.get("engine_version", "").startswith("1.2."),
            "Unsupported HoDynamics API. Expected 1.2.x / recipe 1.0",
        )
        if op in ("tune", "preview", "apply"):
            require(result.get("action") == op, "Unexpected engine operation")
        return result

    def doctor(self, cfg):
        folder = local_path(cfg["engine"])
        missing = [f"HoMotion{part}.cs" for part in CORE if not (folder / f"HoMotion{part}.cs").is_file()]
        if not (HERE / "HoMotionWorker.cs").is_file():
            missing.append("HoMotionWorker.cs")

        def found(key):
            return Path(self.env.get(key) or "").is_file()

        ajian = Path(cfg.get("ajian") or "")
        blender = found("HO_BLENDER") or found("BLENDER_EXE") or bool(shutil.which("blender"))
        if not blender and os.name == "nt":
            base = Path(self.env.get("ProgramFiles", "")) / "Blender Foundation"
            blender = any(p.is_file() for p in base.glob("Blender */blender.exe"))
        details = dict(
            engine=str(folder),
            missing=missing,
            unity=found("HO_UNITY"),
            blender=blender,
            ajian=bool(
                cfg.get("ajian")
                and shutil.which(os.environ.get("AJIAN_NODE", "node"))
                and all(
                    (ajian / p).is_file()
                    for p in ("motion.py", "runtime/render.js", "model/synthetic.json", "movement/rig.py")
                )
            ),
        )
        result = dict(
            ok=not missing,
            readOnly=True,
            locate=True,
            detected=details,
            dynamics=dict(available=False, path=str(self.home), python=self.python),
        )
        try:
            schema = self.call("schema")
            require(
                8 in schema["substeps"] and {"npz", "glb"} <= set(schema["formats"]),
                "Missing GLB/NPZ or 8-step audit",
            )
            contract = read_json(self.home / "request.schema.json")
            require("oneOf" in contract and "recipe" in contract["$defs"], "Missing request schema")
            result["dynamics"].update(
                available=True,
                version=schema["engine_version"],
                formats=schema["formats"],
                substeps=schema["substeps"],
            )
        except (KeyError, TypeError, OSError, ValueError, subprocess.TimeoutExpired) as ex:
            result["dynamics"]["error"] = str(ex)
        guidance = dict(
            unity="Set HOLIVE_MOTION_UNITY to a Unity 6 editor for HoLive edits or .anim input",
            blender="Set HO_BLENDER for HoDynamics FBX. GLB/NPZ require no Blender",
            ajian="Configure an Ajian directory and Node for assisted interpolation only",
        )
        result["optionalSetup"] = [message for key, message in guidance.items() if not details[key]]
        return result


def inputs(root, take):
    """Resolve just data files. Runtime locations never come from a show or recipe."""
    paths = take.get("inputs")
    require(isinstance(paths, list) and paths, "No input files for this take")
    source, checks = {"inputs": []}, {}

    def resolve(item):
        if isinstance(item, str):
            item = {"path": item}
        only(item, "path sha256 bytes", "input")
        f = file_in(root, item["path"])
        sha = digest(f)
        if "sha256" in item:
            require(sha == item["sha256"], f"Input hash mismatch: {f.name}")
        if "bytes" in item:
            require(f.stat().st_size == item["bytes"], f"Input length mismatch: {f.name}")
        checks[f] = sha
        return str(f)

    source["inputs"] = [resolve(p) for p in paths]
    require(len(checks) == len(paths), "Duplicate motion input")
    if "rig" in take:
        source["rig"] = resolve(take["rig"])
    for field in ("armature", "animation"):
        if field in take:
            source[field] = take[field]
    if "inputFps" in take:
        source["fps"] = number(take["inputFps"])
    kinds = {Path(p).suffix.lower() for p in source["inputs"]}
    require(kinds <= {".glb", ".npz", ".fbx", ".anim", ".vmd"}, "Unsupported motion input")
    require("animation" not in source or kinds == {".glb"}, "Use animation only with GLB inputs")
    require("armature" not in source or kinds == {".fbx"}, "Use armature only with FBX inputs")
    require("fps" not in source or kinds == {".npz"}, "Use inputFps only with NPZ inputs")
    require("rig" not in source or kinds in ({".anim"}, {".vmd"}), "Rig applies to .anim or VMD only")
    for kind, ext in ((".anim", ".fbx"), (".vmd", ".pmx")):
        if kind in kinds:
            require(Path(source.get("rig", "")).suffix.lower() == ext, f"{kind} needs a matching {ext} rig")
    return source, checks


def inspect(engine, source, checks, mapping=None):
    result = engine.call("inspect", **source, plan={"mapping": mapping} if mapping else {})
    ordered = [a["actor"] for a in result["actors"]]
    require(ordered and len(ordered) == len(set(ordered)), "Ambiguous source actors")
    require(
        [r["sha256"] for r in result["inputs"]] == [checks[Path(p)] for p in source["inputs"]],
        "Source hashes differ from inspect",
    )
    if "rig" in source:
        require(
            all(r.get("rig_sha256") == checks[Path(source["rig"])] for r in result["inputs"]),
            "Reference rig hash differs from inspect",
        )
    require(ordered == [n for r in result["inputs"] for n in r["performers"]], "Actor order mismatch")
    return result


def verify_inputs(checks):
    for path, expected in checks.items():
        require(digest(path) == expected, f"Input changed during the probe: {path.name}")


def map_recipe(root, take):
    """Resolve selectors against the ORIGINAL roster before looking at the new input order."""
    roster = take.get("roster", [])
    require(
        isinstance(roster, list)
        and all(name(x, "original performer") for x in roster)
        and len(set(roster)) == len(roster),
        "Duplicate or invalid original roster",
    )
    raw = take.get("recipe", {})
    if isinstance(raw, str):
        raw = read_json(file_in(root, raw))
    require(isinstance(raw, dict), "Expected a source recipe or a saved tune/preview request")
    if "cmd" in raw:
        only(raw, "cmd inputs plan sweep_pct speed_pct tries max_mm animation rig armature fps", "saved request")
        require(
            raw["cmd"] in ("tune", "preview") and isinstance(raw.get("plan"), dict),
            "Only an inline plan from a tune/preview request can be used",
        )
        require(raw.get("animation", 0) == take.get("animation", 0), "Recipe animation index mismatch")
        raw = raw["plan"]
    plan = deepcopy(raw)
    only(
        plan,
        "version fast substeps actors sides frames seconds blend pins peaks protect mapping margin_mm "
        "layers preset amplitude power smooth torso ground hits rebound",
        "recipe",
    )
    require(str(plan.get("version", "1.0")) in ("1", "1.0"), "Unsupported recipe version")
    labels = set()
    count = take["frames"]
    rate = number(take["fps"])
    require(type(count) is int and count > 0 and rate > 0, "Invalid take clock")

    def resolve(x):
        if type(x) is int:
            require(1 <= x <= len(roster), f"Actor #{x} needs an original roster. Never use the new order")
            x = roster[x - 1]
        name(x, "source actor")
        require(not roster or x in roster, f"{x} is not on the original roster")
        labels.add(x)
        return x

    def selectors(row):
        if "actors" in row:
            values = row["actors"]
            require(isinstance(values, list) and values, "Expected actor selectors")
            row["actors"] = [resolve(s) for s in values]
            require(len(set(row["actors"])) == len(values), "Duplicate actor selector")
        require(row.get("sides", "LR") in ("L", "R", "LR"), "Unknown anatomical side")
        require(not ("frames" in row and "seconds" in row), "Conflicting time units")
        if "frames" in row:
            a, b = row["frames"]
            require(type(a) is int and type(b) is int and 0 <= a <= b < count, "Invalid source frame interval")
        if "seconds" in row:
            a, b = map(number, row["seconds"])
            require(0 <= a < b <= count / rate + 1e-7, "Invalid source second interval")
            row["seconds"] = [a, b]

    selectors(plan)
    for layer in plan.get("layers", []):
        only(layer, "actors sides frames seconds blend preset amplitude power smooth torso", "recipe layer")
        selectors(layer)
    for guard in plan.get("protect", []):
        if isinstance(guard, list):
            guard = dict(frames=guard)
        only(guard, "actors sides frames seconds", "protection")
        selectors(guard)
    for field in ("pins", "peaks", "hits"):
        require(all(type(f) is int and 0 <= f < count for f in plan.get(field, [])), f"Invalid {field}")
    contacts = deepcopy(take.get("contacts", []))
    for c in contacts:
        only(c, "name ends frames seconds", "source contact")
        selectors(c)
        require(c["ends"] and ("frames" in c or "seconds" in c), "Contact needs ends and a source range")
        # These are source guards. Caller converts any .hotake localSeconds and supplies its offset.
        for end in c["ends"]:
            only(end, "actor bone", "contact end")
            actor = end["actor"] = resolve(end["actor"])
            bone = name(end["bone"], "contact bone")
            side = "L" if bone.startswith("Left") else "R" if bone.startswith("Right") else "LR"
            guard = {k: c[k] for k in ("frames", "seconds") if k in c}
            plan.setdefault("protect", []).append(dict(guard, actors=[actor], sides=side))
    return plan, contacts, labels


def selection_plan(plan, loc, side, fast):
    require(
        not set(plan).intersection(("layers", "ground", "hits", "rebound", "torso")),
        "Layered, torso or ground recipe: inspect the remapped plan first. Supply its original guards separately",
    )
    who = loc["performer"]
    require(
        who in plan.get("actors", [who]) and set(side) <= set(plan.get("sides", "LR")),
        "Selection outside the source recipe's actor or side",
    )
    a, b = loc["sourceFrames"]
    if "frames" in plan or "seconds" in plan:
        first, last = plan["frames"] if "frames" in plan else keys(*plan["seconds"], loc["fps"])
        require(first <= a <= b <= last, "Selection outside the original recipe window")
    result = {k: plan[k] for k in ("mapping", "protect", "pins", "peaks", "margin_mm", "blend") if k in plan}
    result.update(version="1.0", actors=[who], sides=side, frames=[a, b], fast=fast, substeps=8)
    return result


def validate_goals(args):
    goals = {
        k: getattr(args, k) for k in ("sweep_pct", "speed_pct", "max_mm", "tries") if getattr(args, k) is not None
    }
    if args.preset:
        require(not goals, "Choose a preset or numeric goals, not both")
        require(args.preset != "lift" or args.side == "LR", "lift needs both arms")
    else:
        targets = [goals[k] for k in ("sweep_pct", "speed_pct") if k in goals]
        require(
            any(targets) and all(-100 <= x <= 1000 for x in targets),
            "Give a nonzero sweep or speed goal in [-100,1000], or a preset",
        )
        require(1 <= goals.get("tries", 6) <= 12, "Expected 1..12 tries")
        require(goals.get("max_mm", 1) > 0, "Expected a positive wrist limit")
    return goals


def try_preview(engine, source, info, plan, args):
    """Run one local candidate. A successful process alone is never an acceptance signal."""
    summary = dict(candidate=False, warnings=[])
    goals = validate_goals(args)
    if args.preset:
        plan = dict(plan, preset=args.preset)
    else:
        trial = engine.call("tune", **source, plan=plan, **goals)
        require(trial.get("read_only") is True and trial["inputs"] == info["inputs"], "Unexpected tune source")
        require(
            trial["goals"] == {k: v for k, v in goals.items() if k in ("sweep_pct", "speed_pct")}
            and trial["max_mm"] == goals.get("max_mm"),
            "Unexpected tuning goals or wrist limit",
        )
        summary["tune"] = {
            k: trial[k]
            for k in (
                "goals",
                "target_met",
                "recommended",
                "reason",
                "choice",
                "window",
                "tolerance_pct_points",
                "max_mm",
                "trials",
            )
        }
        summary["warnings"].extend(trial["warnings"])
        if not (trial.get("target_met") is True and trial.get("recommended") is True and trial.get("plan")):
            return dict(summary, reason=trial["reason"])
        selected = trial["plan"]
        require(
            {k: v for k, v in selected.items() if k not in ("amplitude", "power")} == plan,
            "The selected plan altered the selection or guards",
        )
        plan = selected
    probe = engine.call("preview", **source, plan=plan)
    require(probe.get("verified") is True, "Unverified preview")
    actual = probe["actors"]
    require(
        [x["actor"] for x in actual] == [x["actor"] for x in info["actors"]], "Unexpected preview actor order"
    )
    wanted = next(x for x in actual if x["actor"] == plan["actors"][0])
    require(not any(x["changed_frames"] for x in actual if x is not wanted), "Unselected performer changed")
    require(
        probe["frames"] == info["actors"][0]["frames"] and abs(probe["fps"] - info["actors"][0]["fps"]) < 1e-4,
        "Unexpected preview clock",
    )
    summary["warnings"].extend(probe.get("warnings", []))
    summary["warnings"] = list(dict.fromkeys(summary["warnings"]))
    summary.update(preview=probe, controls={k: plan[k] for k in ("preset", "amplitude", "power") if k in plan})
    if args.details:
        summary["plan"] = plan
    if args.preset == "neutral":
        require(not probe["changed"] and not wanted["changed_frames"], "Neutral baseline changed")
        return dict(summary, reason="baseline")
    if not probe["changed"] or not wanted["changed_frames"]:
        return dict(summary, reason="unchanged")
    audit = probe.get("subframe_audit") or {}
    if (
        audit.get("steps") != 8
        or audit.get("actors") != len(actual)
        or not audit.get("intermediate_times_checked")
    ):
        return dict(summary, reason="missing_subframe_audit")
    if (
        probe["new_or_worse_proxy_pairs"]
        or audit.get("risk")
        or wanted["frozen_wrist_displacement_mm"] > 0.02
        or wanted["root_and_leg_displacement_mm"] > 0.02
    ):
        return dict(summary, reason="source_risk")
    if not args.preset:
        for param, metric in (("sweep_pct", "local_sweep"), ("speed_pct", "speed_peak")):
            if param in goals:
                ratio = wanted[metric + "_ratio"]
                if (
                    ratio is None
                    or wanted[metric + "_count"] < (3 if param == "sweep_pct" else 1)
                    or abs((ratio - 1) * 100 - goals[param]) > trial["tolerance_pct_points"][param] + 0.001
                ):
                    return dict(summary, reason="preview_missed_goal")
        if "max_mm" in goals and wanted["max_wrist_travel_mm"] > goals["max_mm"] + 0.0001:
            return dict(summary, reason="wrist_limit")
    return dict(summary, candidate=True, reason="source_only")
