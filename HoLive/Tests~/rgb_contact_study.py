"""Run RGB MoCap timing only, on already calibrated Ho target shoe data. No installer or models."""
import argparse
import hashlib
import json
from pathlib import Path
import sys

SCRIPTS = Path(__file__).resolve().parents[2]/".agents/skills/ho-live-motion/scripts"
sys.path.insert(0,str(SCRIPTS))
from motion_rgb import compare_support, rate


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def read(path):
    return json.loads(path.read_text("utf-8-sig"))


def experiment(args):
    if not (SCRIPTS/"support_geometry.py").is_file():
        raise SystemExit("This experiment needs ho-live-motion with support analysis. Use motion_rgb.py for receipts only.")
    import numpy as np
    from contact_ik import Take
    from support_geometry import SIDES, feet

    sys.path.insert(0, str(args.trusted_source.resolve(strict=True)))
    from mocap import correction
    if not Path(correction.__file__).resolve().is_relative_to(args.trusted_source.resolve()):
        raise ValueError("Wrong RGB MoCap module")
    report, profile = read(args.scan), read(args.shoes)
    actor = Take(args.take)
    n, hz = len(actor.t), actor.fps
    if (report.get("takeSha256")!=digest(args.take) or report.get("profileSha256")!=digest(args.shoes)
            or not report.get("calibrated") or report["samples"]!=n or report["fps"]!=hz
            or report.get("action")!="support"):
        raise ValueError("Expected a matching calibrated scan and profile")
    if any(k in profile for k in ("scale","anchor","yaw","bones")):
        raise ValueError("This experiment takes a native, untransformed calibrated rig")
    with np.load(args.rig,allow_pickle=False) as z:
        if str(z["actor"])!=args.actor or float(z["frame_rate"])!=hz or args.first < 0:
            raise ValueError("Review source actor, origin and fps")
        scores = z["foot_contacts"][args.first:args.first+n]
        if scores.shape!=(n,2,2) or not np.isfinite(scores).all():
            raise ValueError("Need aligned [frames, left/right, ankle/toe] predictions")
        scores = np.clip(scores.reshape(n,4),0,1)
    calibrated = feet(actor,profile["feet"])
    x = np.stack([calibrated[k].pads(actor) for k in SIDES],axis=1)
    x[:,:,:,1] = np.stack([calibrated[k].levels(actor) for k in SIDES],axis=1)
    ground = profile.get("ground",0.)
    assumed = np.zeros((n,2),bool)
    review = np.zeros_like(assumed)
    for w in report["windows"]:
        sel = review if w["mode"]=="review" else assumed
        sel[w["first"]:w["stop"], SIDES.index(w["side"])] = True
    if (assumed & review).any():
        raise ValueError("Overlapping support classes")
    result = []
    for mode in ("flat","multi_level"):
        for preset in ("weak","normal","strong"):
            active,_,_,shift,_,segments = correction.prepare_contacts(
                x.reshape(n,4,3).copy(),scores.copy(),hz,ground,preset=preset,mode=mode)
            tracks = [[[int(a),int(b)] for a,b in correction.intervals(active[:,i])] for i in (0,1)]
            comparison = compare_support(report,report['takeSha256'],args.actor,(n,rate(float(hz))),"0",
                                         {s+"Foot":dict(ranges=t) for s,t in zip(SIDES,tracks)})
            if sum(x["commonSamples"] for x in comparison["differences"].values())!=int((assumed & active).sum()):
                raise ValueError("Interval/sample accounting mismatch")
            cuts=[]
            for side in (0,1):
                for a,b in tracks[side]:
                    v = x[a:b,side,1]-x[a:b,side,0]
                    angle = np.unwrap(np.arctan2(v[:,0],v[:,2]))
                    turn = float(np.rad2deg(np.ptp(angle)))
                    if turn>=15:
                        cuts.append(dict(side=SIDES[side], span=[a,b],degrees=round(turn,2)))
            result.append(dict(mode=mode,preset=preset,active=active.sum(axis=0).tolist(),
                common=int((assumed & active).sum()),hoOnly=int((assumed & ~active).sum()),
                rgbOnly=int((active & ~assumed).sum()),onReview=int((active & review).sum()),
                outsideHo=int((active & ~(assumed | review)).sum()),differences=comparison["differences"],
                anchors=len(segments),tracks=tracks,turns=cuts,
                proposedShiftMaxMm=round(float(np.linalg.norm(shift,axis=-1).max()*1000),3)))
    return dict(actor=args.actor,first=args.first,samples=n,fps=hz,ho=assumed.sum(axis=0).tolist(),
                hoReview=review.sum(axis=0).tolist(),
                files={k:digest(getattr(args,k)) for k in ("rig","take","scan","shoes")},
                correctionSha256=digest(Path(correction.__file__)),runs=result,
                scope="Target shoe proxy, source predictions, timing candidates only. No correction or ground truth.")


if __name__=="__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("trusted-source","take","shoes","scan","rig","out"):
        parser.add_argument("--"+name,type=Path,required=True)
    parser.add_argument("--actor", required=True)
    parser.add_argument("--first",type=int,required=True)
    args=parser.parse_args()
    result=experiment(args)
    with args.out.open("x",encoding="utf-8") as f:
        json.dump(result,f,indent=2,ensure_ascii=False,allow_nan=False)
