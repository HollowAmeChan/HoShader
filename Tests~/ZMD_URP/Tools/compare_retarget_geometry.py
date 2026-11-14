"""Compare evaluated skin motion through a correspondence fixed at bind geometry.

This consumes EndfieldRetargetDiagnostics JSON, not FBX files. It intentionally
does not infer success from bone matrices or silently compare different vertex
indices. Source/current topology can differ. Only raw-rest positions within the
reported tolerance establish correspondence; that pairing is then held fixed
through all animation observations. Reports are diagnostic evidence, not visual
acceptance or proof for unmatched geometry.

Requires numpy and scipy. Run from any directory:
  python compare_retarget_geometry.py world-pose-diagnostic.json -o geometry.json
"""

from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path

import numpy as np
from scipy.spatial import cKDTree


def points(skin: dict, key: str) -> np.ndarray:
    values = skin.get(key)
    if not values:
        raise ValueError(f"{skin['name']}: missing {key}; rerun the full-vertex diagnostic")
    array = np.asarray([[v[axis] for axis in "xyz"] for v in values], dtype=np.float64)
    if array.shape != (skin["vertices"], 3) or not np.all(np.isfinite(array)):
        raise ValueError(f"{skin['name']}: invalid {key} shape/values {array.shape}")
    return array


def transform(vertices: np.ndarray, matrix: np.ndarray) -> np.ndarray:
    return vertices @ matrix[:3, :3].T + matrix[:3, 3]


def statistics(values: np.ndarray) -> dict:
    values = np.asarray(values, dtype=np.float64)
    if not len(values):
        return {"count": 0}
    return {
        "count": len(values),
        "mean": float(values.mean()),
        "rms": float(np.sqrt(np.mean(values * values))),
        "median": float(np.median(values)),
        "p95": float(np.quantile(values, .95)),
        "p99": float(np.quantile(values, .99)),
        "maximum": float(values.max()),
    }


def skin_of(pose: dict, name: str) -> dict:
    matches = [s for s in pose["skins"] if s["name"] == name]
    if len(matches) != 1:
        raise ValueError(f"Expected exactly one {name} in {pose['rig']}/{pose['state']}")
    return matches[0]


def pose_of(poses: list[dict], rig: str, state: str, time: float = -1) -> dict:
    matches = [p for p in poses if p["rig"] == rig and p["state"] == state
               and abs(p["time"] - time) <= 1e-6]
    if len(matches) != 1:
        raise ValueError(f"Expected exactly one {rig}/{state} pose at {time}, got {len(matches)}")
    return matches[0]


def compare(data: dict, tolerance: float) -> dict:
    retarget = data.get("retarget") or {}
    flat_matrix = retarget.get("sourceToTargetWorldMatrix")
    if not flat_matrix or len(flat_matrix) != 16:
        raise ValueError("Missing measured sourceToTargetWorldMatrix")
    # Unity Matrix4x4 indexer emits column-major flattened values.
    matrix = np.asarray(flat_matrix, dtype=np.float64).reshape((4, 4), order="F")
    if not np.all(np.isfinite(matrix)) or not np.allclose(matrix[3], [0, 0, 0, 1], atol=1e-6):
        raise ValueError("Invalid homogeneous source-to-target matrix")
    if not np.allclose(matrix[:3, :3].T @ matrix[:3, :3], np.eye(3), atol=1e-4):
        raise ValueError("Source-to-target basis is not the expected rigid transform")
    poses = data["poses"]
    source_rest_pose = pose_of(poses, "source", "prefab-rest")
    native_rest_pose = pose_of(poses, "native", "prefab-rest")
    names = [s["name"] for s in native_rest_pose["skins"]
             if "_cloth_01_" in s["name"] or "_body_01_" in s["name"]]
    if not names:
        raise ValueError("No diagnostic body/cloth skins found")
    output = {
        "schema": "endfield-retarget-geometry-correspondence-v1",
        "clip": data["clip"],
        "units": "metres",
        "restToleranceMeters": tolerance,
        "correspondencePolicy": "nearest raw-rest position within tolerance; equal-distance ties use lowest source index; pairing never depends on animated positions",
        "scope": "matched geometry only; unmatched vertices and unobserved clip times remain unverified; numerical comparison does not replace rendered inspection",
        "sourceReferencePolicy": retarget.get("sourceReferencePosePolicy", "NOT_REPORTED"),
        "sourceBindingReferenceBones": retarget.get("sourceBindingReferenceBones"),
        "sourceToTargetWorldMatrixColumnMajor": flat_matrix,
        "meshes": [],
    }
    for name in names:
        source_rest = transform(points(skin_of(source_rest_pose, name), "rawWorldVertices"), matrix)
        native_rest = points(skin_of(native_rest_pose, name), "rawWorldVertices")
        source_tree = cKDTree(source_rest)
        distances, indices = source_tree.query(native_rest, k=1, workers=1)
        # FBX vertex duplication can create equal-distance candidates. Choose
        # deterministically using rest data only, and audit their animated spread.
        candidates = source_tree.query_ball_point(native_rest, distances + 1e-10, workers=1)
        for i, group in enumerate(candidates):
            if group:
                indices[i] = min(group)
        covered = distances <= tolerance
        native_indices = np.flatnonzero(covered)
        source_indices = indices[covered]
        reverse_distances, _ = cKDTree(native_rest).query(source_rest, k=1, workers=1)
        mesh = {
            "name": name,
            "sourceVertices": len(source_rest),
            "nativeVertices": len(native_rest),
            "matchedNativeVertices": int(covered.sum()),
            "matchedNativeFraction": float(covered.mean()),
            "matchedSourceVertices": int((reverse_distances <= tolerance).sum()),
            "matchedSourceFraction": float((reverse_distances <= tolerance).mean()),
            "nativeRestNearestDistanceMeters": statistics(distances),
            "matchedRestDistanceMeters": statistics(distances[covered]),
            "nativeCorrespondencesWithRestTies": sum(len(candidates[i]) > 1 for i in native_indices),
            "observations": [],
        }
        if not len(native_indices):
            raise ValueError(f"No raw-rest correspondence within {tolerance} m for {name}")
        for pose in poses:
            if pose["rig"] != "native" or pose["state"] == "prefab-rest":
                continue
            source_pose = pose_of(poses, "source", "original-curves", pose["time"])
            source_playback = transform(points(skin_of(source_pose, name), "fullWorldVertices"), matrix)
            native_playback = points(skin_of(pose, name), "fullWorldVertices")
            predicted = source_playback[source_indices]
            actual = native_playback[native_indices]
            residual = np.linalg.norm(actual - predicted, axis=1)
            deformation_delta = ((actual - native_rest[native_indices])
                                 - (predicted - source_rest[source_indices]))
            delta_error = np.linalg.norm(deformation_delta, axis=1)
            tie_spread = []
            for i in native_indices:
                group = candidates[i]
                if len(group) > 1:
                    tie_spread.append(float(np.linalg.norm(
                        source_playback[group] - source_playback[indices[i]], axis=1).max()))
            worst = np.argsort(residual)[-10:][::-1]
            mesh["observations"].append({
                "state": pose["state"],
                "timeSeconds": pose["time"],
                "absolutePositionErrorMeters": statistics(residual),
                "deformationDeltaErrorMeters": statistics(delta_error),
                "sourceRestTieAnimatedSpreadMeters": statistics(np.asarray(tie_spread)),
                "worstCorrespondences": [{
                    "nativeVertex": int(native_indices[i]),
                    "sourceVertex": int(source_indices[i]),
                    "rawRestDistanceMeters": float(distances[native_indices[i]]),
                    "absolutePositionErrorMeters": float(residual[i]),
                    "deformationDeltaErrorMeters": float(delta_error[i]),
                    "nativeRestWorld": native_rest[native_indices[i]].tolist(),
                    "nativeAnimatedWorld": actual[i].tolist(),
                    "sourceAnimatedInNativeWorld": predicted[i].tolist(),
                } for i in worst],
            })
        output["meshes"].append(mesh)
    return output


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("diagnostic", type=Path)
    parser.add_argument("-o", "--output", type=Path, required=True)
    parser.add_argument("--rest-tolerance-m", type=float, default=1e-5)
    args = parser.parse_args()
    if not 0 < args.rest_tolerance_m <= .001:
        parser.error("rest tolerance must be positive and at most 1 mm")
    raw = args.diagnostic.read_bytes()
    output = compare(json.loads(raw.decode("utf-8-sig")), args.rest_tolerance_m)
    output["input"] = str(args.diagnostic.resolve())
    output["inputSha256"] = hashlib.sha256(raw).hexdigest().upper()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(output, indent=2, ensure_ascii=False), encoding="utf-8")
    for mesh in output["meshes"]:
        print(f"{mesh['name']}: native rest coverage {mesh['matchedNativeVertices']}/{mesh['nativeVertices']} "
              f"({mesh['matchedNativeFraction']:.2%}), source coverage {mesh['matchedSourceFraction']:.2%}")
        for sample in mesh["observations"]:
            stats = sample["absolutePositionErrorMeters"]
            print(f"  {sample['state']} t={sample['timeSeconds']:.6f}: "
                  f"RMS {stats['rms'] * 1000:.6f} mm, max {stats['maximum'] * 1000:.6f} mm")


if __name__ == "__main__":
    main()
