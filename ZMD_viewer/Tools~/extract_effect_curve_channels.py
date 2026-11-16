"""Preserve original streamed cubic effect channels without YAML identity loss.

Reads the complete TypeTree evidence produced by EndfieldPrefabEvidence. Unlike
the historical AnimeStudio FloatCurve key, channel identity includes the source
script CAB/PathID. Stream coefficients and incoming/outgoing derivatives are
preserved for material animation, not replaced by zero-slope keys.
"""
from __future__ import annotations

import argparse
from collections import Counter, defaultdict
import hashlib
import json
import math
from pathlib import Path
import struct
import zlib


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def crc(text):
    return zlib.crc32(text.encode("utf-8")) & 0xffffffff


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--evidence", required=True, type=Path)
    p.add_argument("--clip", required=True)
    p.add_argument("--root", help="exact source root CAB:PathID; omit for historical multi-root path lookup")
    p.add_argument("--relative-to", default="", help="exact Animator-relative hierarchy path inside --root")
    p.add_argument("--output", required=True, type=Path)
    a = p.parse_args()
    if a.relative_to and not a.root:
        p.error("--relative-to requires an exact --root identity.")
    if a.output.exists():
        p.error("Use a new output file; original evidence is never overwritten.")
    report = read(a.evidence / "prefab-evidence.json")
    if report["failures"]:
        p.error("Prefab evidence contains failures.")
    records = {o["identity"]["key"]: o for o in report["objects"]}
    found = [o for o in report["objects"] if o["identity"]["type"] == "AnimationClip" and o["identity"]["name"] == a.clip]
    if len(found) != 1:
        p.error("Require one exact original clip identity.")
    obj = found[0]
    tree = a.evidence / obj["tree"]
    d = read(tree)
    c = d["m_MuscleClip"]["m_Clip"]["data"]
    if c["m_DenseClip"]["m_CurveCount"] != 0:
        p.error("Dense effect channels are not implemented; refusing a partial export.")
    acl = c.get("m_ACLClip", {})
    if any(acl.get(k) for k in ["m_CurveCount", "curveCount", "CurveCount", "m_Data"]):
        p.error("ACL effect channels are not implemented; refusing a partial export.")
    props, paths, path_nodes = defaultdict(set), defaultdict(set), defaultdict(list)
    scope_nodes = report["nodes"]
    scope_identity = None
    if a.root:
        if sum(root["key"] == a.root for root in report["roots"]) != 1:
            p.error("--root must select one exact reported root identity.")
        root_nodes = [node for node in report["nodes"] if node["root"] == a.root]
        origins = [node for node in root_nodes if node["path"] == a.relative_to]
        if len(origins) != 1:
            p.error("--relative-to must select one exact hierarchy node; duplicate paths are not guessed.")
        scope_identity = origins[0]["transform"]["key"]
        children = defaultdict(list)
        for node in root_nodes:
            transform = records[node["transform"]["key"]]
            fathers = [ref for ref in transform["references"] if ref["field"] == "m_Father"]
            if len(fathers) != 1 or not fathers[0]["resolved"]:
                p.error("A scoped node has an unresolved or ambiguous source parent Transform.")
            if fathers[0].get("target"):
                children[fathers[0]["target"]["key"]].append(node["transform"]["key"])
        selected, pending = set(), [scope_identity]
        while pending:
            key = pending.pop()
            if key in selected:
                raise ValueError("Cyclic or multiply referenced Transform in scoped hierarchy.")
            selected.add(key)
            pending.extend(children[key])
        scope_nodes = [node for node in root_nodes if node["transform"]["key"] in selected]
    for node in scope_nodes:
        path = node["path"]
        if a.relative_to:
            if path == a.relative_to:
                path = ""
            elif path.startswith(a.relative_to + "/"):
                path = path[len(a.relative_to) + 1:]
            else:
                raise ValueError("Source identity-descendant has an inconsistent authored relative path.")
        paths[crc(path)].add(path)
        path_nodes[crc(path)].append(node)
    for record in report["objects"]:
        if record["identity"]["type"] != "Material":
            continue
        mat = read(a.evidence / record["tree"])
        for values in mat["m_SavedProperties"].values():
            for v in values:
                props[crc(v["Key"]) & 0x0fffffff].add(v["Key"])
        for v in mat["m_SavedProperties"]["m_TexEnvs"]:
            for name in [v["Key"] + "_ST", v["Key"] + "_TexelSize"]:
                props[crc(name) & 0x0fffffff].add(name)
    scripts = {(r["fileId"], int(r["pathId"])): r["target"] for r in obj["references"]
               if r["pathId"] != "0" and r.get("target")}
    # Parse the actual little-endian stream. The first -FLT_MAX frame seeds
    # constant initial values; the final +Infinity frame is a sentinel only.
    words = c["m_StreamedClip"]["data"]
    unpack = lambda w: struct.unpack("<f", struct.pack("<I", w))[0]
    frames, offset = [], 0
    while offset < len(words):
        if offset + 2 > len(words):
            raise ValueError("Truncated streamed frame header.")
        time, count = unpack(words[offset]), words[offset + 1]
        offset += 2
        if offset + count * 5 > len(words):
            raise ValueError("Truncated streamed curve frame.")
        keys = []
        for i in range(count):
            channel = words[offset]
            coefficients = [unpack(v) for v in words[offset + 1:offset + 5]]
            if not all(math.isfinite(v) for v in coefficients):
                raise ValueError("Nonfinite original stream coefficients.")
            keys.append((channel, coefficients))
            offset += 5
        frames.append((time, keys))
    if len(frames) < 3 or frames[0][0] >= 0 or frames[-1][0] != math.inf or frames[-1][1]:
        raise ValueError("Unexpected source stream sentinel contract.")
    streamed_count = c["m_StreamedClip"]["curveCount"]
    initial = {i: coeff for i, coeff in frames[0][1]}
    if set(initial) != set(range(streamed_count)):
        raise ValueError("Source sentinel does not account for each streamed channel.")
    scalar_keys = defaultdict(list)
    for time, keys in frames[1:-1]:
        if not math.isfinite(time) or time < 0:
            raise ValueError("Invalid real streamed key time.")
        for channel, coeff in keys:
            scalar_keys[channel].append({"time": time, "coefficients": coeff})
    bindings, channel_offset = [], 0
    for index, b in enumerate(d["m_ClipBindingConstant"]["genericBindings"]):
        class_id, attr = b["typeID"], b["attribute"]
        dimension = (4 if attr == 2 else 3) if class_id == 4 else 1
        ptr = b["script"]
        script = scripts.get((ptr["m_FileID"], ptr["m_PathID"]))
        candidates = sorted(paths[b["path"]])
        nodes = path_nodes[b["path"]]
        node_identities = sorted({node["identity"]["key"] for node in nodes})
        target_identities = set()
        for node in nodes:
            if class_id == 1:
                target_identities.add(node["identity"]["key"])
            elif class_id == 4:
                target_identities.add(node["transform"]["key"])
            else:
                for component in node["components"]:
                    if component.get("classId") != class_id:
                        continue
                    if class_id == 114:
                        source_script = [ref.get("target") for ref in records[component["key"]]["references"]
                                         if ref["field"] == "m_Script" and ref["resolved"]]
                        if script is None or not any(target and target["key"] == script["key"] for target in source_script):
                            continue
                    target_identities.add(component["key"])
        target_identities = sorted(target_identities)
        path_resolved = len(candidates) == 1 and (not a.root or len(node_identities) == 1)
        property_name = ""
        if class_id == 4:
            property_name = {1: "m_LocalPosition", 2: "m_LocalRotation", 3: "m_LocalScale", 4: "localEulerAnglesRaw"}.get(attr, "")
        elif b["customType"] == 22:
            names = props[attr & 0x0fffffff]
            if len(names) == 1:
                property_name = "material." + next(iter(names))
                if not attr & 0x80000000:
                    property_name += "." + ("rgba" if attr & 0x40000000 else "xyzw")[(attr >> 28) & 3]
        elif class_id == 1 and attr == crc("m_IsActive"):
            property_name = "m_IsActive"
        elif class_id == 114 and attr == crc("_intensity") and script is not None:
            property_name = "_intensity"
        lanes = []
        for lane in range(dimension):
            channel = channel_offset + lane
            if channel < streamed_count:
                seed = initial[channel]
                keys = scalar_keys[channel]
                if not keys or keys[0]["time"] != 0:
                    if any(seed[:3]):
                        raise ValueError("Cannot move a nonconstant sentinel polynomial to time zero.")
                    keys = [{"time": 0.0, "coefficients": seed}] + keys
                exported = []
                for k, key in enumerate(keys):
                    coeff = key["coefficients"]
                    incoming = 0.0
                    step_in = False
                    if k:
                        previous = keys[k - 1]
                        delta = key["time"] - previous["time"]
                        ca, cb, cc, cd = previous["coefficients"]
                        step_in = ca == 0 and cb == 0 and cc == 0
                        incoming = (3 * ca * delta + 2 * cb) * delta + cc
                    exported.append({"time": key["time"], "value": coeff[3], "inTangent": incoming,
                                     "inTangentIsStep": step_in, "outTangent": coeff[2], "coefficients": coeff})
                lanes.append({"channel": channel, "lane": lane, "source": "streamed-cubic", "initialCoefficients": seed, "keys": exported})
            else:
                i = channel - streamed_count
                constants = c["m_ConstantClip"]["data"]
                if i >= len(constants):
                    raise ValueError("Binding dimension exceeds encoded source channel closure.")
                lanes.append({"channel": channel, "lane": lane, "source": "constant", "value": constants[i], "keys": []})
        bindings.append({"bindingIndex": index, "pathHash": str(b["path"]), "resolvedPath": candidates[0] if path_resolved else "",
                         "pathResolved": path_resolved, "pathCandidates": candidates,
                         "pathNodeIdentityCandidates": node_identities,
                         "duplicateNodePath": len(node_identities) > len(candidates),
                         "targetIdentityResolved": len(target_identities) == 1,
                         "targetIdentity": target_identities[0] if len(target_identities) == 1 else "",
                         "targetIdentityCandidates": target_identities,
                         "classId": class_id, "attributeHash": str(attr), "property": property_name,
                         "customType": b["customType"], "scriptIdentity": script, "dimension": dimension, "channels": lanes})
        channel_offset += dimension
    if channel_offset != streamed_count + len(c["m_ConstantClip"]["data"]):
        raise ValueError("Binding and encoded channel counts do not match.")
    output = {"schema": "endfield-original-effect-curve-channels-v1", "clipIdentity": obj["identity"],
              "source": {"path": str(tree.resolve()), "sha256": hashlib.sha256(tree.read_bytes()).hexdigest()},
              "sourceScope": {"rootIdentity": a.root, "relativeTo": a.relative_to,
                              "scopeTransformIdentity": scope_identity, "nodeCount": len(scope_nodes),
                              "prefabEvidenceSha256": hashlib.sha256((a.evidence / "prefab-evidence.json").read_bytes()).hexdigest(),
                              "identityRequiredForPathResolution": bool(a.root)},
              "sampleRate": d["m_SampleRate"], "duration": d["m_MuscleClip"]["m_StopTime"],
              "streamedFrameCount": len(frames), "streamedChannelCount": streamed_count,
              "constantChannelCount": len(c["m_ConstantClip"]["data"]), "bindingCount": len(bindings), "channelCount": channel_offset,
              "bindings": bindings,
              "boundaries": ["Original local source coordinate space; no actor rig basis conversion.",
                             "Every material/script scalar retains original cubic coefficients; no dictionary merges across distinct script PPtrs.",
                             "Unresolved source path hashes remain explicit and must not be guessed.",
                             "Scoped lookup resolves descendants by source Transform parent identity. Duplicate node paths retain identity ambiguity; unscoped mode preserves historical path-only compatibility and does not certify a unique target.",
                             "Cubic Hermite derivative fields are supplied for a Unity curve bake; source polynomial coefficients remain the evaluation authority.",
                             "No shader, post-process or final render verification is implied."]}
    a.output.parent.mkdir(parents=True, exist_ok=True)
    a.output.write_text(json.dumps(output, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    print(json.dumps({"output": str(a.output.resolve()), "bindings": len(bindings), "channels": channel_offset,
                      "streamed": streamed_count, "constant": len(c["m_ConstantClip"]["data"]),
                      "unresolvedBindingPaths": sum(not b["pathResolved"] for b in bindings),
                      "unresolvedTargetIdentities": sum(not b["targetIdentityResolved"] for b in bindings),
                      "unresolvedProperties": sum(not b["property"] for b in bindings)}, ensure_ascii=False))


if __name__ == "__main__":
    main()
