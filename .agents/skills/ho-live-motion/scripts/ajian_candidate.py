"""Generate a reversible Ajian 6.3 timing candidate from local HoLive control keys."""
import argparse
from contextlib import contextmanager
from copy import deepcopy
import json
import os
from pathlib import Path
import sys

import numpy as np
from scipy.spatial.transform import Rotation


@contextmanager
def engine(path):
    path = Path(path).resolve()
    for required in ("motion.py", "runtime/render.js", "model/synthetic.json", "movement/rig.py"):
        if not (path / required).is_file():
            raise FileNotFoundError(path / required)
    cwd = Path.cwd()
    sys.path.insert(0, str(path))
    try:
        os.chdir(path)
        import motion
        from movement import rig
        if Path(motion.__file__).resolve() != path / "motion.py" or len(rig.ids) != 51:
            raise ValueError("Unexpected Ajian build or module path")
        yield motion.rebuild, rig
    finally:
        os.chdir(cwd)
        sys.path.pop(0)


def grid_for(u):
    """Project the authored clock to legal ticks. Warp results back, never snap saved keys."""
    n = len(u)
    if not 3 <= n <= 21 or u[0] != 0 or u[-1] != 1 or not np.all(np.diff(u) >= .0001 - 1e-7):
        raise ValueError("Use 3–21 strictly increasing keys including u=0 and 1")
    ticks = [0]
    for i in range(1, n):
        ticks.append(min(40 - 2*(n-1-i), max(ticks[-1]+2, int(round(40*u[i])))))
    return ticks


def basis(rig, target, mode):
    """A reversible *control* rig. Never transfer Humanoid muscle numbers as FBX quaternions."""
    left = target.startswith("Left")
    wrist, sign = (9, -1.) if left else (35, 1.)
    if target in ("LeftDigits", "RightDigits") and mode == "hand":
        # Each column of the linear map describes a curl or a fan in local rotation-vector space.
        # Independent joint channels provide an inverse outside the Ajian renderer.
        A = np.zeros((51, 3, 6))
        normal = rig.unit(np.array([-.77*sign, -.64, 0.]))
        for d, d0 in enumerate([12, 0, 3, 6, 9]):
            base = wrist + 1 + d0
            for part, amount in enumerate([1.17, 1.58, 1.10] if d else [.68, .90, .65]):
                j = base + part
                forward = rig.unit(rig.vec(base + min(2, part+1)))
                fold = rig.unit(np.cross(forward, normal))
                A[rig.ids.index(j), :, d] = fold * amount
                if part == 0:
                    A[rig.ids.index(j), :, 5] = rig.unit(np.cross(forward, fold)) * [0, .34, -.12, -.19, -.31][d]
    elif target in ("LeftWrist", "RightWrist") and mode in ("offset", "pose"):
        A = np.zeros((51, 3, 2))
        A[rig.ids.index(wrist), :, :] = np.array([[0, .74], [0, sign*.58], [sign*1.22, 0]])
    elif target in ("Head", "Neck") and mode in ("offset", "pose"):
        A = np.zeros((51, 3, 3))
        A[rig.ids.index(5 if target == "Head" else 4)] = np.array([[-.68, 0, 0], [0, 0, .82], [0, -.55, 0]])
    else:
        raise ValueError("Use hand + LeftDigits/RightDigits, or offset/pose + LeftWrist/RightWrist/Head/Neck")
    return A.reshape(153, -1)


def solve(layer, rebuild, rig, fps=60):
    target, mode = layer["target"], layer["mode"]
    duration = layer["end"] - layer["start"]
    # Unity stores seconds as float32. Subtracting two late key times can lose a few microseconds.
    if .1 - 2e-5 <= duration < .1 or 30 < duration <= 30 + 2e-5:
        duration = max(.1, min(30., duration))
    if not .1 <= duration <= 30 or not 24 <= fps <= 240:
        raise ValueError("Use a 0.1–30 second layer and 24–240 Hz")
    keys = layer["keys"]
    u = np.array([k["u"] for k in keys], dtype=float)
    grid = grid_for(u)
    x = np.array([k["values"] for k in keys], dtype=float)
    A = basis(rig, target, mode)
    low = 0 if mode == "hand" else -1
    if x.shape != (len(keys), A.shape[1]) or not np.all((low <= x) & (x <= 1)):
        raise ValueError(f"Each key needs {A.shape[1]} controls within [{low}, 1]")
    rotvec = (x @ A.T).reshape(-1, 3)
    quat = Rotation.from_rotvec(rotvec).as_quat().reshape(len(u), 204)
    poses = np.column_stack([np.tile([0., .91, 0.], (len(u), 1)), quat])
    # render.js uses round(fps * duration) + 1 samples. Sample the shortest grid interval
    # at least twice internally so very short or densely keyed layers still have in-betweens.
    # The clip's actual frame rate and each hand-authored time remain unchanged.
    internal_hz = max(fps, int(np.ceil(80 / (min(np.diff(grid)) * duration))))
    result = rebuild(dict(duration=duration, poses=poses.tolist(), grid=grid), fps=internal_hz)
    if result["inputTicks"] != grid:
        raise RuntimeError("Unexpected Ajian key schedule")
    p = np.asarray(result["poses"])
    rv = Rotation.from_quat(p[:, 3:].reshape(-1, 4)).as_rotvec().reshape(-1, 153)
    raw = rv @ np.linalg.pinv(A).T
    clock = np.interp(np.linspace(0., 40., len(raw)), grid, u)
    # Reject overshoot on held poses, leave the surrounding authoring and true key times intact.
    samples = []
    clipped = 0
    # Prioritize authored keys on collision. Preserve a float32-safe separation between
    # generated samples even when the inverse time warp crowds a few grid cells.
    gap = max(2e-6, min(.0001, .08 / max(len(raw), 1), .2 * np.min(np.diff(u))))
    for t, v in zip(clock, raw):
        if np.min(np.abs(t-u)) <= gap or (samples and t - samples[-1]["u"] <= 2e-6):
            continue
        i = np.searchsorted(u, t) - 1
        a, b = x[i], x[i+1]
        guarded = np.clip(v, np.minimum(a, b), np.maximum(a, b))
        clipped += int(np.any(np.abs(guarded-v) > 1e-4))
        samples.append({"u": float(t), "values": guarded.round(7).tolist()})
    samples.extend(deepcopy(keys))
    samples.sort(key=lambda s: s["u"])
    if not np.all(np.diff(np.asarray([k["u"] for k in samples], dtype=np.float32)) >= 1e-6):
        raise ValueError("Timing samples collide at float32 precision")
    if len(samples) <= len(keys):
        raise ValueError("Sample rate too low for these keys")
    layer["candidate"] = dict(solver="Ajian 6.3", mode=mode, target=target, anchors=deepcopy(keys), samples=samples)
    layer["useCandidate"] = True
    return dict(target=target, keys=len(keys), grid=grid, samples=len(samples), internal_hz=internal_hz, bounded_samples=clipped,
                max_timing_warp_ms=round(1000 * duration * np.max(np.abs(u - np.array(grid)/40)), 2))


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("plan", type=Path)
    p.add_argument("--ajian", type=Path, required=True, help="Trusted local Ajian checkout containing motion.py")
    p.add_argument("--layer", type=int, action="append", required=True, help="One-based index, repeatable")
    p.add_argument("--fps", type=int, default=60)
    p.add_argument("--out", type=Path, required=True)
    args = p.parse_args()
    doc = json.loads(args.plan.read_text(encoding="utf-8-sig"))
    if doc.get("version") != 1 or any(not 1 <= n <= len(doc["layers"]) for n in args.layer):
        raise ValueError("Expected a v1 plan and existing layer numbers")
    if args.out.exists():
        raise FileExistsError(args.out)
    with engine(args.ajian) as (rebuild, rig):
        for n in dict.fromkeys(args.layer):
            print(json.dumps(solve(doc["layers"][n-1], rebuild, rig, args.fps)))
    with args.out.open("x", encoding="utf-8") as stream:
        json.dump(doc, stream, ensure_ascii=False, allow_nan=False, indent=2)


if __name__ == "__main__":
    main()
