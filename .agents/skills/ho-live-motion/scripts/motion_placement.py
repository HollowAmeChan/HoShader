"""Bind a checked native take to one main-track use or a local layer in a saved Unity snapshot."""

import hashlib
import math
from pathlib import Path
import re

from motion_dynamics import file_in, map_recipe, read_json
from motion_host import digest
from motion_probe import fingerprint, show_data
from motion_timing import EPS, formation, locate, make_clock, number, require
from motion_versions import check_take, destination, write_new


REGIONS = ("Torso", "Head", "LeftArm", "RightArm", "LeftWrist", "RightWrist", "LeftFingers", "RightFingers")
DIGITS = tuple(side + name for side in ("Left", "Right") for name in ("Thumb", "Index", "Middle", "Ring", "Little"))
MASKS = {region: {region} for region in REGIONS}
MASKS.update(Arms=set(REGIONS[2:4]), Wrists=set(REGIONS[4:6]), Fingers=set(REGIONS[6:]), UpperBody=set(REGIONS))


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


def check_target_guards(root, take, loc, selected, approved):
    """Check pins, actor-specific guards and deliberate contacts on the *target* clock."""
    plan, _, _ = map_recipe(root, take)
    performer = loc["performer"]
    start, end = loc["source"]
    fps = loc["fps"]
    # Torso changes can move both arms. Keep actor-side guards separate for limb edits.
    sides = {"L", "R"} if selected & {"Torso", "Head"} else {region[0] for region in selected}
    for pin in plan.get("pins", []):
        if start - EPS <= pin / fps < end - EPS:
            require(pin in approved.get("pins", []), f"Target pin at source frame {pin}")
    for raw in plan.get("protect", []):
        guard = {"frames": raw} if isinstance(raw, list) else raw
        if performer not in guard.get("actors", [performer]) or sides.isdisjoint(guard.get("sides", "LR")):
            continue
        if "frames" in guard:
            first, last = guard["frames"]
            low, high = first / fps, (last + 1) / fps
        else:
            low, high = guard.get("seconds", (0, take["frames"] / fps))
        if start < high - EPS and end > low + EPS:
            require(raw in approved.get("protect", []), f"Protected target or contact at source {guard}")


def layer_spec(root, args, loc, version, target, take_path):
    """Keep the donor A/B clock distinct from the target C and the show clock."""
    span = loc["spans"][0]
    cut = span["main"][0]
    basis = version["inputs"][version["source"]]
    same = basis == cut["sha256"]
    require(cut["sha256"] != version["sha256"][version["file"]], "Target already contains this take")
    require(args.donor_actor is None or args.donor_actor == version["actor"], "Wrong donor actor")
    require(
        args.donor_actor or (version["actor"] == loc["performer"] and version.get("role", span["role"]) == span["role"]),
        "Confirm the source performer with --donor-actor before borrowing from another actor",
    )
    fps, frames = number(version["fps"]), version["frames"]
    require(fps > 0 and type(frames) is int and frames > 0, "Invalid donor clock")
    if same:
        require(abs(fps - loc["fps"]) < 1e-4 and frames == target["frames"], "Donor clock differs from source")
    if args.donor_frames is None:
        require(same, "Another base requires explicit --donor-frames on the original take")
        start, end = loc["source"]
        first, last = loc["sourceFrames"]
    else:
        first, last = args.donor_frames
        require(0 <= first <= last < frames, "Donor keys outside the original take")
        start, end = first / fps, (last + 1) / fps
    a, b = version["editedFrames"]
    if args.blend == "additive":
        require(first <= b and last >= a, "No edited samples in the donor range")
    duration = loc["spans"][-1]["motion"][1] - span["motion"][0]
    show_duration = loc["show"][1] - loc["show"][0]
    weight = number(args.strength)
    fade_in, fade_out = map(number, args.fade)
    require(0 < weight <= 1, "Layer strength must be in (0, 1]")
    require(min(fade_in, fade_out) >= 0 and fade_in + fade_out <= show_duration + EPS, "Invalid show fades")
    selected = set().union(*(MASKS[m] for m in args.mask))
    # Preserve local rotations on specified digits, without weakening contact or overlap guards.
    keep = args.keep_fingers
    require(len(set(keep)) == len(keep) and set(keep) <= set(DIGITS), "Duplicate or invalid finger")
    for side in ("Left", "Right"):
        count = sum(name.startswith(side) for name in keep)
        require(not count or (side + "Fingers" in selected and count < 5),
                "Keep only a subset of fingers on a hand included in the mask")
    approved = {}
    # Same-source HoDynamics corrections can preserve guards already verified in their recipe.
    # An explicit re-timing or transfer must satisfy the new window independently.
    if same and args.donor_frames is None and version["tool"] == "HoDynamics" and version["actor"] == loc["performer"]:
        approved = read_json(take_path.parent / "data/bundle/recipe.json")
    check_target_guards(root, target, loc, selected, approved)
    for s in loc["spans"]:
        for other in s["layers"]:
            # Explicit joint weights can narrow or extend a mask. Check them on the bound rig in Unity.
            if not other["weights"]:
                for name in (other["mask"] or "").split(","):
                    region = MASKS.get(name.strip())
                    require(region and selected.isdisjoint(region), "Overlapping layer mask: " + str(other["name"]))
    return dict(
        blend=args.blend.capitalize(), mask=", ".join(m for m in REGIONS if m in selected),
        strength=weight, fadeIn=fade_in * duration / show_duration, fadeOut=fade_out * duration / show_duration,
        actor=version["actor"], basisSha256=basis, frames=frames, fps=fps,
        donor=[start, end], speed=(end - start) / duration,
        **({"keepFingers": [d for d in DIGITS if d in keep]} if keep else {}),
    )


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
    overlay = args.command == "layer"
    loc = locate(show, args, aliases, allow_layers=overlay)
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
    target = show["takes"][loc["take"]]
    if overlay:
        layer = layer_spec(root, args, loc, version, target, take_path)
    else:
        require(version["inputs"][original] == cut["sha256"], "Take was built from a different source revision")
        require(
            loc["performer"] == version["actor"] and version.get("role", span["role"]) == span["role"],
            "Candidate performer differs from placement",
        )
        require(
            abs(version["fps"] - loc["fps"]) < 1e-4 and version["frames"] == target["frames"],
            "Revision clock differs from placement",
        )
        a, b = loc["sourceFrames"]
        first, last = version["editedFrames"]
        require(a <= first <= last <= b, "Select the complete edited source window on one cut")
        if cut["capturedPath"]:
            require(version.get("rigSha256"), "Captured XZ travel needs a checked reference rig")
    rig = target.get("rig")
    if rig and (not overlay or (layer["basisSha256"] == cut["sha256"] and version.get("rigSha256"))):
        rig = file_in(root, rig if isinstance(rig, str) else rig["path"])
        require(digest(rig) == version["rigSha256"], "Placement uses a different rig")
    cut_index = loc["cutIndex"]
    source = part["cuts"][cut_index]
    require(snapshot_bytes == shot.read_text(encoding="utf-8-sig").strip().encode(), "Recapture changed snapshot")
    token = hashlib.sha256(snapshot_bytes).hexdigest()
    ticket = dict(
        version=(3 if layer.get("keepFingers") else 2) if overlay else 1,
        track="layer" if overlay else "main",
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
        fps=loc["fps"] if overlay else version["fps"],
        frames=target["frames"],
        rigSha256=version.get("rigSha256") or "",
        take=version["id"],
        outputSha256=version["sha256"][output],
        editedFrames=version["editedFrames"],
    )
    if overlay:
        ticket["layer"] = layer
    path = destination(root, args.out)
    path.parent.mkdir(parents=True, exist_ok=True)
    write_new(path, ticket)
    result = dict(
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
    if overlay:
        risks = {}
        for s in loc["spans"]:
            for peer in s["neighbours"]:
                if peer["review"]:
                    risks.setdefault(peer["role"], set()).update(peer["review"])
        result.update(
            basis=str(file_in(root, original)), layer=layer, motion=ticket["motion"],
            neighbours={role: sorted(issues) for role, issues in risks.items()},
        )
        if risks:
            result["warnings"] = [*version["warnings"], "Check neighbours on stage: " + ", ".join(risks)]
    return result
