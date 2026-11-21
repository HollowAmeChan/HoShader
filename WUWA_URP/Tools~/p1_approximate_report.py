#!/usr/bin/env python3
"""Create an approximate P1 report from WWMI JPEG MRT snapshots.

JPEG exports are intentionally reported as approximate-only; this tool never
promotes their MAE/PSNR to a lossless shader-parity result.
"""
from __future__ import annotations

import hashlib
import json
import os
import re
from pathlib import Path

import numpy as np
from PIL import Image


RAW = Path(r"D:\WUWA_unpack\captures\unknown\20261120-character-preview\raw")
REPORTS = Path(r"D:\WUWA_unpack\work\viewer-validation")
FULL = RAW / "FrameAnalysis-2026-11-20-132248-锁暝1"
VARIANT = os.environ.get("HOSHADER_WUWA_P1_VARIANT", "fullbody")
CAPTURE_NAMES = {
    "fullbody": "FrameAnalysis-2026-11-20-132248-锁暝1",
    "closeup": "FrameAnalysis-2026-11-20-132456-锁暝2",
}
FULL = RAW / CAPTURE_NAMES[VARIANT]
SLOT_DRAWS = {
    "fullbody": {"Bangs": 134, "Hair": 133, "Face": 129, "Up": 136, "Down": 137, "Cloth": 128, "Eye": 127},
    "closeup": {"Bangs": 27, "Hair": 26, "Face": 22, "Up": 29, "Down": 30, "Cloth": 21, "Eye": 19},
}
SLOTS = list(SLOT_DRAWS[VARIANT].items())
DRAW_ORDER = [SLOT_DRAWS[VARIANT][slot] for slot in ("Eye", "Cloth", "Face", "Hair", "Bangs", "Up", "Down")]
CHANNELS = [
    ("o1.normal", "normal", 1, "native octahedral normal xy / Unity packed MRT1 diagnostic"),
    ("o1.shadow", "shadow", 1, "native MRT1 material shadow / Unity scalar shadow diagnostic"),
    ("o2.subsurface", "subsurface", 2, "native sqrt-encoded subsurface / Forward pre-sqrt diagnostic"),
    ("o3.baseColor", "material", 3, "native MRT3 material response / Forward material diagnostic"),
    ("o6.metadata", "ramp", 6, "native rim/classification metadata / Forward o6.rgb debug"),
]
REPO = Path(__file__).resolve().parents[2]
UNITY_PROJECT = REPO / "Tests~" / "WUWA_URP" / "UnityProject"
P0_REPORT = REPORTS / "p0-capture-comparison.json"
P0_MANIFEST = REPORTS / "p0-reference-manifest.json"
P1_ACCUMULATED = REPORTS / f"p1-{VARIANT}-accumulated-materials.json"
OUTPUT_REPORT = REPORTS / ("p1-approximate-material-report.json" if VARIANT == "fullbody" else f"p1-{VARIANT}-approximate-material-report.json")


def file_for(draw: int, output: str) -> Path | None:
    files = sorted(FULL.glob(f"{draw:06}-o{output}=*.jpg"))
    return files[0] if files else None


def image(path: Path) -> np.ndarray:
    return np.asarray(Image.open(path).convert("RGB"), dtype=np.float32)


def stats(reference: np.ndarray, candidate: np.ndarray, mask: np.ndarray) -> dict:
    count = int(mask.sum())
    if count == 0:
        return {"validPixels": 0, "mae": None, "rmse": None, "p95Abs": None, "psnr": None}
    diff = np.abs(reference[mask] - candidate[mask])
    mse = float(np.mean(np.square(reference[mask] - candidate[mask])))
    mae = float(np.mean(diff))
    rmse = float(np.sqrt(mse))
    peak = 255.0
    psnr = float(20.0 * np.log10(peak / rmse)) if rmse > 0 else None
    return {"validPixels": count, "mae": mae, "rmse": rmse, "p95Abs": float(np.percentile(diff, 95)), "psnr": psnr}


def stats_channels(reference: np.ndarray, candidate: np.ndarray, mask: np.ndarray,
                   reference_channels: list[int], candidate_channels: list[int]) -> dict:
    if len(reference_channels) != len(candidate_channels):
        raise ValueError("Reference and candidate channel selections must have equal length")
    count = int(mask.sum())
    if count == 0:
        return {"validPixels": 0, "mae": None, "rmse": None, "p95Abs": None, "psnr": None}
    ref = reference[mask][:, reference_channels]
    cand = candidate[mask][:, candidate_channels]
    diff = np.abs(ref - cand)
    mse = float(np.mean(np.square(ref - cand)))
    rmse = float(np.sqrt(mse))
    return {
        "validPixels": count,
        "mae": float(np.mean(diff)),
        "rmse": rmse,
        "p95Abs": float(np.percentile(diff, 95)),
        "psnr": float(20.0 * np.log10(255.0 / rmse)) if rmse > 0 else None,
    }


def octa_decode(encoded: np.ndarray) -> np.ndarray:
    value = encoded * 2.0 - 1.0
    result = np.concatenate((value[:, :2], np.ones((len(value), 1), dtype=np.float32)), axis=1)
    result[:, 2] -= np.abs(result[:, 0]) + np.abs(result[:, 1])
    folded = result[:, 2] < 0.0
    x, y = result[folded, 0].copy(), result[folded, 1].copy()
    result[folded, 0] = (1.0 - np.abs(y)) * np.where(x >= 0.0, 1.0, -1.0)
    result[folded, 1] = (1.0 - np.abs(x)) * np.where(y >= 0.0, 1.0, -1.0)
    length = np.linalg.norm(result, axis=1, keepdims=True)
    return result / np.maximum(length, 1e-20)


def normal_angle_stats(reference: np.ndarray, candidate: np.ndarray, mask: np.ndarray) -> dict:
    if not mask.any():
        return {"validPixels": 0, "meanDegrees": None, "p95Degrees": None}
    # PNG/JPEG snapshots are 8-bit display values. Decode the packed octa
    # coordinates in normalized 0..1 space before reconstructing the vector.
    ref = octa_decode(reference[mask][:, :2] / 255.0)
    cand = octa_decode(candidate[mask][:, :2] / 255.0)
    cosine = np.clip(np.sum(ref * cand, axis=1), -1.0, 1.0)
    degrees = np.degrees(np.arccos(cosine))
    return {
        "validPixels": int(mask.sum()),
        "meanDegrees": float(np.mean(degrees)),
        "p95Degrees": float(np.percentile(degrees, 95)),
    }


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def dimensions(path: Path) -> list[int] | None:
    try:
        with Image.open(path) as source:
            return [int(source.width), int(source.height)]
    except (OSError, ValueError):
        return None


def artifact(path: Path, encoding: str | None = None) -> dict:
    result = {"path": str(path), "available": path.exists()}
    if not path.exists():
        return result
    result.update({"sha256": sha(path), "bytes": path.stat().st_size})
    shape = dimensions(path)
    if shape:
        result["dimensions"] = shape
    if encoding:
        result["encoding"] = encoding
    return result


def native_identity(path: Path) -> dict:
    match = re.search(r"-(?:o|ps-t)(?P<output>\d+)?=.*?-vs=(?P<vs>[0-9a-f]+)-ps=(?P<ps>[0-9a-f]+)", path.name)
    if not match:
        return {}
    return {
        "vs": match.group("vs"),
        "ps": match.group("ps"),
        "output": "o" + match.group("output") if match.group("output") else None,
    }


def native_delta_mask(draw: int) -> np.ndarray:
    """Approximate the pixels newly written by this draw in the native MRT chain."""
    current_path = file_for(draw, 1)
    if not current_path:
        return np.zeros((1080, 1920), dtype=bool)
    current = image(current_path)
    index = DRAW_ORDER.index(draw)
    if index == 0:
        previous = np.zeros_like(current)
    else:
        previous_path = file_for(DRAW_ORDER[index - 1], 1)
        previous = image(previous_path) if previous_path else np.zeros_like(current)
    # Separate JPEG exports have small ringing differences; a conservative
    # threshold keeps the incremental silhouette while rejecting that noise.
    delta = np.max(np.abs(current - previous), axis=2)
    mask = delta > 8.0
    mask[0, :] = mask[-1, :] = mask[:, 0] = mask[:, -1] = False
    return mask


def channel_records(slot: str, draw: int, mask: np.ndarray) -> list[dict]:
    delta_mask = native_delta_mask(draw)
    result = []
    for name, candidate_suffix, native_output, semantics in CHANNELS:
        reference_path = file_for(draw, native_output)
        accumulated_path = REPORTS / f"p1-{VARIANT}-{slot}-{candidate_suffix}-accumulated.png"
        isolated_path = REPORTS / f"p1-{VARIANT}-{slot}-{candidate_suffix}.png"
        candidate_path = accumulated_path if accumulated_path.exists() else isolated_path
        record = {
            "name": name,
            "semantics": semantics,
            "status": "approximate-only",
            "candidate": dict(
                artifact(candidate_path, "png-display-from-linear-exr"),
                exr=artifact(candidate_path.with_suffix(".exr"), "exr-linear-ARGBFloat"),
                linearReport=artifact(candidate_path.with_suffix(".linear.json"), "json-linear-ARGBFloat-summary"),
            ),
            "candidateDomain": "native-draw-order-accumulated" if candidate_path == accumulated_path else "isolated-slot",
            "reference": dict(artifact(reference_path, "jpeg-lossy") if reference_path else {"available": False}),
            "limitations": [
                "candidate is a debug view, not a lossless native MRT encoding",
                "native reference is JPEG and channel transfer/packing is not fully invertible",
            ],
        }
        if reference_path and candidate_path.exists():
            reference = image(reference_path)
            candidate = image(candidate_path)
            if name == "o1.normal":
                record["comparison"] = stats_channels(reference, candidate, delta_mask, [0, 1], [0, 1])
                record["comparisonChannels"] = {"reference": ["r", "g"], "candidate": ["r", "g"]}
                record["normalAngularError"] = normal_angle_stats(reference, candidate, delta_mask)
            elif name == "o1.shadow":
                record["comparison"] = stats_channels(reference, candidate, delta_mask, [2], [0])
                record["comparisonChannels"] = {"reference": ["b"], "candidate": ["r"]}
            else:
                record["comparison"] = stats(reference, candidate, delta_mask)
            if record.get("comparison", {}).get("validPixels", 0) == 0:
                record["status"] = "not-comparable"
            record["registration"] = {
                "maskSource": "native-o1-incremental-delta",
                "nativeDeltaPixels": int(delta_mask.sum()),
                "fullOutputPixels": int(mask.sum()),
                "comparisonPixels": int(delta_mask.sum()),
            }
            record["reference"]["native"] = native_identity(reference_path)
        result.append(record)
    return result


def load_json(path: Path) -> dict:
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return {}


def build_contract() -> dict:
    comparison = load_json(P0_REPORT)
    reference = load_json(P0_MANIFEST)
    capture = next((item for item in comparison.get("captures", []) if item.get("name") == VARIANT), {})
    mesh_asset = capture.get("meshAsset", "")
    default_mesh = "Suoming_CapturedCloseup.asset" if VARIANT == "closeup" else "Suoming_CapturedFullbody.asset"
    mesh_path = UNITY_PROJECT / mesh_asset if mesh_asset else UNITY_PROJECT / "Assets/WuwaPreview/Geometry/" / default_mesh
    camera = dict(capture.get("camera", {}))
    camera["viewport"] = [1920, 1080]
    consumer = reference.get("captures", {}).get(VARIANT, {}).get("consumer", reference.get("consumer", {}))
    slots = reference.get("slots", [])
    return {
        "schema": "hoshader.wuwa.compare.v1",
        "status": "approximate-only",
        "scope": "P1-material",
        "identity": {
            "build": reference.get("build", "3.8.0-resource3.8.12"),
            "capture": CAPTURE_NAMES[VARIANT],
            "variant": VARIANT,
            "consumer": consumer,
            "materialMapping": slots,
        },
        "pose": {
            "mesh": artifact(mesh_path, "unity-mesh-asset"),
            "bakeSource": "per-draw-cb4-vb6",
        },
        "camera": camera,
        "runtime": {
            "unity": "6000.3.15f1",
            "urp": "17.3.0",
            "api": "D3D11",
            "colorSpace": "Linear",
            "targetFormat": "ARGBFloat",
            "source": [
                "Tests~/WUWA_URP/UnityProject/ProjectSettings/ProjectVersion.txt",
                "Tests~/WUWA_URP/UnityProject/Packages/packages-lock.json",
                "Tests~/WUWA_URP/Editor/WuwaNativeRenderCheck.cs",
            ],
            "o1NormalSource": "interpolated mesh vertex normal in native component basis; Body packed tangent normal is a separate lighting input",
            "displayMetricNote": "normalAngularError decodes 8-bit display PNG/JPEG values after normalization; it is diagnostic-only until native linear float MRT is available",
        },
        "referenceManifest": artifact(P0_MANIFEST, "json"),
        "p0Comparison": artifact(P0_REPORT, "json"),
        "renderHarness": artifact(P1_ACCUMULATED, "json"),
        "limitations": [
            "Native o1/o3 references are JPEG snapshots; this contract is approximate-only.",
            "The P0 comparison artifact records camera and render paths but does not prove final-frame parity.",
            "PNG/JPEG octa-normal metrics are not a lossless float gate; use the saved linear EXR for candidate inspection and require a native linear reference before promotion.",
        ],
    }


def main() -> None:
    background_path = REPORTS / f"p1-{VARIANT}-accumulated-background.png"
    if not background_path.exists():
        background_path = REPORTS / f"p1-{VARIANT}-background.png"
    background = image(background_path) if background_path.exists() else None
    records = []
    for slot, draw in SLOTS:
        o1, o3 = file_for(draw, 1), file_for(draw, 3)
        accumulated_candidate = REPORTS / (f"p1-{VARIANT}-" + slot + "-material-accumulated.png")
        isolated_candidate = REPORTS / (f"p1-{VARIANT}-" + slot + "-material.png")
        candidate_path = accumulated_candidate if accumulated_candidate.exists() else isolated_candidate
        if not o1 or not o3:
            records.append({"slot": slot, "draw": draw, "status": "reference-missing"})
            continue
        if not candidate_path.exists():
            records.append({"slot": slot, "draw": draw, "status": "candidate-missing", "candidate": str(candidate_path)})
            continue
        candidate = image(candidate_path)
        normal = image(o1)
        reference = image(o3)
        # Native o1 is black outside the material draw. Erode the mask one pixel
        # so JPEG ringing and silhouette antialiasing do not dominate the score.
        mask = np.max(normal, axis=2) > 2
        mask[0, :] = mask[-1, :] = mask[:, 0] = mask[:, -1] = False
        candidate_mask = None
        normal_accumulated_path = REPORTS / (f"p1-{VARIANT}-" + slot + "-normal-accumulated.png")
        normal_path = normal_accumulated_path if normal_accumulated_path.exists() else REPORTS / (f"p1-{VARIANT}-" + slot + "-normal.png")
        if background is not None and normal_path.exists():
            candidate_normal = image(normal_path)
            candidate_mask = np.linalg.norm(candidate_normal - background, axis=2) > 18
            candidate_mask[0, :] = candidate_mask[-1, :] = candidate_mask[:, 0] = candidate_mask[:, -1] = False
        intersection = int((mask & candidate_mask).sum()) if candidate_mask is not None else None
        union = int((mask | candidate_mask).sum()) if candidate_mask is not None else None
        record = {
            "slot": slot,
            "draw": draw,
            "status": "approximate-only",
            "identity": {"slot": slot, "draw": draw, "nativeOrder": DRAW_ORDER.index(draw), "native": native_identity(o3)},
            "candidate": dict(
                artifact(candidate_path, "png-display-from-linear-exr"),
                exr=artifact(candidate_path.with_suffix(".exr"), "exr-linear-ARGBFloat"),
                linearReport=artifact(candidate_path.with_suffix(".linear.json"), "json-linear-ARGBFloat-summary"),
            ),
            "reference": dict(artifact(o3, "jpeg-lossy"), native= native_identity(o3)),
            "mask": dict(artifact(o1, "jpeg-lossy"), source="native MRT1 snapshot", pixels=int(mask.sum()), incrementalDeltaPixels=int(native_delta_mask(draw).sum()), native=native_identity(o1)),
            "registration": {
                "candidateMask": str(normal_path),
                "maskIou": intersection / union if union else None,
                "nativePixels": int(mask.sum()),
                "candidatePixels": int(candidate_mask.sum()) if candidate_mask is not None else None,
                "comparisonPixels": int(native_delta_mask(draw).sum()),
                "comparisonMaskSource": "native-o1-incremental-delta",
            },
            "comparison": stats(reference, candidate, mask),
            "channels": channel_records(slot, draw, mask),
            "limitations": ["candidate is combined Unity material debug output", "JPEG transfer/quantization is not a float MRT contract"],
        }
        # Fullbody draw 127 reuses the Eye PS hash but also contains a
        # weapon-shaped primitive absent from the seven-slot captured mesh.
        # Keep the identity mapping for research, but do not rank this mixed
        # domain as an Eye material parity result.
        if VARIANT == "fullbody" and slot == "Eye":
            record["status"] = "not-comparable"
            record["limitations"].append("native fullbody draw 127 contains additional weapon geometry; the Unity seven-slot mesh contains only the eye shell")
        records.append(record)
    output = {
        "schema": "hoshader.wuwa.p1-approximate.v1",
        "status": "approximate-only",
        "scope": f"{VARIANT} material MRT JPEG snapshots vs locked Unity material intermediate",
        "contract": build_contract(),
        "candidate": {"scope": "native draw-order accumulated outputs when available, otherwise isolated slot outputs"},
        "records": records,
        "limitations": ["This report ranks differences only. It is not lossless parity and does not validate closeup consumer equations."],
    }
    path = OUTPUT_REPORT
    path.write_text(json.dumps(output, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(path)


if __name__ == "__main__":
    main()
