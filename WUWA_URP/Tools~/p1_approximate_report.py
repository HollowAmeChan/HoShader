#!/usr/bin/env python3
"""Create an approximate P1 report from WWMI JPEG MRT snapshots.

JPEG exports are intentionally reported as approximate-only; this tool never
promotes their MAE/PSNR to a lossless shader-parity result.
"""
from __future__ import annotations

import hashlib
import json
from pathlib import Path

import numpy as np
from PIL import Image


RAW = Path(r"D:\WUWA_unpack\captures\unknown\20261120-character-preview\raw")
REPORTS = Path(r"D:\WUWA_unpack\work\viewer-validation")
FULL = RAW / "FrameAnalysis-2026-11-20-132248-锁暝1"
SLOTS = [("Bangs", 134), ("Hair", 133), ("Face", 129), ("Up", 136), ("Down", 137), ("Cloth", 128), ("Eye", 127)]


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


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main() -> None:
    records = []
    for slot, draw in SLOTS:
        o1, o3 = file_for(draw, 1), file_for(draw, 3)
        candidate_path = REPORTS / ("p1-fullbody-" + slot + "-material.png")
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
        records.append({
            "slot": slot,
            "draw": draw,
            "status": "approximate-only",
            "candidate": {"path": str(candidate_path), "sha256": sha(candidate_path), "encoding": "png-display-from-linear-exr"},
            "reference": {"path": str(o3), "sha256": sha(o3), "encoding": "jpeg-lossy"},
            "mask": {"path": str(o1), "sha256": sha(o1), "source": "native MRT1 snapshot", "pixels": int(mask.sum())},
            "comparison": stats(reference, candidate, mask),
            "limitations": ["candidate is combined Unity material debug output", "JPEG transfer/quantization is not a float MRT contract"],
        })
    output = {
        "schema": "hoshader.wuwa.p1-approximate.v1",
        "status": "approximate-only",
        "scope": "fullbody material MRT JPEG snapshots vs locked Unity material intermediate",
        "candidate": {"scope": "isolated material slot outputs"},
        "records": records,
        "limitations": ["This report ranks differences only. It is not lossless parity and does not validate closeup consumer equations."],
    }
    path = REPORTS / "p1-approximate-material-report.json"
    path.write_text(json.dumps(output, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(path)


if __name__ == "__main__":
    main()
