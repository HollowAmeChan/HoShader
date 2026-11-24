#!/usr/bin/env python3
"""Extract traceable private fabric reference crops from verified local assets.

Requires Python 3.10+, NumPy and Pillow (BC5/BC7 DDS decoding). Inputs are the
read-only Unity UV/binding report and existing local payload/PNG exports. The
script fails closed on unknown renderer/material associations, non-identity ST,
unverified Texture2D payloads, ambiguous manifests, or incompatible PNG pixels.
It writes only below HoShader/Tests~/HoZmdTextureResearch/ReferenceCrops or
LocalReports, outside the UPM package so Unity never scans private game assets.
The crops are private analysis references, not redistributable texture samples.
"""

from __future__ import annotations

import argparse
import hashlib
import io
import json
import math
import re
import struct
from datetime import datetime
from pathlib import Path

import numpy as np
import PIL
from PIL import Image, ImageDraw, ImageFilter, ImageFont


PACKAGE = Path(__file__).resolve().parent.parent
PRIVATE_ROOT = PACKAGE.parent / "Tests~" / "HoZmdTextureResearch"
VERSION = "1.0.0"
SLOTS = {
    "_BaseMap": ("Base", ["sRGB color R", "sRGB color G", "sRGB color B", "source alpha"]),
    "_BumpMap": ("Normal", ["linear encoded tangent X", "linear encoded tangent Y", "format-dependent; BC5 implicit 0", "format-dependent; BC5 implicit 1"]),
    "_PackedMap": ("Packed", ["metallic", "reflectivity", "shadow/AO", "smoothness"]),
    "_ClearCoatMask": ("Coat", ["clear coat coverage", "unconsumed by current consumer", "unconsumed by current consumer", "unconsumed by current consumer"]),
}
REQUIRED = ("_BaseMap", "_BumpMap", "_PackedMap")
DEFAULT_MATERIALS = ("M_actor_seraph_cloth_03", "M_actor_yvonne_cloth_03")


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def load_json(path: Path) -> dict:
    return json.loads(path.read_text(encoding="utf-8-sig"))


def write_json(path: Path, value: dict) -> None:
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def inside(path: Path, root: Path) -> bool:
    return path == root or root in path.parents


def output_directory(path: Path) -> Path:
    resolved = path.resolve()
    roots = [PRIVATE_ROOT / "ReferenceCrops", PRIVATE_ROOT / "LocalReports"]
    if not any(inside(resolved, r.resolve()) and resolved != r.resolve() for r in roots):
        raise ValueError("--output must be a new subdirectory below HoShader/Tests~/HoZmdTextureResearch/{ReferenceCrops,LocalReports}, outside the UPM package.")
    if resolved.exists() and any(resolved.iterdir()):
        raise FileExistsError(f"Preserve earlier evidence; output directory is not empty: {resolved}")
    resolved.mkdir(parents=True, exist_ok=True)
    return resolved


def asset_guid(path: Path) -> str:
    meta = path.with_name(path.name + ".meta")
    match = re.search(r"^guid:\s*([0-9a-fA-F]{32})\s*$", meta.read_text(encoding="utf-8-sig"), re.M)
    if not match:
        raise ValueError(f"Unity GUID unavailable: {meta}")
    return match.group(1).lower()


def asset_payload(path: Path, slot: dict) -> tuple[bytes, dict]:
    """Verify the exact bound serialized Texture2D, not merely a matching name."""
    if path.suffix != ".asset":
        raise ValueError(f"Bound {slot['propertyName']} must be a native Texture2D .asset for payload proof: {path}")
    if asset_guid(path) != slot["textureGuid"].lower():
        raise ValueError(f"Bound texture GUID drifted: {path}")
    text = path.read_text(encoding="utf-8-sig")
    found = re.search(r"^\s+_typelessdata:\s*([0-9a-fA-F]+)\s*$", text, re.M)
    if not found:
        raise ValueError(f"Serialized Texture2D has no inline raw data; external streams need a separate verifier: {path}")
    payload = bytes.fromhex(found.group(1))
    headers = {}
    for key in ("m_Width", "m_Height", "m_TextureFormat", "m_MipCount", "m_ColorSpace", "m_CompleteImageSize"):
        found = re.search(r"^\s+" + key + r":\s*(\d+)\s*$", text, re.M)
        if not found:
            raise ValueError(f"Texture2D header {key} unavailable: {path}")
        headers[key] = int(found.group(1))
    if (headers["m_Width"], headers["m_Height"]) != (slot["width"], slot["height"]):
        raise ValueError(f"Texture2D dimensions differ from exported binding: {path}")
    if len(payload) != headers["m_CompleteImageSize"]:
        raise ValueError(f"Texture2D raw size mismatch: {path}")
    return payload, headers


def decode_mip0(raw: bytes, record: dict) -> np.ndarray:
    """Decode untransformed numerical channels; DDS sRGB metadata is not applied."""
    mip = record["mips"][0]
    data = raw[mip["offset"]:mip["offset"] + mip["bytes"]]
    if hashlib.sha256(data).hexdigest().lower() != mip["sha256"].lower():
        raise ValueError("Mip0 SHA differs from the payload manifest.")
    w, h = record["width"], record["height"]
    fmt = record["format"]
    if fmt in ("BC5", "BC7"):
        dxgi = 83 if fmt == "BC5" else 98
        values = [124, 0x81007, h, w, len(data), 0, 1] + [0] * 11
        values += [32, 4, int.from_bytes(b"DX10", "little"), 0, 0, 0, 0, 0, 0x1000, 0, 0, 0, 0]
        header = b"DDS " + struct.pack("<31I", *values) + struct.pack("<5I", dxgi, 3, 0, 1, 0)
        with Image.open(io.BytesIO(header + data)) as decoded:
            return np.asarray(decoded.convert("RGBA")).copy()
    if fmt == "RGBA32":
        return np.frombuffer(data, np.uint8).reshape(h, w, 4).copy()
    raise ValueError(f"Unsupported checked decoder format: {fmt}")


def discover_texture_root(project: Path, slot: dict) -> Path:
    """Derive the narrow source search root from the exact bound asset path.

    Character labels and mesh/material filenames are not used. A material may
    bind resources from another local export root, as Endministrator does.
    The nearest bound-asset ancestor containing a payload manifest is selected;
    resolve_texture still proves raw asset bytes/header/identity before use.
    """
    bound_asset = (project / slot["textureAssetPath"]).resolve()
    assets = (project / "Assets").resolve()
    if not inside(bound_asset, assets):
        raise ValueError(f"Bound texture is outside the project's Assets root: {bound_asset}")
    for candidate in bound_asset.parents:
        if candidate == assets:
            break
        if not inside(candidate, assets):
            break
        if next(candidate.rglob("unity_texture_payloads.json"), None) is not None:
            return candidate
    raise ValueError(f"No payload manifest exists beneath an ancestor of the exact bound texture asset: {bound_asset}")


def resolve_texture(project: Path, character_root: Path, slot: dict) -> tuple[np.ndarray, dict]:
    bound_asset = (project / slot["textureAssetPath"]).resolve()
    raw_asset, headers = asset_payload(bound_asset, slot)
    digest = hashlib.sha256(raw_asset).hexdigest()
    matches = []
    for manifest_path in character_root.rglob("unity_texture_payloads.json"):
        manifest = load_json(manifest_path)
        for record in manifest.get("textures", []):
            if record.get("name") != slot["textureName"] or record.get("status") != "exported":
                continue
            if record.get("sha256", "").lower() != digest:
                continue
            if (record["width"], record["height"], record["formatId"], record["mipCount"]) != (
                    headers["m_Width"], headers["m_Height"], headers["m_TextureFormat"], headers["m_MipCount"]):
                continue
            payload_path = (manifest_path.parent / record["relativePath"]).resolve()
            if not inside(payload_path, manifest_path.parent.resolve()):
                raise ValueError("Payload path escapes its manifest directory.")
            if not payload_path.is_file() or sha(payload_path) != digest:
                raise ValueError(f"Manifest payload unavailable or SHA mismatch: {payload_path}")
            if bool(record["sRGB"]) != bool(slot["srgb"]):
                raise ValueError(f"sRGB differs between manifest and bound Texture2D: {slot['textureName']}")
            matches.append((manifest_path, manifest, record, payload_path))
    if not matches:
        raise ValueError(f"No payload manifest matches the exact bound texture raw SHA: {bound_asset}")
    identities = {(m[1].get("sourceBuild"), m[2].get("sourceCab"), m[2].get("sourcePathId"), m[2]["sha256"]) for m in matches}
    if len(identities) != 1:
        raise ValueError(f"Ambiguous raw texture identity: {bound_asset}")
    manifest_path, manifest, record, payload_path = matches[0]
    decoded = decode_mip0(raw_asset, record)
    channels = [0, 1] if record["format"] == "BC5" else [0, 1, 2, 3]
    valid_pngs = []
    for path in character_root.rglob(slot["textureName"] + ".png"):
        with Image.open(path) as source:
            pixels = np.asarray(source.convert("RGBA")).copy()
        if pixels.shape != decoded.shape:
            continue
        for flipped in (False, True):
            expected = decoded[::-1] if flipped else decoded
            if np.array_equal(pixels[..., channels], expected[..., channels]):
                valid_pngs.append((path, pixels, flipped))
    if not valid_pngs:
        raise ValueError(f"No decoded PNG matches source mip0 channels, with or without vertical flip: {slot['textureName']}")
    hashes = {sha(p[0]) for p in valid_pngs}
    if len(hashes) > 1:
        # Container encodings may differ. Require equality of all numerical pixels.
        if any(not np.array_equal(valid_pngs[0][1], x[1]) for x in valid_pngs[1:]):
            raise ValueError(f"Multiple PNGs differ outside source-semantic channels: {slot['textureName']}")
    valid_pngs.sort(key=lambda x: (x[0].parent != bound_asset.parent, str(x[0])))
    png_path, pixels, flipped = valid_pngs[0]
    return pixels, {
        "materialSlot": slot["propertyName"], "textureName": slot["textureName"],
        "textureGuid": slot["textureGuid"], "boundAsset": str(bound_asset), "boundAssetSha256": sha(bound_asset),
        "nativeSerializedHeader": headers, "sourceBuild": manifest.get("sourceBuild"),
        "manifest": str(manifest_path.resolve()), "manifestSha256": sha(manifest_path),
        "sourceCab": record.get("sourceCab"), "sourcePathId": record.get("sourcePathId"),
        "sourcePayload": str(payload_path), "sourcePayloadSha256": digest,
        "sourcePng": str(png_path.resolve()), "sourcePngSha256": sha(png_path),
        "sourcePngCandidatesWithIdenticalPixels": [str(x[0].resolve()) for x in valid_pngs],
        "mip0Sha256": record["mips"][0]["sha256"], "width": record["width"], "height": record["height"],
        "format": record["format"], "formatId": record["formatId"], "srgb": record["sRGB"], "mipCount": record["mipCount"],
        "selectedMip": 0, "pngTopIsUvV1": flipped,
        "decodeVerification": {"decoder": "Pillow DDS BCn / direct RGBA32", "pillowVersion": PIL.__version__,
                               "semanticChannelsCompared": channels, "maxAbsoluteByteError": 0,
                               "verticalFlipRelativeToGpuBlockOrder": flipped,
                               "note": "BC5 source contains RG only; B/A in PNG are not additional source-authored channels." if record["format"] == "BC5" else "All RGBA bytes checked."},
        "transformST": [slot["scaleX"], slot["scaleY"], slot["offsetX"], slot["offsetY"]],
        "identityProof": "Bound Unity Texture GUID -> inline raw bytes SHA -> manifest identity/header/SHA -> raw file SHA -> independently decoded mip0 pixel equality with PNG",
        "verifiedSourceSearchRoot": str(character_root.resolve()),
        "sourceRootDerivation": "Nearest ancestor of the exact bound texture asset path containing a payload manifest; character/mesh filename is not used to guess source textures.",
    }


def identity_st(slot: dict) -> bool:
    return all(abs(a - b) < 1e-7 for a, b in zip(
        [slot["scaleX"], slot["scaleY"], slot["offsetX"], slot["offsetY"]], [1, 1, 0, 0]))


def material_associations(mesh: dict, material: dict) -> list[dict]:
    association = mesh.get("association") or {}
    if association.get("status") != "confirmed-exact-mesh-asset-id":
        raise ValueError(f"Unknown mesh/prefab association: {mesh['meshName']}")
    evidence = []
    for renderer in association.get("renderers") or []:
        if renderer.get("meshGuid", "").lower() != mesh["meshGuid"].lower() or renderer.get("meshLocalFileId") != mesh["meshLocalFileId"]:
            continue
        for slot in renderer.get("materialSlots") or []:
            if slot.get("materialGuid", "").lower() == material["materialGuid"].lower() and slot.get("materialAssetPath") == material["materialAssetPath"]:
                evidence.append({"prefabPath": renderer.get("prefabPath", ""), "hierarchyPath": renderer["hierarchyPath"],
                                 "meshGuid": renderer["meshGuid"], "meshLocalFileId": renderer["meshLocalFileId"],
                                 "materialSlot": slot["slot"], "materialGuid": slot["materialGuid"],
                                 **({"scenePath": renderer["scenePath"], "sourceType": renderer.get("sourceType"),
                                     "hierarchyPathScope": renderer.get("hierarchyPathScope"),
                                     "sceneParentHierarchy": renderer.get("sceneParentHierarchy"),
                                     "sceneYamlEvidence": renderer.get("sceneYamlEvidence")} if renderer.get("scenePath") else {})})
    if not evidence:
        raise ValueError(f"Material is only a name-based candidate, not a verified renderer binding: {material['materialName']}")
    return evidence


def coverage_image(mesh: dict, material_slots: set[int], width: int, height: int, png_top_is_v1: bool) -> Image.Image:
    if mesh.get("uv0Status") != "complete":
        raise ValueError(f"UV0 unavailable: {mesh['meshName']}")
    uv = np.asarray(mesh["uv0"], np.float64).reshape(-1, 2)
    if len(uv) != mesh["vertexCount"] or not np.isfinite(uv).all():
        raise ValueError("Invalid UV length or non-finite coordinates.")
    mask = Image.new("L", (width, height), 0)
    draw = ImageDraw.Draw(mask)
    used = 0
    edge_counts: dict[tuple, int] = {}
    edge_positions: dict[tuple, tuple] = {}
    for sub in mesh.get("subMeshes") or []:
        if sub["subMeshIndex"] not in material_slots:
            continue
        if sub.get("indexStatus") != "complete" or sub.get("topology") != "Triangles":
            raise ValueError("Relevant submesh topology/indices are unavailable.")
        indices = np.asarray(sub["triangleIndices"], np.int64)
        if len(indices) % 3 or (len(indices) and (indices.min() < 0 or indices.max() >= len(uv))):
            raise ValueError("Invalid relevant submesh triangle indices.")
        for tri in uv[indices.reshape(-1, 3)]:
            if np.any(tri < -1e-5) or np.any(tri > 1 + 1e-5):
                raise ValueError("Relevant UVs leave [0,1]; repeat/wrapped UV extraction needs an explicit adapter.")
            edge_a, edge_b = tri[1] - tri[0], tri[2] - tri[0]
            if abs(edge_a[0] * edge_b[1] - edge_a[1] * edge_b[0]) < 1e-12:
                continue
            coords = [(float(p[0] * width), float(((1 - p[1]) if png_top_is_v1 else p[1]) * height)) for p in tri]
            draw.polygon(coords, fill=255)
            # A duplicated vertex at a smooth UV edge is still an interior edge.
            # Quantized UV edge identity suppresses internal triangulation edges,
            # while explicit single-sided UV edges get a guarded exclusion band.
            for a, b in ((0, 1), (1, 2), (2, 0)):
                endpoints = [tuple(np.rint(tri[i] * 1_000_000).astype(np.int64)) for i in (a, b)]
                edge = tuple(sorted(endpoints))
                edge_counts[edge] = edge_counts.get(edge, 0) + 1
                edge_positions[edge] = (coords[a], coords[b])
            used += 1
    if not used:
        raise ValueError("No UV triangles were found for the confirmed material slot(s).")
    for edge, count in edge_counts.items():
        if count == 1:
            draw.line(edge_positions[edge], fill=0, width=3)
    return mask


def integral(values: np.ndarray) -> np.ndarray:
    return np.pad(values.astype(np.float64).cumsum(0).cumsum(1), ((1, 0), (1, 0)))


def window_sum(sat: np.ndarray, x: int, y: int, side: int) -> float:
    return float(sat[y + side, x + side] - sat[y, x + side] - sat[y + side, x] + sat[y, x])


def pick_regions(mask: Image.Image, base: np.ndarray, normal: np.ndarray, count: int, side: int, min_side: int) -> list[dict]:
    """Require every pixel of each candidate (plus 4px guard) to be UV-covered."""
    safe = np.asarray(mask.filter(ImageFilter.MinFilter(9))) > 0
    occupied = integral(safe)
    base_luma = np.mean(base[..., :3].astype(np.float64), -1) / 255
    normal_rg = normal[..., :2].astype(np.float64) / 255
    if normal_rg.shape[:2] != base.shape[:2]:
        normal_rg = np.asarray(Image.fromarray(normal).resize((base.shape[1], base.shape[0]), Image.Resampling.BILINEAR))[..., :2] / 255
    texture_energy = np.hypot(*np.gradient(base_luma))
    texture_energy += 0.4 * sum(np.hypot(*np.gradient(normal_rg[..., i])) for i in range(2))
    energy = integral(texture_energy)
    luminance = integral(base_luma)
    luminance2 = integral(base_luma ** 2)
    candidates = []
    sizes = []
    while side >= min_side:
        sizes.append(side)
        side //= 2
    for size in sizes:
        stride = max(4, size // 8)
        candidates.clear()
        for y in range(0, base.shape[0] - size + 1, stride):
            for x in range(0, base.shape[1] - size + 1, stride):
                if window_sum(occupied, x, y, size) != size * size:
                    continue
                mean = window_sum(luminance, x, y, size) / (size * size)
                variance = max(0.0, window_sum(luminance2, x, y, size) / (size * size) - mean * mean)
                score = window_sum(energy, x, y, size) / (size * size)
                # Excess contrast can indicate decals/seams. This is ranking only, not semantic classification.
                score /= 1 + 5 * math.sqrt(variance)
                candidates.append({"rect": [x, y, x + size, y + size], "sidePixels": size,
                                   "detailScore": score, "baseLuminanceStdDev": math.sqrt(variance),
                                   "uvCoverageFraction": 1.0, "boundaryGuardPixels": 4})
        if candidates:
            break
    if not candidates:
        raise ValueError(f"No {min_side}px-or-larger square fits within confirmed UV coverage plus 4px boundary guard.")
    selected = []
    for candidate in sorted(candidates, key=lambda x: (-x["detailScore"], x["rect"])):
        rect = candidate["rect"]
        if any(not (rect[2] <= s["rect"][0] or rect[0] >= s["rect"][2] or rect[3] <= s["rect"][1] or rect[1] >= s["rect"][3]) for s in selected):
            continue
        selected.append(candidate)
        if len(selected) >= count:
            break
    return selected


def normalized_rect(rect: list[int], width: int, height: int, top_is_v1: bool) -> list[float]:
    x0, y0, x1, y1 = rect
    return [x0 / width, (1 - y1 / height) if top_is_v1 else y0 / height,
            x1 / width, (1 - y0 / height) if top_is_v1 else y1 / height]


def pixel_rect(uv_rect: list[float], width: int, height: int, top_is_v1: bool) -> list[int]:
    u0, v0, u1, v1 = uv_rect
    return [round(u0 * width), round(((1 - v1) if top_is_v1 else v0) * height),
            round(u1 * width), round(((1 - v0) if top_is_v1 else v1) * height)]


def preview_normal(crop: Image.Image) -> Image.Image:
    pixels = np.asarray(crop.convert("RGBA"), np.float64) / 255
    xy = (pixels[..., :2] * 2) - 1
    z = np.sqrt(np.maximum(1 - (xy ** 2).sum(-1), 0))
    rgb = np.dstack([pixels[..., :2], z * 0.5 + 0.5])
    return Image.fromarray(np.rint(rgb * 255).clip(0, 255).astype(np.uint8))


def contact_sheet(crops: dict[str, Image.Image], target: Path) -> None:
    panels = []
    for slot, crop in crops.items():
        label = SLOTS[slot][0]
        panels.append((label + (" RGB / encoded values" if slot != "_BumpMap" else " RG + reconstructed Z"),
                       preview_normal(crop) if slot == "_BumpMap" else crop.convert("RGB")))
        channels = "RGBA" if slot == "_PackedMap" else ("A" if slot == "_BaseMap" else "R" if slot == "_ClearCoatMask" else "RG")
        for channel in channels:
            panels.append((label + "." + channel + " / unchanged 0..255", crop.getchannel(channel).convert("RGB")))
    tile, caption, columns = 256, 34, 4
    rows = math.ceil(len(panels) / columns)
    sheet = Image.new("RGB", (columns * tile, rows * (tile + caption)), (30, 31, 35))
    draw = ImageDraw.Draw(sheet)
    for i, (label, panel) in enumerate(panels):
        x, y = i % columns * tile, i // columns * (tile + caption)
        sheet.paste(panel.resize((tile, tile), Image.Resampling.NEAREST), (x, y + caption))
        draw.text((x + 7, y + 10), label, fill=(235, 235, 235))
    sheet.save(target)


def extract_material(report: dict, report_path: Path, mesh: dict, material: dict, output: Path, args: argparse.Namespace) -> dict:
    project = Path(report["projectRoot"]).resolve()
    evidence = material_associations(mesh, material)
    if len({e["materialSlot"] for e in evidence}) > mesh["subMeshCount"]:
        raise ValueError("Renderer material slots do not correspond to available submeshes.")
    material_path = project / material["materialAssetPath"]
    if sha(material_path).lower() != material["sourceFileSha256"].lower() or asset_guid(material_path) != material["materialGuid"].lower():
        raise ValueError("Material asset content or GUID changed after the Unity report.")
    texture_slots = {s["propertyName"]: s for s in material["textureSlots"] if s.get("textureGuid")}
    for name in REQUIRED:
        if name not in texture_slots:
            raise ValueError(f"Required paired slot not bound: {name}")
    textures, descriptors = {}, {}
    for name in SLOTS:
        if name not in texture_slots:
            continue
        slot = texture_slots[name]
        if not identity_st(slot):
            raise ValueError(f"Nonidentity {name} ST requires a shader-consumer-specific UV adapter; extraction refuses to assume independent ST semantics.")
        source_root = discover_texture_root(project, slot)
        textures[name], descriptors[name] = resolve_texture(project, source_root, slot)
    base = textures["_BaseMap"]
    h, w = base.shape[:2]
    top = descriptors["_BaseMap"]["pngTopIsUvV1"]
    mask = coverage_image(mesh, {e["materialSlot"] for e in evidence}, w, h, top)
    selected = pick_regions(mask, base, textures["_BumpMap"], args.count, args.side, args.min_side)
    material_dir = output / material["materialName"]
    material_dir.mkdir()
    mask.save(material_dir / "uv-coverage.png")
    overlay = Image.fromarray(base[..., :3]).convert("RGB")
    dark = Image.new("RGB", overlay.size, (15, 15, 18))
    overlay = Image.composite(overlay, dark, mask)
    draw = ImageDraw.Draw(overlay)
    samples = []
    for i, selection in enumerate(selected, 1):
        sample_dir = material_dir / f"sample-{i:02d}"
        sample_dir.mkdir()
        uv_rect = normalized_rect(selection["rect"], w, h, top)
        record = {
            "schema": "hozmd-private-reference-crop-v1", "status": "verified-reference-not-tileable",
            "sampleId": material["materialName"] + f"_sample{i:02d}", "character": mesh["character"],
            "materialName": material["materialName"], "materialGuid": material["materialGuid"],
            "materialAssetPath": material["materialAssetPath"], "materialAssetSha256": material["sourceFileSha256"],
            "meshAssetPath": mesh["meshAssetPath"], "meshGuid": mesh["meshGuid"], "meshLocalFileId": mesh["meshLocalFileId"],
            "rendererAssociation": evidence, "materialKeywords": material["shaderKeywords"],
            "materialParameters": material["silkAndCoatParameters"], "materialColors": material["silkAndCoatColors"],
            "bindingReport": str(report_path), "bindingReportSha256": sha(report_path),
            "uvRect": uv_rect, "uvOrigin": "Unity bottom-left UV0, before ST", "selection": selection,
            "selectionLimit": "UV interior and detail-ranked only. Single-sided quantized UV edges are excluded. Coincident/overlapping islands, semantic cloth type, decals, seams within an island, and weave periodicity still require visual review; selection is not a fabric classifier.",
            "uvOverlapStatus": "Not proven absent: the report contains UV0 but no independent island-to-surface correspondence. A crop of texture space remains unambiguous even where geometry reuses it.",
            "privateOnly": True, "mayRedistribute": False, "tileable": False,
            "licenseScope": "Original game asset reference crop for local analysis; not covered by HoShader source license.",
            "processingSteps": ["Verify exact native Texture2D serialized bytes and source manifest identity", "Independently decode original mip0 and verify decoded PNG semantic channels", "Rasterize confirmed material submesh UVs", "Select fully covered square with 4px guard", "Crop the same normalized UV rectangle from every slot without resampling or color transformation"],
            "maps": {}, "tool": {"name": "extract_reference_crops.py", "version": VERSION, "scriptSha256": sha(Path(__file__)), "pillow": PIL.__version__, "numpy": np.__version__},
        }
        crops = {}
        for name, pixels in textures.items():
            desc = descriptors[name]
            rect = pixel_rect(uv_rect, desc["width"], desc["height"], desc["pngTopIsUvV1"])
            if rect[0] < 0 or rect[1] < 0 or rect[2] > desc["width"] or rect[3] > desc["height"]:
                raise ValueError("Mapped crop leaves texture bounds.")
            image = Image.fromarray(pixels).crop(rect)
            crops[name] = image
            filename = SLOTS[name][0] + "_raw.png"
            image.save(sample_dir / filename)
            channels = SLOTS[name][1]
            record["maps"][name] = {**desc, "pixelRect": rect, "pixelRectConvention": "left,top,right-exclusive,bottom-exclusive",
                                    "output": filename, "outputSha256": sha(sample_dir / filename), "channels": channels,
                                    "quantizedUvRect": normalized_rect(rect, desc["width"], desc["height"], desc["pngTopIsUvV1"])}
            if name == "_PackedMap":
                for c in "RGBA":
                    image.getchannel(c).save(sample_dir / ("Packed_" + c + ".png"))
        contact_sheet(crops, sample_dir / "channel-contact-sheet.png")
        record["contactSheet"] = {"path": "channel-contact-sheet.png", "viewOnly": True, "note": "Nearest-scaled raw channel values; Normal RGB preview reconstructs Z. No min/max contrast normalization."}
        write_json(sample_dir / "sample.json", record)
        draw.rectangle(selection["rect"], outline=(255, 75, 30), width=5)
        draw.text((selection["rect"][0] + 8, selection["rect"][1] + 8), str(i), fill=(255, 255, 255))
        samples.append({"sampleId": record["sampleId"], "metadata": str((sample_dir / "sample.json").relative_to(output)), "uvRect": uv_rect})
    overlay.thumbnail((1024, 1024))
    overlay.save(material_dir / "uv-crop-locations.png")
    return {"material": material["materialName"], "mesh": mesh["meshName"], "status": "PASS", "samples": samples}


def self_test() -> None:
    # Coverage and UV origin/range conversions must round-trip without source data.
    for flipped in (False, True):
        r = [16, 32, 80, 96]
        assert pixel_rect(normalized_rect(r, 128, 128, flipped), 128, 128, flipped) == r
    fields = np.arange(100).reshape(10, 10)
    sat = integral(fields)
    assert window_sum(sat, 2, 3, 4) == fields[3:7, 2:6].sum()
    mesh = {"meshName": "test", "meshGuid": "a", "meshLocalFileId": 1, "uv0Status": "complete", "vertexCount": 4,
            "uv0": [0, 0, 1, 0, 1, 1, 0, 1], "subMeshes": [{"subMeshIndex": 0, "indexStatus": "complete", "topology": "Triangles", "triangleIndices": [0, 1, 2, 0, 2, 3]}]}
    mask = coverage_image(mesh, {0}, 128, 128, True)
    assert np.asarray(mask)[4:-4, 4:-4].min() == 255
    assert material_association_must_fail(mesh)
    print(json.dumps({"selfTest": "PASS", "checks": ["UV/pixel origin roundtrip", "integral sums", "confirmed submesh UV raster", "unknown association fails closed"]}))


def material_association_must_fail(mesh: dict) -> bool:
    try:
        material_associations(mesh, {"materialName": "unknown"})
    except ValueError:
        return True
    return False


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bindings", type=Path, help="source-uv-bindings.json exported by Unity")
    parser.add_argument("--output", type=Path, help="new private directory below HoShader/Tests~/HoZmdTextureResearch/ReferenceCrops or LocalReports; defaults to a timestamped ReferenceCrops directory")
    parser.add_argument("--material", action="append", dest="materials", help="exact confirmed material name; repeatable")
    parser.add_argument("--count", type=int, default=2, help="maximum non-overlapping crops per material")
    parser.add_argument("--side", type=int, default=256, help="preferred crop edge in Base pixels")
    parser.add_argument("--min-side", type=int, default=64, help="smallest permitted crop edge in Base pixels")
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()
    if args.self_test:
        self_test()
        return 0
    if not args.bindings:
        parser.error("--bindings is required (unless --self-test)")
    if args.count < 1 or args.count > 8 or args.min_side < 16 or args.side < args.min_side:
        parser.error("count must be 1..8 and side >= min-side >=16")
    report_path = args.bindings.resolve()
    report = load_json(report_path)
    if report.get("schema") != "hozmd-reference-uv-export-v1":
        raise ValueError("Unsupported Unity binding report schema.")
    requested_output = args.output or PRIVATE_ROOT / "ReferenceCrops" / ("reference-crops-" + datetime.now().strftime("%Y%m%d-%H%M%S"))
    output = output_directory(requested_output)
    wanted = set(args.materials or DEFAULT_MATERIALS)
    records, handled = [], set()
    for mesh in report.get("meshes") or []:
        for material in mesh.get("materials") or []:
            name = material.get("materialName")
            if name not in wanted or name in handled:
                continue
            try:
                result = extract_material(report, report_path, mesh, material, output, args)
                handled.add(name)
                records.append(result)
            except (ValueError, OSError, KeyError) as error:
                records.append({"material": name, "mesh": mesh.get("meshName"), "status": "FAILED", "reason": str(error)})
    missing = sorted(wanted - handled)
    summary = {"schema": "hozmd-private-reference-extraction-v1", "createdAt": datetime.now().astimezone().isoformat(),
               "status": "PASS" if not missing else "PARTIAL", "bindingReport": str(report_path), "bindingReportSha256": sha(report_path),
               "output": str(output), "privateOnly": True, "mayRedistribute": False,
               "requestedMaterials": sorted(wanted), "unextractedMaterials": missing, "results": records,
               "scope": "Verified local reference crops, not tileable derivatives, semantic fabric classification, or game-render parity."}
    write_json(output / "extraction-report.json", summary)
    print(json.dumps(summary, ensure_ascii=False, indent=2))
    return 0 if not missing else 1


if __name__ == "__main__":
    raise SystemExit(main())
