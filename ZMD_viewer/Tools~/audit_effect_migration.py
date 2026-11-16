"""Compare original effect serialized values with a Unity native probe read-back.

No rendering claim is made. Missing active fields, changed values, unresolved
object pointers and unported materials remain separate, visible blockers.
"""
from __future__ import annotations

import argparse
from collections import Counter
import hashlib
import json
import math
from pathlib import Path
import re


def read(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def digest(value: bytes):
    return hashlib.sha256(value).hexdigest()


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--inputs", required=True, type=Path)
    p.add_argument("--probe", required=True, type=Path)
    p.add_argument("--output", required=True, type=Path)
    a = p.parse_args()
    if a.output.exists():
        p.error("Use a new audit output file; evidence is never overwritten.")
    source, probe = read(a.inputs), read(a.probe)
    if source["schema"] != "endfield-fx-native-reconstruction-inputs-v1" or probe["schema"] != "endfield-fx-native-source-probe-v1":
        p.error("Input/probe schema mismatch.")
    if digest(a.inputs.read_bytes()) != probe["inputSha256"]:
        p.error("Native probe read a different source reconstruction document.")
    components = {c["identity"]: c for c in source["components"] if c["nativeProbeSupported"]}
    reports = {c["identity"]: c for c in probe["components"]}
    if set(components) != set(reports):
        p.error("Native probe component closure does not match source.")
    results, stats = [], Counter()
    for identity, c in components.items():
        r = reports[identity]
        if digest(c["serializedTemplate"].encode("utf-8")) != r["sourceTemplateSha256"]:
            p.error("Native probe component source hash differs: " + identity)
        item = {"identity": identity, "type": c["type"], "path": c["path"],
                "matches": 0, "differences": [], "missingSourceFields": [],
                "ignoredDormantGradientFields": 0,
                "nativePropertiesAssigned": r.get("nativePropertiesAssigned", 0),
                "absentNativeProperties": r.get("absentNativeProperties", []),
                "unsupportedNativeProperties": r.get("unsupportedNativeProperties", []),
                "ignoredDisabledFields": 0, "unresolvedPointers": r.get("unresolvedPointers", []), "error": r.get("error")}
        if item["error"]:
            results.append(item)
            stats["componentErrors"] += 1
            continue
        path = a.probe.parent / r["snapshot"]
        if not path.resolve().is_relative_to(a.probe.parent.resolve()):
            p.error("Probe snapshot escaped its result directory.")
        actual = read(path)
        item["snapshotSha256"] = digest(path.read_bytes())
        # Native EditorJsonUtility objects have a class envelope. This is also
        # required on FromJsonOverwrite; the unwrapped source can be silently
        # ignored by Unity without throwing an exception.
        if not isinstance(actual, dict) or set(actual) != {c["type"]} or not isinstance(actual[c["type"]], dict):
            p.error("Native serializer did not return its unique exact class envelope: " + identity)
        item["serializerRoot"] = c["type"]
        actual = actual[c["type"]]
        expected = json.loads(c["serializedTemplate"])

        def count_leaves(v):
            if isinstance(v, dict): return sum(count_leaves(x) for x in v.values())
            if isinstance(v, list): return sum(count_leaves(x) for x in v)
            return 1

        def compare(x, y, field=""):
            # Object ownership and asset identity have their own exact resolver.
            # Unity instance IDs are session-local and cannot be compared with
            # the staging document's placeholder IDs.
            if isinstance(x, dict) and set(x) == {"instanceID"}:
                return
            if isinstance(x, dict):
                if not isinstance(y, dict):
                    item["differences"].append({"path": field, "source": x, "native": y})
                    return
                disabled = x.get("enabled") is False
                gradient = "m_NumColorKeys" in x and "m_NumAlphaKeys" in x
                for k, v in x.items():
                    if disabled and k != "enabled":
                        item["ignoredDisabledFields"] += count_leaves(v)
                        continue
                    child = field + "." + k if field else k
                    # Unity's Gradient API preserves only the declared active
                    # key counts. Serialized 8-slot capacity can contain stale
                    # alpha times/colors beyond those counts; they cannot
                    # affect evaluation and must not be called active changes.
                    if gradient:
                        key = re.fullmatch(r"key(\d+)", k)
                        time = re.fullmatch(r"([ca])time(\d+)", k)
                        if time and int(time[2]) >= x["m_NumColorKeys" if time[1] == "c" else "m_NumAlphaKeys"]:
                            item["ignoredDormantGradientFields"] += count_leaves(v)
                            continue
                        if key:
                            active = {channel: value for channel, value in v.items()
                                      if int(key[1]) < x["m_NumAlphaKeys" if channel == "a" else "m_NumColorKeys"]}
                            item["ignoredDormantGradientFields"] += len(v) - len(active)
                            v = active
                            if not v: continue
                    if k not in y:
                        item["missingSourceFields"].append({"path": child, "source": v})
                    else:
                        compare(v, y[k], child)
                return
            if isinstance(x, list):
                if not isinstance(y, list) or len(x) != len(y):
                    item["differences"].append({"path": field + ".length", "source": len(x), "native": len(y) if isinstance(y, list) else None})
                    return
                for i, (left, right) in enumerate(zip(x, y)):
                    compare(left, right, f"{field}[{i}]")
                return
            if isinstance(x, (int, float, bool)) and isinstance(y, (int, float, bool)):
                equal = math.isclose(float(x), float(y), rel_tol=2e-6, abs_tol=2e-7)
            else:
                equal = x == y
            if equal: item["matches"] += 1
            else: item["differences"].append({"path": field, "source": x, "native": y})

        compare(expected, actual)
        item["nativeSharedFieldsPreserved"] = item["matches"] > 0 and not item["differences"]
        item["sourceActiveFieldsAccountedFor"] = not item["missingSourceFields"]
        for name in ["matches", "ignoredDisabledFields", "ignoredDormantGradientFields"]:
            stats[name] += item[name]
        stats["differences"] += len(item["differences"])
        stats["missingSourceFields"] += len(item["missingSourceFields"])
        stats["unresolvedPointers"] += len(item["unresolvedPointers"])
        results.append(item)
    finite = all(s["finitePositions"] for s in probe["samples"])
    summary = {"schema": "endfield-fx-native-migration-audit-v1",
               "sources": [{"path": str(v.resolve()), "sha256": digest(v.read_bytes())} for v in [a.inputs, a.probe]],
               "componentCount": len(results), "counts": dict(stats), "finiteSourceSpaceSimulation": finite,
               "nativeClassEnvelopeUsed": bool(probe.get("nativeClassEnvelopeUsed", False)),
               "sourcePropertyTransport": probe.get("sourcePropertyTransport", "unversioned native JSON overwrite"),
               "sharedNativeValuesPreserved": stats["matches"] > 0 and not stats["differences"] and not stats["componentErrors"],
               "allActiveSourceFieldsRepresented": not stats["missingSourceFields"] and not stats["componentErrors"],
               "allObjectPointersResolved": not stats["unresolvedPointers"],
               "nativeShaderPortVerified": False, "actorAttachmentBasisVerified": False, "renderParityVerified": False,
               "components": results,
               "scope": "Comparison is over original source fields in enabled modules; dormant module payloads remain in source evidence. "
                        "A native field read-back and finite simulation do not certify custom HGRP fields, shader rendering, missing paths, timeline event offsets or post-processing."}
    a.output.parent.mkdir(parents=True, exist_ok=True)
    a.output.write_text(json.dumps(summary, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    print(json.dumps({"output": str(a.output.resolve()), "componentCount": len(results), "counts": dict(stats),
                      "finiteSourceSpaceSimulation": finite, "renderParityVerified": False}, ensure_ascii=False))


if __name__ == "__main__":
    main()
