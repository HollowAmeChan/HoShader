"""Plan a FlowHMR pilot, explicitly run one local take, or audit existing SMPL-H takes."""

import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
import zipfile

from motion_host import digest, local_path, settings

ENTRY = "run_v2m_demo_generation.py"
MODELS = (
    "flowhmr_latest/flowhmr_latest.ckpt", "flowhmr_latest/config.yml", "yolox/yolox_l.pth",
    "sam-3d-body-dinov3/model.ckpt", "sam-3d-body-dinov3/model_config.yaml",
    "sam-3d-body-dinov3/assets/mhr_model.pt", "body_models/smpl_neutral_J_regressor.pt",
    "vggt-omega/vggt_omega_1b_512.pt",
)
BODIES = ("body_models/smplh/neutral/model.npz", "mano_v1_2/models/SMPLH_male.pkl",
          "mano_v1_2/models/SMPLH_female.pkl")


def check(condition, reason):
    if not condition:
        raise ValueError(reason)


def installation(cfg):
    """File discovery only. Never import the solver, load weights or start a service here."""
    if not cfg.get("flowhmr"):
        return dict(configured=False, cliFilesPresent=False, runtimeTested=False)
    home = local_path(cfg["flowhmr"])
    default = home / ".venv" / ("Scripts/python.exe" if os.name == "nt" else "bin/python")
    exe = local_path(cfg.get("flowhmr_python") or default)
    models = home / "models"

    def found(path):
        return path.is_file() and path.stat().st_size > 0

    missing = [item for item in MODELS if not found(models / item)]
    if not any(found(models / item) for item in BODIES):
        missing.append("SMPL-H reference")
    # 0.5.1 checks VGGT even on the CLI's fixed-camera path.
    absent = [item for item in (ENTRY, "flowhmr/pipeline/v2m_inference.py") if not found(home / item)]
    if not exe.is_file():
        absent.append("flowhmr_python")
    version = home / "FlowHMR-Version.txt"
    return dict(configured=True, home=str(home), python=str(exe), runtimeTested=False,
                version=version.read_text(encoding="utf-8-sig").strip() if version.is_file() else None,
                missing=absent, missingModels=missing, cliFilesPresent=not (absent or missing))


def unique_roles(names):
    check(all(n and n == n.strip() for n in names) and len({n.casefold() for n in names}) == len(names),
          "Use distinct, nonempty actor keys")


def plan(args):
    cfg = settings(args.config)
    if args.flowhmr:
        cfg["flowhmr"] = args.flowhmr
    if args.python:
        cfg["flowhmr_python"] = args.python
    video = local_path(args.video)
    check(video.is_file() and video.stat().st_size > 0 and
          video.suffix.lower() in (".mp4", ".mov", ".mkv", ".avi", ".m4v", ".webm"), "Expected a local video")
    unique_roles(args.role)
    check(1 <= args.steps <= 100 and 0 <= args.seed <= 2147483647, "Invalid step count or seed")
    params = dict(steps=args.steps, seed=args.seed, static_camera=args.camera == "fixed", auto_frames=False)
    if args.frames:
        start, stop = args.frames
        check(0 <= start < stop, "Use a nonempty [start, stop) on the normalized 30 Hz timeline")
        params.update(start_frame=start, end_frame=stop - 1)
    files = installation(cfg)
    mcp = dict(video_path=str(video), selection_policy="explicit", params=params)
    return dict(ok=True, readOnly=True, action="plan", roles=args.role, sourceSha256=digest(video),
                fileBytes=video.stat().st_size, local=files, computeConfirmed=False, inferenceStarted=False,
                singleClipCli=len(args.role) == 1 and not args.frames, mcpImport=mcp,
                mcpSizeOK=video.stat().st_size <= 1024**3, frames30=args.frames)


def array(z, key, shape, kinds="f"):
    import numpy as np
    check(key in z, f"Missing {key}")
    a = z[key]
    check(a.shape == shape and a.dtype.kind in kinds and np.isfinite(a).all(), f"Invalid {key}, expected {shape}")
    return a


def inspect_take(path, actor):
    import numpy as np
    path = local_path(path)
    check(path.is_file() and path.suffix.lower() == ".npz", "Use one FlowHMR NPZ per actor")
    sha = digest(path)
    with np.load(path, allow_pickle=False) as z:
        frames = int(array(z, "num_frames", (), "iu").item())
        fps = float(array(z, "mocap_framerate", (), "iuf").item())
        check(frames > 0 and 0 < fps <= 240, "Invalid take length or rate")
        array(z, "poses", (frames, 52, 3))
        array(z, "trans", (frames, 3))
        for key, dims in (("Rh", (3,)), ("foot_contacts", (4,)), ("pelvis_world", (3,)),
                          ("stage_pelvis", (3,)), ("stage_joints", (52, 3))):
            if key in z:
                array(z, key, (frames, *dims))
        stage = "stage_pelvis" in z and "stage_joints" in z
        check(stage or not ("stage_pelvis" in z or "stage_joints" in z), "Incomplete stage registration")
    check(sha == digest(path), "Take changed during inspection")
    return dict(role=actor, path=str(path), sha256=sha, frames=frames, fps=fps,
                stageFields=stage, nextCheck="motion_probe inspect" if stage else "register pelvis and skeleton")


def runs(mask, start):
    """Absolute half-open runs in the normalized clip, not original camera frames."""
    import numpy as np
    edges = np.flatnonzero(np.diff(mask.astype(np.int8), prepend=0, append=0))
    return (edges.reshape(-1, 2) + start).tolist()


def inspect(args):
    import numpy as np
    unique_roles([key for key, _ in args.actor])
    takes = [inspect_take(path, key) for key, path in args.actor]
    check(len({a["path"] for a in takes}) == len(takes), "Actor mapping reuses a file")
    start = args.start
    fps, n = takes[0]["fps"], takes[0]["frames"]
    first, end = start, start + n
    check(start >= 0 and all((t["fps"], t["frames"]) == (fps, n) for t in takes), "Take clock mismatch")
    start, stop = args.frames or (first, end)
    check(first <= start < stop <= end, "The selection must be inside the supplied take")
    result = dict(ok=True, action="inspect", readOnly=True, actors=takes, frameRange=[start, stop],
                  takeRange=[first, end], takeLocalFrames=[start-first, stop-first],
                  seconds=[start / fps, stop / fps], commonClockVerified=False, sharedStageVerified=False)
    if args.timing:
        with np.load(args.timing, allow_pickle=False) as z:
            t, ids, pts = z["t"], z["ids"], z["original_pts"]
            check(t.ndim == pts.ndim == 1 and len(t) >= end and ids.shape == t.shape and
                  ids.dtype.kind in "iu" and np.isfinite(pts).all() and np.all(pts[1:] >= pts[:-1]) and
                  np.all(ids[1:] >= ids[:-1]) and ids.min() >= 0 and ids.max() < len(pts) and
                  np.allclose(t, np.arange(len(t)) / fps, rtol=0, atol=1e-5), "Invalid video time map")
            result["timing"] = dict(sha256=digest(Path(args.timing)), samples=len(t),
                                    firstSourceFrame=int(ids[start]), lastSourceFrame=int(ids[stop - 1]),
                                    firstPTS=float(pts[ids[start]]), lastPTS=float(pts[ids[stop - 1]]),
                                    repeatedFrames=int(np.count_nonzero(np.diff(ids[start:stop]) == 0)))
    check(bool(args.tracks) == bool(args.columns), "Pass --tracks and its explicit zero-based --columns together")
    check(args.identity_min is None or (args.tracks and 0 <= args.identity_min <= 1),
          "Identity threshold requires tracks and a value in [0,1]")
    if args.tracks:
        with np.load(args.tracks, allow_pickle=False) as z:
            v = z["visible"]
            check(v.ndim == 2 and v.dtype.kind == "b" and len(v) >= end and
                  len(set(args.columns)) == len(args.columns) == len(takes) and
                  min(args.columns) >= 0 and max(args.columns) < v.shape[1], "Invalid visibility table or column map")
            if args.timing:
                check(len(v) == result["timing"]["samples"], "Observation and timing lengths differ")
            flags = ~v
            if "hidden" in z:
                flags |= array(z, "hidden", v.shape, "b")
            identity = None
            if args.identity_min is not None:
                identity = array(z, "identity_conf", v.shape)
                check(identity.min() >= 0 and identity.max() <= 1, "Invalid identity confidences")
                result["identityMin"] = args.identity_min
            result["tracksSha256"] = digest(Path(args.tracks))
            for actor, col in zip(takes, args.columns):
                f = flags[start:stop, col]
                actor.update(column=col, unobservedFrames=int(f.sum()), review=runs(f, start))
                if identity is not None:
                    actor["identityReview"] = runs(identity[start:stop, col] < args.identity_min, start)
    return result


# Only a trusted local checkout selected by the user/operator supplies executable code.
# Keep the upstream entry point and model search paths, but isolate even its feature cache.
LAUNCH = """
import sys
from pathlib import Path
root, output, video, *opts = sys.argv[1:]
sys.path.insert(0, root)
import run_v2m_demo_generation as demo
if Path(demo.__file__).resolve() != Path(root) / "run_v2m_demo_generation.py":
    raise ValueError("Unexpected FlowHMR entry")
demo.OUTPUT_ROOT = output
sys.argv = [demo.__file__, video, *opts]
demo.main()
"""


def run_local(args):
    report = plan(args)
    check(report["singleClipCli"], "Local demo accepts one single-performer clip only, use explicit selection for groups")
    check(report["sourceSha256"] == args.confirm_local, "Review this file and confirm local compute before inference")
    cfg = report["local"]
    check(cfg["cliFilesPresent"] and cfg["version"] == "0.5.1", "Check the 0.5.1 checkout, runtime and model files")
    import numpy  # Ensure the host can verify the result before starting expensive work.
    video = Path(report["mcpImport"]["video_path"])
    check(video.stem.strip(". ") and not video.stem.startswith("-"), "Use a simple clip name")
    dest = local_path(args.out)
    dest.mkdir(parents=True, exist_ok=False)
    cmd = [cfg["python"], "-B", "-I", "-c", LAUNCH, cfg["home"], str(dest), str(video),
           "--steps", str(args.steps), "--seed", str(args.seed)]
    if args.camera == "fixed":
        cmd.append("--static_camera")
    with (dest / "capture.log").open("xb") as stream:
        proc = subprocess.run(cmd, cwd=cfg["home"], stdout=stream, stderr=subprocess.STDOUT,
                              stdin=subprocess.DEVNULL, timeout=args.timeout)
    check(proc.returncode == 0, f"FlowHMR exited {proc.returncode}. Inspect {dest / 'capture.log'}")
    check(digest(video) == report["sourceSha256"], "Source changed while running FlowHMR")
    tag = "flowhmr_latest" + (f"_seed{args.seed}" if args.seed else "")
    result = inspect_take(dest / video.stem / (tag + ".npz"), args.role[0])
    check(result["fps"] == 30, "Unexpected sampling rate for a 30 Hz job")
    report.update(action="run-local", readOnly=False, computeConfirmed=True, inferenceStarted=True, take=result)
    with (dest / "capture.json").open("x", encoding="utf-8") as f:
        json.dump(report, f, ensure_ascii=False, indent=2)
    return report


def main():
    p = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    sub = p.add_subparsers(required=True, dest="action")
    for mode in ("plan", "run-local"):
        q = sub.add_parser(mode, allow_abbrev=False)
        q.add_argument("video")
        q.add_argument("--config")
        q.add_argument("--flowhmr", help="Trusted FlowHMR-Windows checkout")
        q.add_argument("--python", help="Trusted inference interpreter")
        q.add_argument("--role", action="append", required=True)
        q.add_argument("--camera", choices=("fixed", "moving"), required=True)
        q.add_argument("--frames", nargs=2, type=int, metavar=("START", "STOP"))
        q.add_argument("--steps", type=int, default=20)
        q.add_argument("--seed", type=int, default=0)
        if mode == "run-local":
            q.add_argument("--confirm-local", required=True, metavar="VIDEO_SHA256")
            q.add_argument("--out", required=True, help="Unused output directory")
            q.add_argument("--timeout", type=int, default=1800)
    q = sub.add_parser("inspect", allow_abbrev=False)
    q.add_argument("--actor", nargs=2, action="append", required=True, metavar=("ROLE", "NPZ"))
    q.add_argument("--start", type=int, default=0, help="Absolute frame of the first stored sample")
    q.add_argument("--frames", nargs=2, type=int, metavar=("START", "STOP"), help="Absolute half-open range")
    q.add_argument("--identity-min", type=float, help="Flag low identity_conf separately from visibility")
    q.add_argument("--timing")
    q.add_argument("--tracks")
    q.add_argument("--columns", nargs="+", type=int)
    args = p.parse_args()
    try:
        check(getattr(args, "timeout", 1) > 0, "Timeout must be positive")
        result = {"plan": plan, "inspect": inspect, "run-local": run_local}[args.action](args)
    except (ValueError, OSError, TypeError, IndexError, KeyError, EOFError, ImportError,
            AttributeError, OverflowError, zipfile.BadZipFile, subprocess.TimeoutExpired) as ex:
        result = dict(ok=False, action=args.action, error=str(ex), readOnly=args.action != "run-local")
    sys.stdout.buffer.write((json.dumps(result, ensure_ascii=False, allow_nan=False) + "\n").encode())
    return 0 if result["ok"] else 1


if __name__ == "__main__":
    sys.exit(main())
