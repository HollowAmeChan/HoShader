"""Compare final Unity surface samples for a single fitted cast. Read-only; distances in mm."""

import argparse
from collections import defaultdict
import json
import math
from pathlib import Path
import sys


def require(condition, message):
    if not condition:
        raise ValueError(message)


def text(s):
    return isinstance(s, str) and bool(s.strip())


def finite(x):
    return type(x) in (float, int) and math.isfinite(x)


def intervals(frames):
    result = []
    for i in frames:
        if not result or i != result[-1][1]:
            result.append([i, i + 1])
        else:
            result[-1][1] += 1
    return result


def read(directory):
    import numpy as np
    path = Path(directory)
    obj = json.loads((path / "index.json").read_text(encoding="utf-8-sig"))
    require(obj["version"] == 1 and text(obj["setup"]) and text(obj["variant"]), "Invalid capture")
    for key in ("fps", "denominator"):
        require(type(obj[key]) is int and obj[key] > 0, "Missing rational frame rate")
    cap = obj["limitMm"]
    require(finite(cap) and cap > 0 and finite(obj["floorY"]), "Invalid floor or search radius")
    offsets = defaultdict(list)
    count = 0
    for r in obj["regions"]:
        require(all(text(r[k]) for k in ("key", "renderer", "mesh", "selection")) and
                all(type(r[k]) is int and r[k] > 0 for k in ("vertices", "triangles")), "Invalid surface")
        offsets[r["key"]].append(slice(count, count + r["vertices"]))
        count += r["vertices"]
    ids = set()
    for q in obj["queries"]:
        require(text(q["id"]) and q["id"] not in ids and q["a"] in offsets and q["b"] != q["a"] and
                (q["b"] == "" or q["b"] in offsets), "Invalid or duplicate comparison")
        ids.add(q["id"])
    n = len(ids)
    require(n and count and obj["samples"], "No measured surfaces")
    frames = []
    for row in obj["samples"]:
        f = row["frame"]
        require(type(f) is int and f >= 0 and (not frames or f > frames[-1]), "Expected increasing absolute frames")
        frames.append(f)
        require(len(row["mm"]) == len(row["crossing"]) == n, "Missing pair result")
        for q, d, hit in zip(obj["queries"], row["mm"], row["crossing"]):
            require(type(hit) is bool and finite(d) and
                    ((0 <= d <= cap + 1e-5 and (not hit or d == 0)) if q["b"] else not hit),
                    "Invalid distance or crossing flag")
    tape = path / "world.f32"
    require(tape.stat().st_size == len(frames) * count * 12, f"Truncated or stale vertex stream in {path}")
    positions = np.memmap(tape, mode="r", dtype="<f4", shape=(len(frames), count, 3))
    return obj, frames, offsets, positions


def displacements(base, other, regions, frames, protected, *, moved=None, tolerance=0):
    import numpy as np
    peaks, locks = {}, {}
    for i, f in enumerate(frames):
        # Process one frame at a time. A long rehearsal does not need to fit in RAM.
        diff = np.subtract(base[i], other[i], dtype=np.float64)
        squared = np.einsum("ij,ij->i", diff, diff)
        require(np.isfinite(squared).all(), f"Invalid vertices at frame {f}")
        for k, spans in regions.items():
            peak = math.sqrt(max(squared[s].max() for s in spans)) * 1000
            if moved is not None and peak > tolerance:
                moved[k].add(f)
            if k not in peaks or peaks[k]["mm"] < peak:
                peaks[k] = dict(mm=peak, frame=f)
            if f in protected and (k not in locks or locks[k]["mm"] < peak):
                locks[k] = dict(mm=peak, frame=f)
    return peaks, locks


def query_report(before, after, j, args, contacts, moved):
    q = before["queries"][j]
    floor = not q["b"]
    radius = before["limitMm"]
    new, kept, cleared, near, approached, planned, separated = [], [], [], [], [], [], []
    samples = []
    for a, b in zip(before["samples"], after["samples"]):
        f, left, right = a["frame"], a["mm"][j], b["mm"][j]
        old = left < -args.tolerance_mm if floor else a["crossing"][j]
        hit = right < -args.tolerance_mm if floor else b["crossing"][j]
        samples.append((left, right, f))
        if old or hit:
            (kept if old and hit else new if hit else cleared).append(f)
        if not floor and not hit and right <= args.near_mm:
            near.append(f)
            if not old and f not in contacts and left - right > args.tolerance_mm:
                approached.append(f)
        if f in contacts:
            planned.append(f)
            if right > args.near_mm:
                separated.append(f)

    def closest(side):
        value, f = min((s[side], s[2]) for s in samples)
        # The radius is a lower bound for a culled pair. Never turn it into a measurement.
        return dict(atLeastMm=radius) if not floor and value >= radius else dict(mm=value, frame=f)

    # A coarse pair can remain intersecting while the particular fingers touching it change.
    # Ask for finer regions on these frames, even if no new pair triggered the strict gate.
    changed = [f for f in kept if f in moved[q["a"]] or f in moved[q["b"]]]
    return dict(retainedWhileMoving=intervals(changed), kind="belowFloor" if floor else "surfaceCrossing", before=closest(0), after=closest(1),
                introduced=intervals(new), retained=intervals(kept), cleared=intervals(cleared),
                near=intervals(near), closerNear=intervals(approached), plannedContact=intervals(planned),
                contactGap=intervals(separated))


def compare(args):
    before, frames, regions, base = read(args.before)
    after, frames2, _, changed = read(args.after)

    def match(other, clock):
        require(other["variant"] != before["variant"], "Give each variant its own label")
        for k in ("setup", "fps", "denominator", "floorY", "limitMm", "regions", "queries"):
            require(other[k] == before[k], f"Mismatched {k}. Recapture all variants with this cast and costume")
        require(clock == frames, "Frame lists differ. Replay from the same warm-up and clock")

    match(after, frames2)
    require(0 <= args.tolerance_mm < args.near_mm < before["limitMm"], "Require 0 <= tolerance < near < radius")
    require(set(args.expect + args.fixed) <= regions.keys() and not set(args.expect).intersection(args.fixed),
            "Unknown or conflicting motion regions")
    frame_set = set(frames)

    def span(start, stop):
        a, b = int(start), int(stop)
        require(0 < b - a <= len(frames) and frame_set.issuperset(range(a, b)),
                "Missing samples in protected or contact interval")
        return range(a, b)

    locks = set()
    for a, b in args.protect:
        locks.update(span(a, b))
    contacts = defaultdict(set)
    for key, a, b in args.contact:
        require(any(q["id"] == key and q["b"] for q in before["queries"]), "Contact needs a measured surface pair")
        contacts[key].update(span(a, b))
    moved = defaultdict(set)
    peaks, guarded = displacements(base, changed, regions, frames, locks, moved=moved, tolerance=args.tolerance_mm)
    errors = []
    for key in args.expect:
        if peaks[key]["mm"] <= args.tolerance_mm:
            errors.append("No expected motion in " + key)
    for key in args.fixed:
        if peaks[key]["mm"] > args.tolerance_mm:
            errors.append("Unexpected motion in " + key)
    for key, value in guarded.items():
        if value["mm"] > args.tolerance_mm:
            errors.append("Protected frame moved in " + key)
    undo = None
    if args.undo:
        restored, clock, _, tape = read(args.undo)
        match(restored, clock)
        require(restored["variant"] != after["variant"], "Undo must be an independent replay")
        delta, _ = displacements(base, tape, regions, frames, ())
        mismatch = []
        for a, b in zip(before["samples"], restored["samples"]):
            if a["crossing"] != b["crossing"] or any(abs(x-y) > args.tolerance_mm for x, y in zip(a["mm"], b["mm"])):
                mismatch.append(a["frame"])
        peak = max(delta.values(), key=lambda v: v["mm"])
        undo = dict(variant=restored["variant"], maxMm=peak["mm"], frame=peak["frame"],
                    mismatched=intervals(mismatch), matched=not mismatch and peak["mm"] <= args.tolerance_mm)
        if not undo["matched"]:
            errors.append("Undo differs from the original geometry or contacts")

    queries = {q["id"]: query_report(before, after, j, args, contacts[q["id"]], moved)
               for j, q in enumerate(before["queries"])}
    attention = set()
    retained, changed_contacts = set(), set()
    for q in queries.values():
        for key in ("introduced", "closerNear", "contactGap"):
            for a, b in q[key]:
                attention.update(range(a, b))
        for a, b in q["retainedWhileMoving"]:
            changed_contacts.update(range(a, b))
        for a, b in q["retained"]:
            retained.update(range(a, b))
    if args.strict and attention:
        errors.append("Review new risks on the final cast")
    inventory = defaultdict(list)
    for part in before["regions"]:
        inventory[part["key"]].append(part["renderer"])
    return dict(ok=not errors, readOnly=True, errors=errors, setup=before["setup"], regions=inventory,
                variants=[before["variant"], after["variant"]], fps=[before["fps"], before["denominator"]],
                samples=len(frames), intervals=intervals(frames), vertices=int(base.shape[1]),
                limitMm=before["limitMm"], nearMm=args.near_mm, toleranceMm=args.tolerance_mm,
                changes=peaks, protected=intervals(sorted(locks)), protectedMaxMm=max(
                    (v["mm"] for v in guarded.values()), default=None), rollback=undo,
                reviewFrames=sorted(attention), retainedFrames=sorted(retained),
                changedContactFrames=sorted(changed_contacts), pairs=queries)


def main():
    p = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    p.add_argument("before")
    p.add_argument("after")
    p.add_argument("--undo")
    p.add_argument("--near-mm", type=float, default=3)
    p.add_argument("--tolerance-mm", type=float, default=.05)
    p.add_argument("--expect", action="append", default=[], metavar="MOVING_REGION")
    p.add_argument("--fixed", action="append", default=[], metavar="STATIC_REGION")
    p.add_argument("--protect", nargs=2, action="append", default=[], metavar=("START", "STOP"))
    p.add_argument("--contact", nargs=3, action="append", default=[], metavar=("PAIR", "START", "STOP"))
    p.add_argument("--strict", action="store_true", help="Fail also on additional risks or missed contact")
    args = p.parse_args()
    try:
        result = compare(args)
    except (OSError, ImportError, AttributeError, OverflowError, TypeError, KeyError, IndexError, ValueError) as ex:
        result = dict(ok=False, readOnly=True, error=str(ex))
    sys.stdout.buffer.write((json.dumps(result, ensure_ascii=False, allow_nan=False) + "\n").encode())
    return 0 if result["ok"] else 1


if __name__ == "__main__":
    sys.exit(main())
