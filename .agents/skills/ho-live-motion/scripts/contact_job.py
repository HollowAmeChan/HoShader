"""File adapter for one offline contact solve. No scene or editor extension needed."""
from contextlib import nullcontext
from copy import deepcopy
import hashlib
import os
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory
import time
import uuid

from motion_host import digest, local_path, pack


def rebase(plan, parent, target):
    """Make the saved plan usable from the result folder, including after a fit."""
    copy = deepcopy(plan)
    for item in copy["actors"].values():
        for key in ("source","model","bind"):
            if item.get(key):
                path = local_path(parent / Path(item[key]).expanduser())
                try:
                    path = Path(os.path.relpath(path, start=target))
                except ValueError:
                    pass  # Windows volumes differ. Retain the absolute path.
                item[key] = path.as_posix()
    return copy


def stage_manifest(report, kind, fbx, metadata):
    """Portable playback metadata. No assumption about the host's performer slots."""
    roster = []
    for name,state in report["actors"].items():
        role = dict(actor=name, **state["placement"], take=name+".hotake",
                    fps=state["fps"], samples=state["samples"],
                    duration=(state["samples"]-1)/state["fps"])
        source = metadata[name]
        role["source"] = source["file"]
        if "sourceRange" in source:
            role["sourceRange"] = source["sourceRange"]
            role["avatar"] = Path(source.get("model",source["file"])).stem
            role["avatarSha256"] = source.get("modelSha256",source["sourceSha256"])
        if kind in ("both","human"):
            role["human"] = name+".anim"
        if kind in ("both","generic"):
            role["generic"] = name+(".generic.anim" if kind=="both" else ".anim")
        if fbx:
            role["fbx"] = name+".fbx"
        roster.append(role)
    events = [dict(name=r["name"], span=r["span"], ends=r["ends"], met=r["met"])
              for r in report.get("playback",report)["contacts"]]
    return dict(version=1, coordinates="Unity", units="metres", yawUnit="degrees",
                clock="localSeconds", met=report["met"], actors=roster, contacts=events)


def contact(host, spec, base, perform, run_blender, stage, commit):
    import json
    from contact_plan import solve, validate, number
    beginning = time.perf_counter()
    if set(spec)-{"action","plan","out","anim","fbx","strict","fit_reach","limit_mm"}:
        raise ValueError("Expected contact plan, out and optional anim, fbx, strict, fit_reach, limit_mm")
    for option in ("strict","fbx"):
        if option in spec and type(spec[option]) is not bool:
            raise ValueError(option+" must be boolean")
    kind = spec.get("anim")
    if kind not in (None,"human","generic","both"):
        raise ValueError("Choose human, generic or both as the animation output")
    policy = spec.get("fit_reach")
    limit = spec.get("limit_mm")
    if policy not in (None,"targets","placement") or (policy is None and limit is not None):
        raise ValueError("Choose targets or placement with --fit-reach before specifying a limit")
    if limit is not None:
        limit = number(limit,0,1e5)
    plan_path = local_path(base / spec["plan"])
    folder = local_path(base / spec["out"])
    if (folder.exists() or (base / spec["out"]).is_symlink() or
            Path(str(folder)+".meta").exists() or folder.is_relative_to(host.path)):
        raise FileExistsError("Choose a NEW output directory outside the cache: "+str(folder))
    if plan_path.is_relative_to(host.path):
        raise ValueError("Keep the contact plan outside the disposable cache")
    raw = plan_path.read_bytes()
    plan = json.loads(raw.decode("utf-8-sig"))
    validate(plan)
    metadata = {}
    assets = {}
    inputs = {}
    original = {}
    for name, item in plan["actors"].items():
        path = local_path(plan_path.parent / Path(item["source"]).expanduser())
        if not path.is_file() or path.is_relative_to(host.path):
            raise ValueError(f"Missing or invalid source for {name}: {path}")
        if path.suffix.lower()==".hotake":
            if kind or set(item) & {"model","bind","range","fps","rig","take"}:
                raise ValueError(f"{name}: .hotake is already sampled. Use .anim with a model FBX or .horig or an animated "
                                 "FBX to bake .anim, or call HoMotionContactClip with the original prefab.")
            inputs[name] = path
        else:
            if path.suffix.lower() not in (".fbx",".anim") or (path.suffix.lower()==".anim" and not item.get("model")):
                raise ValueError(f"{name} requires an animated FBX, .anim with a model FBX or .horig, or .hotake")
            rig = item.get("rig","human")
            if (kind in ("human","both") and rig!="human") or rig not in ("generic","human"):
                raise ValueError(f"{name} needs a matching input rig. Humanoid output requires Humanoid input.")
            original[name] = {k:v for k,v in item.items() if k in ("source","model","bind","range","fps","rig","take")}
        metadata[name] = {"file":path.name, "sourceSha256":digest(path)}
        if item.get("model"):
            metadata[name]["model"] = Path(item["model"]).name
    folder.parent.mkdir(parents=True,exist_ok=True)
    with (host.session() if original else nullcontext()), TemporaryDirectory(prefix="holive-contact-") as tmp:
        work = Path(tmp).resolve()
        samples = work/"inputs"
        samples.mkdir()
        for name,item in original.items():
            dst = samples/(name+".hotake")
            sample = perform(host,dict(item,action="export",out=str(dst)),plan_path.parent)
            if not sample["ok"]:
                raise ValueError(name+" sampling: "+sample["error"])
            actual = json.loads(dst.with_suffix(".report.json").read_text("utf-8"))
            if actual["sourceSha256"] != metadata[name]["sourceSha256"]:
                raise ValueError("Source changed during sampling")
            metadata[name].update({k:sample[k] for k in ("clip","sourceRange","modelSha256","bindSha256","build")
                                   if k in sample})
            inputs[name] = dst
        def bake(name, solved, output):
            item = original[name]
            run = uuid.uuid4().hex
            stem = name+(".generic" if output=="generic" and kind=="both" else "")
            job = dict(id=run,action="contact",outputRig=output,name=stem,take=item.get("take",""),
                       range=item.get("range",[]))
            info = {}
            stage(host,job,item,plan_path.parent,info,item.get("rig","human"))
            for k in ("sourceSha256","modelSha256","bindSha256"):
                if metadata[name].get(k)!=info.get(k):
                    raise ValueError(name+" changed between sampling and baking")
            take, clip, played = [host.exchange/(run+x) for x in (".hotake",".anim",".played")]
            try:
                shutil.copyfile(solved,take)
                result = host.call(job)
                if not result.get("verified"):
                    raise ValueError("No reimport check for "+name)
                mm = result["roundTripMm"]
                degrees = result["roundTripDegrees"]
                metadata[name][output] = dict(worstMm=mm,worstDegrees=degrees,
                    measured="pelvis, wrists and ankles" if output=="human" else "all joints")
                if output=="generic" and (mm>.1 or degrees>.05):
                    raise ValueError(f"Failed Generic round trip for {name}: {mm} mm, {degrees} degrees")
                target = work/(stem+".anim")
                shutil.copyfile(clip,target)
                assets[target.name] = target
                if output=="human":
                    reimport = work/(name+".played")
                    shutil.copyfile(played,reimport)
                    return reimport
            finally:
                for p in (take,clip,played):
                    p.unlink(missing_ok=True)
        fit = None
        if policy:
            from contact_reach import adapt
            probe = work/"probe"
            probe.mkdir()
            forecast = solve(plan,inputs,probe)
            fit = adapt(plan,forecast.get("reachOptions"),policy,limit)
        report = solve(plan,inputs,work,playback=(lambda n,t:bake(n,t,"human")) if kind in ("human","both") else None)
        for name in inputs:
            p = work/(name+".hotake")
            assets[p.name] = p
            if kind in ("generic","both"):
                bake(name,p,"generic")
            if spec.get("fbx"):
                f = work/(name+".fbx")
                run_blender(host.config,p,f)
                assets[f.name] = f
        copy = work/"contact.json"
        copy.write_bytes(pack(rebase(plan,plan_path.parent,folder)))
        report["sourcePlanSha256"] = hashlib.sha256(raw).hexdigest()
        if fit:
            report["reachFit"] = fit
            report["met"] &= fit["feasible"]
        manifest = work/"stage.json"
        manifest.write_bytes(pack(stage_manifest(report,kind,spec.get("fbx"),metadata)))
        assets[manifest.name] = manifest
        assets[copy.name] = copy
        paths = {k:folder/k for k in assets}
        paths["report"] = folder/"report.json"
        report.update(action="contact", input=metadata, files={k:p.name for k,p in paths.items()},
                      sha256={k:digest(p) for k,p in assets.items()})
        if spec.get("strict") and not report["met"]:
            report.update(ok=False,error="Contact, floor or reach check failed. See report.json.")
        report["ms"] = round(1000*(time.perf_counter()-beginning),1)
        folder.mkdir(exist_ok=False)
        try:
            commit(paths,assets,report)
        except BaseException:
            try:
                folder.rmdir()
            except OSError:
                pass
            raise
    summary = report.get("playback",report)
    return {k:report[k] for k in ("ok","action","verified","met","ms","error","reachFit") if k in report} | {
        "report":str(paths["report"]),"files":report["files"],
        "contacts":[dict(name=x["name"],beforeMedianMm=x["beforeMm"]["median"],maxMm=x["afterMm"]["max"],
                         met=x["met"]) for x in summary["contacts"]],"floors":summary["floors"]}
