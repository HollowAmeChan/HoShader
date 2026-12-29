"""Turn measured hand-confidence samples into bounded, editable gap proposals."""
import argparse
import csv
import json
import math
from pathlib import Path


def read_csv(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        rows = list(csv.DictReader(stream))
    if len(rows) < 3 or not {"frame", "left", "right"} <= set(rows[0]):
        raise ValueError("Expected frame,left,right and at least three rows")
    for i, row in enumerate(rows):
        if int(row["frame"]) != i:
            raise ValueError("Use a contiguous zero-based frame column at the clip rate")
        for side in ("left", "right"):
            row[side] = float(row[side])
            if not 0 <= row[side] <= 1:
                raise ValueError(f"{side}: invalid confidence at frame {i}")
    return rows


def propose(rows, fps, threshold=.25, max_seconds=.24, strength=.85):
    if not all(map(math.isfinite, [fps, max_seconds, strength, threshold])) or not (
        fps > 0 and max_seconds > 0 and 0 < threshold <= 1 and 0 < strength <= 1
    ):
        raise ValueError("Check fps, threshold, duration and strength")
    layers, notes = [], []
    for side in ("left", "right"):
        i = 0
        while i < len(rows):
            if rows[i][side] >= threshold:
                i += 1
                continue
            a = i
            while i < len(rows) and rows[i][side] < threshold:
                i += 1
            # Both endpoints of heal are observations. No samples inside a long hole become anchors.
            reason = ("edge" if a == 0 or i == len(rows) else
                      "long" if (i - a + 1) / fps > max_seconds + 1e-9 else "proposed")
            notes.append(dict(side=side, first=a, last=i - 1, frames=i - a, action=reason))
            if reason == "proposed":
                layers.append(dict(name=f"{'左' if side == 'left' else '右'}手 · 缺口 {a}–{i - 1}",
                                   mode="heal", target=side.title() + "Digits", start=(a-1)/fps,
                                   end=i/fps, fade=0, strength=strength, keys=[]))
    layers.sort(key=lambda l: (l["start"], l["target"]))
    return {"version": 1, "layers": layers}, notes


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("csv", type=Path)
    p.add_argument("--fps", type=float, required=True)
    p.add_argument("--threshold", type=float, default=.25)
    p.add_argument("--max-seconds", type=float, default=.24, help="Includes both bounding observations")
    p.add_argument("--strength", type=float, default=.85)
    p.add_argument("--out", type=Path, required=True)
    args = p.parse_args()
    plan, notes = propose(read_csv(args.csv), args.fps, args.threshold, args.max_seconds, args.strength)
    with args.out.open("x", encoding="utf-8") as stream:
        json.dump(plan, stream, ensure_ascii=False, allow_nan=False, indent=2)
    print(json.dumps({"layers": len(plan["layers"]), "gaps": notes}, ensure_ascii=False))


if __name__ == "__main__":
    main()
