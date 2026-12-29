"""Locate a show selection on exported HoMotion tracks. Data only, no Unity host."""

from fractions import Fraction
from itertools import pairwise
import math

EPS = 1e-9  # HoMotionSection.TimeTolerance


def require(ok, message):
    if not ok:
        raise ValueError(message)


def number(value):
    try:
        if isinstance(value, bool) or not isinstance(value, (float, int, str)):
            raise ValueError()
        x = float(Fraction(value)) if isinstance(value, str) else float(value)
        if math.isfinite(x):
            return x
    except (ValueError, OverflowError, ZeroDivisionError):
        pass
    raise ValueError(f"Expected a finite number or ratio, got {value!r}")


def name(value, field):
    require(isinstance(value, str) and value and value.strip() == value, f"Missing or ambiguous {field}")
    return value


def only(row, keys, what):
    require(isinstance(row, dict), f"Expected an object for {what}")
    unknown = sorted(set(row) - set(keys.split()))
    require(not unknown, f"Unknown {what} fields: {unknown}")


def interval(row):
    a, b = number(row["start"]), number(row["end"])
    require(0 <= a < b, "Expected start < end in show seconds")
    return a, b


def selection(show, args):
    # Selection clocks are local to the show. clipIn is added exactly once.
    if args.section is not None:
        sections = sorted(interval(s) for s in show.get("sections", []) if s["name"] == args.section)
        require(sections, f"No section {args.section!r}. Supply its show time or an exact marker")
        if args.occurrence is None:
            require(len(sections) == 1, f"Ambiguous {args.section!r}: {sections}. Choose --occurrence (1-based)")
        i = args.occurrence if args.occurrence is not None else 1
        require(1 <= i <= len(sections), f"Section occurrence out of range: {sections}")
        return sections[i - 1]
    require(args.occurrence is None, "--occurrence requires --section")
    if args.seconds is not None:
        a, b = map(number, args.seconds)
    else:
        fps = number(show.get("clock", {}).get("fps"))
        require(fps > 0, "Output frames need a positive show clock.fps")
        i, j = (args.frame, args.frame + 1) if args.frame is not None else args.show_frames
        a, b = i / fps, j / fps
    require(0 <= a < b, "Expected a nonempty half-open interval")
    return a, b


def keys(a, b, rate):
    # HoDynamics.controls.interval selects only keys in [a,b). No nearest-frame rounding.
    return [math.ceil(a * rate - 1e-7), math.ceil(b * rate - 1e-7) - 1]


def smooth(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def track(rows, takes, layer=False):
    """Validate a single non-nested track before taking any decision from it."""
    require(isinstance(rows, list) and rows, "A track needs clips")
    clips = []
    for i, row in enumerate(rows):
        only(
            row,
            "clip start from to speed fps frames offsetXZ capturedPath path rigPath rigSha256 sha256 metaSha256"
            + (" strength fadeIn fadeOut reference referenceTime" if layer else ""),
            "clip",
        )
        clip = name(row["clip"], "clip")
        meta = takes.get(clip, {})
        rate = number(row.get("fps", meta.get("fps")))
        # AnimationClip.length may be a fraction of a sample. Keep the runtime's
        # endpoint here. Only the external source take needs an integer sample count.
        count = number(row.get("frames", meta.get("frames")))
        require(rate > 0 and count >= 1, f"Invalid clip metadata for {clip}")
        start, src, speed = (number(row.get(k, d)) for k, d in (("start", 0), ("from", 0), ("speed", 1)))
        limit = number(row.get("to", -1))
        if limit == -1:
            limit = count / rate
        require(
            start >= 0 and speed > 0 and 0 <= src < limit <= count / rate + 1e-5,
            f"Clip {clip} needs a valid forward source range",
        )
        end = start + (limit - src) / speed
        require(math.isfinite(end) and start + EPS < end <= 2147483647, f"Invalid duration for {clip}")
        if i:
            require(clips[-1]["start"] + EPS < start and clips[-1]["end"] + EPS < end, "Nested or unsorted clips")
        if i > 1:
            require(start + EPS >= clips[-2]["end"], "Three overlapping clips on one track")
        strength, fade_in, fade_out = (
            number(row.get(k, d)) for k, d in (("strength", 1), ("fadeIn", 0), ("fadeOut", 0))
        )
        require(
            0 <= strength <= 1 and min(fade_in, fade_out) >= 0 and fade_in + fade_out <= end - start + 1e-8,
            "Invalid strip strength or fade",
        )
        if "capturedPath" in row:
            require(type(row["capturedPath"]) is bool, "Invalid capturedPath")
        if "offsetXZ" in row:
            offset = row["offsetXZ"]
            if isinstance(offset, dict):
                only(offset, "x y", "Unity Vector2 offset")
                offset = [offset["x"], offset["y"]]
            require(isinstance(offset, list) and len(offset) == 2, "Expected an XZ offset")
            row = dict(row, offsetXZ=list(map(number, offset)))
        clips.append(
            dict(
                row,
                index=i,
                fps=rate,
                frames=count,
                start=start,
                end=end,
                src=src,
                limit=limit,
                speed=speed,
                strength=strength,
                fadeIn=fade_in,
                fadeOut=fade_out,
            )
        )
    return clips


def active(clips, t, hold):
    # As in HoMotionSchedule.At: a main-track gap holds the preceding pose.
    i = max(0, next((j for j, x in enumerate(clips) if x["start"] > t + EPS), len(clips)) - 1)
    c = clips[i]
    if t + EPS < c["start"] or t + EPS >= c["end"]:
        return ([c] if hold else []), True
    if i and t + EPS < clips[i - 1]["end"]:
        return clips[i - 1 : i + 1], False
    return [c], False


def source_at(clip, t, sample=True):
    end = clip["limit"] - (1 / clip["fps"] if sample else 0)
    return min(max(clip["src"], end), clip["src"] + max(0, t - clip["start"]) * clip["speed"])


def describe(clips, t0, t1, weight=1.0, held=False):
    times = [t0, (t0 + t1) / 2, t1]
    result = []
    for i, c in enumerate(clips):

        def amount(t, i=i, c=c):
            m = 1.0
            if len(clips) == 2:
                f = smooth((t - clips[1]["start"]) / (clips[0]["end"] - clips[1]["start"]))
                m = f if i else 1 - f
            fade = 1.0
            if c["fadeIn"]:
                fade = min(fade, (t - c["start"]) / c["fadeIn"])
            if c["fadeOut"]:
                fade = min(fade, (c["end"] - t) / c["fadeOut"])
            return m * smooth(fade) * weight * c["strength"]

        samples = [source_at(c, t) for t in times]
        a, b = [source_at(c, t, False) for t in (t0, t1)]
        row = dict(
            clip=c["clip"],
            index=c["index"],
            sample=samples,
            weight=[amount(t) for t in times],
            fps=c["fps"],
            frames=c["frames"],
            speed=c["speed"],
        )
        if held:
            row["hold"] = True
        elif b > a:
            row["source"] = [a, b]
            first, last = keys(a, b, c["fps"])
            row["keys"] = [first, last] if first <= last else []
        for k in ("path", "rigPath", "rigSha256", "offsetXZ", "capturedPath", "sha256", "metaSha256"):
            if c.get(k) is not None and c[k] != "":
                row[k] = c[k]
        if c.get("reference") or c.get("referenceTime", -1) != -1:
            fixed = number(c.get("referenceTime", -1))
            row.update(
                reference=c.get("reference") or c["clip"], referenceSample=samples if fixed == -1 else [fixed] * 3
            )
        result.append(row)
    return result


def make_clock(spec, clip_in):
    only(spec, "origin start speed bounds", "clock transform")
    speed = number(spec.get("speed", 1))
    origin, start = number(spec.get("origin", 0)), number(spec.get("start", 0))
    shift = start + (clip_in - origin) * speed
    low, high = map(number, spec["bounds"]) if "bounds" in spec else (0.0, math.inf)
    require(speed > 0 and 0 <= low < high, "Unsupported clock speed or bounds")

    def read(t):
        return min(high, max(low, shift + t * speed))

    def inverse(t):
        return (t - shift) / speed

    return read, inverse, [inverse(low), inverse(high)]


def tracks_for(parts, definitions):
    index = {}
    for p in parts:
        only(p, "role slot actor avatar formation cuts layers", "part")
        role = name(p["role"], "role")
        require(role not in index, f"Duplicate role {role}")
        if "slot" in p:
            require(type(p["slot"]) is int and p["slot"] >= -1, "Invalid slot")
        main = track(p["cuts"], definitions)
        layers = []
        for j, layer in enumerate(p.get("layers", [])):
            only(layer, "name blend mask muted strength strips weights", "layer")
            strength = number(layer.get("strength", 1))
            require(0 <= strength <= 1 and type(layer.get("muted", False)) is bool, "Invalid layer")
            blend = layer.get("blend", "Override")
            require(blend in ("Override", "Additive"), "Invalid layer blend")
            strips = track(layer["strips"], definitions, True)
            for s in strips:
                fixed = number(s.get("referenceTime", -1))
                has_ref = bool(s.get("reference")) or fixed >= 0
                require(
                    (fixed == -1 or fixed >= 0) and (blend == "Additive") == has_ref,
                    "Additive needs a reference. Override must have none",
                )
            if not layer.get("muted") and strength:
                meta = dict(
                    index=j,
                    name=layer.get("name"),
                    blend=blend,
                    mask=layer.get("mask"),
                    weights=layer.get("weights", []),
                )
                layers.append((meta, strength, strips))
        index[role] = main, layers
    return index


def formation(row):
    # Relative matrix of the actor's parent, in the player's common space.
    if "formation" in row and row["formation"] != []:
        m = row["formation"]
        require(isinstance(m, list) and len(m) == 12, "Expected a row-major 3x4 formation matrix")
        return list(map(number, m))


def bindings(show):
    if "cast" in show:
        # Time-dependent casting is explicit. Never fill its gaps from a stale player snapshot.
        result = []
        for c in show["cast"]:
            only(c, "slot role actor avatar formation start end", "cast")
            require(type(c["slot"]) is int and c["slot"] >= 0, "Expected a nonnegative stage slot")
            start, end = interval(c)
            result.append(dict(c, role=name(c["role"], "role"), formation=formation(c), start=start, end=end))
        return result
    return [
        dict(
            slot=p.get("slot", -1),
            role=p["role"],
            actor=p.get("actor"),
            avatar=p.get("avatar"),
            formation=formation(p),
            start=0.0,
            end=math.inf,
        )
        for p in show["parts"]
    ]


def link(item, role, aliases, takes):
    """A Unity GUID identifies a clip, not which revision of its data was loaded."""
    take = aliases.get(item["clip"])
    if take is None:
        return "unmapped_clip"
    meta = takes[take]
    performer = meta["actors"].get(role)
    item.update(take=take, performer=performer)
    if not performer:
        return "unmapped_performer"
    bindings = meta.get("clips")
    explicit = bindings[item["clip"]] if isinstance(bindings, dict) else {}
    if explicit.get("performer", performer) != performer:
        return "clip_performer_mismatch"
    # Both the file and its Unity import settings can change under the same GUID.
    is_fbx = item.get("path", "").lower().endswith(".fbx")
    for field, catalog, mismatch, unknown in (
        ("sha256", "catalogFbx", "clip_hash_mismatch", "unverified_clip"),
        ("metaSha256", "catalogMeta", "import_hash_mismatch", "unverified_import"),
    ):
        expected = [explicit.get(field)]
        if is_fbx:
            expected.append(meta.get(catalog, {}).get(performer))
        if any(value and value != item.get(field) for value in expected):
            return mismatch
        if item.get(field) and not any(expected):
            return unknown
    rate, count = number(meta["fps"]), meta["frames"]
    if abs(item["fps"] - rate) >= 1e-4 or abs(item["frames"] - count) >= 0.001:
        item["takeClock"] = dict(fps=rate, frames=count)
        return "clip_clock_mismatch"
    return None


def contributions(actor, tracks, aliases, takes, t0, t1):
    main, layers = tracks[actor["role"]]
    tm = (t0 + t1) / 2
    pair, hold = active(main, tm, True)
    errors = []
    if hold or t1 - t0 <= EPS:
        errors.append("held_pose")
    if len(pair) > 1:
        errors.append("crossfade")
    detail = describe(pair, t0, t1, held=hold or t1 - t0 <= EPS)
    for item in detail:
        issue = link(item, actor["role"], aliases, takes)
        if issue:
            errors.append(issue)
    active_layers = []
    for desc, gain, strips in layers:
        live, _ = active(strips, tm, False)
        if live:
            entries = describe(live, t0, t1, gain)
            if any(any(e["weight"]) for e in entries):
                errors.append("layered_pose")
                active_layers.append(dict(desc, strips=entries))
    return dict(
        role=actor["role"],
        slot=actor["slot"],
        actor=actor.get("actor"),
        avatar=actor.get("avatar"),
        formation=actor["formation"],
        main=detail,
        layers=active_layers,
    ), errors


def placement_issues(current, other):
    base, ref = current["main"][0], other["main"][0]
    if any(
        abs(u - v) > 1e-6 for u, v in zip(base.get("offsetXZ", [0, 0]), ref.get("offsetXZ", [0, 0]), strict=True)
    ):
        yield "different_placement"
    a, b = current["formation"], other["formation"]
    if (a is None) != (b is None):
        yield "unknown_formation"
    elif a and any(abs(u - v) > 1e-5 for u, v in zip(a, b, strict=True)):
        yield "different_formation"
    if base.get("capturedPath") != ref.get("capturedPath"):
        yield "different_travel"


def locate(show, args, aliases, *, allow_layers=False):
    """Split on all contributing intervals. Report instantaneous samples AND source windows."""
    a, b = selection(show, args)
    clock = show.get("clock", {})
    only(clock, "clipIn fps motion stage loopSeconds", "clock")
    clip_in = number(clock.get("clipIn", 0))
    motion, inverse, edges = make_clock(clock.get("motion", {}), clip_in)
    stage, _, stage_edges = make_clock(clock.get("stage", {}), clip_in)
    loop = number(clock.get("loopSeconds", 0))
    require(loop >= 0, "Invalid loop duration")
    require(args.slot is None or args.slot >= 0, "Use a nonnegative stage slot")
    defs = {c: show["takes"][k] for c, k in aliases.items()}
    tracks = tracks_for(show["parts"], defs)
    roster = bindings(show)
    require(all(row["role"] in tracks for row in roster), "Cast refers to an unknown role")
    selected = [
        r
        for r in roster
        if (r["role"] == args.role if args.role is not None else r["slot"] == args.slot)
        and r["start"] < b
        and r["end"] > a
    ]
    require(selected, "No active binding for that slot or role")
    points = {a, b}

    def mark(t):
        if a + EPS < t < b - EPS:
            points.add(t)

    for edge in edges + stage_edges:
        mark(edge)
    times = set()
    for row in roster:
        mark(row["start"])
        mark(row["end"])
    for row in roster:
        if row["end"] <= a or row["start"] >= b:
            continue
        main, layers = tracks[row["role"]]
        for clip in main + [s for _, _, strips in layers for s in strips]:
            times.update((clip["start"], clip["end"]))
    lo, hi = (math.floor(motion(t) / loop) for t in (a, b)) if loop else (0, 0)
    require((hi - lo + 1) * (len(times) + 1) < 100000, "Narrow the selection or check the loop duration")
    for cycle in range(lo, hi + 1):
        if loop:
            mark(inverse(cycle * loop))
        for sec in times:
            if not loop or sec < loop:
                mark(inverse(cycle * loop + sec))

    spans, blocked = [], []
    if hi > lo and motion(b) > hi * loop + EPS:
        blocked.append("loop_boundary")
    if len(selected) > 1:
        blocked.append("cast_change")
    points = sorted(points)
    for t, end in pairwise(points):
        if end - t <= EPS:
            continue
        mid = (t + end) / 2
        scene = [r for r in roster if r["start"] <= mid < r["end"]]
        active_cast = [r for r in selected if r["start"] <= mid < r["end"]]
        require(len(active_cast) == 1, f"Missing or ambiguous casting in [{t}, {end})")
        r = active_cast[0]
        slots = [x["slot"] for x in scene if x["slot"] >= 0]
        require(
            len(slots) == len(set(slots)) and len({x["role"] for x in scene}) == len(scene),
            "Duplicate slot or role in cast",
        )
        offset = math.floor(motion(mid) / loop) * loop if loop else 0.0
        t0, t1 = motion(t) - offset, motion(end) - offset
        current, issues = contributions(r, tracks, aliases, show["takes"], t0, t1)
        blocked.extend(issues)
        context = []
        base = current["main"][0]
        for peer in scene:
            if peer is r:
                continue
            other, risks = contributions(peer, tracks, aliases, show["takes"], t0, t1)
            ref = other["main"][0]
            if ref.get("take") != base.get("take"):
                risks.append("different_take")
            if any(abs(u - v) > EPS for u, v in zip(base["sample"], ref["sample"], strict=True)):
                risks.append("different_source_time")
            risks.extend(placement_issues(current, other))
            context.append(dict(other, review=sorted(set(risks))))
        spans.append(
            dict(current, show=[t, end], motion=[t0, t1], stage=[stage(t), stage(end)], neighbours=context)
        )
    require(spans, "No samples in the requested interval")
    chosen = spans[0]["main"][0]
    if len({(s["role"], m["index"]) for s in spans for m in s["main"]}) != 1:
        blocked.append("multiple_cuts")
    if any(abs(x["motion"][1] - y["motion"][0]) > EPS for x, y in pairwise(spans)):
        blocked.append("discontinuous_clock")
    # A new masked strip needs the main clock, not an unlayered pose. The
    # placement adapter checks overlapping masks. Keep all layers in the spans.
    if allow_layers:
        blocked = [issue for issue in blocked if issue != "layered_pose"]
    result = dict(show=[a, b], clipIn=clip_in, spans=spans, blocked=sorted(set(blocked)))
    if not blocked:
        take = chosen["take"]
        info = show["takes"][take]
        rate = number(info["fps"])
        require(type(info["frames"]) is int and info["frames"] > 0 and rate > 0, "Invalid source clock")
        first, last = chosen["source"][0], spans[-1]["main"][0]["source"][1]
        start_key, end_key = keys(first, last, rate)
        clip = tracks[spans[0]["role"]][0][chosen["index"]]
        if clip["limit"] > info["frames"] / rate + 1.0e-5 or start_key < 0 or end_key >= info["frames"]:
            result["blocked"].append("outside_take")
        if start_key > end_key:
            result["blocked"].append("no_source_key")
        uses = [i["index"] for i in tracks[spans[0]["role"]][0] if i["clip"] == chosen["clip"]]
        result.update(
            take=take,
            performer=chosen["performer"],
            source=[first, last],
            sourceFrames=[start_key, end_key] if start_key <= end_key else [],
            fps=rate,
            cutIndex=chosen["index"],
            sameClipCuts=uses,
        )
    return result
