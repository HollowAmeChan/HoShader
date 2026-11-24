#!/usr/bin/env python3
"""Measure verified private reference crops without editing any input pixels.

The output describes only the selected UV rectangles. It is not a fabric-type
classifier, a whole-character survey, or a measure of rendered contribution.
Requires NumPy and Pillow. Gaussian filtering uses a float64 separable kernel,
so weak data-map variation is not lost through an 8-bit blur roundtrip.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
from datetime import datetime
from pathlib import Path

import numpy as np
import PIL
from PIL import Image


VERSION = "1.0.0"
PACKAGE = Path(__file__).resolve().parent.parent
PRIVATE_ROOT = PACKAGE.parent / "Tests~" / "HoZmdTextureResearch"
CHANNELS = "RGBA"


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def load_json(path: Path) -> dict:
    return json.loads(path.read_text(encoding="utf-8-sig"))


def gaussian_blur(values: np.ndarray, sigma: float) -> np.ndarray:
    radius = max(1, math.ceil(sigma * 3))
    position = np.arange(-radius, radius + 1, dtype=np.float64)
    kernel = np.exp(-0.5 * (position / sigma) ** 2)
    kernel /= kernel.sum()
    result = values.astype(np.float64)
    for axis in (0, 1):
        result = np.apply_along_axis(
            lambda row: np.convolve(np.pad(row, (radius, radius), mode="reflect"), kernel, mode="valid"),
            axis, result)
    return result


def rms(values: np.ndarray) -> float:
    value = float(np.sqrt(np.mean(values ** 2)))
    return 0.0 if abs(value) < 1e-12 else value


def field_metrics(values: np.ndarray, sigma: float = 2.0) -> dict:
    values = values.astype(np.float64)
    std = float(values.std())
    highpass = values - gaussian_blur(values, sigma)
    guard = max(1, math.ceil(sigma * 3))
    center = highpass[guard:-guard, guard:-guard] if min(values.shape) > guard * 2 else highpass
    variance = float(values.var())
    row_variance = float(values.mean(axis=1).var())
    column_variance = float(values.mean(axis=0).var())
    residual = values - values.mean(axis=1, keepdims=True) - values.mean(axis=0, keepdims=True) + values.mean()
    return {
        "min": float(values.min()), "max": float(values.max()), "mean": float(values.mean()), "std": std,
        "gaussianSigmaPixels": sigma,
        "highpassRms": rms(highpass), "highpassRmsInner": rms(center),
        "highpassRmsToStdRatio": rms(center) / std if std > 1e-12 else 0.0,
        "highpassInnerGuardPixels": guard,
        "adjacentDifferenceRmsU": rms(np.diff(values, axis=1)),
        "adjacentDifferenceRmsImageY": rms(np.diff(values, axis=0)),
        "rowMeanVarianceFraction": row_variance / variance if variance > 1e-24 else 0.0,
        "columnMeanVarianceFraction": column_variance / variance if variance > 1e-24 else 0.0,
        "nonseparableResidualVarianceFraction": float(residual.var()) / variance if variance > 1e-24 else 0.0,
        "note": "Row/column variance fractions describe encoded image structure, not physical anisotropy. High-pass values are amplitudes in this channel's numerical domain; they cannot rank visual contribution across different shader inputs.",
    }


def srgb_to_linear(rgb: np.ndarray) -> np.ndarray:
    return np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4)


def verify_hash(path: Path, expected: str, cache: dict[Path, str]) -> str:
    path = path.resolve()
    actual = cache.setdefault(path, sha(path)) if path not in cache else cache[path]
    if actual.lower() != expected.lower():
        raise ValueError(f"Hash mismatch: {path}")
    return actual


def analyze_sample(path: Path, cache: dict[Path, str]) -> dict:
    metadata = load_json(path)
    if metadata.get("schema") != "hozmd-private-reference-crop-v1":
        raise ValueError(f"Unsupported sample schema: {path}")
    if metadata.get("status") != "verified-reference-not-tileable":
        raise ValueError(f"Unverified sample: {path}")
    if not metadata.get("privateOnly") or metadata.get("mayRedistribute"):
        raise ValueError(f"Incompatible reference-asset policy: {path}")
    verify_hash(Path(metadata["bindingReport"]), metadata["bindingReportSha256"], cache)
    results = {}
    base_width = metadata["maps"]["_BaseMap"]["pixelRect"][2] - metadata["maps"]["_BaseMap"]["pixelRect"][0]
    for slot, record in metadata["maps"].items():
        crop_path = path.parent / record["output"]
        verify_hash(crop_path, record["outputSha256"], cache)
        for key, expected in (("boundAsset", "boundAssetSha256"), ("sourcePayload", "sourcePayloadSha256"),
                              ("sourcePng", "sourcePngSha256"), ("manifest", "manifestSha256")):
            verify_hash(Path(record[key]), record[expected], cache)
        with Image.open(crop_path) as source:
            pixels = np.asarray(source.convert("RGBA")).copy()
        with Image.open(record["sourcePng"]) as source:
            expected_pixels = np.asarray(source.convert("RGBA").crop(record["pixelRect"]))
        if not np.array_equal(pixels, expected_pixels):
            raise ValueError(f"Crop no longer equals its unchanged source rectangle: {crop_path}")
        normalized = pixels.astype(np.float64) / 255
        native_sigma = 2.0
        matched_sigma = native_sigma * pixels.shape[1] / base_width
        channel_metrics = {}
        for i, channel in enumerate(CHANNELS):
            native = field_metrics(normalized[..., i], native_sigma)
            native["minByte"] = int(pixels[..., i].min())
            native["maxByte"] = int(pixels[..., i].max())
            native["semantic"] = record["channels"][i]
            if record["format"] == "BC5" and channel in "BA":
                native["authoredChannel"] = False
                native["semantic"] = "BC5 has no authored " + channel + "; PNG default/fill channel only"
            else:
                native["authoredChannel"] = True
            if abs(matched_sigma - native_sigma) > 1e-12:
                matched = field_metrics(normalized[..., i], matched_sigma)
                native["matchedBasePixelSigma2"] = {
                    "gaussianSigmaPixels": matched_sigma,
                    "highpassRms": matched["highpassRms"], "highpassRmsInner": matched["highpassRmsInner"],
                    "highpassRmsToStdRatio": matched["highpassRmsToStdRatio"],
                }
            channel_metrics[channel] = native
        entry = {"file": str(crop_path.resolve()), "fileSha256": sha(crop_path),
                 "textureName": record["textureName"], "sourceBuild": record["sourceBuild"],
                 "sourcePayloadSha256": record["sourcePayloadSha256"], "sourcePngSha256": record["sourcePngSha256"],
                 "pixelRect": record["pixelRect"], "width": pixels.shape[1], "height": pixels.shape[0],
                 "format": record["format"], "srgb": record["srgb"], "channels": channel_metrics,
                 "domain": "Raw encoded PNG bytes normalized to 0..1; data maps remain linear numbers. No image is resampled or modified.",
                 "sourceRectanglePixelEquality": True}
        if slot == "_BaseMap":
            linear_rgb = srgb_to_linear(normalized[..., :3]) if record["srgb"] else normalized[..., :3]
            entry["encodedLuminance"] = field_metrics(normalized[..., :3] @ np.array([0.2126, 0.7152, 0.0722]))
            entry["linearLuminance"] = field_metrics(linear_rgb @ np.array([0.2126, 0.7152, 0.0722]))
            entry["linearLuminance"]["domain"] = "sRGB EOTF applied before Rec.709 luma weights; numerical analysis only"
        if slot == "_PackedMap":
            entry["roughnessFromOneMinusA"] = field_metrics(1 - normalized[..., 3])
        results[slot] = entry
    return {"sampleId": metadata["sampleId"], "material": metadata["materialName"], "character": metadata["character"],
            "metadata": str(path.resolve()), "metadataSha256": sha(path), "uvRect": metadata["uvRect"],
            "rendererAssociation": metadata["rendererAssociation"], "selection": metadata["selection"], "maps": results,
            "scope": "Only this exact source build/material/UV rectangle; texture signal statistics do not prove rendered contribution or generalize to other garments."}


def self_test() -> None:
    constant = np.ones((32, 32)) * 0.3
    assert field_metrics(constant)["highpassRms"] == 0
    yy, xx = np.mgrid[:64, :64]
    slow = np.sin(xx * 2 * np.pi / 64)
    fast = np.sin(xx * 2 * np.pi / 4)
    assert field_metrics(fast)["highpassRmsToStdRatio"] > field_metrics(slow)["highpassRmsToStdRatio"] * 10
    horizontal = np.sin(yy * 2 * np.pi / 8)
    metrics = field_metrics(horizontal)
    assert metrics["rowMeanVarianceFraction"] > 0.9999
    assert metrics["columnMeanVarianceFraction"] < 1e-12
    assert np.allclose(srgb_to_linear(np.array([0, 0.04045, 1])), [0, 0.0031308, 1], atol=1e-7)
    print(json.dumps({"selfTest": "PASS", "checks": ["constant channel has zero highpass", "frequency scale separates slow/fast", "row variation identity", "sRGB EOTF endpoints"]}))


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input", type=Path, help="private reference crop root containing sample.json files")
    parser.add_argument("--output", type=Path, help="new analysis JSON below Tests~/HoZmdTextureResearch/ReferenceCrops or LocalReports, outside the UPM package")
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()
    if args.self_test:
        self_test()
        return 0
    if not args.input:
        parser.error("--input is required")
    root = args.input.resolve()
    output = args.output.resolve() if args.output else root / "analysis.json"
    if not any((PRIVATE_ROOT / part).resolve() in output.parents for part in ("ReferenceCrops", "LocalReports")):
        raise ValueError("Analysis must remain below HoShader/Tests~/HoZmdTextureResearch/{ReferenceCrops,LocalReports}, outside the UPM package.")
    if output.exists():
        raise FileExistsError(f"Preserve previous analysis; choose a new output path: {output}")
    samples = sorted(root.rglob("sample.json"))
    if not samples:
        raise ValueError("No sample.json files found.")
    snapshots = {p.resolve(): sha(p) for p in samples}
    for p in root.rglob("*.png"):
        snapshots[p.resolve()] = sha(p)
    cache = {}
    analyses = [analyze_sample(path, cache) for path in samples]
    for path, digest in snapshots.items():
        if sha(path) != digest:
            raise RuntimeError(f"Input changed while analyzing; refusing a coherent report claim: {path}")
    report = {"schema": "hozmd-private-reference-analysis-v1", "status": "PASS",
              "createdAt": datetime.now().astimezone().isoformat(), "input": str(root),
              "privateOnly": True, "mayRedistribute": False,
              "method": {"gaussianSigmaNativePixels": 2, "kernel": "float64 separable Gaussian, radius ceil(3*sigma), reflect padding",
                         "highpassRmsInner": "RMS(input - Gaussian(input)) after discarding ceil(3*sigma) pixels at each edge",
                         "matchedBasePixelSigma2": "For a lower-resolution coat crop, sigma is scaled by crop width/base crop width so the spatial UV scale matches Base sigma=2.",
                         "verification": "Rehash metadata/crop/source PNG/payload/manifest/bound native Texture2D; compare crop pixels against original PNG rectangle; rehash all crop PNGs and metadata after analysis",
                         "limitations": ["Gaussian scale is in texels, not physical millimeters", "Channel RMS values are in different semantic domains and cannot rank rendered visual contribution", "Only selected source-build/material/UV rectangles are sampled", "Subpixel/mip/view/light/shader effects are not measured"]},
              "tool": {"script": str(Path(__file__).resolve()), "version": VERSION, "scriptSha256": sha(Path(__file__)), "numpy": np.__version__, "pillow": PIL.__version__},
              "sourceInputFilesUnchanged": True, "verifiedSourceFiles": len(cache), "sampleCount": len(analyses), "samples": analyses}
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"status": report["status"], "sampleCount": len(analyses), "verifiedSourceFiles": len(cache), "output": str(output), "sha256": sha(output)}, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
