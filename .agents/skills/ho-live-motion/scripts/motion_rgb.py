"""Read exported RGB MoCap receipts offline. Never runs an installer, inference or project mutation."""
from __future__ import annotations

import argparse
import csv
from fractions import Fraction
import hashlib
import io
import json
import math
from pathlib import Path
import re
import sys

TRACKS = ("LeftFoot", "RightFoot", "LeftHand", "RightHand")
FACE = set("""browInnerUp browDownLeft browDownRight browOuterUpLeft browOuterUpRight
eyeLookUpLeft eyeLookUpRight eyeLookDownLeft eyeLookDownRight eyeLookInLeft eyeLookInRight
eyeLookOutLeft eyeLookOutRight eyeBlinkLeft eyeBlinkRight eyeSquintLeft eyeSquintRight
eyeWideLeft eyeWideRight cheekPuff cheekSquintLeft cheekSquintRight noseSneerLeft noseSneerRight
jawOpen jawForward jawLeft jawRight mouthFunnel mouthPucker mouthLeft mouthRight
mouthRollUpper mouthRollLower mouthShrugUpper mouthShrugLower mouthClose mouthSmileLeft
mouthSmileRight mouthFrownLeft mouthFrownRight mouthDimpleLeft mouthDimpleRight
mouthUpperUpLeft mouthUpperUpRight mouthLowerDownLeft mouthLowerDownRight mouthPressLeft
mouthPressRight mouthStretchLeft mouthStretchRight tongueOut""".split())


def check(condition, message):
    if not condition:
        raise ValueError(message)


def data(path):
    raw = Path(path).read_bytes()
    return raw.decode("utf-8-sig"), hashlib.sha256(raw).hexdigest()


def unique(pairs):
    result = dict(pairs)
    check(len(result) == len(pairs), "Duplicate JSON key")
    return result


def invalid_number(token):
    raise ValueError("Non-finite JSON number: "+token)


def receipt(path, cli=True):
    source, digest = data(path)
    doc = json.loads(source, object_pairs_hook=unique, parse_constant=invalid_number)
    check(isinstance(doc, dict), "Expected a JSON object")
    if cli:
        check(doc.get("ok") is True and type(doc.get("schema_version")) is int
              and doc["schema_version"] == 1, "Expected a successful RGB MoCap CLI v1 receipt")
    return doc, digest


def rate(value):
    check(type(value) in (int, float) and 0 < value <= 1000, "Invalid working fps")
    return Fraction(str(value))


def size(n):
    check(type(n) is int and 0 < n <= 10000000, "Invalid frame count")
    return n


def intervals(rows, length):
    if rows is None:
        return None
    check(isinstance(rows, list), "Expected frame ranges")
    out = []
    for pair in rows:
        check(isinstance(pair, list) and len(pair) == 2 and all(type(v) is int for v in pair),
              "Expected integer [start,stop)")
        a, b = pair
        check(0 <= a < b <= length and (not out or out[-1][1] <= a), "Invalid or overlapping contact spans")
        out.append(pair)
    return out


def path_key(path):
    check(isinstance(path, str) and path.strip(), "Missing take path")
    value = path.replace("\\", "/").rstrip("/")
    return value.casefold() if re.match(r"^[A-Za-z]:/|^//",value) else value


def project_windows(rows, source_fps, target_fps, origin, samples):
    """Use times of actual samples, including the start, excluding the end."""
    result = []
    for pair in rows:
        lo, hi = (math.ceil((n/source_fps - origin)*target_fps) for n in pair)
        if max(0, lo) < min(samples, hi):
            result.append([max(0, lo), min(samples, hi)])
    return result


def subtract(spans, covered):
    """Subtract sorted half-open spans without allocating a clip-length array."""
    output = []
    i = 0
    for start, stop in spans:
        while i < len(covered) and covered[i][1] <= start:
            i += 1
        j = i
        while j < len(covered) and covered[j][0] < stop:
            a, b = covered[j]
            if a > start:
                output.append([start, a])
            start = max(start,b)
            j += 1
        if start < stop:
            output.append([start,stop])
    return output


def compare_support(report, digest, actor, clock, offset, tracks):
    check(report.get("version")==1 and report.get("action") == "support" and report.get("calibrated") is True,
          "Use an actual calibrated Ho support scan")
    check(re.fullmatch("[0-9a-f]{64}", digest or "") and digest == report.get("takeSha256"),
          "Confirm this actor and the target motion fingerprint")
    n, hz = size(report["samples"]), rate(report["fps"])
    start = Fraction(offset)
    check(start >= 0 and start + (n - 1)/hz < clock[0]/clock[1],
          "Scan samples outside this take. Align the origin and speed first.")
    windows = report["windows"]
    check(isinstance(windows, list), "Missing support windows")
    result = dict(actor=actor, takeSha256=digest, samples=n, fps=float(hz),
                  sourceOriginSeconds=str(start), candidateIntervals={}, comparisons=[], differences={})
    accepted = {"Left":[], "Right":[]}
    uncertain = {"Left":[], "Right":[]}
    for name, event in tracks.items():
        spans = event["ranges"]
        result["candidateIntervals"][name] = (None if spans is None else
            project_windows(spans, clock[1], hz, start, n))
    for window in windows:
        side, a, b = window["side"], window["first"], window["stop"]
        check(side in ("Left", "Right"), "Unknown side")
        intervals([[a, b]], n)
        other = result["candidateIntervals"][side+"Foot"]
        overlap = None if other is None else sum(max(0, min(b, y)-max(a, x)) for x, y in other)
        mode = window["mode"]
        check(mode in ("review","plant","pivot"), "Review unknown Ho support mode")
        if mode != "review":
            accepted[side].append([a,b])
        else:
            uncertain[side].append([a,b])
        result["comparisons"].append(dict(side=side, span=[a, b], hoMode=mode, pivot=window.get("pivot"),
                                          turnDeg=window.get("turnDeg"), rgbSamples=overlap, samples=b-a))
    for side, selected in accepted.items():
        spans = intervals(sorted(selected),n)
        other = result["candidateIntervals"][side+"Foot"]
        if other is None:
            result["differences"][side] = None
            continue
        ho_only, rgb_only = subtract(spans,other), subtract(other,spans)
        common = sum(b-a for a,b in spans)-sum(b-a for a,b in ho_only)
        outside = subtract(rgb_only,intervals(sorted(uncertain[side]),n))
        result["differences"][side] = dict(commonSamples=common, hoOnly=ho_only, rgbOnly=rgb_only,
                                            onReview=subtract(rgb_only,outside), outsideHo=outside)
    return result


def contacts(args):
    doc, src_hash = receipt(args.contacts)
    inventory, index_hash = receipt(args.inspect)
    check("warning" in doc and not doc["warning"], "Stale or ambiguous RGB contacts. Review the source take.")
    check(args.actor.strip() and args.take.strip(), "Supply the resolved actor and take")
    rows = [t for t in inventory["takes"] if t["id"] == args.take]
    check(len(rows) == 1, "Expected one take ID")
    row = rows[0]
    check(sum(path_key(t["project"])==path_key(doc["project"]) for t in inventory["takes"])==1,
          "Contact project cannot uniquely identify the inspected take")
    check(row.get("export_ready") is True, "Resolve the take's export issue before handoff")
    check(path_key(row["project"]) == path_key(doc["project"]), "Contact and take paths differ")
    check(type(row["person_id"]) is int and row["person_id"] > 0 and row["person_id"] == args.person_id,
          "Wrong person for this take")
    check(any(p["id"]==row["person_id"] and p["name"]==row["person"] for p in inventory["people"]),
          "Inconsistent person identity in inspect report")
    frames, fps = size(doc["frames"]), rate(doc["fps"])
    check(size(row["frames"]) == frames, "Contact frame count differs from project inspect")
    tracks = {}
    def rows_for(field):
        v = doc[field]
        if v is None:
            return [None]*4
        check(isinstance(v, list) and len(v) in (2, 4), "Expected two or four tracks")
        return [intervals(x, frames) for x in v] + [None]*(4-len(v))
    for key, manual, auto in zip(TRACKS, rows_for("ranges"), rows_for("automatic")):
        choice = "manual" if manual is not None else ("automatic" if auto is not None else "unknown")
        tracks[key] = dict(source=choice, ranges=manual if manual is not None else auto,
                           automatic=auto, manual=manual)
    result = dict(ok=True, kind="rgb-contact-review", version=1, actor=args.actor,
                  take=row["id"], model=inventory["model"], person=row["person"],
                  personId=row["person_id"], result=row["result"], revision=doc.get("revision"),
                  frames=frames, fps=float(fps), tracks=tracks, finalCastVerified=False,
                  hashes=dict(project=index_hash, contacts=src_hash), bodyTracksAvailable=False,
                  modelVerifiedByContacts=False, solverReappliedVerified=False)
    result["optionWindows"] = {k:intervals(doc[k], frames) for k in ("stay_in_place","hand_floor_guard") if k in doc}
    if args.support:
        check(args.origin is not None, "Specify the first scan frame in RGB take seconds")
        support, result["hashes"]["support"] = receipt(args.support, cli=False)
        result["support"] = compare_support(support, args.take_sha256, args.actor, (frames,fps), args.origin, tracks)
    else:
        check(args.origin is None and args.take_sha256 is None, "Missing --support")
    return result


def trial(args):
    """Prepare one local Ho support proposal. Never run the solver or select a final take."""
    review, _ = receipt(args.review,cli=False)
    report, report_digest = receipt(args.scan,cli=False)
    profile, profile_digest = receipt(args.shoes,cli=False)
    check(review.get("kind")=="rgb-contact-review" and review.get("version")==1
          and review.get("ok") is True and "support" in review
          and review["hashes"]["support"]==report_digest,
          "A matching reviewed support report is required")
    check(profile_digest==report.get("profileSha256") and "feet" in profile
          and set(profile)<={"feet","ground","anchor","yaw","scale","bones"}, "Shoe calibration mismatch")
    motion = Path(args.motion).resolve(strict=True)
    check(motion.suffix.lower()==".hotake", "Use the actual sampled motion")
    digest = hashlib.sha256(motion.read_bytes()).hexdigest()
    check(re.fullmatch(r"[A-Za-z0-9_\u3400-\u9fff-]{1,64}",args.actor)
          and not re.fullmatch("(con|prn|aux|nul|com[0-9]|lpt[0-9])",args.actor,re.I)
          and review["actor"]==args.actor, "Confirm a unique file-safe actor")
    side = args.side
    clock = size(review["frames"]),rate(review["fps"])
    for name in TRACKS:
        intervals(review["tracks"][name]["ranges"],clock[0])
    comparison = compare_support(report,digest,args.actor,clock,review["support"]["sourceOriginSeconds"],review["tracks"])
    check(comparison==review["support"], "Review changed. Rebuild from the original receipts.")
    lo,hi = intervals([args.frames],report["samples"])[0]
    # Resolve protected intervals on the target actor's clock upstream. A whole window
    # is refused even when only its easing overlaps. Never trim a protected hold.
    for pair in getattr(args,"protect",None) or []:
        start,stop = intervals([pair],report["samples"])[0]
        check(stop<=lo or hi<=start,"Includes a protected span. Choose another interval.")
    rows = [w for w in comparison["comparisons"] if w["side"]==side and w["span"][0]<=lo<hi<=w["span"][1]]
    check(len(rows)==1, "Choose a span inside one Ho scan window")
    check(any(a<=lo<hi<=b for a,b in comparison["candidateIntervals"][side+"Foot"] or []),
          "Choose a span inside one RGB contact window")
    check(args.mode!="plant" or rows[0]["hoMode"]=="plant", "Do not turn a pivot or uncertain window into a rigid lock")
    check(0<args.ease and 2*args.ease+2<=hi-lo,"Leave at least two hold samples between the fades")
    check(0<=args.knee<=180 and 0<=args.step<=180, "Use finite knee limits in degrees")
    hz = rate(report["fps"])
    span = [float(f/hz) for f in (lo,lo+args.ease,hi-1-args.ease,hi-1)]
    window = dict(side=side,span=span,mode=args.mode)
    if args.mode=="pivot" and rows[0]["pivot"] is not None:
        window["pivot"]=rows[0]["pivot"]
    actor = {k:profile[k] for k in ("anchor","yaw","scale","bones") if k in profile}
    actor.update(source=str(motion),support=dict(ground=profile.get("ground",0),feet=profile["feet"],
                 windows=[window],takeSha256=digest,maxKneeChangeDeg=args.knee,maxKneeStepChangeDeg=args.step))
    return dict(version=1,actors={args.actor:actor})


def face_rows(text, person):
    """Keep explicit held/missing states and exclude the unsupported tongue signal."""
    stream = io.StringIO(text, newline="")
    check(stream.readline().strip() == "# rgbmocap_face_v1", "Expected RGB MoCap face TXT v1, not Live Link CSV")
    meta = {}
    while True:
        pos = stream.tell()
        line = stream.readline()
        if not line.startswith("# "):
            stream.seek(pos)
            break
        key, val = line[2:].strip().split("=",1)
        check(key not in meta, "Duplicate header field")
        meta[key] = val
    check(person.strip() and json.loads(meta["person"]) == person, "Exported face and selected person differ")
    check(meta.get("channels")=="ARKit52; tongueOut=unsupported_zero" and
          meta.get("frame_origin")=="0; timestamps=seconds; missing_values=empty", "Unexpected RGB TXT schema")
    timing = re.fullmatch(r"([^;]+); capture_fps=([^;]+); capture_start=(.+)",meta["fps"])
    check(timing, "Missing capture time base")
    fps, capture_fps, capture_start = rate(float(timing[1])), rate(float(timing[2])), float(timing[3])
    check(math.isfinite(capture_start), "Invalid capture start")
    reader = csv.reader(stream, delimiter="\t")
    header = next(reader, [])
    fields = ["export_frame","export_seconds","source_frame","source_seconds","state","last_detected_source_frame"]
    check(header[:6] == fields and len(header) == 58 and set(header[6:]) == FACE, "Expected 52 unique ARKit fields")
    rows, previous = [], None
    for number, line in enumerate(reader):
        check(len(line) == 58, "Incorrect face row width")
        idx, seconds, source, original, state, last = line[:6]
        index = int(idx)
        clock = float(seconds)
        check((previous is None or index == previous+1) and abs(clock-index/float(fps)) < 1e-5, "Export clock mismatch")
        previous = index
        if state == "reference":
            check(number == 0 and not source and not original and not last, "Unexpected reference row")
            continue
        check(state in ("tracked","held","missing"), "Unknown face sample state")
        tick, source_time = int(source), float(original)
        check((tick >= 0 or state=="missing") and math.isfinite(source_time)
              and abs((source_time-capture_start)*float(capture_fps) - tick) <= .50001,
              "Invalid source frame or time")
        if rows:
            check(abs(source_time-rows[-1]["source_seconds"]-1/float(fps)) < 1e-5, "Source clock discontinuity")
        values = {}
        if state == "missing":
            check(not last and not any(line[6:]), "Missing sample must have empty channels")
        else:
            check(last and 0 <= int(last) <= tick and (int(last)==tick)==(state=="tracked"), "Inconsistent detection state")
            values = dict(zip(header[6:],map(float,line[6:])))
            check(all(math.isfinite(x) for x in values.values()), "Invalid coefficient")
            check(values.pop("tongueOut") == 0, "Unrecognized tongueOut signal")
        rows.append(dict(frame=index, time_s=clock, source_frame=tick, source_seconds=source_time,
                         detectedFrame=int(last) if last else None, state=state,
                         tracked=state=="tracked", weights=values))
    check(rows, "No facial samples")
    return float(fps), rows, dict(fps=float(capture_fps),start=capture_start)


def face(args):
    text, digest = data(args.txt)
    hz, rows, capture = face_rows(text, args.person)
    check(any(row["tracked"] for row in rows), "No directly tracked face samples")
    return dict(ok=True, version=1, kind="rgb-face-review", person=args.person, sourceSha256=digest,
                fps=hz, time_unit="s", capture=capture, unsupported=["tongueOut"], frames=rows,
                counts={k:sum(row["state"]==k for row in rows) for k in ("tracked","held","missing")})


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    sub = parser.add_subparsers(dest="task", required=True)
    c = sub.add_parser("contacts", allow_abbrev=False)
    c.add_argument("inspect", help="project inspect --json")
    c.add_argument("contacts", help="contacts list --json")
    for flag in ("--take","--actor","--person-id"):
        c.add_argument(flag, required=True, type=int if flag=="--person-id" else str)
    c.add_argument("--support", help="Calibrated Ho support report for this actor")
    c.add_argument("--origin", help="Take-relative seconds of the first support sample, e.g. 89/30")
    c.add_argument("--take-sha256", help="Confirmed target motion fingerprint")
    f = sub.add_parser("face", allow_abbrev=False)
    f.add_argument("txt", help="RGB MoCap --face txt output")
    f.add_argument("--person", required=True)
    t = sub.add_parser("trial", allow_abbrev=False, help="One local Ho proposal, no solving or replacement")
    for name in ("review","scan","motion","shoes"):
        t.add_argument(name)
    t.add_argument("--actor", required=True)
    t.add_argument("--side", required=True, choices=("Left","Right"))
    t.add_argument("--frames", type=int,nargs=2,required=True,metavar=("START","STOP"),help="Target [start,stop)")
    t.add_argument("--protect", type=int, nargs=2, action="append", metavar=("START","STOP"),
                   help="Repeat for protected target frame intervals, including transitions")
    t.add_argument("--mode",choices=("plant","pivot","ground"),required=True)
    t.add_argument("--ease",type=int,required=True,help="Fade samples at each end")
    t.add_argument("--knee",type=float,required=True,help="Maximum extra knee bend, degrees")
    t.add_argument("--step",type=float,required=True,help="Maximum added knee change per frame, degrees")
    for p in (c,f,t):
        p.add_argument("--out", help="Fresh JSON file. Defaults to stdout")
    args = parser.parse_args(argv)
    try:
        result = {"contacts":contacts,"face":face,"trial":trial}[args.task](args)
        msg = json.dumps(result, ensure_ascii=False, allow_nan=False)
        if args.out:
            with Path(args.out).open("x",encoding="utf-8") as stream:
                stream.write(msg+"\n")
            print(json.dumps(dict(ok=True, file=args.out, kind=result.get("kind","ho-contact-proposal"))))
        else:
            print(msg)
        return 0
    except (ValueError, KeyError, TypeError, AttributeError, OverflowError, ZeroDivisionError, OSError, csv.Error) as exc:
        print(json.dumps(dict(ok=False, error=str(exc)),ensure_ascii=False))
        return 1


if __name__ == "__main__":
    sys.exit(main())
