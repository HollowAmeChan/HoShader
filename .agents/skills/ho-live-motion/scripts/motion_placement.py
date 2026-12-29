"""Bind a checked, full-length native take to one main-track use in a saved Unity snapshot."""

import hashlib
import math
from pathlib import Path
import re

from motion_dynamics import file_in, read_json
from motion_host import digest
from motion_probe import fingerprint, show_data
from motion_timing import EPS, formation, locate, make_clock, number, require
from motion_versions import check_take, destination, write_new


def cycle_for(clock, loc, cycles):
    period = number(clock.get("loopSeconds", 0))
    if not period:
        require(cycles is None, "Only looped motion accepts --cycles")
        return 0, 1, 0.0
    require(cycles is not None and 2 <= cycles <= 1000, "Loop requires explicit finite --cycles 2..1000")
    motion, _, _ = make_clock(clock.get("motion", {}), loc["clipIn"])
    begin, end = map(motion, loc["show"])
    cycle = math.floor((begin + EPS) / period)
    require(0 <= cycle < cycles and end <= (cycle + 1) * period + EPS, "Selection outside one finite cycle")
    return cycle, cycles, period


def key(value):
    return isinstance(value, str) and re.fullmatch(r"[0-9a-f]{32}:-?[0-9]+", value)


def bind(root, args):
    # Load the timing/cast via exactly the same path as locate/preview. No match by name or nearest time.
    show, aliases = show_data(root, file_in(root, args.show))
    require("snapshot" in show, "Placement needs a fresh HoMotionSnapshot of a saved choreography")
    shot = file_in(root, show["snapshot"])
    snapshot_bytes = shot.read_text(encoding="utf-8-sig").strip().encode()
    info = read_json(shot)
    require(
        key(info.get("choreography"))
        and info.get("choreographySha256")
        and info.get("motions")
        and all(info["motions"])
        and info["parts"] == show["parts"],
        "Expected saved motion assets",
    )
    loc = locate(show, args, aliases)
    require(not loc["blocked"], "Ambiguous placement: " + ", ".join(loc["blocked"]))
    span = loc["spans"][0]
    cut = span["main"][0]
    part = next(p for p in info["parts"] if p["role"] == span["role"])
    bindings = info.get("bindings", [])
    require(
        len(bindings) == len(info["parts"]) and bindings[info["parts"].index(part)],
        "Recapture the saved scene with actor identities",
    )
    require(
        span.get("actor")
        and span["actor"] == part["actor"]
        and span["slot"] == part["slot"]
        and span.get("avatar") == part.get("avatar")
        and span["formation"] == formation(part),
        "Current player does not match the cast at this time",
    )
    require(key(cut["clip"]) and cut.get("sha256"), "Expected a saved clip with a fingerprint")
    cycle, cycles, period = cycle_for(show.get("clock", {}), loc, args.cycles)
    take_path = file_in(root, args.take)
    version = check_take(root, str(take_path))
    require(
        version["fullLength"] and not version.get("grouped"), "Cannot detach a cropped, retimed or group take"
    )
    original, output = version["source"], version["file"]
    require(
        Path(output).suffix.lower() == ".anim"
        and Path(original).suffix.lower() == ".anim"
        and cut["path"].lower().endswith(".anim"),
        "Native .anim source and revision required. No implicit conversion",
    )
    require(version["inputs"][original] == cut["sha256"], "Take was built from a different source revision")
    require(
        loc["performer"] == version["actor"] and version.get("role", span["role"]) == span["role"],
        "Candidate performer differs from placement",
    )
    require(
        abs(version["fps"] - loc["fps"]) < 1e-4 and version["frames"] == show["takes"][loc["take"]]["frames"],
        "Revision clock differs from placement",
    )
    a, b = loc["sourceFrames"]
    first, last = version["editedFrames"]
    require(a <= first <= last <= b, "Select the complete edited source window on one cut")
    if cut["capturedPath"]:
        require(version.get("rigSha256"), "Captured XZ travel needs a checked reference rig")
    rig = show["takes"][loc["take"]].get("rig")
    if rig:
        rig = file_in(root, rig if isinstance(rig, str) else rig["path"])
        require(digest(rig) == version["rigSha256"], "Placement uses a different rig")
    cut_index = loc["cutIndex"]
    source = part["cuts"][cut_index]
    require(snapshot_bytes == shot.read_text(encoding="utf-8-sig").strip().encode(), "Recapture changed snapshot")
    token = hashlib.sha256(snapshot_bytes).hexdigest()
    ticket = dict(
        version=1,
        track="main",
        tool=version["tool"],
        choreography=info["choreography"],
        snapshot=token,
        showHash=fingerprint(show),
        role=span["role"],
        slot=span["slot"],
        performer=loc["performer"],
        actor=span["actor"],
        section=args.section or "",
        occurrence=args.occurrence or 0,
        index=cut_index,
        cycle=cycle,
        cycles=cycles,
        period=period,
        indexAfter=cycle * len(part["cuts"]) + cut_index,
        show=loc["show"],
        motion=[span["motion"][0], loc["spans"][-1]["motion"][1]],
        source=loc["source"],
        keys=loc["sourceFrames"],
        clip=cut["clip"],
        sha256=cut["sha256"],
        start=number(source["start"]),
        trim=number(source["from"]),
        end=number(source["to"]),
        speed=number(source["speed"]),
        offsetXZ=cut["offsetXZ"],
        capturedPath=cut["capturedPath"],
        fps=version["fps"],
        frames=version["frames"],
        rigSha256=version.get("rigSha256") or "",
        take=version["id"],
        outputSha256=version["sha256"][output],
        editedFrames=version["editedFrames"],
    )
    path = destination(root, args.out)
    path.parent.mkdir(parents=True, exist_ok=True)
    write_new(path, ticket)
    return dict(
        ok=True,
        ticket=str(path),
        ticketSha256=digest(path),
        file=str(take_path.parent / "data" / output),
        take=version["id"],
        role=span["role"],
        cutIndex=cut_index,
        cycle=cycle,
        indexAfter=ticket["indexAfter"],
        show=ticket["show"],
        warnings=version["warnings"],
        finalCastVerified=False,
    )
