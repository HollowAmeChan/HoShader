#!/usr/bin/env python3
"""Create original, deterministic clean fabric maps, metadata and a contact sheet.

Only NumPy and Pillow are required. No photographs, reference pixels, random
fibers, extracted parameters, illumination or crease fields enter these maps.
Height is an explicitly authored analytic surface, not a recovered measurement.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import uuid
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont


VERSION = "1.0.0"
DEFAULT_SIZE = 512
GUID_NAMESPACE = uuid.UUID("1e28b9da-a6a9-52ce-9dac-0fe006a61537")
FABRICS = {
    "Twill": dict(cell=(4, 4), pitch=32, height_scale=0.0075,
                  color=(0.23, 0.30, 0.34), roughness=0.74, aniso=0.55, silk=0.34,
                  geometry="2/2 twill; warp over two then under two; offset one crossing per row",
                  direction="constant U yarn axis; distinct from the diagonal twill ridge"),
    "Herringbone": dict(cell=(8, 4), pitch=32, height_scale=0.0075,
                        color=(0.31, 0.28, 0.23), roughness=0.70, aniso=0.64, silk=0.42,
                        geometry="2/2 broken twill; mirrored four-column runs form a chevron",
                        direction="authored +45/-45 degree chevron finish axis, not the orthogonal yarn fiber axes"),
    "RibKnit": dict(cell=(2, 2), pitch=64, height_scale=0.0100,
                    color=(0.33, 0.22, 0.22), roughness=0.88, aniso=0.38, silk=0.20,
                    geometry="regular longitudinal ribs with paired smooth periodic loop legs; stylized knit surface",
                    direction="constant V along the longitudinal ribs"),
    "Satin": dict(cell=(8, 8), pitch=32, height_scale=0.0045,
                  color=(0.22, 0.27, 0.32), roughness=0.48, aniso=0.88, silk=0.86,
                  geometry="8-harness warp-faced satin; seven-over one-under, binding step three",
                  direction="constant V along the seven-crossing warp floats"),
}
SUFFIXES = ("BaseColor", "Height", "Normal", "Mask", "Properties", "Direction")


def u8(a):
    return np.rint(np.clip(a, 0, 1) * 255).astype(np.uint8)


def smoothstep(t):
    return t * t * (3 - 2 * t)


def srgb_encode(a):
    return np.where(a <= 0.0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - 0.055)


def smooth_max(a, b, radius=0.025):
    # Stable smooth upper envelope; rounded junctions instead of a max() crease.
    return np.maximum(a, b) + radius * np.log1p(np.exp(-np.abs(a - b) / radius))


def topology(name, ix, iy):
    if name == "Satin":
        return ((ix + 3 * iy) % 8 != 0).astype(float)
    if name == "Herringbone":
        mirrored = np.minimum(ix % 8, 7 - ix % 8)
        return ((mirrored - iy) % 4 < 2).astype(float)
    return ((ix - iy) % 4 < 2).astype(float)


def topology_field(name, x, y):
    # Discrete crossings are centered on thread centers. Smooth interpolation
    # only changes yarn elevation, never inventing grain in the dye color.
    ix = np.floor(x - 0.5).astype(int)
    iy = np.floor(y - 0.5).astype(int)
    tx = smoothstep((x - 0.5) % 1)
    ty = smoothstep((y - 0.5) % 1)
    a = topology(name, ix, iy) * (1 - tx) + topology(name, ix + 1, iy) * tx
    b = topology(name, ix, iy + 1) * (1 - tx) + topology(name, ix + 1, iy + 1) * tx
    return a * (1 - ty) + b * ty


def analytic_unit(name, width, height):
    p = FABRICS[name]
    cx, cy = p["cell"]
    x, y = np.meshgrid((np.arange(width) + 0.5) * cx / width,
                       (np.arange(height) + 0.5) * cy / height)
    if name == "RibKnit":
        # Two smooth Gaussian yarn legs close once per course and open into a
        # rounded loop head; an uninterrupted lower rib gives longitudinal form.
        # Adjacent ribs repeat exactly and use the same course registration.
        dx = (x % 1) - 0.5
        opening = 0.205 * (0.5 + 0.5 * np.cos(2 * np.pi * y))
        left = np.exp(-0.5 * ((dx - opening) / 0.070) ** 2)
        right = np.exp(-0.5 * ((dx + opening) / 0.070) ** 2)
        legs = smooth_max(left, right, 0.04)
        rib = np.sin(np.pi * (x % 1)) ** 2.6
        h = 0.27 * rib + 0.25 * legs
        coverage = np.clip(0.50 * rib + 0.50 * legs, 0, 1)
        # Uniform dye; all surface shape comes from maps that represent shape.
        dye = np.ones_like(x)
        direction = np.stack((-np.ones_like(x), np.zeros_like(x)), -1)
        top = np.ones_like(x)
    else:
        warp = np.sin(np.pi * (x % 1)) ** (1.5 if name == "Satin" else 1.8)
        weft = np.sin(np.pi * (y % 1)) ** 1.8
        top = topology_field(name, x, y)
        warp_h = warp * (0.27 + 0.25 * top)
        weft_h = weft * (0.27 + 0.25 * (1 - top))
        h = smooth_max(warp_h, weft_h)
        coverage = warp + weft - warp * weft
        dye = np.ones_like(x)
        if name == "Twill":
            direction = np.stack((np.ones_like(x), np.zeros_like(x)), -1)
        elif name == "Satin":
            direction = np.stack((-np.ones_like(x), np.zeros_like(x)), -1)
        else:
            # A deliberately authored finish following chevron bands. Fiber
            # axes of the underlying weave remain U/V, documented separately.
            # cos(2θ)=0; a 1/8-thread transition blends opposing sin(2θ).
            phase = x % 8
            sign = np.where(phase < 4, 1.0, -1.0)
            distance = np.minimum(phase % 4, 4 - phase % 4)
            blend = smoothstep(np.clip(distance / 0.125, 0, 1))
            direction = np.stack((np.zeros_like(x), sign * blend), -1)
    # A fixed normalization preserves one authored scale for every repeat.
    return np.clip(h / 0.60, 0, 1), coverage, dye, direction, top


def normal_from_height(height16, height_scale):
    h = height16.astype(np.float64) / 65535
    size = h.shape[0]
    du = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * (0.5 * size * height_scale)
    drow = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * (0.5 * size * height_scale)
    n = np.stack((-du, drow, np.ones_like(h)), -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True)


def make_maps(name, size):
    p = FABRICS[name]
    # Evaluate and quantize exactly one repeat, then tile bytes. This prevents
    # phase-roundoff producing different pixels in supposedly identical cells.
    unit_w = p["cell"][0] * p["pitch"] * size // DEFAULT_SIZE
    unit_h = p["cell"][1] * p["pitch"] * size // DEFAULT_SIZE
    if size % unit_w or size % unit_h:
        raise ValueError("unit cell must divide both output dimensions")
    h, coverage, dye, direction, top = analytic_unit(name, unit_w, unit_h)
    opaque = np.ones(h.shape + (1,))
    rgb = np.asarray(p["color"])[None, None, :] * dye[..., None]
    base = u8(np.concatenate((srgb_encode(rgb), opaque), -1))
    h16 = np.rint(h * 65535).astype(np.uint16)
    # Continuous neutral drawing mask follows the actual rounded surface;
    # unlike coverage alone, it retains each weave's distinct float topology.
    mask = u8(np.concatenate((np.repeat(h[..., None], 3, -1), opaque), -1))
    roughness = np.full_like(h, p["roughness"])  # multiplier for the material roughness
    aniso = p["aniso"] * (0.85 + 0.15 * coverage)
    ao = 0.91 + 0.09 * coverage  # authored approximate ambient accessibility
    silk = np.full_like(h, p["silk"])
    properties = u8(np.stack((roughness, aniso, ao, silk), -1))
    direction_rgba = u8(np.concatenate((0.5 + 0.5 * direction, np.zeros_like(opaque), opaque), -1))
    fields = {"BaseColor": base, "Height": h16, "Mask": mask,
              "Properties": properties, "Direction": direction_rgba}
    fields = {suffix: np.tile(a, (size // unit_h, size // unit_w) + (() if a.ndim == 2 else (1,)))
              for suffix, a in fields.items()}
    n = normal_from_height(fields["Height"], p["height_scale"])
    fields["Normal"] = u8(np.concatenate((n * 0.5 + 0.5, np.ones(n.shape[:2] + (1,))), -1))
    return fields, (unit_w, unit_h)


def meta(path, *, srgb=False, size=512, texture=False, folder=False):
    # Path relative to this sample, not absolute workspace, determines identity.
    key = "surface-palette/" + path.name
    guid = uuid.uuid5(GUID_NAMESPACE, key).hex
    if texture:
        text = f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {int(srgb)}
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  textureFormat: 1
  maxTextureSize: {max(2048, size)}
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 8
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 0
  compressionQuality: 100
  alphaUsage: 1
  alphaIsTransparency: 0
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  ignorePngGamma: 1
  applyGammaDecoding: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {max(2048, size)}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 100
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
  userData: Original analytic fabric; direct RGB normal decode; no NormalMap conversion
  assetBundleName:
  assetBundleVariant:
"""
    else:
        text = (f"fileFormatVersion: 2\nguid: {guid}\n" + ("folderAsset: yes\n" if folder else "") +
                ("DefaultImporter:\n" if folder else "TextScriptImporter:\n") +
                "  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n")
    path.with_name(path.name + ".meta").write_text(text, encoding="utf-8", newline="\n")


def array_metrics(a, unit):
    data = a.astype(np.int64)
    unit_w, unit_h = unit
    repeat_error = max(int(np.abs(data - np.roll(data, unit_w, 1)).max()),
                       int(np.abs(data - np.roll(data, unit_h, 0)).max()))
    seams = {}
    for axis, label in ((1, "u"), (0, "v")):
        seam = np.abs(np.take(data, 0, axis) - np.take(data, -1, axis))
        interior = np.abs(np.diff(data, axis=axis))
        # Compare against the actual slope range, not the mean slope: a normal
        # seam at a rounded yarn valley can legitimately exceed mean variation.
        max_step, interior_max = int(seam.max()), int(interior.max())
        if max_step > interior_max + 1:
            raise RuntimeError(f"{label} wrap step {max_step} exceeds interior maximum {interior_max}")
        seams[label] = dict(wrapMaximumCodeStep=max_step, interiorMaximumCodeStep=interior_max,
                            wrapMeanCodeStep=float(seam.mean()))
    if repeat_error:
        raise RuntimeError(f"Nonidentical repeated cells: {repeat_error}")
    return dict(unitCellMaximumCodeDifference=repeat_error, wrapSeams=seams)


def normal_metrics(name, maps):
    expected = normal_from_height(maps["Height"], FABRICS[name]["height_scale"])
    decoded = maps["Normal"][..., :3].astype(float) / 255 * 2 - 1
    decoded /= np.linalg.norm(decoded, axis=-1, keepdims=True)
    angle = np.rad2deg(np.arccos(np.clip(np.sum(expected * decoded, -1), -1, 1)))
    tilt = np.rad2deg(np.arccos(np.clip(expected[..., 2], -1, 1)))
    if angle.max() > 0.5 or tilt.max() > 55 or tilt.max() < 3:
        raise RuntimeError(f"Normal coherence/strength gate failed for {name}")
    return dict(maximumEncodedVsHeightAngleDegrees=float(angle.max()),
                rmsEncodedVsHeightAngleDegrees=float(np.sqrt(np.mean(angle ** 2))),
                maximumTiltDegrees=float(tilt.max()), rmsTiltDegrees=float(np.sqrt(np.mean(tilt ** 2))),
                minimumZ=float(expected[..., 2].min()), positiveZ=True,
                convention="N=normalize(-dH/dU,+dH/dPNG_row,1); Unity +V points up; +G used")


def resolution_check(name):
    low, _ = make_maps(name, 512)
    high, unit_high = make_maps(name, 1024)
    for a in high.values():
        array_metrics(a, unit_high)
    normal_metrics(name, high)
    n0 = normal_from_height(low["Height"], FABRICS[name]["height_scale"])
    n1 = normal_from_height(high["Height"], FABRICS[name]["height_scale"])
    n1 = n1.reshape(512, 2, 512, 2, 3).mean((1, 3))
    n1 /= np.linalg.norm(n1, axis=-1, keepdims=True)
    angle = np.rad2deg(np.arccos(np.clip(np.sum(n0 * n1, -1), -1, 1)))
    rms = float(np.sqrt(np.mean(angle ** 2)))
    if rms > 0.75 or angle.max() > 4:
        raise RuntimeError(f"512/1024 normal strength drift: {name}: rms={rms}")
    return dict(resolutions=[512, 1024], passed=True,
                highResolutionSeamRepeatAndNormalCoherencePassed=True, rmsNormalAngleDegrees=rms,
                maximumNormalAngleDegrees=float(angle.max()),
                method="Compare 512 height-derived normals with normalized 2x2 mean of 1024 normals; UV height amplitude constant")


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def contact_sheet(all_maps, output):
    tile, margin, label = 196, 14, 34
    columns = ("Preview", "Height", "Normal", "Mask", "Properties", "Direction")
    sheet = Image.new("RGB", (margin + (tile + margin) * len(columns), 55 + (tile + label + margin) * 4), (25, 29, 34))
    draw = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 16)
        small = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 12)
    except OSError:
        font = small = ImageFont.load_default()
    draw.text((margin, 10), "ORIGINAL SURFACE PALETTE  |  analytic relief + direct RGB tangent normals", fill=(235, 237, 241), font=font)
    for row, (name, maps) in enumerate(all_maps.items()):
        for col, suffix in enumerate(columns):
            if suffix == "Preview":
                n = normal_from_height(maps["Height"], FABRICS[name]["height_scale"])
                light = np.array([-0.45, 0.65, 0.62]); light /= np.linalg.norm(light)
                shade = 0.35 + 0.65 * np.maximum(0, np.sum(n * light, -1))
                # Preview is labelled; it is never reused as material BaseColor.
                linear = np.array(FABRICS[name]["color"])[None, None, :] * shade[..., None]
                a = u8(srgb_encode(linear))
            elif suffix == "Height":
                a = (maps[suffix] // 257).astype(np.uint8)
            else:
                a = maps[suffix]
            # Show a square crop covering a complete repeat. Rectangular units
            # repeat vertically so texels/angles retain their actual proportions.
            p = FABRICS[name]
            w = p["cell"][0] * p["pitch"] * a.shape[1] // DEFAULT_SIZE
            h = p["cell"][1] * p["pitch"] * a.shape[0] // DEFAULT_SIZE
            side = max(w, h)
            thumb = Image.fromarray(a[:side, :side]).convert("RGB").resize((tile, tile), Image.Resampling.LANCZOS)
            xpos, ypos = margin + col * (tile + margin), 55 + row * (tile + label + margin)
            sheet.paste(thumb, (xpos, ypos))
            draw.text((xpos, ypos + tile + 3), f"{name} / {suffix}", fill=(220, 224, 231), font=small)
    path = output / "surface-palette-contact.png"
    sheet.save(path, optimize=True)
    meta(path, srgb=True, size=max(sheet.size), texture=True)
    return path


def write_palette(output, size):
    output.mkdir(parents=True, exist_ok=True)
    meta(output, folder=True)
    all_maps, fabrics, files = {}, {}, {}
    channels = {
        "BaseColor": {"RGB": "uniform low-chroma yarn dye, sRGB; no illumination, crease or height shading", "A": "1"},
        "Height": {"R": "linear16 normalized analytic relief; actual height in UV units = R * heightScaleUv"},
        "Normal": {"RGB": "positive-Z tangent normal encoded N*.5+.5; +G is Unity tangent +V", "A": "1"},
        "Mask": {"RGB": "identical continuous linear relief/drawing mask; same analytic surface as Height; not binary crossing topology", "A": "1"},
        "Properties": {"R": "roughness multiplier", "G": "anisotropy amount", "B": "approximate ambient accessibility/AO", "A": "silk weight"},
        "Direction": {"R": ".5+.5*cos(2*theta)", "G": ".5+.5*sin(2*theta)", "B": "0 (reserved)", "A": "1"},
    }
    for name, p in FABRICS.items():
        maps, unit = make_maps(name, size)
        all_maps[name] = maps
        fabrics[name] = dict(geometry=p["geometry"], direction=p["direction"],
                             unitCellPixels=list(unit), unitCellUv=[unit[0] / size, unit[1] / size],
                             repeatsPerUv=[size // unit[0], size // unit[1]],
                             heightScaleUv=p["height_scale"],
                             heightStatus="original authored analytic surface; not inferred, fitted or recovered",
                             normalValidation=normal_metrics(name, maps),
                             resolutionValidation=resolution_check(name))
        if name != "RibKnit":
            cx, cy = p["cell"]
            ix, iy = np.meshgrid(np.arange(cx), np.arange(cy))
            fabrics[name]["crossingTopology"] = dict(
                warpOverRows=["".join(str(int(v)) for v in row) for row in topology(name, ix, iy)],
                convention="Rows follow PNG down; columns right; 1=warp above weft; original discrete crossing plan, smoothly interpolated for height")
        for suffix in SUFFIXES:
            a = maps[suffix]
            path = output / f"{name}_{suffix}.png"
            Image.fromarray(a).save(path, format="PNG", optimize=True)
            meta(path, srgb=suffix == "BaseColor", size=size, texture=True)
            files[path.name] = dict(sha256=sha(path), width=size, height=size,
                                   format="PNG Gray16" if suffix == "Height" else "PNG RGBA8",
                                   srgb=suffix == "BaseColor", channels=channels[suffix],
                                   validation=array_metrics(a, unit),
                                   minimumCode=[int(v) for v in np.atleast_1d(a.min(axis=(0, 1)))],
                                   maximumCode=[int(v) for v in np.atleast_1d(a.max(axis=(0, 1)))])
    preview = contact_sheet(all_maps, output)
    manifest = dict(schema="hozmd-original-surface-palette-v1", generatorVersion=VERSION,
                    generator="Tools~/make_surface_palette.py", size=size,
                    assetOrigin="Original analytic construction; no source-game pixels, source-derived parameter fitting or private study input",
                    deterministic=True, randomNoise=False, fiberNoise=False, lowFrequencyGrain=False,
                    creases=False, bakedLightingInBaseColor=False,
                    unitCellPolicy="Compute one repeat, quantize, then tile byte-identical cells; normal derivatives wrap periodically",
                    directionEncoding="Axial double angle in Unity tangent UV, RG=.5+.5*(cos2theta,sin2theta); theta=.5*atan2(2G-1,2R-1). U=0 degrees, V=90 degrees. Decoded vector magnitude is anisotropy coherence; attenuate anisotropy by coherence and set anisotropy to zero at magnitude <=.01. A +U fallback frame at zero coherence is only a debug basis, not a replacement physical anisotropy axis.",
                    unityImport="Default/data textures, direct RGB normal decoding, no NormalMap conversion; BaseColor only sRGB; Repeat, mipmaps, trilinear, aniso8, no NPOT scaling or compression",
                    note="Generic original study packing; no claim of source-game material or measured textile reconstruction",
                    fabrics=fabrics, maps=files,
                    preview=dict(file=preview.name, sha256=sha(preview), purpose="illustrative analytic light preview plus one-repeat data inspection; never a material input"))
    path = output / "surface-palette-manifest.json"
    path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    meta(path)
    return manifest


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--size", type=int, choices=(512, 1024), default=512,
                        help="512 or 1024 only; smaller maps undersample rounded yarn shoulders")
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    output = args.output or Path(__file__).resolve().parent.parent / "Samples~" / "SurfacePalette" / "Textures"
    manifest = write_palette(output.resolve(), args.size)
    print(json.dumps(dict(status="ok", size=args.size, output=str(output.resolve()),
                          fabrics=list(FABRICS), mapCount=len(manifest["maps"]),
                          manifestSha256=sha(output / "surface-palette-manifest.json")), indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
