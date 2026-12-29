"""Offline comparison of local Ho solves on known RGB/Ho time windows. Do not deploy these trials."""
import argparse
import csv
import hashlib
import json
from pathlib import Path
import sys
import tempfile

SCRIPTS = Path(__file__).resolve().parents[2]/".agents/skills/ho-live-motion/scripts"
sys.path.insert(0,str(SCRIPTS))


def read(path):
    return path.read_bytes().decode("utf-8-sig")


def run(timing, scan, shoes, take, output):
    if not all((SCRIPTS/name).is_file() for name in ("support_geometry.py","contact_support.py")):
        raise SystemExit("This experiment needs ho-live-motion with the support solver. Use motion_rgb.py for receipts only.")
    import numpy as np
    from contact_ik import Take, Limb
    from contact_plan import solve
    from support_geometry import SIDES, feet, pivot, bend, yaw

    study=json.loads(read(timing))
    report=json.loads(read(scan))
    profile=json.loads(read(shoes))
    for k,path in (("take",take),("scan",scan),("shoes",shoes)):
        if hashlib.sha256(path.read_bytes()).hexdigest()!=study["files"][k]:
            raise ValueError("Use the exact "+k+" file from the timing study")
    if set(profile)!={"ground","feet"}:
        raise ValueError("Use an untransformed, calibrated shoe profile")
    base=Take(take)
    if base.fps!=30 or len(base.t)!=study["samples"]:
        raise ValueError("These predefined fade lengths are for a 30 Hz take")
    tracks=next(r["tracks"] for r in study["runs"] if (r["mode"],r["preset"])==("flat","normal"))
    cases=sorted((x for x in report["windows"] if x["stop"]-x["first"]>=24),key=lambda w:(w["side"],w["first"]))
    if not cases:
        raise ValueError("No Ho support windows of at least 24 frames")
    calibrated=feet(base,profile["feet"])
    pads={k:calibrated[k].pads(base) for k in SIDES}
    bends={k:bend(Limb(base,k+"Foot")) for k in SIDES}
    rows=[]
    if output.exists():
        raise FileExistsError(output)

    # No root lift, posture changes, coupled actors or automatic full-clip floor guard.
    # Each leg's non-overlapping windows are solved together to avoid re-reading the entire take per event.
    for mode in ("ground","plant","pivot"):
        for fade in (4,10):
            windows=[]
            untouched=np.ones(len(base.t),bool)
            for case in cases:
                a,b=case["first"],case["stop"]
                untouched[a:b]=False
                window=dict(side=case["side"],mode=mode,span=[f/base.fps for f in (a,a+fade,b-1-fade,b-1)])
                if mode=="pivot":
                    window["pivot"]=case["pivot"]
                windows.append(window)
            support=dict(**profile,windows=windows,takeSha256=study["files"]["take"])
            request=dict(version=1,actors=dict(A=dict(source=str(take),support=support)))
            with tempfile.TemporaryDirectory(dir=output.resolve().parent,prefix="local-solve-") as d:
                result=solve(request,{"A":take},d)
                after=Take(Path(d)/"A.hotake")
            if not (result["verified"] and result["actors"]["A"]["untouchedExact"]
                    and np.array_equal(base.p[untouched],after.p[untouched]) and
                    np.array_equal(base.r[untouched],after.r[untouched])):
                raise ValueError("Unplanned out-of-window edits")
            changes={k:bend(Limb(after,k+"Foot"))-bends[k] for k in SIDES}
            moved={k:calibrated[k].pads(after) for k in SIDES}
            checks=result["support"][0]["windows"]
            if len(checks)!=len(cases):
                raise ValueError("Window count changed")
            for case,request_row,check in zip(cases,windows,checks):
                if check["side"]!=case["side"] or not np.allclose(check["span"],request_row["span"],rtol=0,atol=1e-6):
                    raise ValueError("Unexpected window order")
                a,b,side=case["first"],case["stop"],case["side"]
                held=slice(a+fade,b-fade)
                full=any(start<=a and stop>=b for start,stop in tracks[SIDES.index(side)])
                before_p=pads[side][held]
                after_p=moved[side][held]
                def distance(samples):
                    xz=pivot(samples,case["pivot"])[:,[0,2]]
                    return np.percentile(np.linalg.norm(xz-xz.mean(0),axis=-1),95)*1000
                raw_yaw=np.rad2deg(np.ptp(yaw(before_p)))
                new_yaw=np.rad2deg(np.ptp(yaw(after_p)))
                knee=np.max(np.abs(changes[side][a:b]))
                step=np.max(np.abs(np.diff(changes[side][a:b])))
                rows.append(dict(actor=study["actor"],side=side,first=a,stop=b,
                    hoMode=case["mode"],rgbCovers=bool(full),solve=mode,fade=fade,
                    holdSamples=b-a-2*fade,kneeDeg=knee,kneeStepDeg=step,
                    rawYaw=raw_yaw,solvedYaw=new_yaw,
                    rawDriftP95Mm=distance(before_p),solvedDriftP95Mm=distance(after_p),
                    floorErrorMm=check["floorErrorMm"]["max"],contactMet=bool(check["met"]),
                    budgetMet=bool(check["met"] and knee<=5 and step<=1.75),
                    rotationPreserved=bool(abs(raw_yaw-new_yaw)<=.3)))
    with output.open("x",encoding="utf-8-sig",newline="") as f:
        writer=csv.DictWriter(f,fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)
    return len(rows)


if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    for field in ("timing","scan","shoes","take","output"):
        p.add_argument("--"+field,type=Path,required=True)
    print(run(**vars(p.parse_args())),"rows")
