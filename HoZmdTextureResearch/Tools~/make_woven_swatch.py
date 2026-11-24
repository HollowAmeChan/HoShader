#!/usr/bin/env python3
"""Generate a deterministic, original, tileable woven-fabric research swatch.

The output is a procedural study asset, not extracted from any game texture.
Requires Pillow and NumPy. Running this file writes PNGs, Unity importer metadata,
and a manifest beside the script's package sample folder.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import uuid
from pathlib import Path

import numpy as np
from PIL import Image


GENERATOR_VERSION = "2.0.0"
DEFAULT_SEED = 472901
DEFAULT_SIZE = 512
THREADS_PER_EDGE = 32
UNITY_GUID_NAMESPACE = uuid.UUID("9495970f-a821-4e85-901d-cd952fb4cf75")


def to_u8(values: np.ndarray) -> np.ndarray:
    return np.rint(np.clip(values, 0.0, 1.0) * 255.0).astype(np.uint8)


def srgb_encode(linear: np.ndarray) -> np.ndarray:
    linear = np.clip(linear, 0.0, 1.0)
    return np.where(linear <= 0.0031308, 12.92 * linear,
                    1.055 * np.power(linear, 1.0 / 2.4) - 0.055)


def make_fields(size: int, seed: int) -> tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray]:
    """Return clean relief/body/warp/weft; no stochastic or fiber-noise terms.

    Evaluate one two-yarn repeat, then copy it exactly. This also avoids tiny
    floating-point phase differences becoming different quantized pixels in
    nominally identical cells. ``seed`` remains accepted for old command lines.
    """
    unit_size = size // (THREADS_PER_EDGE // 2)
    axis = (np.arange(unit_size, dtype=np.float64) + 0.5) / unit_size
    u, v = np.meshgrid(axis, axis, indexing="xy")

    phase_u = 4.0 * np.pi * u
    phase_v = 4.0 * np.pi * v
    # Smooth yarn shoulders are intentional geometry, with no baked lighting.
    warp = np.maximum(0.0, 0.5 + 0.5 * np.cos(phase_u)) ** 1.8
    weft = np.maximum(0.0, 0.5 + 0.5 * np.cos(phase_v)) ** 1.8

    # Cell ids are centered on yarns; their parity changes at yarn valleys, where
    # both profiles approach zero. This keeps the over/under alternation seamless.
    cell_u = np.floor(u * 2.0 + 0.5)
    cell_v = np.floor(v * 2.0 + 0.5)
    over_under = np.where(((cell_u + cell_v).astype(np.int64) & 1) == 0, 1.0, -1.0)
    crossing = warp * weft
    body = 0.56 * warp + 0.44 * weft + 0.10 * over_under * crossing

    relief = 0.60 * warp + 0.46 * weft + 0.18 * over_under * crossing
    repeats = THREADS_PER_EDGE // 2
    return tuple(np.tile(field, (repeats, repeats)) for field in (relief, body, warp, weft))


def make_maps(size: int, seed: int) -> dict[str, np.ndarray]:
    relief, body, warp, weft = make_fields(size, seed)

    # A neutral, cool flax-gray dyed yarn. Values are authored as linear color,
    # then encoded for an sRGB Base Color texture.
    luminance = 0.245 + 0.020 * body
    linear_rgb = np.stack((luminance * 0.91, luminance * 0.98, luminance * 1.06), axis=-1)
    base_rgb = srgb_encode(np.clip(linear_rgb, 0.0, 1.0))
    base = to_u8(np.concatenate((base_rgb, np.ones((size, size, 1))), axis=-1))

    # Tangent-space normal follows the same height field as the visible weave.
    height = 0.18 * relief + 0.10 * body
    # Keep the apparent relief fixed as image resolution changes. Central differences
    # are measured in UV units, normalized to the original 512px reference amplitude.
    derivative_scale = size / float(DEFAULT_SIZE)
    du = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * derivative_scale
    dv = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5 * derivative_scale
    nx = -du * 3.0
    # PNG rows increase downward; Unity's positive texture V points upward.
    # A white-top/black-bottom PNG import probe confirms this convention in
    # HoZmdFabricLabValidation. Therefore -dH/dV = +dH/d(image-row).
    ny = dv * 3.0
    normal_length = np.sqrt(nx * nx + ny * ny + 1.0)
    tangent_normal = np.stack((nx / normal_length, ny / normal_length,
                               np.ones_like(nx) / normal_length), axis=-1)
    normal = to_u8(np.concatenate((tangent_normal * 0.5 + 0.5,
                                  np.ones((size, size, 1))), axis=-1))

    roughness = np.clip(0.67 - 0.045 * body, 0.56, 0.78)
    anisotropy_strength = 0.42 + 0.28 * warp
    # Valleys between both yarn families are slightly occluded. over_under is
    # signed parity (+/-1), so abs(over_under) cannot encode an occlusion mask.
    ao = np.clip(0.98 - 0.12 * (1.0 - warp) * (1.0 - weft), 0.80, 1.0)
    sheen_weight = np.clip(0.62 + 0.10 * body, 0.0, 1.0)
    properties = to_u8(np.stack((roughness, anisotropy_strength, ao, sheen_weight), axis=-1))
    # Neutral reusable pattern mask: no dye color, directional light or folds.
    mask = (body - body.min()) / (body.max() - body.min())
    mask = to_u8(np.stack((mask, mask, mask, np.ones_like(mask)), axis=-1))
    return {
        "Woven_BaseColor.png": base,
        "Woven_Normal.png": normal,
        "Woven_Properties.png": properties,
        "Woven_WeaveMask.png": mask,
    }


def seam_metrics(image: np.ndarray) -> dict[str, float]:
    """Compare wrap-boundary finite differences with neighboring interior steps."""
    image_f = image.astype(np.float64) / 255.0
    metrics: dict[str, float] = {}
    for axis, label in ((1, "u"), (0, "v")):
        boundary = np.roll(image_f, -1, axis=axis) - image_f
        interior = np.diff(image_f, axis=axis)
        if axis == 1:
            seam = boundary[:, -1, :]
            edge_neighbors = np.stack((interior[:, 0, :], interior[:, -1, :]), axis=0)
        else:
            seam = boundary[-1, :, :]
            edge_neighbors = np.stack((interior[0, :, :], interior[-1, :, :]), axis=0)
        reference = np.mean(np.abs(interior), axis=axis)
        metrics[f"{label}_seam_step_mean"] = float(np.mean(np.abs(seam)))
        metrics[f"{label}_interior_step_mean"] = float(np.mean(np.abs(interior)))
        metrics[f"{label}_seam_step_max"] = float(np.max(np.abs(seam)))
        metrics[f"{label}_boundary_curvature_error_mean"] = float(
            np.mean(np.abs(seam[None, ...] - edge_neighbors)))
        metrics[f"{label}_seam_to_interior_ratio"] = float(
            metrics[f"{label}_seam_step_mean"] / max(float(np.mean(reference)), 1e-8))
    return metrics


def make_unity_meta(path: Path, *, srgb: bool, size: int = DEFAULT_SIZE) -> None:
    guid = uuid.uuid5(UNITY_GUID_NAMESPACE, path.name.replace("\\", "/")).hex
    text = f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {1 if srgb else 0}
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
    mipMapsPreserveCoverage: 0
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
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
  lightmap: 0
  compressionQuality: 100
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 0
  spriteTessellationDetail: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 1
  applyGammaDecoding: 0
  cookieMode: 0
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
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID:
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""
    path.with_name(path.name + ".meta").write_text(text, encoding="utf-8", newline="\n")


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def write_swatch(output: Path, size: int, seed: int) -> dict[str, object]:
    output.mkdir(parents=True, exist_ok=True)
    maps = make_maps(size, seed)
    file_info: dict[str, object] = {}
    for name, pixels in maps.items():
        path = output / name
        Image.fromarray(pixels).save(path, format="PNG", optimize=True)
        make_unity_meta(path, srgb=(name == "Woven_BaseColor.png"), size=size)
        seam = seam_metrics(pixels)
        seam_ratio = max(seam["u_seam_to_interior_ratio"], seam["v_seam_to_interior_ratio"])
        if seam_ratio > 2.25:
            raise RuntimeError(f"{name} failed the wrap-boundary continuity gate: ratio={seam_ratio:.3f}")
        unit_size = size // (THREADS_PER_EDGE // 2)
        repeat_error = max(int(np.max(np.abs(pixels.astype(np.int16) - np.roll(
            pixels, unit_size, axis=axis).astype(np.int16)))) for axis in (0, 1))
        if repeat_error:
            raise RuntimeError(f"{name} has inconsistent repeated cells: {repeat_error}")
        file_info[name] = {
            "width": size,
            "height": size,
            "format": "PNG RGBA8",
            "sha256": sha256(path),
            "seamMetrics": seam,
            "tileValidation": {
                "passed": True,
                "criterion": "U and V wrap-boundary first differences are <= 2.25x mean interior first difference",
                "maximumSeamToInteriorRatio": seam_ratio,
                "unitCellPixels": unit_size,
                "unitCellMaximumByteDifference": repeat_error,
            },
        }

    manifest: dict[str, object] = {
        "schema": "hozmd-procedural-woven-swatch-v1",
        "generator": "HoZmdTextureResearch/Tools~/make_woven_swatch.py",
        "generatorVersion": GENERATOR_VERSION,
        "assetOrigin": "original procedural research asset; not derived from game textures",
        "seed": None,
        "legacySeedArgument": "accepted for compatibility; clean geometry does not use randomness",
        "size": size,
        "weave": {
            "type": "clean plain/tabby weave; identical two-yarn unit cells",
            "threadsPerUvEdge": THREADS_PER_EDGE,
            "tilePeriod": "1/16 UV unit; byte-identical repeats and periodic finite-difference normals",
            "randomNoise": False,
            "fiberNoise": False,
            "bakedLightingOrFolds": False,
            "palette": "cool flax-gray, neutral low-chroma dyed yarn",
            "normalStrength": 3.0,
            "normalDerivativeReferenceSize": DEFAULT_SIZE,
            "normalDerivativeScaling": "central difference multiplied by size/512 to retain UV-space relief across output resolutions",
            "occlusionModel": "0.98 - 0.12 * warp_valley * weft_valley; a procedural approximation, not measured light transport",
        },
        "maps": {
            "Woven_BaseColor.png": {
                **file_info["Woven_BaseColor.png"],
                "srgb": True,
                "channels": {"R": "base color red, sRGB", "G": "base color green, sRGB",
                             "B": "base color blue, sRGB", "A": "opaque; 1.0"},
                "unityImport": "Default texture; sRGB on; Repeat; mipmaps on; trilinear; anisotropy 8",
            },
            "Woven_Normal.png": {
                **file_info["Woven_Normal.png"],
                "srgb": False,
                "channels": {"R": "tangent-space normal X encoded 0..1",
                             "G": "tangent-space normal Y encoded 0..1",
                             "B": "tangent-space normal Z encoded 0..1",
                             "A": "opaque; 1.0"},
                "unityImport": "Default data texture, not Unity NormalMap conversion; sRGB off; Repeat; mipmaps on",
            },
            "Woven_Properties.png": {
                **file_info["Woven_Properties.png"],
                "srgb": False,
                "channels": {"R": "linear perceptual roughness, 0 smooth to 1 rough",
                             "G": "linear anisotropy amount, axis follows tangent +U",
                             "B": "linear ambient occlusion, 0 occluded to 1 open",
                             "A": "linear silk sheen-lobe coverage/weight"},
                "unityImport": "Default data texture; sRGB off; Repeat; mipmaps on",
            },
            "Woven_WeaveMask.png": {
                **file_info["Woven_WeaveMask.png"],
                "srgb": False,
                "channels": {"RGB": "identical linear 0..1 weave mask; white yarn / dark valley", "A": "opaque; 1.0"},
                "unityImport": "Default data texture; sRGB off; Repeat; mipmaps on",
                "usage": "Neutral drawing/overlay mask; not automatically assigned by FabricLab materials.",
            },
        },
        "note": "HoZMD research properties packing is a new generic layout, not the source ZMD packed-map convention.",
    }
    manifest_path = output / "woven-swatch-manifest.json"
    manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n",
                             encoding="utf-8", newline="\n")
    guid = uuid.uuid5(UNITY_GUID_NAMESPACE, manifest_path.name).hex
    manifest_path.with_name(manifest_path.name + ".meta").write_text(
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "TextScriptImporter:\n"
        "  externalObjects: {}\n"
        "  userData:\n"
        "  assetBundleName:\n"
        "  assetBundleVariant:\n", encoding="utf-8", newline="\n")
    return manifest


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--size", type=int, default=DEFAULT_SIZE)
    parser.add_argument("--seed", type=int, default=DEFAULT_SEED, help="Legacy compatibility only; the clean pattern uses no randomness")
    parser.add_argument("--output", type=Path, default=None)
    args = parser.parse_args()
    if args.size < 512 or args.size > 4096 or args.size & (args.size - 1):
        parser.error("--size must be a power of two between 512 and 4096; lower sizes undersample the 32-yarn weave")
    output = args.output or Path(__file__).resolve().parent.parent / "Samples~" / "FabricLab" / "Textures"
    manifest = write_swatch(output.resolve(), args.size, args.seed)
    print(json.dumps({
        "status": "ok",
        "output": str(output.resolve()),
        "size": args.size,
        "randomNoise": False,
        "files": list(manifest["maps"].keys()),
        "sha256": {name: info["sha256"] for name, info in manifest["maps"].items()},
    }, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
