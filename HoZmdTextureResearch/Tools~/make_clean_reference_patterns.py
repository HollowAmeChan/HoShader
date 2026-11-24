#!/usr/bin/env python3
"""Rebuild clean PRIVATE pattern masters from verified game-reference measurements.

Requires NumPy, Pillow and SciPy. Inputs are read only. This deliberately fits
idealized geometry; no decoded source pixel, noise, fold envelope or half-tile
crossfade is copied into the final masters. Run with --verify to regenerate all
outputs in memory and compare them against an existing output directory.
"""
from __future__ import annotations

import argparse
import hashlib
import io
import json
from pathlib import Path

import numpy as np
import PIL
import scipy
from PIL import Image, ImageDraw
from scipy.optimize import minimize

from analyze_reference_crops import analyze_sample

VERSION = "1.0.0"
PACKAGE = Path(__file__).resolve().parent.parent
PRIVATE_ROOT = PACKAGE.parent / "Tests~" / "HoZmdTextureResearch"
CASES = (("Seraph", "M_actor_seraph_cloth_03", "sample-01"),
         ("Seraph", "M_actor_seraph_cloth_03", "sample-02"),
         ("Yvonne", "M_actor_yvonne_cloth_03", "sample-02"))
CONTRASTS = (("Subtle", 0.08), ("Strong", 0.25))


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def digest(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def json_bytes(value: object) -> bytes:
    return (json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False) + "\n").encode("utf-8")


def png(values: np.ndarray) -> bytes:
    stream = io.BytesIO()
    Image.fromarray(values).save(stream, format="PNG", optimize=True)
    return stream.getvalue()


def polynomial(x: np.ndarray, y: np.ndarray) -> np.ndarray:
    x = (x.ravel() - x.mean()) / max(float(x.ptp()) if hasattr(x, "ptp") else float(np.ptp(x)), 1)
    y = (y.ravel() - y.mean()) / max(float(y.ptp()) if hasattr(y, "ptp") else float(np.ptp(y)), 1)
    return np.column_stack([x**i * y**j for i in range(5) for j in range(5-i)])


def measure_peak(alpha: np.ndarray, seed: tuple[float, float]) -> dict:
    """Windowed DTFT sub-bin fit; the polynomial is only a nuisance fit."""
    y, x = np.mgrid[:alpha.shape[0], :alpha.shape[1]]
    p = polynomial(x, y)
    residual = (alpha.ravel() - p @ np.linalg.lstsq(p, alpha.ravel(), rcond=None)[0]).reshape(alpha.shape)
    weights = np.hanning(alpha.shape[0])[:, None] * np.hanning(alpha.shape[1])[None, :]
    field = residual * weights

    def objective(q: np.ndarray) -> float:
        return -float(abs(np.sum(field * np.exp(-2j*np.pi*(q[0]*x + q[1]*y))))**2)

    fit = minimize(objective, np.array(seed), method="Nelder-Mead",
                   bounds=[(seed[0]-.015, seed[0]+.015), (seed[1]-.015, seed[1]+.015)],
                   options={"xatol": 1e-10, "fatol": 1e-12, "maxiter": 300})
    q = fit.x
    coefficient = np.sum(field * np.exp(-2j*np.pi*(q[0]*x + q[1]*y))) / weights.sum()
    return {"frequencyCyclesPerSourcePixelXY": q.tolist(),
            "normalSpacingSourcePixels": float(1/np.linalg.norm(q)),
            "frequencyAngleDegreesImageXY": float(np.degrees(np.arctan2(q[1], q[0]))),
            "coherentAmplitude": float(abs(coefficient)*2),
            "peakPhaseCycles": float(-np.angle(coefficient)/(2*np.pi) % 1),
            "optimizerConverged": bool(fit.success)}


def periodic_ridge(phase: np.ndarray, width: float) -> np.ndarray:
    # Smooth periodic Gaussian-shaped ridge (von Mises profile); never a blur.
    return np.exp(-0.5 * (np.sin(np.pi*phase) / (np.pi*width))**2)


def hex_edge_distance(u: np.ndarray, v: np.ndarray, width: float, height: float) -> np.ndarray:
    """Exact six-neighbour Voronoi hexagons on a two-centre rectangular lattice."""
    nearest = np.full(u.shape, np.inf)
    local_x, local_y = np.zeros_like(u), np.zeros_like(v)
    for cx, cy in ((0., 0.), (.5, .5)):
        dx, dy = ((u-cx+.5) % 1-.5)*width, ((v-cy+.5) % 1-.5)*height
        length = dx*dx + dy*dy
        use = length < nearest
        local_x, local_y = np.where(use, dx, local_x), np.where(use, dy, local_y)
        nearest = np.minimum(nearest, length)
    distance = np.full(u.shape, np.inf)
    for nx, ny in ((0., height), (0., -height), (width/2, height/2),
                   (-width/2, height/2), (width/2, -height/2), (-width/2, -height/2)):
        length = np.hypot(nx, ny)
        distance = np.minimum(distance, length/2 - (local_x*nx + local_y*ny)/length)
    return np.maximum(distance, 0.)


def fit_geometry(alpha: np.ndarray, kind: str, frequencies: np.ndarray,
                 dimensions: tuple[float, float], seeds: list[float]) -> dict:
    y, x = np.mgrid[:alpha.shape[0], :alpha.shape[1]]
    u = frequencies[0, 0]*x + frequencies[0, 1]*y
    v = frequencies[1, 0]*x + frequencies[1, 1]*y
    weights = np.sqrt(np.hanning(alpha.shape[0])[:, None] * np.hanning(alpha.shape[1])[None, :]).ravel()
    nuisance = polynomial(x, y) * weights[:, None]
    basis = np.linalg.qr(nuisance, mode="reduced")[0]
    data = alpha.ravel()*weights
    target = data - basis @ (basis.T @ data)

    def components(params: np.ndarray) -> np.ndarray:
        if kind == "grid":
            return np.column_stack([periodic_ridge(u-params[0], params[2]).ravel(),
                                    periodic_ridge(v-params[1], params[3]).ravel()])
        distance = hex_edge_distance(u-params[0], v-params[1], *dimensions)
        return np.exp(-.5*(distance/params[2])**2).reshape(-1, 1)

    def solve(params: np.ndarray) -> tuple[float, np.ndarray]:
        fields = components(params)*weights[:, None]
        projected = fields - basis @ (basis.T @ fields)
        amplitudes = np.linalg.lstsq(projected, target, rcond=None)[0]
        if np.any(amplitudes < 0):
            return 1e5+float(np.abs(amplitudes).sum()), amplitudes
        error = target - projected @ amplitudes
        return float(np.mean(error*error)), amplitudes

    if kind == "grid":
        starts = [[seeds[0], seeds[1], .12, .12]]
        bounds = [(-1., 2.), (-1., 2.), (.045, .28), (.045, .28)]
    else:
        # Coarse deterministic phase grid avoids stochastic initialization.
        starts = [[a/4, b/4, .35] for a in range(4) for b in range(4)]
        bounds = [(-1., 2.), (-1., 2.), (.12, .9)]
        starts = sorted(starts, key=lambda p: solve(np.array(p))[0])[:3]
    results = [minimize(lambda p: solve(p)[0], np.array(start), method="Nelder-Mead", bounds=bounds,
                        options={"xatol": 1e-8, "fatol": 1e-12, "maxiter": 500}) for start in starts]
    fit = min(results, key=lambda r: r.fun)
    error, amplitudes = solve(fit.x)
    return {"phaseCyclesUV": (fit.x[:2] % 1).tolist(), "widthParameters": fit.x[2:].tolist(),
            "positiveSignalAmplitudes": amplitudes.tolist(),
            "weightedDetrendedRmsBefore": float(np.sqrt(np.mean(target*target))),
            "weightedDetrendedRmsResidual": float(np.sqrt(error)),
            "weightedDetrendedVarianceExplained": float(1-error/np.mean(target*target)),
            "optimizerConverged": bool(fit.success),
            "phaseIsMeasurementOnly": "Master origin is reset to symmetric cell centres; measured phases are not copied."}


def master_cell(kind: str, dimensions: tuple[float, float], widths: list[float],
                amplitudes: list[float], cell_size: tuple[int, int]) -> np.ndarray:
    cw, ch = cell_size
    # Integer mirrored texel-centre coordinates give bit-identical opposing edges.
    # This is sampling an even periodic model, not copying/feathering edge pixels.
    tx = (np.minimum(np.arange(cw), np.arange(cw)[::-1]) + .5)/cw
    ty = (np.minimum(np.arange(ch), np.arange(ch)[::-1]) + .5)/ch
    u, v = np.meshgrid(tx, ty)
    if kind == "grid":
        field = amplitudes[0]*periodic_ridge(u, widths[0]) + amplitudes[1]*periodic_ridge(v, widths[1])
    else:
        distance = hex_edge_distance(u, v, *dimensions)
        field = np.exp(-.5*(distance/widths[0])**2)
    field -= field.min()
    field /= field.max()
    return field


def quality(values: np.ndarray, cell: np.ndarray) -> dict:
    ch, cw = cell.shape
    rebuilt = np.tile(cell, (values.shape[0]//ch, values.shape[1]//cw))
    repeated_error = int(np.max(np.abs(values.astype(np.int64)-rebuilt.astype(np.int64))))
    # Every aligned cell must have the same mean, RMS and bytes, with no slow envelope.
    cells = values.reshape(values.shape[0]//ch, ch, values.shape[1]//cw, cw).transpose(0, 2, 1, 3)
    means = cells.astype(np.float64).mean(axis=(2, 3))
    spectrum = np.abs(np.fft.fft2(values.astype(np.float64)-float(values.mean())))**2
    ry, rx = values.shape[0]//ch, values.shape[1]//cw
    yy, xx = np.mgrid[:values.shape[0], :values.shape[1]]
    forbidden = (yy % ry != 0) | (xx % rx != 0)
    outside = float(spectrum[forbidden].sum()/max(float(spectrum.sum()), 1e-30))
    edge_x = int(np.max(np.abs(values[:, 0].astype(np.int64)-values[:, -1].astype(np.int64))))
    edge_y = int(np.max(np.abs(values[0].astype(np.int64)-values[-1].astype(np.int64))))
    if repeated_error or edge_x or edge_y or np.ptp(means) > 0 or outside > 1e-20:
        raise RuntimeError("Exact cell/edge/no-envelope gate failed.")
    return {"passed": True, "unitCellByteReuseMaxError": repeated_error,
            "opposingEdgeMaxIntegerErrorU": edge_x, "opposingEdgeMaxIntegerErrorV": edge_y,
            "alignedCellMeanRangeIntegerUnits": float(np.ptp(means)),
            "energyOutsideExactCellFrequencyLatticeFraction": outside,
            "boundaryMethod": "Even periodic geometry sampled at texel centres; no duplicated endpoint, edge blend or sin-squared window.",
            "limitation": "Checks the stored periodic pattern, not source-byte fidelity or final shader mip response."}


def source_record(path: Path, verified: dict[Path, str]) -> tuple[np.ndarray, dict]:
    metadata = json.loads(path.read_text(encoding="utf-8-sig"))
    analysis = analyze_sample(path, verified)
    packed = metadata["maps"]["_PackedMap"]
    if packed.get("srgb") or packed["channels"][3] != "smoothness":
        raise ValueError(f"Not verified linear smoothness: {path}")
    for association in metadata["rendererAssociation"]:
        if association["meshGuid"] != metadata["meshGuid"] or association["materialGuid"] != metadata["materialGuid"]:
            raise ValueError(f"Mismatched renderer association: {path}")
    crop = path.parent/packed["output"]
    with Image.open(crop) as im:
        alpha = np.asarray(im.convert("RGBA"))[..., 3].astype(np.float64)/255
    record = {"sampleId": metadata["sampleId"], "material": metadata["materialName"],
              "sourceMetadata": str(path), "sourceMetadataSha256": sha(path),
              "sourcePackedCrop": str(crop), "sourcePackedCropSha256": sha(crop),
              "alphaBytesSha256": digest(np.rint(alpha*255).astype(np.uint8).tobytes()),
              "sourceTexture": packed["textureName"], "sourceBuild": packed["sourceBuild"],
              "sourcePayloadSha256": packed["sourcePayloadSha256"], "sourcePngSha256": packed["sourcePngSha256"],
              "sourcePackedPixelRect": packed["pixelRect"], "uvRect": metadata["uvRect"],
              "uvConvention": metadata["uvOrigin"], "rendererAssociation": metadata["rendererAssociation"],
              "sourceChannel": "linear P.A = smoothness", "width": alpha.shape[1], "height": alpha.shape[0],
              "verifiedSourceRectanglePixelEquality": analysis["maps"]["_PackedMap"]["sourceRectanglePixelEquality"]}
    return alpha, record


def generate(source: Path) -> tuple[dict[str, bytes], dict]:
    verified: dict[Path, str] = {}
    inputs_before = {p: sha(p) for p in source.rglob("*") if p.is_file()}
    samples = []
    for character, material, sample in CASES:
        alpha, record = source_record(source/material/sample/"sample.json", verified)
        # Seraph has strong ~0.195 and ~0.4025 cycles/pixel components. They are
        # close to a second-harmonic alias relation, but native samples cannot
        # uniquely determine the continuous physical weave fundamental. Choose
        # the finest prominent line carrier and record BOTH components below.
        seeds = ((.32, 0.), (.005, .405), (.005, .195)) if character == "Seraph" else ((.21, 0.), (.105, .175), (-.105, .175))
        record["spectralPeaks"] = [measure_peak(alpha, seed) for seed in seeds]
        samples.append((character, alpha, record))
    outputs: dict[str, bytes] = {}
    pattern_reports = []
    render_inputs = []
    for kind, name, sizes, repeats in (("grid", "Seraph_Grid", (96, 76), (6, 6)),
                                        ("hex", "Yvonne_Honeycomb", (160, 96), (4, 6))):
        relevant = [(a, r) for c, a, r in samples if (c == "Seraph") == (kind == "grid")]
        source_fits = []
        measured_dimensions = []
        fitted_widths, fitted_amplitudes = [], []
        for alpha, record in relevant:
            peaks = record["spectralPeaks"]
            q = np.array([p["frequencyCyclesPerSourcePixelXY"] for p in peaks])
            if kind == "grid":
                frequencies = q[:2]
                dimensions = (peaks[0]["normalSpacingSourcePixels"], peaks[1]["normalSpacingSourcePixels"])
            else:
                # Symmetrize the measured positive/negative diagonals. Primitive
                # cell is oblique; this rectangular cell contains TWO centres.
                fx = (q[0, 0]/2 + (q[1, 0]-q[2, 0])/2)/2
                fy = (q[1, 1]+q[2, 1])/2
                frequencies = np.array([[fx, 0.], [0., fy]])
                dimensions = (1/fx, 1/fy)
            fit = fit_geometry(alpha, kind, frequencies, dimensions, [p["peakPhaseCycles"] for p in peaks[:2]])
            record["geometryFit"] = fit
            record["measuredRectangularCellSourcePixelsXY"] = list(dimensions)
            measured_dimensions.append(dimensions)
            fitted_widths.append(fit["widthParameters"])
            fitted_amplitudes.append(fit["positiveSignalAmplitudes"])
            source_fits.append(record)
        dimensions = tuple(np.median(measured_dimensions, axis=0).tolist())
        measured_widths = np.median(fitted_widths, axis=0).tolist()
        # At 2.5-3.2 native texels/period, the source line profile and width are
        # underdetermined by aliasing and BC7. Keep a deliberately thin, regular
        # painting profile instead of turning the model into broad soft blobs.
        widths = [min(w, .10) for w in measured_widths] if kind == "grid" else measured_widths
        amplitudes = np.median(fitted_amplitudes, axis=0).tolist()
        unit = master_cell(kind, dimensions, widths, amplitudes, sizes)
        again = master_cell(kind, dimensions, widths, amplitudes, sizes)
        if not np.array_equal(unit, again):
            raise RuntimeError("Master regeneration is nondeterministic.")
        tile = np.tile(unit, (repeats[1], repeats[0]))
        mask = np.rint(tile*255).astype(np.uint8)
        # A topology mask should retain both thread directions, irrespective of
        # their unequal measured smoothness amplitudes. Threshold each isolated
        # unweighted ridge, then union them; keep AA/D/probe data independent.
        if kind == "grid":
            cw, ch = sizes
            tx = (np.minimum(np.arange(cw), np.arange(cw)[::-1])+.5)/cw
            ty = (np.minimum(np.arange(ch), np.arange(ch)[::-1])+.5)/ch
            u, v = np.meshgrid(tx, ty)
            binary_cell = ((periodic_ridge(u, widths[0]) >= .5) | (periodic_ridge(v, widths[1]) >= .5)).astype(np.uint8)*255
        else:
            binary_cell = (unit >= .5).astype(np.uint8)*255
        binary = np.tile(binary_cell, (repeats[1], repeats[0]))
        outputs[f"{name}/Mask_BW_antialiased_linear8.png"] = png(mask)
        outputs[f"{name}/Mask_BW_binary_linear8.png"] = png(binary)
        outputs[f"{name}/UnitCell_Mask_linear16.png"] = png(np.rint(unit*65535).astype(np.uint16))
        outputs[f"{name}/Mask_Repeat_3x3_view-only.png"] = png(np.tile(mask, (3, 3)))
        unit_centered = unit-unit.mean()
        unit_centered /= np.max(np.abs(unit_centered))
        variants = []
        for label, amplitude in CONTRASTS:
            cell = np.rint((.5+amplitude*unit_centered)*65535).astype(np.uint16)
            detail = np.tile(cell, (repeats[1], repeats[0]))
            data = png(detail)
            filename = f"{name}/SmoothnessDetail_{label}_linear16.png"
            outputs[filename] = data
            with Image.open(io.BytesIO(data)) as im:
                if not np.array_equal(np.asarray(im, dtype=np.uint16), detail):
                    raise RuntimeError("16-bit PNG roundtrip changed data.")
            outputs[f"{name}/SmoothnessDetail_{label}_Repeat_3x3_view-only.png"] = png(np.tile(np.rint(detail/257).astype(np.uint8), (3, 3)))
            rgba = np.full((*detail.shape, 4), 255, dtype=np.uint8)
            rgba[..., 0] = np.rint((1-detail.astype(np.float64)/65535)*255).astype(np.uint8)
            render_path = f"RenderInputs/{name}_{label}_Roughness_RGBA8.png"
            outputs[render_path] = png(rgba)
            metrics = quality(detail, cell)
            variants.append({"name": label, "amplitude": amplitude, "file": filename,
                             "minimum": int(detail.min()), "maximum": int(detail.max()),
                             "mean": float(detail.mean()/65535), "quality": metrics,
                             "pngSha256": digest(data), "grayscale16Roundtrip": True})
            render_inputs.append({"studyId": f"{name}_{label}", "sourceDetail": filename,
                                  "sourceDetailSha256": digest(data), "path": render_path,
                                  "sha256": digest(outputs[render_path]), "width": detail.shape[1], "height": detail.shape[0]})
        report = {"schema": "hozmd-private-clean-pattern-v1", "patternId": name,
                  "privateOnly": True, "mayRedistribute": False,
                  "status": "idealized-reference-measured-parametric-reconstruction",
                  "reconstructionIsNotOriginalBytes": True, "randomNoise": False,
                  "sourceMeasurements": source_fits,
                  "measuredSourceRectangularCellPixelsXY": list(dimensions),
                  "measurementConfidence": {"scope": "Coherent spectral periods in these finite, BC7-decoded crops; no physical fabric scale or unique continuous weave fundamental is inferred.",
                      "periodSelection": "Use ~0.317 cycles/source-pixel X and ~0.403 cycles/source-pixel Y for the clean fine-line carrier. The additional strong ~0.195 Y component (~5.12 pixels) may encode a two-line motif, alias or garment sampling; both peaks are recorded. The chosen mother intentionally omits that ambiguity." if kind == "grid" else "Three strong reciprocal peaks identify a staggered hexagonal lattice; average the symmetric diagonals. Rectangular cell contains two hexagon centres.",
                      "rectangularCellSpreadAcrossSourcesPixelsXY": np.ptp(np.array(measured_dimensions), axis=0).tolist(),
                      "lineWidth": "Underresolved source profile: canonical thin-line width is an explicit idealization." if kind == "grid" else "Idealized straight Voronoi edges fit source phase/width; residual source pixels are discarded."},
                  "canonicalCellSizePixelsXY": list(sizes), "masterRepeatCountXY": list(repeats),
                  "masterSizePixelsXY": [tile.shape[1], tile.shape[0]],
                  "geometry": {"kind": "crossed periodic smooth ridges" if kind == "grid" else "six-neighbour Voronoi honeycomb edge network; two staggered centres per rectangular cell",
                               "widthParameters": widths, "fittedSourceWidthsBeforeCanonicalProfile": measured_widths,
                               "widthPolicy": "Source fits are recorded; canonical grid sigma is capped at 0.10 period because the 2.5-3.2-texel source cannot determine a clean subtexel line profile." if kind == "grid" else "Use the fitted edge-width sigma; no image blur is applied.",
                               "widthUnits": "fraction of each measured period" if kind == "grid" else "measured source pixels (Gaussian sigma of edge profile)",
                               "relativeRidgeAmplitudes": amplitudes,
                               "modelFormula": "exp(-0.5*(sin(pi*phase)/(pi*width))^2), weighted warp + weft" if kind == "grid" else "exp(-0.5*(minimum distance to nearest-cell bisectors / width)^2)",
                               "measurementMethod": "Degree-4 polynomial nuisance + Hann-weighted sub-bin DTFT peaks; deterministic bounded Nelder-Mead geometry/phase fit after polynomial projection. No Gaussian image filtering.",
                               "reconstructionMethod": "Median fitted positive amplitudes; fitted widths with documented canonical thin-grid policy; geometric model evaluated directly on ONE cell; integer byte-identical cell reuse. No source residual is added.",
                               "orientation": "Source PNG image X right, image Y down. Canonical lattice aligned to X/Y; tiny measured shear, local fold/phase drift and source phase are rectified. Use the recorded measured frequency vectors when matching source UV orientation.",
                               "removed": ["compression and quantization particles", "source broad brightness/fold envelope", "local phase/spacing drift", "old half-tile crossfade", "Fourier alias/ringing residual", "random per-cell variation"]},
                  "maskQuality": quality(mask, mask[:sizes[1], :sizes[0]]),
                  "binaryMaskQuality": quality(binary, binary_cell),
                  "variants": variants, "deterministicMasterRegeneration": True,
                  "detailEncoding": "Unsigned grayscale 16-bit linear PNG: D=0.5+amplitude*(mask-mean(mask))/max(abs(mask-mean(mask))). Disable sRGB. This is relative smoothness DETAIL, not calibrated smoothness or height.",
                  "maskEncoding": "Black gap/interior, white ridge/border. Antialiased grayscale8 and hard binary0/255 masks are supplied.",
                  "binaryMaskDefinition": "Union of individually thresholded UNWEIGHTED warp and weft ridge >=0.5; clean topology mask, not a threshold of unequal-amplitude AA smoothness mask." if kind == "grid" else "Threshold normalized honeycomb-edge mask >=0.5.",
                  "use": "smoothness=saturate(baseSmoothness + strength*(D-0.5)*2); roughness=1-smoothness. Masks can guide painting. Master is oversampled clean geometry, not newly recovered source detail.",
                  "limitations": ["Ideal geometry retains measured pattern family, period ratio and lattice structure, not every source texel or garment warp.", "Local source direction shear is documented but removed from the canonical rectangular master.", "No absolute physical scale, measured height, normal, or final-render equivalence is claimed."]}
        outputs[f"{name}/pattern.json"] = json_bytes(report)
        pattern_reports.append(report)
    outputs["RenderInputs/inputs.json"] = json_bytes({"schema": "hozmd-clean-private-render-inputs-v1", "privateOnly": True,
        "encoding": "RGBA8 linear: R=round((1-D)*255), G=B=A=255. View/probe input; 16-bit master is authoritative.", "inputs": render_inputs})
    # Source-only evidence preview, contrast stretched for inspection. No source
    # crop file is modified and this preview is explicitly private/view-only.
    contact = Image.new("L", (1024, 552), 24)
    draw = ImageDraw.Draw(contact)
    for index, character in enumerate(("Seraph", "Yvonne")):
        _, alpha, _ = next(s for s in samples if s[0] == character)
        normalized = np.rint((alpha-alpha.min())/(alpha.max()-alpha.min())*255).astype(np.uint8)
        contact.paste(Image.fromarray(normalized).resize((512, 512), Image.Resampling.NEAREST), (index*512, 40))
        draw.text((index*512+8, 8), f"{character} raw P.A crop / contrast-stretched / 4x nearest / VIEW ONLY", fill=240)
    stream = io.BytesIO(); contact.save(stream, format="PNG", optimize=True)
    outputs["Inspect_Source_PackedA_view-only.png"] = stream.getvalue()
    if any(sha(p) != h for p, h in inputs_before.items()) or any(sha(p) != h for p, h in verified.items()):
        raise RuntimeError("A read-only source changed during reconstruction.")
    summary = {"schema": "hozmd-private-clean-patterns-v1", "status": "PASS", "privateOnly": True,
               "mayRedistribute": False, "reconstructionIsNotOriginalBytes": True,
               "sourceInputsUnchanged": True, "referenceFilesRehashed": len(inputs_before),
               "verifiedSourceFiles": len(verified), "patterns": [{"patternId": r["patternId"],
                    "metadata": f'{r["patternId"]}/pattern.json', "measuredSourceRectangularCellPixelsXY": r["measuredSourceRectangularCellPixelsXY"],
                    "masterSizePixelsXY": r["masterSizePixelsXY"], "variants": r["variants"]} for r in pattern_reports],
               "randomNoise": False, "unitCellsAreExactlyReused": True,
               "strictOpposingEdgeEquality": True, "noLowFrequencyCellEnvelope": True,
               "tool": {"version": VERSION, "scriptSha256": sha(Path(__file__)),
                        "numpy": np.__version__, "pillow": PIL.__version__, "scipy": scipy.__version__},
               "boundary": "PRIVATE idealized, game-reference-measured mathematical reconstructions. Keep every image outside UPM and distribution. These are not original source bytes.",
               "files": [{"path": p, "sha256": digest(data), "sizeBytes": len(data)} for p, data in sorted(outputs.items())]}
    outputs["clean-patterns-report.json"] = json_bytes(summary)
    return outputs, summary


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input", type=Path, default=PRIVATE_ROOT/"ReferenceCrops/reference-crops-20261124-final")
    parser.add_argument("--output", type=Path, default=PRIVATE_ROOT/"PrivateDerivatives/CleanPatterns-20261124")
    parser.add_argument("--verify", action="store_true", help="Regenerate in memory and compare all bytes; do not write.")
    args = parser.parse_args()
    source, output = args.input.resolve(), args.output.resolve()
    if (PRIVATE_ROOT/"ReferenceCrops").resolve() not in source.parents:
        raise ValueError("Input must be a private ReferenceCrops subdirectory.")
    if (PRIVATE_ROOT/"PrivateDerivatives").resolve() not in output.parents:
        raise ValueError("Output must stay inside private Tests~/HoZmdTextureResearch/PrivateDerivatives, outside UPM.")
    generated, summary = generate(source)
    if args.verify:
        missing = [p for p in generated if not (output/p).is_file()]
        changed = [p for p, data in generated.items() if (output/p).is_file() and (output/p).read_bytes() != data]
        if missing or changed:
            raise RuntimeError(f"Reproduction mismatch: missing={missing}, changed={changed}")
        print(json.dumps({"status": "PASS", "mode": "verify", "identicalFiles": len(generated), "output": str(output)}))
    else:
        # Refuse to overwrite unrelated files or old studies, but allow a clean
        # rerun of this generator into its own explicitly selected new directory.
        conflicts = [p for p in output.rglob("*") if p.is_file() and str(p.relative_to(output)).replace("\\", "/") not in generated] if output.exists() else []
        if conflicts:
            raise FileExistsError(f"Output contains unrelated files: {conflicts}")
        for path, data in generated.items():
            target = output/path
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(data)
        print(json.dumps({"status": summary["status"], "patterns": len(summary["patterns"]),
                          "generatedFiles": len(generated), "output": str(output),
                          "sourceInputsUnchanged": summary["sourceInputsUnchanged"]}))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
