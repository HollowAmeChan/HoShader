"""Prepare versioned motion candidates and single-placement tickets. Never modifies a Unity project."""

import argparse
import json
import subprocess
import sys

from motion_dynamics import file_in
from motion_host import local_path
from motion_import import collect
from motion_placement import DIGITS, MASKS, bind
from motion_probe import runtime
from motion_versions import apply_dynamics, build_take, check_take, summary, verify_bundle


def parser():
    main = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    subs = main.add_subparsers(dest="command", required=True)
    apply = subs.add_parser("apply", allow_abbrev=False)
    apply.add_argument("show")
    apply.add_argument("--preview", required=True, help="Accepted motion_probe.py preview --details JSON")
    apply.add_argument("--out", required=True)
    gather = subs.add_parser("collect", allow_abbrev=False)
    gather.add_argument("report", help="On-disk ho_motion.py edit/contact report")
    gather.add_argument("--source", required=True)
    gather.add_argument("--actor", required=True)
    gather.add_argument("--rig")
    gather.add_argument("--out", required=True)
    gather.add_argument("--workspace", default=".")
    layer = subs.add_parser("layer", allow_abbrev=False, help="Overlay one Humanoid region on one occurrence")
    for cmd in (subs.add_parser("place", allow_abbrev=False), layer):
        cmd.add_argument("show")
        cmd.add_argument("--take", required=True)
        cmd.add_argument("--out", required=True)
        cmd.add_argument("--workspace", default=".")
        actor = cmd.add_mutually_exclusive_group(required=True)
        actor.add_argument("--role")
        actor.add_argument("--slot", type=int)
        window = cmd.add_mutually_exclusive_group(required=True)
        window.add_argument("--section")
        window.add_argument("--seconds", nargs=2)
        window.add_argument("--show-frames", type=int, nargs=2)
        cmd.add_argument("--occurrence", type=int)
        cmd.add_argument("--cycles", type=int)
        cmd.set_defaults(frame=None)
    layer.add_argument("--mask", choices=MASKS, nargs="+", required=True)
    layer.add_argument("--keep-fingers", choices=DIGITS, nargs="+", action="extend", default=[],
                       help="Preserve all three original joint rotations for these fingers")
    layer.add_argument("--blend", choices=("override", "additive"), required=True)
    layer.add_argument("--strength", default="1")
    layer.add_argument("--fade", nargs=2, default=("0", "0"), metavar=("IN", "OUT"), help="Show seconds")
    layer.add_argument("--donor-frames", type=int, nargs=2, metavar=("FIRST", "LAST"),
                       help="Inclusive source keys on A and B mapped to the selection. Required for another base")
    layer.add_argument("--donor-actor", help="Confirm the source performer when borrowing from another actor")
    verify = subs.add_parser("verify", allow_abbrev=False)
    verify.add_argument("take")
    verify.add_argument("--engine", action="store_true", help="Additionally run HoDynamics integrity checks")
    for cmd in (apply, verify):
        cmd.add_argument("--workspace", default=".", help="All data paths are relative to this directory")
        cmd.add_argument("--config")
        cmd.add_argument("--dynamics")
    return main


def run(args):
    root = local_path(args.workspace)
    if args.command == "apply":
        return build_take(root, args.out, lambda data: apply_dynamics(root, args, data))
    if args.command == "collect":
        return build_take(root, args.out, lambda data: collect(root, args, data))
    if args.command in ("place", "layer"):
        return bind(root, args)
    path = file_in(root, args.take)
    take = check_take(root, str(path))
    result = summary(path, take)
    if args.engine:
        if take["tool"] != "HoDynamics":
            raise ValueError("--engine expects a HoDynamics take")
        result["integrity"] = verify_bundle(runtime(args), path.parent / "data/bundle")
    return result


def main():
    args = parser().parse_args()
    try:
        result = run(args)
        text = json.dumps(result, ensure_ascii=False, allow_nan=False)
    except (
        ValueError,
        TypeError,
        KeyError,
        AttributeError,
        IndexError,
        OverflowError,
        OSError,
        subprocess.TimeoutExpired,
    ) as exc:
        result = dict(ok=False, command=args.command, error=str(exc))
        text = json.dumps(result, ensure_ascii=False)
    sys.stdout.buffer.write((text + "\n").encode("utf-8"))
    return 0 if result["ok"] else 1


if __name__ == "__main__":
    sys.exit(main())
