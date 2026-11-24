#!/usr/bin/env python3
"""Read-only local surface survey; private outputs stay outside the UPM package.

Uses exact prefab renderer/material/texture GUIDs, an offline uncompressed Unity
Mesh UV0 decoder, and the existing independently checked Texture2D decoder.
No source Unity session, RenderDoc state, or source asset is modified. Crops are
atlas references, never advertised as seamless or redistributed assets.
"""
from __future__ import annotations

import argparse
import json
import re
from pathlib import Path

import numpy as np
import yaml
from PIL import Image, ImageDraw

import extract_reference_crops as ext
import analyze_reference_crops as analysis

PACKAGE = Path(__file__).resolve().parent.parent
PROJECT = PACKAGE.parent / "Tests~" / "ZMD_viewer" / "UnityProject"
LOCAL = PROJECT / "Assets" / "EndfieldLocal"
OUT_ROOT = PACKAGE.parent / "Tests~" / "HoZmdTextureResearch" / "LocalReports" / "SurfaceStudies-20261124"
FORMAT_BYTES = {0: 4, 1: 2, 2: 1, 3: 1, 4: 2, 5: 2, 6: 1, 7: 1, 8: 2, 9: 2, 10: 4, 11: 4}


def docs(path: Path):
    source = path.read_text(encoding="utf-8-sig")
    for match in re.finditer(r"^--- !u!(\d+) &(-?\d+)[^\n]*\n([\s\S]*?)(?=^--- !u!|\Z)", source, re.M):
        yield int(match[1]), int(match[2]), yaml.load(match[3], Loader=yaml.CBaseLoader)


def guid_index():
    result = {}
    for meta in (PROJECT / "Assets").rglob("*.meta"):
        found = re.search(r"^guid: ([0-9a-f]{32})$", meta.read_text(encoding="utf-8-sig"), re.M)
        if found:
            if found[1] in result:
                raise ValueError("Duplicate Unity GUID prevents unambiguous source binding: " + found[1])
            result[found[1]] = meta.with_suffix("")
    return result


def rel(path):
    return path.relative_to(PROJECT).as_posix()


def mesh_uv(path):
    cls, file_id, root = next(docs(path))
    if cls != 43:
        raise ValueError("Only exact native Mesh assets are supported")
    m = root["Mesh"]
    if int(m["m_MeshCompression"]) != 0 or int(m["m_CompressedMesh"]["m_UV"]["m_NumItems"]) != 0:
        raise ValueError("Compressed Mesh UVs require another decoder")
    v = m["m_VertexData"]
    count = int(v["m_VertexCount"])
    channels = [{k: int(x) for k, x in c.items()} for c in v["m_Channels"]]
    strides = {}
    for c in channels:
        if c["dimension"]:
            if c["format"] not in FORMAT_BYTES:
                raise ValueError("Unsupported vertex format")
            strides[c["stream"]] = max(strides.get(c["stream"], 0), c["offset"] + FORMAT_BYTES[c["format"]] * c["dimension"])
    starts, current, end = {}, 0, 0
    for stream, stride in sorted(strides.items()):
        starts[stream] = current
        end = current + count * stride
        current = (end + 15) & ~15
    raw = bytes.fromhex(v["_typelessdata"])
    if len(raw) != int(v["m_DataSize"]) or len(raw) not in (end, current):
        raise ValueError("Unexpected stream layout/length")
    c = channels[4]
    if c["format"] != 0 or c["dimension"] != 2:
        raise ValueError("This survey supports authored float32x2 UV0 only")
    uv = np.ndarray((count, 2), dtype="<f4", buffer=raw, offset=starts[c["stream"]] + c["offset"], strides=(strides[c["stream"]], 4)).copy()
    index_size = 2 if int(m["m_IndexFormat"]) == 0 else 4
    indices = np.frombuffer(bytes.fromhex(m["m_IndexBuffer"]), dtype="<u2" if index_size == 2 else "<u4")
    subs = []
    for i, sub in enumerate(m["m_SubMeshes"]):
        if int(sub["topology"]) != 0:
            raise ValueError("Only triangle submeshes are supported")
        first, number = int(sub["firstByte"]) // index_size, int(sub["indexCount"])
        tri = indices[first:first + number].astype(np.int64) + int(sub["baseVertex"])
        if len(tri) != number or len(tri) % 3 or tri.max(initial=0) >= count:
            raise ValueError("Invalid index buffer")
        subs.append({"subMeshIndex": i, "indexStatus": "complete", "topology": "Triangles", "triangleIndices": tri.tolist()})
    return {"meshName": m["m_Name"], "meshAssetPath": rel(path), "meshGuid": ext.asset_guid(path), "meshLocalFileId": file_id,
            "sourceFileSha256": ext.sha(path), "vertexCount": count, "subMeshCount": len(subs), "uv0Status": "complete", "uv0": uv.reshape(-1).tolist(), "subMeshes": subs,
            "readPolicy": "Offline current native Mesh YAML float32 UV0 and authored index buffer; no Unity session"}


def validate_decoder():
    report = PACKAGE.parent / "Tests~" / "HoZmdTextureResearch" / "LocalReports" / "SourceUvs-Supplement-20261124" / "source-uv-bindings.json"
    r = ext.load_json(report)
    results = []
    for known in r["meshes"]:
        current = mesh_uv(PROJECT / known["meshAssetPath"])
        err = float(np.max(np.abs(np.asarray(current["uv0"]) - np.asarray(known["uv0"]))))
        # Unity's JsonUtility serializes float32 with a short decimal representation.
        if err > 6e-8 or any(a["triangleIndices"] != b["triangleIndices"] for a, b in zip(current["subMeshes"], known["subMeshes"])):
            raise ValueError("Offline Mesh decoder differs from prior Unity export")
        results.append({"mesh": current["meshAssetPath"], "maxUvAbsoluteDifference": err, "indicesEqual": True})
    return {"referenceReport": str(report), "referenceReportSha256": ext.sha(report), "status": "PASS", "checks": results}


def material(path, index):
    _, _, root = next(docs(path))
    m = root["Material"]
    props = m["m_SavedProperties"]
    floats = {k: float(v) for entry in props["m_Floats"] for k, v in entry.items()}
    colors = {k: {c: float(x) for c, x in v.items()} for entry in props["m_Colors"] for k, v in entry.items()}
    slots = []
    for entry in props["m_TexEnvs"]:
        name, value = next(iter(entry.items()))
        guid = value["m_Texture"].get("guid")
        if not guid:
            continue
        texture = index[guid]
        # Read header without YAML-loading the full Texture2D payload.
        if texture.suffix == ".asset":
            header = texture.read_text(encoding="utf-8-sig")[:1600]
            def field(n):
                return re.search(r"^\s+" + n + r":\s*(.+)$", header, re.M)[1]
            texture_name, width, height, srgb = field("m_Name"), int(field("m_Width")), int(field("m_Height")), int(field("m_ColorSpace")) == 1
        else:
            with Image.open(texture) as im:
                width, height = im.size
            texture_name = texture.stem
            meta = texture.with_name(texture.name + ".meta").read_text(encoding="utf-8-sig")
            srgb = bool(int(re.search(r"^\s+sRGBTexture:\s*(\d+)", meta, re.M)[1]))
        slots.append({"propertyName": name, "textureGuid": guid, "textureName": texture_name, "textureAssetPath": rel(texture),
                      "width": width, "height": height, "srgb": srgb,
                      "scaleX": float(value["m_Scale"]["x"]), "scaleY": float(value["m_Scale"]["y"]),
                      "offsetX": float(value["m_Offset"]["x"]), "offsetY": float(value["m_Offset"]["y"])})
    return {"materialName": m["m_Name"], "materialGuid": ext.asset_guid(path), "materialAssetPath": rel(path), "sourceFileSha256": ext.sha(path),
            "shaderGuid": m["m_Shader"].get("guid"), "shaderKeywords": m["m_ValidKeywords"], "floats": floats, "colors": colors, "textureSlots": slots,
            "silkAndCoatParameters": [{"propertyName": k, "value": v} for k, v in floats.items() if "Silk" in k or "Coat" in k],
            "silkAndCoatColors": [{"propertyName": k, "value": v} for k, v in colors.items() if "Silk" in k or "Coat" in k]}


def bindings(prefab, index):
    records = list(docs(prefab))
    gameobjects = {fid: d["GameObject"]["m_Name"] for cls, fid, d in records if cls == 1}
    result = []
    for cls, fid, data in records:
        if cls != 137:
            continue
        r = data["SkinnedMeshRenderer"]
        mesh = r.get("m_Mesh", {})
        if mesh.get("guid") not in index:
            continue
        mats = []
        for slot, reference in enumerate(r["m_Materials"]):
            if reference.get("guid") not in index:
                continue
            m = material(index[reference["guid"]], index)
            mats.append({"slot": slot, "materialGuid": m["materialGuid"], "materialAssetPath": m["materialAssetPath"], "material": m})
        result.append({"prefabPath": rel(prefab), "prefabSha256": ext.sha(prefab), "rendererLocalFileId": fid,
                       "hierarchyPath": gameobjects[int(r["m_GameObject"]["fileID"])], "hierarchyPathScope": "Exact renderer GameObject name; no inferred body-part classification",
                       "meshGuid": mesh["guid"], "meshLocalFileId": int(mesh["fileID"]), "meshPath": index[mesh["guid"]], "materialSlots": mats})
    return result


def stats(pixels):
    return {c: {"minByte": int(pixels[..., i].min()), "maxByte": int(pixels[..., i].max()), **analysis.field_metrics(pixels[..., i].astype(np.float64) / 255)} for i, c in enumerate("RGBA")}


def verify_outputs(output, results):
    cache, snapshots = {}, {}
    for result in results:
        if result["status"] != "PASS":
            continue
        evidence_path = Path(result["evidence"])
        evidence = ext.load_json(evidence_path)
        for path, expected in [(PROJECT / evidence["renderer"]["prefabPath"], evidence["renderer"]["prefabSha256"]),
                               (PROJECT / evidence["material"]["materialAssetPath"], evidence["material"]["sourceFileSha256"]),
                               (PROJECT / evidence["mesh"]["meshAssetPath"], evidence["mesh"]["sourceFileSha256"])]:
            analysis.verify_hash(path, expected, cache)
        for sample in sorted(evidence_path.parent.glob("sample-*/sample.json")):
            snapshots[sample] = ext.sha(sample)
            for record in ext.load_json(sample)["maps"].values():
                crop = sample.parent / record["output"]
                snapshots[crop] = analysis.verify_hash(crop, record["outputSha256"], cache)
                for key, expected in (("boundAsset", "boundAssetSha256"), ("sourcePayload", "sourcePayloadSha256"), ("sourcePng", "sourcePngSha256"), ("manifest", "manifestSha256")):
                    analysis.verify_hash(Path(record[key]), record[expected], cache)
                with Image.open(crop) as c, Image.open(record["sourcePng"]) as p:
                    if not np.array_equal(np.asarray(c.convert("RGBA")), np.asarray(p.convert("RGBA").crop(record["pixelRect"]))):
                        raise ValueError("Saved crop differs from exact unchanged source PNG rectangle")
    for path, digest in {**cache, **snapshots}.items():
        if ext.sha(path) != digest:
            raise ValueError("Input changed during source survey: " + str(path))
    return {"status": "PASS", "sourceFilesRehashed": len(cache), "cropAndMetadataSnapshots": len(snapshots), "sourceRectanglePixelEquality": True, "sourceInputFilesUnchanged": True}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--material", action="append", default=[])
    parser.add_argument("--output", type=Path, default=OUT_ROOT / "source-survey")
    parser.add_argument("--side", type=int, default=128)
    parser.add_argument("--count", type=int, default=3)
    args = parser.parse_args()
    output = args.output.resolve()
    if not ext.inside(output, OUT_ROOT.resolve()) or output == OUT_ROOT.resolve() or output.exists():
        raise ValueError("Use a new private output directory under SurfaceStudies-20261124")
    output.mkdir(parents=True)
    index = guid_index()
    validation = validate_decoder()
    all_bindings, skipped = [], []
    for prefab in sorted(LOCAL.glob("*/*.prefab")):
        try:
            all_bindings.extend(bindings(prefab, index))
        except (KeyError, ValueError, StopIteration) as error:
            skipped.append({"prefab": rel(prefab), "reason": str(error)})
            print("SKIP", rel(prefab), str(error))
    inventory = [{k: v for k, v in r.items() if k != "meshPath"} for r in all_bindings]
    ext.write_json(output / "material-inventory.json", {"status": "read-only-local-bindings", "renderers": inventory, "skippedPrefabs": skipped, "decoderValidation": validation})
    wanted = set(args.material)
    handled, attempted, results = set(), set(), []
    for renderer in all_bindings:
        for binding in renderer["materialSlots"]:
            mat = binding["material"]
            if mat["materialName"] not in wanted or mat["materialName"] in attempted:
                continue
            attempted.add(mat["materialName"])
            path = output / mat["materialName"]
            path.mkdir()
            try:
                mesh = mesh_uv(renderer["meshPath"])
                if mesh["meshLocalFileId"] != renderer["meshLocalFileId"]:
                    raise ValueError("Mesh file ID mismatch")
                slots = {s["propertyName"]: s for s in mat["textureSlots"]}
                pixels, provenance = {}, {}
                for name in ext.SLOTS:
                    if name in slots:
                        if not ext.identity_st(slots[name]):
                            raise ValueError("Nonidentity ST needs explicit consumer adapter")
                        pixels[name], provenance[name] = ext.resolve_texture(PROJECT, ext.discover_texture_root(PROJECT, slots[name]), slots[name])
                if any(n not in pixels for n in ("_BaseMap", "_BumpMap")):
                    raise ValueError("No complete D/N binding")
                if "_PackedMap" not in pixels and mat["floats"].get("_UsePackedMap", 0) != 0:
                    raise ValueError("Packed map enabled without verified bound data")
                base = pixels["_BaseMap"]
                top = provenance["_BaseMap"]["pngTopIsUvV1"]
                mask = ext.coverage_image(mesh, {binding["slot"]}, base.shape[1], base.shape[0], top)
                selected = ext.pick_regions(mask, base, pixels["_BumpMap"], args.count, args.side, 32)
                overview = Image.fromarray(base[..., :3])
                draw = ImageDraw.Draw(overview)
                samples = []
                for i, selection in enumerate(selected, 1):
                    uvrect = ext.normalized_rect(selection["rect"], base.shape[1], base.shape[0], top)
                    sample = path / f"sample-{i:02d}"
                    sample.mkdir()
                    crops, maps = {}, {}
                    for name, image in pixels.items():
                        desc = provenance[name]
                        rect = ext.pixel_rect(uvrect, desc["width"], desc["height"], desc["pngTopIsUvV1"])
                        crop = Image.fromarray(image).crop(rect)
                        crops[name] = crop
                        filename = ext.SLOTS[name][0] + "_raw.png"
                        crop.save(sample / filename)
                        maps[name] = {**desc, "pixelRect": rect, "output": filename, "outputSha256": ext.sha(sample / filename), "stats": stats(np.asarray(crop))}
                    ext.contact_sheet(crops, sample / "channel-contact-sheet.png")
                    record = {"sampleId": f"{mat['materialName']}_sample{i:02d}", "uvRect": uvrect, "selection": selection, "maps": maps, "privateOnly": True,
                              "tileable": False, "mayRedistribute": False, "scope": "Exact local atlas UV crop; no physical fabric classification, final game appearance, or geometry-body-part assignment"}
                    ext.write_json(sample / "sample.json", record)
                    samples.append(record)
                    draw.rectangle(selection["rect"], outline=(255, 75, 30), width=5)
                    draw.text((selection["rect"][0]+8, selection["rect"][1]+8), str(i), fill="white")
                overview.thumbnail((768, 768))
                overview.save(path / "uv-crop-locations.png")
                mask.thumbnail((768, 768))
                mask.save(path / "uv-coverage.png")
                result = {"status": "PASS", "material": mat, "renderer": {k: v for k, v in renderer.items() if k not in ("meshPath", "materialSlots")},
                          "slot": binding["slot"], "mesh": mesh, "samples": samples}
                ext.write_json(path / "source-evidence.json", result)
                results.append({"material": mat["materialName"], "status": "PASS", "evidence": str(path / "source-evidence.json"), "samples": len(samples)})
                handled.add(mat["materialName"])
                print("PASS", mat["materialName"], len(samples))
            except (KeyError, ValueError, OSError) as error:
                results.append({"material": mat["materialName"], "status": "FAILED", "reason": str(error)})
                print("FAILED", mat["materialName"], str(error))
    report = {"schema": "hozmd-private-surface-source-survey-v1", "scriptSha256": ext.sha(Path(__file__)), "privateOnly": True, "decoderValidation": validation, "finalVerification": verify_outputs(output, results),
              "results": results, "missing": sorted(wanted-handled), "status": "PASS" if not wanted-handled else "PARTIAL"}
    ext.write_json(output / "survey-report.json", report)
    print(json.dumps({"output": str(output), "status": report["status"], "missing": report["missing"]}))


if __name__ == "__main__":
    main()
