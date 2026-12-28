"""Read a StageWorks export before opening Unity. Emit one JSON record per show."""
import argparse
import collections
import hashlib
import json
import mmap
from pathlib import Path
import sys


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def under(root, relative):
    """Disallow absolute or external names from the manifest."""
    path = (root / relative).resolve()
    if Path(relative).is_absolute() or not path.is_relative_to(root.resolve()) or path == root.resolve():
        raise ValueError(f"outside input folder: {relative}")
    return path


def inspect_tracks(equipment, volumes):
    post = volumes["volumes"]
    empty = {item["id"] for item in post if "profile" in item and item["profile"] is None}
    null_cues = [c for track in volumes["tracks"] for c in track["clips"] if c["volume"] in empty]
    motion = collections.Counter()
    for track in equipment["tracks"]:
        for clip in track["clips"]:
            mode = clip.get("movingMode", 0)
            if not mode:
                continue
            if mode not in (1, 2) or track["job"] != "light":
                motion["other"] += 1
                continue
            motion["ignoreRoll" if mode == 2 else "rotate"] += 1
            values = [clip.get(field) or {} for field in ("rotateSpeed", "rotateAngle")]
            if not all(v.get("valid") for v in values):
                motion["incomplete"] += 1
            elif any(v.get("mode", 0) for v in values):
                motion["animated"] += 1
            elif not any(v.get("value") for v in values):
                motion["bothZero"] += 1
            elif all(v.get("value") for v in values):
                motion["bothNonzero"] += 1
            else:
                motion["oneZero"] += 1
    return dict(emptyProfiles=sorted(empty), preservedIntervals=[
        [c["volume"], c["start"], c["end"]] for c in null_cues], motion=dict(motion))


def inspect_rig(folder, equipment, lights):
    """Keep original clip indices. These checks never change the ownership of a light."""
    addresses = {item["index"]: item["ids"] for item in equipment.get("values", [])}
    mounts = collections.defaultdict(list)
    spots = collections.defaultdict(list)
    for slot, item in enumerate(equipment.get("fixtures", [])):
        beam = (item.get("beam") or {}).get("path")
        if beam:
            mounts[item.get("path"), beam].append(slot)
        if item.get("type") == "component" and (item.get("light") or {}).get("type") == "spot":
            spots[item["id"]].append(slot)
    empty, rotating, overlaps = [], collections.Counter(), []
    for track, line in enumerate(equipment["tracks"]):
        if line["job"] != "light":
            continue
        for index, cue in enumerate(line["clips"]):
            if cue.get("sub") and cue.get("start") is not None and cue["start"] == cue.get("end"):
                empty.append([track, index, line.get("value"), cue["start"]])
            if cue.get("movingMode") in (1, 2):
                for address in set(addresses.get(line.get("value"), [])):
                    rotating.update(spots.get(address, []))
    if lights is not None:
        for slot, light in enumerate(lights["timeline"]):
            key = light.get("movingHead"), light.get("path")
            if key[0] and light.get("type") == "spot" and key in mounts:
                overlaps.append(dict(slot=slot, fixtures=mounts[key], path=key[1],
                                     noTrack=light.get("tracks") == [], constant=None))
    if overlaps:
        channels = lights["channels"]
        frames = lights["frames"]
        if not isinstance(frames, int) or frames < 1 or len(channels) != 16:
            raise ValueError("Unexpected frame-light dimensions")
        path = under(folder, lights["file"])
        size = 4 * len(channels)
        stride = size * len(lights["timeline"])
        if path.stat().st_size != frames * stride:
            raise ValueError("Frame-light byte count differs from timeline")
        with path.open("rb") as stream, mmap.mmap(stream.fileno(), 0, access=mmap.ACCESS_READ) as data:
            for match in overlaps:
                start = size * match["slot"]
                reference = data[start:start + size]
                match["constant"] = all(data[k:k + size] == reference
                                        for k in range(start + stride, len(data), stride))
                match["frames"] = frames
    return dict(zeroLengthSubtracks=empty,
                standaloneRotations=[dict(fixture=i, clips=count) for i, count in sorted(rotating.items())],
                overlappingSpots=overlaps)


def inspect_fx(particles, air):
    # Mesh renderer assets and emission shape meshes are independent sources.
    empty, bad_shape = [], []
    count = particles.get("meshes", 0)
    for system in particles["systems"]:
        r = system.get("renderer") or {}
        settings = r.get("settings") or {}
        if settings.get("m_RenderMode") == 4 and not any(0 <= v < count for v in r.get("meshes", [])):
            empty.append([system["path"], r.get("serializedFile"), r.get("pathId"), settings.get("m_Enabled")])
        if "shapeMesh" in system and not 0 <= system["shapeMesh"] < count:
            bad_shape.append(system["path"])
    roots = collections.defaultdict(list)
    static_2d = 0
    for beam in air["beams"]:
        if beam["slot"] < 0:
            roots[beam["path"]].append(beam["component"])
        data = beam["beam"]
        if data.get("noiseMode") == 0 and data.get("noiseIntensity", 0) > 0:
            static_2d += 1
    return dict(emptyDrawMeshes=empty, invalidShapeMeshes=bad_shape,
                repeatedBeamPaths={p: values for p, values in roots.items() if len(values) > 1},
                flatNoiseCandidates=static_2d)


def builtin_meshes(root, key, source, particles, empty):
    registry = root / "Expansion/Lighting/BuiltinMeshes.json"
    if not empty or not registry.is_file():
        return [], empty
    index = load(registry)
    entry = index["stages"].get(key)
    if not entry:
        return [], empty
    if (particles["sourceHash"] != entry["hash"]
            or hashlib.sha256(source.read_bytes()).hexdigest() != entry["source"]):
        raise ValueError("stale built-in mesh registry")
    archive = root / "Match/Source/Player/TrueEnd_Data/Resources/unity default resources"
    if not archive.is_file():
        return [], empty
    if hashlib.sha256(archive.read_bytes()).hexdigest() != index["archive"]:
        raise ValueError("wrong built-in mesh archive")
    resolved, unknown = [], []
    for row in empty:
        path, owner_file, rid, _ = row
        ref = entry["renderers"].get(str(rid))
        if not ref:
            unknown.append(row)
            continue
        owners = [s["pathId"] for s in particles["systems"]
                  if s.get("renderer") and s["renderer"].get("serializedFile") == owner_file
                  and s["renderer"].get("pathId") == rid]
        if (owners != [ref["owner"]] or ref["path"] != path or ref["file"] != owner_file
                or ref["external"] != "unity default resources" or not ref["mesh"] or not ref["id"]):
            raise ValueError(f"unverified built-in mesh for {rid}")
        resolved.append([path, rid, ref["id"], ref["mesh"]])
    return resolved, unknown


def reviewed_air(root, key, base, air):
    # Supplemental manifests keep original paths for source lookup. Only canonical
    # object names in a verified review distinguish duplicate Transform leaves.
    folder = root / "Expansion/BeamReview"
    manifest = folder / "review.json"
    entry = load(manifest).get(key) if manifest.is_file() else None
    if not entry:
        return air, []
    overlay = under(folder, key + ".json")
    for name, path in (("base", base), ("overlay", overlay)):
        if hashlib.sha256(path.read_bytes()).hexdigest() != entry[name]:
            raise ValueError(f"stale beam {name} digest for {key}")
    updated = load(overlay)
    if (updated["stage"], updated["show"]) != (air["stage"], air["show"]):
        raise ValueError("wrong beam supplement")
    resolved = []
    for row in updated.get("bindingOverrides", []):
        index = row["index"]
        if index < 0 or index >= len(updated["beams"]) or not row.get("leaf") or not row.get("goId"):
            raise ValueError(f"invalid beam override {index}")
        v = updated["beams"][index]
        src = v["path"]
        target = src.rpartition("/")[0] + "/" + row["leaf"]
        v["path"] = target
        resolved.append([src, v["component"], row["goId"], target])
    return updated, resolved


def inspect_penlights(root, job, scope):
    """Compare the optional near-audience binding with the shared programme palette."""
    directors = [d for d in scope["directors"]
                 if d["path"].rsplit("/", 1)[-1] == "AudiencePenlight" and d.get("enabled", True)]
    info = dict(paths=[d["path"] for d in directors], issues=[])
    if len(directors) > 1:
        info["issues"].append("ambiguous director")
    name = job["stage"] + ".json"
    binding = under(root, "Expansion/Audience/Bindings/" + name)
    if not binding.is_file():
        return info
    doc = load(binding)
    if (doc["stage"], doc["show"]) != (job["stage"], job["key"]):
        info["issues"].append("binding identity")
        return info
    props = [r for r in doc["renderers"] if "pen" in r]
    info.update(sticks=len(props), tables=len(doc["palette"]))
    crowd = under(root, "Expansion/Crowds/" + name)
    if not props or not crowd.is_file():
        return info
    shared = load(crowd)
    if (shared["stage"], shared["showKey"], shared["timeline"]) != (job["stage"], job["key"], job["timeline"]):
        info["issues"].append("crowd identity")
        return info
    if "colors" not in shared:
        return info
    expected = shared["colors"]
    info["sharedTables"] = len(expected)
    if len(expected) != len(doc["palette"]):
        info["issues"].append("table count")
        return info
    for i, (a, b) in enumerate(zip(expected, doc["palette"])):
        projected = bool(a.get("projection"))
        if (any(a[field] != b[field] for field in ("start", "end", "colors"))
                or projected != b["projected"] or (projected and
                    (a["uvMin"] != b["projectionMin"] or a["uvMax"] != b["projectionMax"]))):
            info["issues"].append(f"table {i}")
    return info


def inspect(root, job):
    key, show = job["stage"], job["key"]
    folder = under(root / "Shows", key)
    pyro = under(root / "Pyro", key)
    result = dict(stage=key, show=show, missing=[], conflicts=[])
    missing, conflicts = result["missing"], result["conflicts"]

    def read(directory, name):
        path = under(directory, name)
        if not path.is_file():
            missing.append(path.relative_to(root).as_posix())
            return None
        return load(path)

    scope = read(folder, "source-objects.json")
    if scope is not None:
        if (scope["stage"], scope["showKey"], scope["timeline"]) != (key, show, job["timeline"]):
            conflicts.append("source-objects.json")
        paths = [entry["path"] for entry in scope["directors"]]
        result["overlays"] = [p for p in paths if p.startswith("Overlay/")]
        result["mob"] = [p for p in paths if p == "Mob" or p.startswith("Mob/")]
        result["penlights"] = inspect_penlights(root, job, scope)
        if result["penlights"]["issues"]:
            conflicts.append("AudiencePenlight")
    wall = read(folder, "monitor/monitor.json")
    if wall is not None:
        result["wallWindows"] = [v.get("playing") for v in wall.get("videos", [])]
        for v in wall.get("videos", []):
            name = v.get("file")
            if name and not under(folder / "monitor", name).is_file():
                missing.append("monitor/" + name)
    equipment, volumes = read(folder, "equipment.json"), read(folder, "volumes.json")
    if equipment is not None:
        lights = under(folder, "lights.json")
        result.update(inspect_rig(folder, equipment, load(lights) if lights.is_file() else None))
    if equipment is not None and volumes is not None:
        result.update(inspect_tracks(equipment, volumes))
    particles, air = read(pyro, "source.json"), read(pyro, "decor.json")
    for name, source in (("source.json", particles), ("decor.json", air)):
        if source is not None and (source["stage"], source["show"]) != (key, show):
            conflicts.append(name)
    if particles is not None and air is not None:
        result["rawRepeatedPaths"] = inspect_fx(particles, air)["repeatedBeamPaths"]
        air, result["checkedOverrides"] = reviewed_air(root, key, pyro / "decor.json", air)
        result.update(inspect_fx(particles, air))
        result["rawEmptyDrawMeshes"] = result["emptyDrawMeshes"]
        result["registeredMeshes"], result["emptyDrawMeshes"] = builtin_meshes(
            root, key, pyro / "source.json", particles, result["rawEmptyDrawMeshes"])
    return result


def scan(root, selection):
    rows = []
    for number, job in enumerate(selection, 1):
        try:
            row = inspect(root, job)
        except (KeyError, OSError, TypeError, ValueError) as exc:
            row = dict(stage=job.get("stage") if isinstance(job, dict) else None,
                       error=f"{type(exc).__name__}: {exc}")
        rows.append(dict(order=number, **row))
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path, help="Parent of Shows and Pyro")
    parser.add_argument("--selection", type=Path, help="Default is Shows/selection.json")
    args = parser.parse_args()
    root = args.root.resolve()
    selection = load(args.selection or root / "Shows/selection.json")
    if not isinstance(selection, list) or not selection:
        parser.error("Expected a non-empty array of show entries")
    rows = scan(root, selection)
    print(json.dumps(rows, indent=1, ensure_ascii=False))
    return int(any(row.get("error") or row.get("conflicts") for row in rows))


if __name__ == "__main__":
    sys.exit(main())
