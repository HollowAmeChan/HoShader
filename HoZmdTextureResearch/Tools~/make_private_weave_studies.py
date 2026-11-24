#!/usr/bin/env python3
"""Create private, periodic smoothness-detail painting studies from verified P.A.

These are processed game-derived reference studies, not original redistributable
assets, authored height fields, or calibrated absolute smoothness measurements.
Original crops and their metadata are read only. Requires NumPy and Pillow plus
the adjacent analyze_reference_crops.py provenance verifier.
"""
from __future__ import annotations

import argparse
import hashlib
import io
import json
from datetime import datetime
from pathlib import Path

import numpy as np
import PIL
from PIL import Image

from analyze_reference_crops import analyze_sample, gaussian_blur

VERSION = "1.0.0"
PACKAGE = Path(__file__).resolve().parent.parent
PRIVATE_ROOT = PACKAGE.parent / "Tests~" / "HoZmdTextureResearch"
CASES = (
    ("Seraph_Grid_01", "M_actor_seraph_cloth_03", "sample-01"),
    ("Seraph_Grid_02", "M_actor_seraph_cloth_03", "sample-02"),
    ("Yvonne_Cellular_02", "M_actor_yvonne_cloth_03", "sample-02"),
)


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def load_json(path: Path) -> dict:
    return json.loads(path.read_text(encoding="utf-8-sig"))


def write_json(path: Path, value: dict) -> None:
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def encode_png(values: np.ndarray) -> bytes:
    stream = io.BytesIO()
    Image.fromarray(values).save(stream, format="PNG", optimize=True)
    return stream.getvalue()


def periodicize(values: np.ndarray) -> np.ndarray:
    """Cosine-square overlap-add; replace each input edge with input interior.

    wx=sin²(pi*(x+.5)/width) has zero value and derivative at the old boundary,
    and 1 at the half-shifted copy's boundary. Blend X, then Y. Neither a hard
    crop repetition nor a blurred flat rim is substituted for seam treatment.
    """
    height, width = values.shape
    wx = np.sin(np.pi * (np.arange(width, dtype=np.float64) + 0.5) / width) ** 2
    blend_x = values * wx[None, :] + np.roll(values, width // 2, axis=1) * (1 - wx[None, :])
    wy = np.sin(np.pi * (np.arange(height, dtype=np.float64) + 0.5) / height) ** 2
    result = blend_x * wy[:, None] + np.roll(blend_x, height // 2, axis=0) * (1 - wy[:, None])
    return result - result.mean()


def derive(alpha: np.ndarray, sigma: float) -> tuple[np.ndarray, dict]:
    smoothness = alpha.astype(np.float64) / 255
    highpass = smoothness - gaussian_blur(smoothness, sigma)
    periodic = periodicize(highpass)
    peak = float(np.max(np.abs(periodic)))
    if peak <= 1e-6:
        raise ValueError("The selected source contains no useful smoothness-detail variation.")
    scale = 0.49 / peak
    normalized = 0.5 + periodic * scale
    encoded = np.rint(np.clip(normalized, 0, 1) * 65535).astype(np.uint16)
    return encoded, {
        "gaussianSigmaSourcePixels": sigma,
        "gaussianKernel": "float64 separable Gaussian, radius ceil(3*sigma), reflect padding",
        "highpassFormula": "H = (P.A/255) - Gaussian(P.A/255, sigma)",
        "periodicization": "cosine-square half-tile overlap-add along X then Y; see script periodicize()",
        "normalization": "D = 0.5 + periodic(H) * normalizationScale; periodic(H) is zero-mean",
        "normalizationScale": scale,
        "sourceDomainPeakAfterPeriodization": peak,
        "integerEncoding": "round(D*65535), PNG grayscale unsigned 16-bit; linear numerical data",
        "min": int(encoded.min()),
        "max": int(encoded.max()),
        "meanNormalized": float(encoded.mean() / 65535),
    }


def seam_metrics(values: np.ndarray) -> dict:
    data = values.astype(np.float64) / 65535
    result = {}
    for axis, label in ((1, "U"), (0, "V/imageY")):
        step = np.take(data, 0, axis=axis) - np.take(data, -1, axis=axis)
        interior = np.diff(data, axis=axis)
        mean = float(np.abs(interior).mean())
        ratio = float(np.abs(step).mean() / max(mean, 1e-12))
        rms_ratio = float(np.sqrt(np.mean(step**2)) / max(np.sqrt(np.mean(interior**2)), 1e-12))
        result[label] = {
            "wrapFirstDifferenceMean": float(np.abs(step).mean()),
            "interiorFirstDifferenceMean": mean,
            "wrapFirstDifferenceMax": float(np.abs(step).max()),
            "wrapToInteriorMeanRatio": ratio,
            "wrapToInteriorRmsRatio": rms_ratio,
            "passed": ratio <= 2.25 and rms_ratio <= 2.5,
        }
    return result


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input", type=Path, default=PRIVATE_ROOT / "ReferenceCrops/reference-crops-20261124-final")
    parser.add_argument("--output", type=Path, default=PRIVATE_ROOT / "PrivateDerivatives/weave-studies-20261124")
    parser.add_argument("--sigma", type=float, default=3.0)
    args = parser.parse_args()
    source = args.input.resolve()
    output = args.output.resolve()
    if not (PRIVATE_ROOT / "ReferenceCrops").resolve() in source.parents:
        raise ValueError("Source must be a verified private ReferenceCrops subdirectory.")
    if not (PRIVATE_ROOT / "PrivateDerivatives").resolve() in output.parents:
        raise ValueError("Output must be a new subdirectory of Tests~/HoZmdTextureResearch/PrivateDerivatives, outside UPM.")
    if output.exists() and any(output.iterdir()):
        raise FileExistsError(f"Preserve previous evidence; output is not empty: {output}")
    if not 0.5 <= args.sigma <= 12:
        raise ValueError("--sigma must be between 0.5 and 12 source pixels.")
    metadata_paths = [source / material / sample / "sample.json" for _, material, sample in CASES]
    before = {path: sha(path) for path in source.rglob("*") if path.is_file()}
    verified_sources: dict[Path, str] = {}
    output.mkdir(parents=True, exist_ok=True)
    records = []
    for (name, expected_material, _), metadata_path in zip(CASES, metadata_paths):
        metadata = load_json(metadata_path)
        if metadata.get("materialName") != expected_material or not metadata.get("rendererAssociation"):
            raise ValueError(f"Unknown or mismatched source material association: {metadata_path}")
        for association in metadata["rendererAssociation"]:
            if association.get("meshGuid") != metadata.get("meshGuid") or association.get("materialGuid") != metadata.get("materialGuid"):
                raise ValueError(f"Unverified mesh/material association: {metadata_path}")
        analysis = analyze_sample(metadata_path, verified_sources)
        packed = metadata["maps"]["_PackedMap"]
        if packed.get("srgb") or packed.get("channels", [None] * 4)[3] != "smoothness":
            raise ValueError(f"Source is not verified linear Cloth P.A smoothness: {metadata_path}")
        crop = metadata_path.parent / packed["output"]
        with Image.open(crop) as image:
            alpha = np.asarray(image.convert("RGBA"))[..., 3].copy()
        height, width = alpha.shape
        if height != width or width % 2:
            raise ValueError("Current periodic overlap-add requires an even square source crop.")
        tile, processing = derive(alpha, args.sigma)
        tile_again, _ = derive(alpha, args.sigma)
        encoded = encode_png(tile)
        if not np.array_equal(tile, tile_again) or encoded != encode_png(tile_again):
            raise RuntimeError("Deterministic regeneration failed.")
        metrics = seam_metrics(tile)
        if not all(item["passed"] for item in metrics.values()):
            raise ValueError(f"Wrap first-difference continuity gate failed: {name}: {metrics}")
        directory = output / name
        directory.mkdir()
        tile_path = directory / "SmoothnessDetail_linear16.png"
        tile_path.write_bytes(encoded)
        preview = np.rint(np.tile(tile.astype(np.float64) / 65535, (3, 3)) * 255).astype(np.uint8)
        preview_path = directory / "Repeat_3x3_view-only.png"
        preview_path.write_bytes(encode_png(preview))
        with Image.open(tile_path) as image:
            decoded = np.asarray(image, dtype=np.uint16)
            if not np.array_equal(decoded, tile):
                raise RuntimeError(f"16-bit PNG data roundtrip failed: {tile_path}")
        record = {
            "schema": "hozmd-private-smoothness-study-v1",
            "status": "processed-private-periodic-painting-study",
            "studyId": name,
            "width": width, "height": height,
            "sourceMetadata": str(metadata_path), "sourceMetadataSha256": sha(metadata_path),
            "sourceSampleId": metadata["sampleId"], "material": metadata["materialName"],
            "rendererAssociation": metadata["rendererAssociation"], "uvRect": metadata["uvRect"],
            "sourceTexture": packed["textureName"], "sourceBuild": packed["sourceBuild"],
            "sourcePackedCrop": str(crop), "sourcePackedCropSha256": sha(crop),
            "sourcePayloadSha256": packed["sourcePayloadSha256"],
            "sourcePngSha256": packed["sourcePngSha256"], "sourceChannel": "P.A = smoothness",
            "sourceVerification": analysis["maps"]["_PackedMap"]["sourceRectanglePixelEquality"],
            "privateOnly": True, "mayRedistribute": False,
            "origin": "Processed local game-derived reference; not an original/procedural redistributable asset.",
            "semantic": "Normalized, zero-centered smoothness DETAIL painting input. This is not height, normal, or absolute roughness.",
            "use": "Import as linear data with sRGB disabled. Example: smoothness = saturate(baseSmoothness + strength * (D - 0.5) * 2). For roughness, use 1 - smoothness.",
            "orientation": "Image row order inherits the source PNG. Original positive texture V points upward; no rotate/mirror is performed.",
            "processing": processing, "tileable": True,
            "tileContinuityGate": {
                "criterion": "Each U/V wrap-boundary mean first difference <=2.25x interior mean; RMS <=2.5x interior RMS",
                "metrics": metrics,
                "limitation": "This numerical seam check does not prove a material's distant mip stability or final-game visual equivalence."
            },
            "deterministicPngRegeneration": True, "grayscale16Roundtrip": True,
            "outputs": {
                "tile": {"path": tile_path.name, "sha256": sha(tile_path), "format": "PNG unsigned grayscale 16-bit"},
                "preview": {"path": preview_path.name, "sha256": sha(preview_path), "viewOnly": True, "format": "3x3 repeat, grayscale 8-bit"}
            },
            "tool": {"version": VERSION, "sha256": sha(Path(__file__)), "numpy": np.__version__, "pillow": PIL.__version__}
        }
        write_json(directory / "study.json", record)
        records.append({"studyId": name, "metadata": str((directory / "study.json").relative_to(output)),
                        "tileSha256": sha(tile_path), "tileSize": [width, height],
                        "maximumSeamMeanRatio": max(m["wrapToInteriorMeanRatio"] for m in metrics.values()),
                        "maximumSeamRmsRatio": max(m["wrapToInteriorRmsRatio"] for m in metrics.values())})
    if any(sha(path) != digest for path, digest in before.items()):
        raise RuntimeError("Original reference inputs changed during processing.")
    if any(sha(path) != digest for path, digest in verified_sources.items()):
        raise RuntimeError("A verified source changed during processing.")
    summary = {
        "schema": "hozmd-private-weave-studies-v1", "status": "PASS",
        "createdAt": datetime.now().astimezone().isoformat(),
        "input": str(source), "output": str(output), "privateOnly": True, "mayRedistribute": False,
        "sourceInputsUnchanged": True, "verifiedSourceFiles": len(verified_sources),
        "referenceFilesRehashed": len(before), "studyCount": len(records), "studies": records,
        "boundary": "Private processed smoothness-detail studies; not original game bytes, physical height, or calibrated material parameters."
    }
    write_json(output / "weave-studies-report.json", summary)
    (output / "README.txt").write_text(
        "Private processed smoothness-detail painting studies.\n"
        "These files derive from local game texture references and must stay outside distributable UPM content.\n"
        "SmoothnessDetail_linear16.png is LINEAR numerical data, centered at 0.5. Disable sRGB on import.\n"
        "Example: smoothness=saturate(baseSmoothness+strength*(D-0.5)*2); roughness=1-smoothness.\n"
        "Do NOT use this directly as height/normal. Contrast was normalized; it is not absolute source smoothness.\n"
        "Native source dimensions are retained. Sixteen-bit storage preserves processed values, not additional authored source detail.\n"
        "See study.json for exact source hashes/UV, Gaussian high-pass and cosine-square overlap-add treatment.\n"
        "Repeat previews are 8-bit view-only 3x3 repeats. Numerical seam checks are not final shader/minification validation.\n",
        encoding="utf-8")
    print(json.dumps(summary, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
