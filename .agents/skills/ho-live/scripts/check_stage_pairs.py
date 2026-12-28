"""Check StageWorks reference and Play Mode captures without opening Unity.

Read-only. Uses PNG signatures, dimensions and SHA-256 plus the JSON beside each image.
Exit 1 for broken evidence. Use --require-pose to fail on misaligned authored cameras too.
The report is about sampling, not a rendering quality score.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import re
import struct
import sys
from collections import Counter
from pathlib import Path


def require(ok, message):
    if not ok:
        raise ValueError(message)


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def safe(name):
    require(isinstance(name, str) and re.fullmatch(r"[A-Za-z0-9_-]+", name),
            "expected a local shot ID or folder name")
    return name


def png(path, digest):
    with path.open("rb") as stream:
        header = stream.read(24)
        require(header.startswith(b"\x89PNG\r\n\x1a\n\0\0\0\rIHDR"), f"PNG header {path}")
        h = hashlib.sha256(header)
        for chunk in iter(lambda: stream.read(1 << 20), b""):
            h.update(chunk)
    require(h.hexdigest() == digest.lower(), f"image digest {path}")
    return struct.unpack(">II", header[16:])


def degrees(euler, quat):
    """Unity Euler order is Z then X then Y. Compare orientations including q and -q."""
    x, y, z = (math.radians(t) * .5 for t in euler)
    cx, cy, cz = map(math.cos, (x, y, z))
    sx, sy, sz = map(math.sin, (x, y, z))
    expected = (cy*sx*cz + sy*cx*sz, sy*cx*cz - cy*sx*sz,
                cy*cx*sz - sy*sx*cz, cy*cx*cz + sy*sx*sz)
    norm = math.hypot(*quat)
    require(len(quat) == 4 and math.isfinite(norm) and abs(norm - 1) < .001, "invalid camera rotation")
    dot = abs(sum(a*b for a, b in zip(expected, quat))) / norm
    return math.degrees(2 * math.acos(min(dot, 1.0)))


def inspect(root, row, groups, tolerances, forward=False):
    name = safe(row["id"])
    source = root / "Source" / name
    ref = read(source.with_suffix(".json"))
    stage, show, t, cut = (row[k] for k in ("stage", "show", "seconds", "cut"))
    control, fixtures, pose = ref["transport"], ref["fixtures"], ref["camera"]
    require((ref["shotId"], ref["stage"], ref["sourceShow"], ref["sourceCut"]) ==
            (name, stage, show, cut), "reference identity")
    require(control["paused"] and abs(control["time"] - t) < .0002 and
            abs(ref["screenshot"]["time"] - t) < .0002, "reference clock")
    require(pose["mode"] == fixtures["mode"] == "official" and not fixtures["overrides"]
            and not fixtures["labels"] and not ref["screenshot"]["include_labels"], "reference overrides")
    if forward:
        travel = ref["rolling"]
        require(travel["fromStart"] and travel["rate"] == control["rate"] == 1
                and control["seek_count"] == travel["seekCount"] == 0
                and travel["observations"], "missing 1x forward playback evidence")
    require(len(pose["position"]) == 3 and all(math.isfinite(x) for x in pose["rotation"]),
            "invalid reference camera")
    size = png(source.with_suffix(".png"), ref["sha256"])
    require(size == tuple(ref["size"]), "reference size")
    if row.get("video"):
        video = (root / row["video"]).resolve()
        require(root.resolve() in video.parents and video.is_file() and row.get("pts") is not None,
                "decoded monitor frame or PTS missing")
        metadata = read(video.parent / (safe(stage) + ".json"))
        require(metadata["stage"] == stage and metadata["image"] == video.name and
                metadata["pts"] == row["pts"] and abs(metadata["seconds"] - t) < .00001,
                "decoded monitor identity or clock")
        require(png(video, metadata["sha256"]) == (metadata["width"], metadata["height"]),
                "decoded monitor size")
    else:
        require(row.get("pts") is None, "PTS without monitor frame")
    result = {"id": name, "stage": stage, "cut": cut, "seconds": t, "size": size}
    for group in groups:
        path = root / safe(group) / name
        shot = read(path.with_suffix(".json"))
        require(all(shot[k] == row[k] for k in ("id", "stage", "show", "cut", "order"))
                and abs(shot["seconds"] - t) < .00001, f"{group} identity or clock")
        require(all(shot.get(k) == row.get(k) for k in ("monitor", "video", "pts")), f"{group} monitor")
        require(png(path.with_suffix(".png"), shot["imageHash"]) ==
                (shot["width"], shot["height"]), f"{group} dimensions")
        require(shot["draws"] > 0 and shot["native"] >= shot["draws"], f"{group} Play Mode draws")
        cam = shot["camera"]
        errors = (math.dist(pose["position"], cam["position"]), degrees(pose["rotation"], cam["rotation"]),
                  abs(pose["fov"] - cam["fov"]))
        require(all(map(math.isfinite, errors)), f"{group} invalid camera")
        authored = cam["sensorOverride"] is False and abs(cam["fov"] - cam["authoredFov"]) < 1e-5
        aspect_ok = abs(cam["aspect"] * size[1] - size[0]) <= 1.0 and abs(
            shot["width"] - cam["aspect"] * shot["height"]) <= max(1.0, cam["aspect"] * .5)
        result[group] = dict(zip(("position", "rotationDegrees", "fovDegrees"), errors))
        result[group].update(authored=authored, aspect=aspect_ok, width=shot["width"], draws=shot["native"],
                             matched=authored and aspect_ok and all(x <= y for x, y in zip(errors, tolerances)))
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path, help="Match directory with Source, capture groups and a manifest")
    parser.add_argument("manifest", help="JSON shot list relative to Match")
    parser.add_argument("groups", nargs="+", help="one or more Play Mode capture folders")
    parser.add_argument("--forward", action="store_true")
    parser.add_argument("--require-pose", action="store_true")
    parser.add_argument("--detail", action="store_true", help="include per-shot results")
    parser.add_argument("--tolerances", nargs=3, type=float, default=(.001, .01, .005),
                        metavar=("WORLD_UNITS", "ANGLE_DEG", "FOV_DEG"))
    args = parser.parse_args()
    if not all(math.isfinite(x) and x >= 0 for x in args.tolerances):
        parser.error("tolerances must be finite and nonnegative")
    manifest = (args.root / args.manifest).resolve()
    if args.root.resolve() not in manifest.parents:
        parser.error("manifest must be inside Match")
    rows = read(manifest)
    if not rows or len({r["id"] for r in rows}) != len(rows):
        parser.error("empty or duplicate shot IDs")
    if set(args.groups) & {"size", "id", "stage", "cut", "seconds"} or len(set(args.groups)) != len(args.groups):
        parser.error("reserved or duplicate group name")
    valid, failed = [], {}
    for row in rows:
        try:
            valid.append(inspect(args.root, row, args.groups, args.tolerances, args.forward))
        except (OSError, ValueError, TypeError, KeyError, AttributeError, OverflowError) as exc:
            failed[row["id"]] = str(exc)
    out = {"shots": len(rows), "verified": len(valid), "errors": failed, "tolerances": args.tolerances, "groups": {}}
    good = not failed
    for g in args.groups:
        missed = [r["id"] for r in valid if not r[g]["matched"]]
        out["groups"][g] = {
            "aligned": len(valid) - len(missed), "unaligned": missed,
            "widths": dict(Counter(r[g]["width"] for r in valid)),
            "overridden": [r["id"] for r in valid if not r[g]["authored"]],
        }
        if args.require_pose and missed:
            good = False
    if args.detail:
        out["rows"] = valid
    print(json.dumps(out, ensure_ascii=False, indent=2))
    return 0 if good else 1


if __name__ == "__main__":
    sys.exit(main())
