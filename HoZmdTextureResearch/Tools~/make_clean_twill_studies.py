#!/usr/bin/env python3
"""Measure verified PRIVATE normal references; construct clean periodic geometry.

NumPy/Pillow/SciPy required. No source residual, random noise, fold envelope or
edge crossfade enters a master. All generated media stays outside the UPM tree.
--verify regenerates all bytes and compares them without writing.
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
from scipy.ndimage import gaussian_filter
from scipy.optimize import minimize

from analyze_reference_crops import analyze_sample

VERSION = "1.0.0"
PACKAGE = Path(__file__).resolve().parent.parent
PRIVATE = PACKAGE.parent / "Tests~" / "HoZmdTextureResearch"
VARIANTS = (("Subtle", .16), ("Standard", .35), ("Strong", .60))


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def digest(value: bytes) -> str:
    return hashlib.sha256(value).hexdigest()


def json_bytes(value: object) -> bytes:
    return (json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False)+"\n").encode("utf-8")


def png(values: np.ndarray | Image.Image) -> bytes:
    out = io.BytesIO()
    (values if isinstance(values, Image.Image) else Image.fromarray(values)).save(out, format="PNG", optimize=True)
    return out.getvalue()


def rgb_normal(rg: np.ndarray) -> np.ndarray:
    xy = rg.astype(np.float64)/255*2-1
    z = np.sqrt(np.maximum(0, 1-np.sum(xy*xy, axis=-1)))
    return np.dstack((rg, np.rint((z*.5+.5)*255).astype(np.uint8)))


def spectral_grid(shape: tuple[int, int]) -> tuple[np.ndarray, np.ndarray]:
    ky = np.broadcast_to(np.fft.fftfreq(shape[0])[:, None]*2*np.pi, shape).copy()
    kx = np.broadcast_to(np.fft.fftfreq(shape[1])[None, :]*2*np.pi, shape).copy()
    # A real even-size discrete field has no unique signed Nyquist derivative.
    if shape[1] % 2 == 0:
        kx[:, shape[1]//2] = 0
    if shape[0] % 2 == 0:
        ky[shape[0]//2, :] = 0
    return kx, ky


def derivatives(height: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    kx, ky = spectral_grid(height.shape)
    spectrum = np.fft.fft2(height)
    return np.fft.ifft2(1j*kx*spectrum).real, np.fft.ifft2(1j*ky*spectrum).real


def fit_peak(field: np.ndarray, seed: tuple[float, float]) -> dict:
    """Joint RG sub-bin windowed DTFT; frequencies in PNG image coordinates."""
    sy, sx = field.shape[:2]
    y, x = np.mgrid[:sy, :sx]
    weight = np.hanning(sy)[:, None]*np.hanning(sx)[None, :]
    high = field-gaussian_filter(field, sigma=(8., 8., 0.), mode="reflect")
    signal = high*weight[..., None]

    def energy(q: np.ndarray) -> float:
        basis = np.exp(-2j*np.pi*(q[0]*x+q[1]*y))
        coeff = np.sum(signal*basis[..., None], axis=(0, 1))
        return -float(np.sum(abs(coeff)**2))

    fitted = minimize(energy, np.array(seed), method="Nelder-Mead",
                      bounds=[(seed[0]-.012, seed[0]+.012), (seed[1]-.012, seed[1]+.012)],
                      options={"xatol": 1e-10, "fatol": 1e-9, "maxiter": 180})
    frequency = fitted.x
    coefficient = np.sum(signal*np.exp(-2j*np.pi*(frequency[0]*x+frequency[1]*y))[..., None], axis=(0, 1))/weight.sum()
    return {"frequencyCyclesPerSourcePixelXY": frequency.tolist(),
            "spacingNormalToRidgesSourcePixels": float(1/np.linalg.norm(frequency)),
            "wavevectorAngleDegreesImageXY": float(np.degrees(np.arctan2(frequency[1], frequency[0]))),
            "ridgeDirectionDegreesImageXY": float((np.degrees(np.arctan2(frequency[1], frequency[0]))+90)%180),
            "coherentRGAmplitude": (2*abs(coefficient)).tolist(),
            "coherentRGPhaseCycles": (np.angle(coefficient)/(2*np.pi)).tolist(),
            "optimizerConverged": bool(fitted.success)}


def integrability(rg: np.ndarray) -> dict:
    """Diagnostic, not recovery: flat equal-texel chart metric is assumed."""
    xy = rg.astype(np.float64)/255*2-1
    z = np.sqrt(np.maximum(1e-8, 1-np.sum(xy*xy, axis=2)))
    y, x = np.mgrid[:rg.shape[0], :rg.shape[1]]
    kx, ky = spectral_grid(rg.shape[:2])
    k2 = kx*kx+ky*ky
    fx = np.fft.fftfreq(rg.shape[1])[None, :]
    fy = np.fft.fftfreq(rg.shape[0])[:, None]
    radial = np.hypot(fx, fy)
    band = (radial >= .04) & (abs(fx)<.45) & (abs(fy)<.45) & (k2>0)
    weight = np.hanning(rg.shape[0])[:, None]*np.hanning(rg.shape[1])[None, :]
    results = []
    for gsign in (1, -1):
        # u points right, tangent v points up: h_imageY=+ny/nz.
        gx, gy = -xy[..., 0]/z, gsign*xy[..., 1]/z
        gx -= gaussian_filter(gx, 8, mode="reflect")
        gy -= gaussian_filter(gy, 8, mode="reflect")
        a, b = np.fft.fft2(gx*weight), np.fft.fft2(gy*weight)
        total = float(np.sum((abs(a)**2+abs(b)**2)[band]))
        longitudinal = abs(kx*a+ky*b)**2/np.maximum(k2, 1e-20)
        rotation = abs(kx*b-ky*a)**2/np.maximum(k2, 1e-20)
        dgx_y, dgy_x = np.gradient(gx, axis=0), np.gradient(gy, axis=1)
        inner = np.s_[16:-16, 16:-16]
        curl = dgy_x-dgx_y
        results.append({"tangentGSign": gsign,
            "longitudinalSlopeEnergyFraction": float(longitudinal[band].sum()/total),
            "nonGradientSlopeEnergyFraction": float(rotation[band].sum()/total),
            "interiorCentralDifferenceCurlRms": float(np.sqrt(np.mean(curl[inner]**2))),
            "curlToCrossDerivativeRms": float(np.sqrt(np.mean(curl[inner]**2)/(np.mean(dgx_y[inner]**2+dgy_x[inner]**2)+1e-30)))})
    return {"diagnosticOnly": True, "heightRecoveryAttempted": False,
        "assumptions": "nz=+sqrt(1-nx^2-ny^2); h_x=-nx/nz; h_imageY=+ny/nz; flat chart, equal physical scale per U/V texel. Also report flipped G to expose sign sensitivity.",
        "method": "Subtract reflect Gaussian sigma=8 per slope; 2D Hann; spectral Helmholtz decomposition in radial f>=.04 and abs(fx),abs(fy)<.45. Source is not assumed periodic. Central-difference curl discards 16px border.",
        "sourceXYOutsideUnitDiskFraction": float(np.mean(np.sum(xy*xy, axis=2)>=1)),
        "conventions": results,
        "limitation": "BC5 quantization, window leakage, resampling, normal composition, unknown UV-to-tangent metric and handedness can cause residual curl. This is not proof that the uncompressed authored normal had no height origin. Neither diagnostic is original measured height."}


def measure_source(path: Path, verified: dict[Path, str]) -> tuple[np.ndarray, dict]:
    metadata = json.loads(path.read_text(encoding="utf-8-sig"))
    result = analyze_sample(path, verified)
    normal = metadata["maps"]["_BumpMap"]
    if normal["srgb"] or normal["format"] != "BC5":
        raise ValueError("Expected the verified linear BC5 source.")
    crop = path.parent/normal["output"]
    rg = np.asarray(Image.open(crop).convert("RGB"))[..., :2]
    if rg.shape != (256, 256, 2):
        raise ValueError("This finite-crop study requires the verified 256x256 pair.")
    values = rg.astype(np.float64)/255
    seeds = ((.206, 0.), (.103, .206), (.206, -.206),
             (.206, .206), (.103, 0.), (.103, -.206))
    peaks = [fit_peak(values, seed) for seed in seeds]
    local = []
    for y in (0, 128):
        for x in (0, 128):
            local.append({"pixelRectWithinCrop": [x, y, x+128, y+128],
                          "peak": fit_peak(values[y:y+128, x:x+128], seeds[0])})
    freqs = np.array([a["peak"]["frequencyCyclesPerSourcePixelXY"] for a in local])
    weight = np.hanning(256)[:, None]*np.hanning(256)[None, :]
    spectrum = sum(abs(np.fft.fft2((values[..., c]-values[..., c].mean())*weight))**2 for c in (0, 1))
    fy = np.fft.fftfreq(256)[:, None]
    fx = np.fft.fftfreq(256)[None, :]
    bands = {"macroBelow004": np.hypot(fx, fy)<.04,
             "fineAbove004": np.hypot(fx, fy)>=.04,
             "nearNyquistEitherAxisAbove040": (abs(fx)>.40)|(abs(fy)>.40)}
    record = {"sampleId": metadata["sampleId"], "material": metadata["materialName"],
        "sourceMetadata": str(path), "sourceMetadataSha256": sha(path),
        "sourceNormalCrop": str(crop), "sourceNormalCropSha256": sha(crop),
        "sourceBuild": normal["sourceBuild"], "sourceTexture": normal["textureName"],
        "sourcePayloadSha256": normal["sourcePayloadSha256"], "sourcePngSha256": normal["sourcePngSha256"],
        "sourceNativeAssetSha256": normal["boundAssetSha256"],
        "pixelRect": normal["pixelRect"], "uvRect": metadata["uvRect"], "uvOrigin": metadata["uvOrigin"],
        "rendererAssociation": metadata["rendererAssociation"],
        "sourceRectanglePixelEquality": result["maps"]["_BumpMap"]["sourceRectanglePixelEquality"],
        "coherentPeaks": peaks, "localCarrierMeasurements": local,
        "localCarrierFrequencyRangeCyclesPerPixelXY": np.ptp(freqs, axis=0).tolist(),
        "spectralBandFractions": {key: float(spectrum[band].sum()/spectrum.sum()) for key, band in bands.items()},
        "integrability": integrability(rg),
        "measurementUncertainty": {"globalHannMainLobeHalfWidthCyclesPerPixelApprox": 2/256,
            "local128HannMainLobeHalfWidthCyclesPerPixelApprox": 2/128,
            "frequencyPrecision": "Optimizer decimal precision is not statistical confidence. Local ranges measure drift, not a confidence interval; only two selected BC5-decoded crops are observed.",
            "nyquistCyclesPerPixelPerAxis": .5,
            "sourceProfile": "~4.85 source pixels per axial carrier; high harmonics exceed Nyquist. Yarn cross section, absolute height, fiber texture and physical dimensions are not recoverable from this sample."}}
    return rg, record


def geometry(kind: str, width: int, height: int) -> np.ndarray:
    u, v = np.meshgrid((np.arange(width)+.5)/width, (np.arange(height)+.5)/height)
    if kind == "Herringbone":
        # Finite analytic Fourier triangle: rounded chevron tips, no cusp/window.
        triangle = 8/np.pi**2*sum(np.cos(2*np.pi*n*u)/n**2 for n in (1, 3, 5))
        phase = v-.5*triangle
        field = .18*np.cos(4*np.pi*u)+.82*np.exp(3*(np.cos(2*np.pi*phase)-1))
    else:
        # Single-handed comparison geometry; no claim of recovered 2/2 topology.
        field = .90*np.exp(2*(np.cos(2*np.pi*(u-v))-1))+.07*np.cos(8*np.pi*u)+.03*np.cos(8*np.pi*v)
    return (field-field.min())/np.ptp(field)


def periodic_quality(values: np.ndarray, cell: np.ndarray) -> dict:
    h, w = cell.shape[:2]
    reps = (values.shape[0]//h, values.shape[1]//w)+( (1,) if values.ndim == 3 else ())
    rebuilt = np.tile(cell, reps)
    error = int(np.max(abs(values.astype(np.int64)-rebuilt.astype(np.int64))))
    field = values.astype(np.float64)
    if field.ndim == 3:
        field = field[..., 0]
    energy = abs(np.fft.fft2(field-field.mean()))**2
    yy, xx = np.mgrid[:field.shape[0], :field.shape[1]]
    forbidden = (yy % reps[0] != 0)|(xx % reps[1] != 0)
    fraction = float(energy[forbidden].sum()/max(float(energy.sum()), 1e-30))
    meanrange = float(np.ptp(field.reshape(reps[0], h, reps[1], w).mean(axis=(1, 3))))
    wrapx = float(np.sqrt(np.mean((field[:, 0]-field[:, -1])**2)))
    wrapy = float(np.sqrt(np.mean((field[0]-field[-1])**2)))
    if error or fraction > 1e-20 or meanrange:
        raise RuntimeError("Exact periodic cell/no-envelope gate failed.")
    return {"passed": True, "unitCellMaxIntegerError": error,
        "outsideExactCellFrequencyLatticeEnergyFraction": fraction,
        "alignedCellMeanRange": meanrange,
        "wrapStepRmsU": wrapx, "wrapStepRmsImageY": wrapy,
        "ordinaryStepRmsU": float(np.sqrt(np.mean(np.diff(field, axis=1)**2))),
        "ordinaryStepRmsImageY": float(np.sqrt(np.mean(np.diff(field, axis=0)**2))),
        "boundary": "Uniform texel-centre samples on an analytic torus, no duplicated endpoint or edge edit. Opposing normal texels need not equal: their wrapped difference is one ordinary sample step."}


def make_normal(height16: np.ndarray, slope_rms: float) -> tuple[np.ndarray, dict]:
    dx, dy = derivatives(height16.astype(np.float64)/65535)
    scale = slope_rms/np.sqrt(np.mean(dx*dx+dy*dy))
    dx, dy = dx*scale, dy*scale
    # image +Y points down, tangent +Y points up. n=(-hx,+h_imageY,1).
    n = np.dstack((-dx, dy, np.ones_like(dx)))
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    encoded = np.rint((n*.5+.5)*255).astype(np.uint8)
    decoded = encoded.astype(np.float64)/255*2-1
    unit = decoded/np.linalg.norm(decoded, axis=2, keepdims=True)
    angle = np.degrees(np.arccos(np.clip(np.sum(unit*n, axis=2), -1, 1)))
    dxy, _ = derivatives(dy)
    _, dyx = derivatives(dx)
    curl = dxy-dyx
    rg = decoded[..., :2]
    z = np.sqrt(np.maximum(1e-9, 1-np.sum(rg*rg, axis=2)))
    slope_recovered = np.dstack((-rg[..., 0]/z, rg[..., 1]/z))
    slope_true = np.dstack((dx, dy))
    if np.sqrt(np.mean(curl*curl)) > 1e-12 or angle.max() > .5 or np.any(np.sum(rg*rg, axis=2)>=1):
        raise RuntimeError("Height-to-normal coherence gate failed.")
    return encoded, {"normalFromStoredHeight16": True,
        "targetCombinedSlopeRms": slope_rms, "heightScaleInOutputTexels": float(scale),
        "floatGradientCurlRms": float(np.sqrt(np.mean(curl*curl))),
        "floatNormalLengthMaxError": float(np.max(abs(np.linalg.norm(n, axis=2)-1))),
        "rgb8AngularErrorDegreesRms": float(np.sqrt(np.mean(angle*angle))),
        "rgb8AngularErrorDegreesMax": float(angle.max()),
        "rg8ReconstructedZSlopeRelativeRmsError": float(np.sqrt(np.mean((slope_recovered-slope_true)**2)/np.mean(slope_true**2))),
        "rg8OutsideUnitDiskFraction": float(np.mean(np.sum(rg*rg, axis=2)>=1)),
        "rgb8DecodedLengthMaxError": float(np.max(abs(np.linalg.norm(decoded, axis=2)-1))),
        "derivative": "Periodic spectral derivative of exported uint16 height; signed Nyquist derivatives set to zero. Strength rescales gradients, not RGB channels."}


def labelled_contact(panels: list[tuple[str, np.ndarray]], columns: int = 3, side: int = 384) -> Image.Image:
    rows = (len(panels)+columns-1)//columns
    contact = Image.new("RGB", (columns*side, rows*(side+36)), (24, 24, 24))
    draw = ImageDraw.Draw(contact)
    for index, (label, pixels) in enumerate(panels):
        x, y = index % columns*side, index//columns*(side+36)
        draw.text((x+8, y+10), label, fill=(240, 240, 240))
        im = Image.fromarray(pixels).convert("RGB").resize((side, side), Image.Resampling.NEAREST)
        contact.paste(im, (x, y+36))
    return contact


def generate(source: Path) -> tuple[dict[str, bytes], dict]:
    paths = [source/"M_actor_endminf_cloth_01_ZMD"/s/"sample.json" for s in ("sample-01", "sample-02")]
    snapshots = {p.resolve(): sha(p) for p in source.rglob("*") if p.is_file()}
    verified: dict[Path, str] = {}
    measured = [measure_source(path, verified) for path in paths]
    outputs: dict[str, bytes] = {}
    fx = float(np.mean([record["coherentPeaks"][0]["frequencyCyclesPerSourcePixelXY"][0] for _, record in measured]))
    fy = float(np.mean([record["coherentPeaks"][1]["frequencyCyclesPerSourcePixelXY"][1] for _, record in measured]))
    source_dimensions = [2/fx, 1/fy]
    previews = []
    render_inputs = []
    models = []
    for kind, dimensions in (("Herringbone", (128, 64)), ("Twill", (128, 128))):
        cw, ch = dimensions
        height = np.rint(geometry(kind, cw, ch)*65535).astype(np.uint16)
        mask = np.rint(height.astype(np.float64)/65535*255).astype(np.uint8)
        repetitions = (512//ch, 512//cw)
        height_tile, mask_tile = np.tile(height, repetitions), np.tile(mask, repetitions)
        outputs[f"{kind}/CleanHeight16.png"] = png(height_tile)
        outputs[f"{kind}/NeutralMask8.png"] = png(mask_tile)
        outputs[f"{kind}/Repeat3x3_Mask.png"] = png(np.tile(mask_tile, (3, 3)))
        with Image.open(io.BytesIO(outputs[f"{kind}/CleanHeight16.png"])) as im:
            if not np.array_equal(np.asarray(im), height_tile):
                raise RuntimeError("Height16 roundtrip changed pixels.")
        normals = []
        for label, strength in VARIANTS:
            normal, metrics = make_normal(height, strength)
            normal_tile = np.tile(normal, repetitions+(1,))
            filename = f"{kind}/NormalRGB8_{label}.png"
            outputs[filename] = png(normal_tile)
            normals.append({"variant": label, "file": filename, "sha256": digest(outputs[filename]),
                            "coherence": metrics, "periodicity": periodic_quality(normal_tile, normal)})
            render_inputs.append({"studyId": f"{kind}_{label}", "path": filename,
                                  "sha256": digest(outputs[filename]), "width": 512, "height": 512})
            if label == "Standard":
                outputs[f"{kind}/Repeat3x3_Normal.png"] = png(np.tile(normal_tile, (3, 3, 1)))
                dx, dy = derivatives(height.astype(np.float64)/65535)
                slope = .35/np.sqrt(np.mean(dx*dx+dy*dy))
                n = np.dstack((-dx*slope, dy*slope, np.ones_like(dx)))
                n /= np.linalg.norm(n, axis=2, keepdims=True)
                light = np.array([-.4, .5, .7681145748]); light /= np.linalg.norm(light)
                lit = np.rint(np.clip(.15+.8*np.maximum(n@light, 0), 0, 1)*255).astype(np.uint8)
                outputs[f"{kind}/GeometryInspection.png"] = png(labelled_contact([
                    (f"{kind}: clean geometric mask", mask_tile),
                    ("Normal / RGB linear", normal_tile),
                    ("Normal only / fixed oblique light", np.tile(lit, repetitions))]))
                preview_repeats = (14, 7) if kind == "Herringbone" else (7, 7)
                previews.extend([(f"{kind}: clean mask, correct XY aspect", np.tile(mask, preview_repeats)),
                                 (f"{kind}: clean normal", np.tile(normal, preview_repeats+(1,)))])
        model = {"kind": kind, "privateOnly": True, "mayRedistribute": False,
            "reconstructionStatus": "idealized-parametric-height-reference-guided; NOT original measured height",
            "sourcePixelsInMaster": False, "randomNoise": False, "sourceFoldEnvelope": False,
            "macroMotifInMaster": False, "hardWindowCrossfade": False,
            "canonicalCellSizePixelsXY": [cw, ch], "masterSizePixelsXY": [512, 512],
            "masterCellRepeatCountXY": [repetitions[1], repetitions[0]],
            "sourceGuideCellPixelsXY": source_dimensions if kind == "Herringbone" else None,
            "heightFormula": "0.18*cos(4*pi*u)+0.82*exp(3*(cos(2*pi*(v-0.5*T(u)))-1)); T(u)=8/pi^2*sum_{n=1,3,5} cos(2*pi*n*u)/n^2" if kind == "Herringbone" else "0.90*exp(2*(cos(2*pi*(u-v))-1))+0.07*cos(8*pi*u)+0.03*cos(8*pi*v)",
            "profileSelection": "Rounded triangle phase gives alternating diagonal ridges and an axial backbone; weights/3 triangle harmonics are explicit clean geometry choices, not uniquely measured yarn shape." if kind == "Herringbone" else "Single-handed diagonal comparison with weaker axis yarn carriers; not a recovered 2/2 textile draft or another source-classification claim.",
            "orientation": "PNG +X right, +Y down. Stored conventional tangent normal X points right and Y up. Rotate UVs to choose garment direction.",
            "heightEncoding": "uint16 linear full-range relative height, min=0 max=65535; no meters or original height calibration. Gradient scales per strength are recorded.",
            "maskEncoding": "uint8 linear black-to-white relative geometric elevation; neutral drawing guide, not measured color, roughness, AO or opacity.",
            "normalEncoding": "Conventional RGB8 linear n*0.5+0.5, positive tangent Z, direct RG and reconstructed-from-height B; neither BC5 B=0 nor Unity packed AG. Import as Default/sRGB=false when using a shader that directly reads RG.",
            "heightPeriodicity": periodic_quality(height_tile, height),
            "maskPeriodicity": periodic_quality(mask_tile, mask), "normals": normals,
            "limitations": ["Reference scale is UV/source-pixel scale, not physical cloth size.", "Clean masters oversample chosen geometry; they do not recover missing source detail.", "No source-derived game texture is authorized for redistribution by this study."]}
        outputs[f"{kind}/study.json"] = json_bytes(model)
        models.append(model)
    source_panels = []
    for index, (rg, record) in enumerate(measured):
        values = rg.astype(np.float64)/255
        macro = gaussian_filter(values, sigma=(8, 8, 0), mode="reflect")
        high = values-macro
        # Contrast is deliberately amplified for evidence; never a master input.
        high_rg = np.rint(np.clip(.5+high*1.25, 0, 1)*255).astype(np.uint8)
        source_panels.extend([(f"E{index+1} source RG + Z / unchanged RG", rgb_normal(rg)),
                              (f"E{index+1} macro sigma8 / VIEW ONLY", rgb_normal(np.rint(macro*255).astype(np.uint8))),
                              (f"E{index+1} high frequency / 1.25x VIEW", rgb_normal(high_rg))])
    outputs["Inspect_SourceScaleSeparation_VIEWONLY.png"] = png(labelled_contact(source_panels))
    outputs["Inspect_SourceVsClean_VIEWONLY.png"] = png(labelled_contact([
        ("E1 source: 64px crop, nearest / VIEW", rgb_normal(measured[0][0][64:128, 64:128])),
        ("E2 source: 64px crop, nearest / VIEW", rgb_normal(measured[1][0][64:128, 64:128])),
        *previews], columns=3))
    outputs["RGBNormalRenderInputs.json"] = json_bytes({"schema": "hozmd-private-normal-render-inputs-v1", "privateOnly": True,
        "encoding": "RGB8 linear direct RG; conventional tangent +Y up; B encodes positive Z. Import sRGB=false, TextureImporterType.Default for current direct-RG research shader.",
        "inputs": render_inputs})
    if any(sha(p) != h for p, h in snapshots.items()) or any(sha(p) != h for p, h in verified.items()):
        raise RuntimeError("Immutable source changed during analysis.")
    report = {"schema": "hozmd-private-normal-weave-studies-v1", "status": "PASS",
        "privateOnly": True, "mayRedistribute": False, "sourceInputsUnchanged": True,
        "referenceFilesRehashed": len(snapshots), "verifiedSourceFiles": len(verified),
        "sourceMeasurements": [record for _, record in measured],
        "measuredHerringboneGuideCellSourcePixelsXY": source_dimensions,
        "sourceMeasurementMethod": "Read-only existing analyzer verifies all D/N/P source hashes and exact crop rectangle pixels. Joint normal RG Hann DTFT after sigma8 macro subtraction; 128px local carrier fits; Helmholtz slope diagnostic.",
        "reconstructionStatus": "idealized geometry only; original measured height NOT reconstructed",
        "models": models, "deterministicRegeneration": True,
        "cleanGeometry": "Each master is integer reuse of one parametric cell. No source pixels, compression residual, RNG, per-cell jitter, fold/design envelope, image denoising or hard-window/crossfade enters a master.",
        "tool": {"version": VERSION, "scriptSha256": sha(Path(__file__)),
                 "numpy": np.__version__, "pillow": PIL.__version__, "scipy": scipy.__version__},
        "files": [{"path": path, "sha256": digest(data), "sizeBytes": len(data)} for path, data in sorted(outputs.items())]}
    outputs["normal-weave-report.json"] = json_bytes(report)
    return outputs, report


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input", type=Path, default=PRIVATE/"ReferenceCrops/endministrator-cloth01-20261124")
    parser.add_argument("--output", type=Path, default=PRIVATE/"PrivateDerivatives/NormalWeaveStudies-20261124")
    parser.add_argument("--verify", action="store_true")
    args = parser.parse_args()
    source, output = args.input.resolve(), args.output.resolve()
    if (PRIVATE/"ReferenceCrops").resolve() not in source.parents:
        raise ValueError("Input must be under private ReferenceCrops.")
    if (PRIVATE/"PrivateDerivatives").resolve() not in output.parents:
        raise ValueError("Output must be private, outside the UPM package.")
    generated, report = generate(source)
    if args.verify:
        mismatches = [p for p, data in generated.items() if not (output/p).is_file() or (output/p).read_bytes() != data]
        if mismatches:
            raise RuntimeError(f"Bit-for-bit reproduction mismatch: {mismatches}")
        print(json.dumps({"status": "PASS", "mode": "verify", "identicalFiles": len(generated)}))
    else:
        for name, data in generated.items():
            target = output/name
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(data)
        print(json.dumps({"status": report["status"], "generatedFiles": len(generated),
                          "verifiedSourceFiles": report["verifiedSourceFiles"], "output": str(output)}))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
