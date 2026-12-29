"""HoLive local motion tool. Commands emit one JSON result; batch paths are relative to the job file."""
import argparse
import contextlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import time
import uuid

sys.dont_write_bytecode = True
from motion_host import HERE, HIDDEN, Host, digest, load, local_path, pack, settings
from confidence_plan import propose, read_csv

POSES = dict(soft=[.26,.17,.23,.30,.34,.26], open=[.08,.03,.02,.04,.06,.65],
             point=[.74,.02,.90,.91,.90,.08], peace=[.74,.03,.025,.92,.91,.98],
             fist=[.85,.93,.95,.94,.93,.02], thumb=[0,.91,.93,.94,.93,.04])
OPERATIONS = ("hand", "heal", "smooth", "limit", "offset", "borrow", "plan", "confidence")
FIELDS = {"action", "source", "out", "take", "rig", "target", "times", "range", "strength",
          "fade", "at", "pin", "from", "reference_take", "stride", "ajian", "model", "fbx",
          "threshold", "max_gap", "fps", "bind", "keys", "solve", "draft", "pad", *OPERATIONS}


def path_at(base, s):
    if not isinstance(s, (str, Path)) or not str(s).strip():
        raise ValueError("Missing path")
    return local_path(base / Path(s).expanduser())


def shape(name):
    if name not in POSES:
        raise ValueError("Choose " + ", ".join(POSES))
    return list(POSES[name])


def span(job, key="range"):
    v = job.get(key)
    if not isinstance(v, (list, tuple)) or len(v) != 2 or min(v) < 0 or v[0] == v[1] or (key == "range" and v[0] > v[1]):
        raise ValueError("Expected --" + key + " START END in seconds")
    return list(map(float, v))


def make_plan(spec, job, base, report):
    ops = [op for op in OPERATIONS if spec.get(op) is not None and spec.get(op) is not False]
    if len(ops) != 1:
        raise ValueError("Choose exactly one of " + ", ".join("--" + k for k in OPERATIONS))
    op = ops[0]
    if spec.get("pin") and op != "heal":
        raise ValueError("--pin is for --heal")
    if spec.get("at") is not None and not spec.get("pin"):
        raise ValueError("--at needs --pin")
    if op == "plan":
        if any(k in spec for k in ("range", "fade", "strength", "target", "keys")):
            raise ValueError("Edit the plan's own timing, target and weight instead of passing layer flags")
        raw = spec[op]
        return raw if isinstance(raw, dict) else json.loads(load(path_at(base, raw)))
    if op == "confidence":
        if "fps" not in spec:
            raise ValueError("--confidence needs the source --fps")
        rows = read_csv(path_at(base, spec[op]))
        plan, notes = propose(rows, spec["fps"], spec.get("threshold", .25), spec.get("max_gap", .24),
                              spec.get("strength", .85))
        report["gaps"] = notes
        job["confidenceFrames"], job["confidenceFps"] = len(rows), spec["fps"]
        if not plan["layers"]:
            raise ValueError("No bounded short gaps. Inspect the gaps list first.")
        return plan
    start, end = span(spec)
    target = job["target"]
    strength = spec.get("strength", 1)
    fade = spec.get("fade", min(.12, .2 * (end - start)))
    if op == "borrow":
        job.update(action="borrow", range=[start, end], fade=fade, strength=strength, stride=spec.get("stride", 2),
                   referenceTake=spec.get("reference_take", ""))
        job["from"] = span(spec, "from")
        if type(job["stride"]) is not int or job["stride"] <= 0:
            raise ValueError("Use an integer --stride of one frame or greater")
        return None
    layer = dict(name=target + " · " + op, mode=op, target=target, start=start, end=end, fade=fade,
                 strength=strength, keys=[])
    if op in ("hand", "offset"):
        if op == "hand":
            names = spec[op].split(",") if isinstance(spec[op], str) else spec[op]
            v = [shape(x.strip()) for x in names]
        else:
            amount = [float(x) for x in spec[op]]
            v = [[0]*len(amount), amount, [0]*len(amount)]
        u = spec.get("keys") or ([.5] if len(v) == 1 else [i/(len(v)-1) for i in range(len(v))])
        layer["keys"] = [dict(u=x, values=y) for x, y in zip(u, v, strict=True)]
    elif op == "smooth":
        layer["radius"] = spec["smooth"]
    elif op == "heal":
        layer["fade"] = 0
        if spec.get("pin"):
            job.update(at=spec.get("at", .5*(start+end)), anchor=shape(spec["pin"]))
    return {"version": 1, "layers": [layer]}


def solve_local(plan, spec, config):
    # Keep normal inspections and edits on the standard library fast path.
    if not config.get("ajian"):
        raise ValueError("Set HOLIVE_MOTION_AJIAN to a local Ajian 6.3 folder")
    if not plan:
        raise ValueError("Use --ajian with keyed layers, not a borrowed dense track")
    os.environ["OPENBLAS_NUM_THREADS"] = "1"
    from ajian_candidate import engine, solve
    layers = plan["layers"]
    numbers = spec.get("solve") or [i+1 for i, l in enumerate(layers) if not l.get("muted") and
        (l["mode"] == "hand" or (l["mode"] in ["offset","pose"] and
         l["target"] in ["LeftWrist","RightWrist","Head","Neck"]))]
    if not numbers or any(n < 1 or n > len(layers) for n in numbers):
        raise ValueError("No matching solver layers. Use --solve with one-based layer numbers")
    with engine(config["ajian"]) as (rebuild, rig):
        return [dict(layer=n, **solve(layers[n-1], rebuild, rig)) for n in dict.fromkeys(numbers)]


def run_blender(config, take, fbx):
    exe = config.get("blender", "")
    if not Path(exe).is_file():
        raise FileNotFoundError("Set HOLIVE_MOTION_BLENDER to the Blender 4.5 executable")
    cmd = [str(exe), "--background", "--factory-startup", "--python-exit-code", "2",
           "--python", str(HERE / "export_fbx.py"), "--", str(take), "--out", str(fbx)]
    p = subprocess.run(cmd, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                       creationflags=HIDDEN, timeout=float(config.get("timeout", 240)))
    if p.returncode or not fbx.is_file():
        raise RuntimeError(p.stdout.decode("utf-8", "replace")[-1000:])


def outputs(spec, base):
    if "out" not in spec:
        raise ValueError("Choose a NEW --out path")
    path = path_at(base, spec["out"])
    if spec.get("action") == "export":
        if path.suffix.lower() not in (".fbx", ".anim", ".hotake"):
            raise ValueError("export expects a .fbx, .anim or .hotake destination")
        key = path.suffix.lower()[1:]
        files = {"take" if key=="hotake" else key: path}
    else:
        if path.suffix.lower() != ".anim":
            raise ValueError("edit expects --out file.anim")
        files = {"anim": path, "plan": path.with_suffix(".motion.json")}
        if spec.get("fbx"):
            files["fbx"] = path.with_suffix(".fbx")
    files["report"] = path.with_suffix(".report.json")
    for dst in files.values():
        if dst.exists() or dst.is_symlink() or Path(str(dst) + ".meta").exists():
            raise FileExistsError(f"Will not overwrite {dst}")
    return files


def commit(paths, files, report):
    # Create-only, rollback on partial output. The report is always the last file.
    created = []
    try:
        for key, dest in paths.items():
            dest.parent.mkdir(parents=True, exist_ok=True)
            with dest.open("xb") as out:
                created.append(dest)
                if key == "report":
                    out.write(pack(report))
                else:
                    with files[key].open("rb") as data:
                        shutil.copyfileobj(data, out)
            if key != "report" and digest(dest) != report["sha256"][key]:
                raise IOError("Output checksum mismatch")
    except BaseException:
        for p in reversed(created):
            p.unlink(missing_ok=True)
        raise


def stage(host, job, spec, base, report, rig):
    job["rig"] = rig
    source = path_at(base, spec["source"])
    host.inputs.mkdir(parents=True, exist_ok=True)
    variant = rig
    if "bind" in spec:
        bind = path_at(base,spec["bind"])
        if (source.suffix.lower() != ".fbx" or rig != "human" or bind.suffix.lower() != ".fbx"
                or bind == source or bind.is_relative_to(host.path)):
            raise ValueError("--bind needs a separate static FBX and a Humanoid FBX source")
        job["bind"], report["bindSha256"] = host.stage(bind,"rest")
        report["bind"] = str(bind)
        variant += "_" + report["bindSha256"][:20]
    job["source"], report["sourceSha256"] = host.stage(source,variant)
    for key, arg in (("reference","borrow"),("model","model")):
        if not spec.get(arg):
            continue
        ref = path_at(base,spec[arg])
        if ref.is_relative_to(host.path):
            raise ValueError("Keep inputs outside the disposable cache")
        if key == "model" and ref.suffix.lower() not in (".fbx", ".horig"):
            raise ValueError("--model expects a .fbx skeleton or calibrated .horig")
        profile = key=="model" and ref.suffix.lower()==".horig"
        if profile and rig!="human":
            raise ValueError(".horig is for Humanoid clips")
        job[key], report[key+"Sha256"] = host.stage(ref,"profile" if profile else rig) if ref != source else (job["source"],report["sourceSha256"])
        report[key] = str(ref)


def perform(host, spec, base):
    start = time.perf_counter()
    run = uuid.uuid4().hex
    report = {"ok": False, "source": spec.get("source") if isinstance(spec, dict) else None}
    files = {k: host.exchange/(run+s) for k,s in
             [("anim",".anim"),("plan",".json"),("fbx",".fbx"),("take",".hotake")]}
    try:
        if isinstance(spec,dict) and spec.get("action") == "contact":
            from contact_job import contact
            return contact(host, spec, base, perform, run_blender, stage, commit)
        if not isinstance(spec, dict) or set(spec) - FIELDS:
            raise ValueError("Invalid job or unknown keys " + str(sorted(set(spec) - FIELDS) if isinstance(spec, dict) else spec))
        action = spec.get("action", "edit")
        if action not in ("inspect","edit","export"):
            raise ValueError("Expected inspect, edit or export")
        source = path_at(base, spec["source"])
        report.update(action=action, source=str(source))
        if source.is_relative_to(host.path):
            raise ValueError("Keep inputs outside the disposable cache")
        target = spec.get("target", "RightDigits")
        job = dict(id=run, action=action, take=spec.get("take", ""), target=target, times=spec.get("times", []))
        paths = {} if action == "inspect" else outputs(spec, base)
        if any(p.is_relative_to(host.path) for p in paths.values()):
            raise ValueError("Keep outputs outside the disposable cache")
        if action != "edit" and any(k in spec for k in OPERATIONS):
            raise ValueError("Use edit to apply a modification")
        if action != "inspect":
            plan = make_plan(spec, job, base, report) if action == "edit" else {"version": 1, "layers": []}
            if action == "export" and "range" in spec:
                job["range"] = span(spec)
            if spec.get("draft"):
                if action != "edit" or spec.get("pad", .3) < 0:
                    raise ValueError("--draft applies to edits, with non-negative padding")
                job.update(draft=True, pad=spec.get("pad", .3))
                report["draft"] = True
            if spec.get("ajian") or spec.get("solve"):
                report["solver"] = solve_local(plan, spec, host.config)
            if plan and plan.get("layers"):
                target = plan["layers"][0].get("target") or target
            job.update(plan=json.dumps(plan, ensure_ascii=False, allow_nan=False),
                       name=next(iter(paths.values())).stem, fbx="fbx" in paths or "take" in paths)
            if action == "export" and "fps" in spec:
                if not job["fbx"] or not 1 <= spec["fps"] <= 240:
                    raise ValueError("--fps requires .fbx or .hotake and a rate from 1 to 240")
                job["sampleFps"] = float(spec["fps"])
            if job["fbx"] and not spec.get("model") and source.suffix.lower() != ".fbx":
                raise ValueError("Provide --model skeleton.fbx or .horig when sampling a .anim")
        rig = spec.get("rig", "generic" if target.startswith("bone:") else "human")
        if rig not in ("human", "generic"):
            raise ValueError("Choose --rig human or --rig generic")
        stage(host, job, spec, base, report, rig)
        host.cold = False
        result = host.call(job)
        report.update(cold=host.cold, engineMs=result["elapsedMs"], build=load(host.path/".build")[:16])
        if action == "inspect":
            report["clips"] = result["clips"]
            if result.get("samples"):
                report.update(target=target, samples=result["samples"])
            if spec.get("take"):
                report["take"] = result["take"]
        else:
            clip = next(c for c in result["clips"] if c["name"] == result["take"])
            clip.pop("targets", None)
            report.update(clip=clip, **{k:result[k] for k in ("changed","events","preserved","preservedKeys","layers","verified","sourceRange","maxOutside","maxChange","peakTime")})
            if "fbx" in paths:
                run_blender(host.config, files["take"], files["fbx"])
            if action == "edit" and result["maxChange"] < 1e-7:
                report["warning"] = "No measurable change at source frame times; check the selected interval and strength"
            report["sha256"] = {k:digest(files[k]) for k in paths if k != "report"}
            report["files"] = {k:str(p) for k,p in paths.items()}
        report["ok"] = True
        report["ms"] = round(1000*(time.perf_counter() - start),1)
        if paths:
            commit(paths, files, report)
            report["changed"] = len(report["changed"])
            report.pop("sha256")
            report.pop("sourceSha256",None)
            report.pop("gaps",None)
        return report
    except Exception as e:
        report.update(ok=False, error=str(e), ms=round(1000*(time.perf_counter() - start),1))
        report.pop("files",None)
        return report
    finally:
        for p in files.values():
            p.unlink(missing_ok=True)


def parser():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--config", help="Trusted local paths only, never read from a motion plan")
    sub=p.add_subparsers(dest="action",required=True)
    sub.add_parser("stop", help="Release this private Unity session")
    sub.add_parser("batch", help="Run independent jobs with one Unity startup").add_argument("list", type=Path)
    c=sub.add_parser("contact",help="Offline planted feet, palm or fingertip contact on the target rigs")
    c.add_argument("plan")
    c.add_argument("--out",required=True,help="A NEW folder, one take per actor plus a verification report")
    c.add_argument("--fbx",action="store_true",help="Also export motion-only FBX for each actor")
    c.add_argument("--anim",choices=["human","generic","both"],help="Also create reimported Unity clips")
    c.add_argument("--strict",action="store_true",help="Fail the command if any tolerance is missed")
    c.add_argument("--fit-reach",choices=["targets","placement"],
                   help="Opt in to fitting world hand targets or a static actor placement")
    c.add_argument("--limit-mm",type=float,help="Limit each fitted displacement, in mm")
    for action in ["inspect","edit","export"]:
        a=sub.add_parser(action, argument_default=argparse.SUPPRESS)
        a.add_argument("source")
        a.add_argument("--rig", choices=["human","generic"])
        a.add_argument("--take")
        a.add_argument("--bind",help="Static FBX for the source Humanoid T-pose")
        if action != "export":
            a.add_argument("--target", help="Default RightDigits, or a path starting with bone:")
        if action == "inspect":
            a.add_argument("--times", nargs="+", type=float)
            continue
        a.add_argument("--out", required=True)
        a.add_argument("--model", help="Target FBX skeleton or calibrated .horig for sampling")
        if action == "export":
            a.add_argument("--fps",type=float,help="Sample a .hotake or .fbx at 1–240 Hz")
            a.add_argument("--range", nargs=2, type=float, metavar=("START","END"))
            continue
        a.add_argument("--fbx", action="store_true", help="Also save motion-only FBX")
        a.add_argument("--draft", action="store_true", help="Bake a short excerpt around edits. Plan still uses source seconds.")
        a.add_argument("--pad", type=float, help="Context on each side of a draft in seconds, default 0.3")
        op=a.add_mutually_exclusive_group(required=True)
        op.add_argument("--plan")
        op.add_argument("--hand", help="Comma-separated " + ", ".join(POSES))
        op.add_argument("--offset", nargs="+", type=float)
        op.add_argument("--heal", action="store_true")
        op.add_argument("--smooth", type=int, metavar="RADIUS")
        op.add_argument("--limit", action="store_true")
        op.add_argument("--borrow", metavar="REFERENCE")
        op.add_argument("--confidence", metavar="CSV")
        a.add_argument("--range", nargs=2, type=float, metavar=("START","END"))
        a.add_argument("--strength", type=float)
        a.add_argument("--fade", type=float)
        a.add_argument("--keys", type=float, nargs="+", help="Normalized key positions for --hand or --offset")
        a.add_argument("--pin", choices=POSES)
        a.add_argument("--at", type=float, help="Anchor second for a pinned finger repair")
        a.add_argument("--from", nargs=2, type=float, metavar=("START","END"))
        a.add_argument("--reference-take")
        a.add_argument("--stride", type=int)
        a.add_argument("--fps", type=float)
        a.add_argument("--threshold", type=float)
        a.add_argument("--max-gap", type=float)
        a.add_argument("--ajian", action="store_true", help="Solve eligible layers locally")
        a.add_argument("--solve", nargs="+", type=int, help="Explicit one-based Ajian layer numbers")
    return p


def main():
    args=vars(parser().parse_args())
    host=Host(settings(args.pop("config",None)))
    def dispatch(job,base):
        # The contact adapter acquires a host only if there is a clip to sample.
        if isinstance(job,dict) and job.get("action")=="contact":
            return perform(host,job,base)
        with host.session():
            return perform(host,job,base)
    if args["action"]=="stop":
        with host.session():
            host.stop()
        return {"ok":True,"stopped":True}
    if args["action"]=="batch":
        path=args["list"].resolve()
        jobs=json.loads(load(path))
        if not isinstance(jobs,list) or not jobs:
            raise ValueError("Expected a non-empty JSON array")
        results=[dispatch(item,path.parent) for item in jobs]
        return {"ok":all(r["ok"] for r in results),"jobs":results}
    return dispatch(args,Path.cwd())


if __name__=="__main__":
    try:
        with contextlib.redirect_stdout(sys.stderr):
            result=main()
    except Exception as e:
        result={"ok":False,"error":str(e)}
    print(json.dumps(result, ensure_ascii=False, allow_nan=False))
    raise SystemExit(0 if result["ok"] else 1)
