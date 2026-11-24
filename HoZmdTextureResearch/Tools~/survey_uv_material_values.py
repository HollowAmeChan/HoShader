#!/usr/bin/env python3
"""Survey exact bound mip0 P bytes inside confirmed material UVs, read-only.

Private artifacts are written only to a new LocalReports/MaterialValues-20261124
subdirectory. P RGBA means encoded metallic, reflectivity, shadow/AO, smoothness
for this consumer. These decoded source bytes are neither physical measurements
nor a semantic cloth classifier. Shared texture texels are unioned, not repeated,
in the separately reported unique-texture aggregate.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import extract_reference_crops as ext
import survey_surface_sources as survey
import confirm_scene_mesh_binding as scene

REPORTS = ext.PRIVATE_ROOT / "LocalReports"
OUTPUT_ROOT = REPORTS / "MaterialValues-20261124"
FROZEN = REPORTS / "SurfaceStudies-20261124" / "source-survey-final"
MEANINGS = dict(zip("RGBA", ("metallic encoding", "reflectivity encoding", "shadow/AO encoding", "smoothness encoding")))
SNAPSHOTS: dict[Path, str] = {}


def capture(path, expected=None):
    path = Path(path).resolve()
    value = ext.sha(path)
    if expected and value.lower() != expected.lower():
        raise ValueError("Frozen input hash changed: " + str(path))
    if path in SNAPSHOTS and SNAPSHOTS[path] != value:
        raise ValueError("Input changed during survey: " + str(path))
    SNAPSHOTS[path] = value
    return value


def field(values):
    a = np.asarray(values)
    if not a.size:
        return {"count": 0}
    q = np.percentile(a, (10, 50, 90)).tolist()
    return {"count": int(a.size), "minByte": int(a.min()), "p10Byte": q[0], "p50Byte": q[1], "p90Byte": q[2],
            "maxByte": int(a.max()), "p10": q[0] / 255, "p50": q[1] / 255, "p90": q[2] / 255,
            "fractionZeroByte": float(np.mean(a == 0)), "fraction255Byte": float(np.mean(a == 255))}


def metrics(values):
    a = np.asarray(values).reshape(-1, 4)
    if not a.size:
        raise ValueError("Empty UV interior")
    low = a[:, 0] <= 2  # Exact byte criterion for R/255 <= .01.
    high = a[:, 0] >= 230  # Exact byte criterion for R/255 >= .9.
    return {"texelCount": len(a), "channels": {c: field(a[:, i]) for i, c in enumerate("RGBA")},
            "roughnessOneMinusA": field(255 - a[:, 3]),
            "metallicGroups": {"lowRThreshold": "R/255 <= .01 (bytes 0..2)", "highRThreshold": "R/255 >= .9 (bytes 230..255)",
                "lowRFraction": float(low.mean()), "highRFraction": float(high.mean()),
                "middleRFraction": float((~low & ~high).mean()), "nonzeroRFraction": float((a[:, 0] > 0).mean()),
                "lowR_Smoothness": field(a[low, 3]), "highR_Smoothness": field(a[high, 3]),
                "lowR_Roughness": field(255 - a[low, 3]), "highR_Roughness": field(255 - a[high, 3])},
            "smoothnessBands": {"A<=.2": float((a[:, 3] <= 51).mean()), "A>.2_and_<.7": float(((a[:, 3] > 51) & (a[:, 3] < 179)).mean()),
                "A>=.7": float((a[:, 3] >= 179).mean())}}


def compare_mesh(current, frozen):
    error = float(np.max(np.abs(np.asarray(current["uv0"]) - np.asarray(frozen["uv0"]))))
    if error > 6e-8 or len(current["subMeshes"]) != len(frozen["subMeshes"]) or any(
            a["triangleIndices"] != b["triangleIndices"] for a, b in zip(current["subMeshes"], frozen["subMeshes"])):
        raise ValueError("Current native Mesh UVs/indices differ from frozen evidence")
    return {"maxUvAbsoluteDifference": error, "indicesEqual": True}


def verify_binding(association, mesh, mat):
    checked = []
    for a in association:
        if a.get("scenePath"):
            path = survey.PROJECT / a["scenePath"]
            capture(path)
            found = scene.find_scene_bindings(scene.documents(path.read_text(encoding="utf-8-sig")),
                (mesh["meshGuid"], mesh["meshLocalFileId"]), (mat["materialGuid"], 2100000), a["scenePath"], mesh, mat)
            if not any(s["slot"] == a["materialSlot"] for x in found for s in x["materialSlots"]):
                raise ValueError("Current scene does not confirm frozen renderer binding")
        else:
            path = survey.PROJECT / a["prefabPath"]
            capture(path, a.get("prefabSha256"))
            found = False
            for cls, fid, root in survey.docs(path):
                if cls != 137:
                    continue
                if a.get("rendererLocalFileId") is not None and int(a["rendererLocalFileId"]) != fid:
                    continue
                r = root["SkinnedMeshRenderer"]
                s = a["materialSlot"]
                if r.get("m_Mesh", {}).get("guid") == mesh["meshGuid"] and int(r["m_Mesh"]["fileID"]) == mesh["meshLocalFileId"] and len(r["m_Materials"]) > s and r["m_Materials"][s].get("guid") == mat["materialGuid"]:
                    found = True
                    break
            if not found:
                raise ValueError("Current prefab does not confirm frozen renderer binding")
        checked.append(a)
    return checked


def coverage_bindings(source, inventory, index):
    """Include every matching material GUID in the frozen renderer inventory."""
    mat = source["material"]
    result = {}
    for renderer in inventory["renderers"]:
        for slot in renderer["materialSlots"]:
            if slot["materialGuid"] != mat["materialGuid"]:
                continue
            if slot["material"]["sourceFileSha256"] != mat["sourceFileSha256"]:
                raise ValueError("Inventory material data differs from frozen crop evidence")
            mesh = survey.mesh_uv(index[renderer["meshGuid"]])
            if mesh["meshGuid"] != renderer["meshGuid"] or mesh["meshLocalFileId"] != int(renderer["meshLocalFileId"]):
                raise ValueError("Inventory mesh native identity differs")
            for path in (index[renderer["meshGuid"]], index[renderer["meshGuid"]].with_name(index[renderer["meshGuid"]].name + ".meta")):
                capture(path)
            association = {k: v for k, v in renderer.items() if k != "materialSlots"}
            association["materialSlot"] = slot["slot"]
            verify_binding([association], mesh, mat)
            key = (mesh["meshGuid"], slot["slot"])
            if key in result:
                result[key]["association"].append(association)
            else:
                result[key] = {"mesh": mesh, "slots": {slot["slot"]}, "association": [association]}
    if not result:
        # Endministrator uses a scene override, outside this prefab inventory.
        result[(source["mesh"]["meshGuid"], tuple(sorted(source["slots"])))] = {
            "mesh": source["mesh"], "slots": source["slots"], "association": source["association"]}
    return list(result.values())


def records(index):
    for path in sorted(FROZEN.glob("*/source-evidence.json")):
        capture(path)
        d = ext.load_json(path)
        mat = d["material"]
        mesh = survey.mesh_uv(survey.PROJECT / d["mesh"]["meshAssetPath"])
        capture(survey.PROJECT / mat["materialAssetPath"], mat["sourceFileSha256"])
        capture(survey.PROJECT / mesh["meshAssetPath"], d["mesh"]["sourceFileSha256"])
        match = compare_mesh(mesh, d["mesh"])
        association = [{**d["renderer"], "materialSlot": d["slot"]}]
        yield {"material": mat, "mesh": mesh, "slots": {d["slot"]}, "association": verify_binding(association, mesh, mat),
               "frozenEvidence": str(path), "decoderComparison": match, "frozenMaps": d["samples"][0]["maps"]}
    for crop_root, name in (("reference-crops-20261124-final", "M_actor_seraph_cloth_03"),
                            ("reference-crops-20261124-final", "M_actor_yvonne_cloth_03"),
                            ("endministrator-cloth01-20261124", "M_actor_endminf_cloth_01_ZMD")):
        path = ext.PRIVATE_ROOT / "ReferenceCrops" / crop_root / name / "sample-01" / "sample.json"
        capture(path)
        s = ext.load_json(path)
        report_path = Path(s["bindingReport"])
        capture(report_path, s["bindingReportSha256"])
        report = ext.load_json(report_path)
        frozen_mesh = next(x for x in report["meshes"] if x["meshGuid"] == s["meshGuid"])
        mesh = survey.mesh_uv(survey.PROJECT / s["meshAssetPath"])
        capture(survey.PROJECT / s["meshAssetPath"])
        match = compare_mesh(mesh, frozen_mesh)
        capture(survey.PROJECT / s["materialAssetPath"], s["materialAssetSha256"])
        mat = survey.material(survey.PROJECT / s["materialAssetPath"], index)
        yield {"material": mat, "mesh": mesh, "slots": {x["materialSlot"] for x in s["rendererAssociation"]},
               "association": verify_binding(s["rendererAssociation"], mesh, mat), "frozenEvidence": str(path),
               "decoderComparison": match, "frozenMaps": s["maps"]}


def windows(mask, pixels):
    """Return completely guarded ROI candidates; selection never changes bytes."""
    candidates = []
    h, w = mask.shape
    for size in (64, 32):
        low = mask & (pixels[..., 0] <= 2)
        high = mask & (pixels[..., 0] >= 230)
        sats = [ext.integral(x) for x in (mask, low, high, pixels[..., 3])]
        for y in range(0, h - size + 1, 8):
            for x in range(0, w - size + 1, 8):
                if ext.window_sum(sats[0], x, y, size) != size * size:
                    continue
                low_count, high_count = (ext.window_sum(s, x, y, size) for s in sats[1:3])
                if low_count != size * size and high_count != size * size:
                    continue
                candidates.append({"rect": [x, y, x + size, y + size], "size": size,
                                   "group": "lowR" if low_count == size * size else "highR",
                                   "meanA": ext.window_sum(sats[3], x, y, size) / (size * size) / 255})
        if any(c["group"] == "lowR" for c in candidates) and any(c["group"] == "highR" for c in candidates):
            break
    result = {}
    for group in ("lowR", "highR"):
        available = [c for c in candidates if c["group"] == group]
        if available:
            # Prefer a 64-pixel square if one exists for this metallic group.
            preferred_size = max(c["size"] for c in available)
            available = [c for c in available if c["size"] == preferred_size]
            result[group + "_minA"] = min(available, key=lambda x: x["meanA"])
            result[group + "_maxA"] = max(available, key=lambda x: x["meanA"])
    return result


def save_roi(output, key, source, candidate, p):
    target = output / "examples" / key
    target.mkdir(parents=True)
    rect = candidate["rect"]
    desc = source["packedProvenance"]
    uvrect = ext.normalized_rect(rect, desc["width"], desc["height"], desc["pngTopIsUvV1"])
    crops = {}
    maps = {}
    for name in ("_BaseMap", "_BumpMap", "_PackedMap"):
        slot = next((x for x in source["material"]["textureSlots"] if x["propertyName"] == name), None)
        if slot is None:
            continue
        if not ext.identity_st(slot):
            raise ValueError("Nonidentity ROI slot ST")
        if name == "_PackedMap":
            a, provenance = p, desc
        else:
            a, provenance = ext.resolve_texture(survey.PROJECT, ext.discover_texture_root(survey.PROJECT, slot), slot)
        for file_key, hash_key in (("boundAsset", "boundAssetSha256"), ("sourcePayload", "sourcePayloadSha256"), ("sourcePng", "sourcePngSha256"), ("manifest", "manifestSha256")):
            capture(provenance[file_key], provenance[hash_key])
        mapped = ext.pixel_rect(uvrect, provenance["width"], provenance["height"], provenance["pngTopIsUvV1"])
        crop = Image.fromarray(a).crop(mapped)
        crops[name] = crop
        filename = ext.SLOTS[name][0] + "_raw.png"
        crop.save(target / filename)
        maps[name] = {**provenance, "pixelRect": mapped, "output": filename, "outputSha256": ext.sha(target / filename)}
        if name == "_PackedMap":
            for c in "RGBA":
                crop.getchannel(c).save(target / ("Packed_" + c + ".png"))
    ext.contact_sheet(crops, target / "channel-contact-sheet.png")
    x0, y0, x1, y1 = rect
    stats = metrics(p[y0:y1, x0:x1])
    value = {"materialName": source["material"]["materialName"], "selection": candidate, "uvRect": uvrect,
             "pixelRectConvention": "left,top,right-exclusive,bottom-exclusive", "maps": maps, "stats": stats,
             "allPackedRoiTexelsInsideGuardedMaterialUvMask": True, "coverageBindings": source["coverageBindingSummary"], "privateOnly": True, "mayRedistribute": False,
             "selectionScope": "Selected by raw P smoothness and metallic values, then inspect Base RGB; no semantic cloth/leather or geometry body-part claim. Raw crops have no contrast normalization."}
    ext.write_json(target / "roi.json", value)
    return {"example": key, "metadata": str(target / "roi.json"), "material": value["materialName"], "rect": rect, "stats": stats}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT_ROOT / "uv-survey")
    args = parser.parse_args()
    output = args.output.resolve()
    if not ext.inside(output, OUTPUT_ROOT.resolve()) or output == OUTPUT_ROOT.resolve() or output.exists():
        raise ValueError("Use a new output directory within MaterialValues-20261124")
    output.mkdir(parents=True)
    capture(Path(__file__))
    validation = survey.validate_decoder()
    capture(validation["referenceReport"], validation["referenceReportSha256"])
    inventory_path = FROZEN / "material-inventory.json"
    capture(inventory_path)
    inventory = ext.load_json(inventory_path)
    index = survey.guid_index()
    results, unique, loaded, candidates = [], {}, {}, {}
    for source in records(index):
        mat, mesh = source["material"], source["mesh"]
        name = mat["materialName"]
        all_bindings = coverage_bindings(source, inventory, index)
        binding_summary = [{"meshAssetPath": x["mesh"]["meshAssetPath"], "meshGuid": x["mesh"]["meshGuid"],
                            "meshSourceFileSha256": x["mesh"]["sourceFileSha256"], "slots": sorted(x["slots"]),
                            "association": x["association"]} for x in all_bindings]
        source["coverageBindingSummary"] = binding_summary
        for path in (survey.PROJECT / mat["materialAssetPath"], survey.PROJECT / mesh["meshAssetPath"]):
            capture(path.with_name(path.name + ".meta"))
        if ext.asset_guid(survey.PROJECT / mat["materialAssetPath"]) != mat["materialGuid"]:
            raise ValueError("Material GUID mismatch")
        slots = {s["propertyName"]: s for s in mat["textureSlots"]}
        summary = {"materialName": name, "materialGuid": mat["materialGuid"], "materialAssetPath": mat["materialAssetPath"],
                   "sourceFileSha256": mat["sourceFileSha256"], "frozenEvidence": source["frozenEvidence"],
                   "meshAssetPath": mesh["meshAssetPath"], "meshSourceFileSha256": mesh["sourceFileSha256"],
                   "decoderComparison": source["decoderComparison"], "association": source["association"],
                   "coverageBindings": binding_summary, "distinctCoverageMeshSlotBindings": len(binding_summary),
                   "coverageScope": "Union of all mesh/slot bindings matching this material GUID in frozen 168-renderer prefab inventory; scene-confirmed fallback for Endministrator absent from inventory.",
                   "currentMaterialScalars": {k: mat["floats"].get(k) for k in ("_UsePackedMap", "_Metallic", "_Roughness", "_Reflectivity", "_OcclusionStrength", "_BumpScale", "_ClearCoat", "_SilkStockings", "_SilkStockingsAdvance")}}
        slot = slots.get("_PackedMap")
        if slot is None:
            if mat["floats"].get("_UsePackedMap", 0) != 0:
                raise ValueError("Packed map enabled without data")
            summary.update({"status": "NO_P_SCALAR_CASE", "note": "No bound P; excluded from texture aggregates. Current source consumer uses scalar metallic/roughness/reflectivity; do not invent P channels."})
            results.append(summary)
            print(name, summary["status"], flush=True)
            continue
        if not ext.identity_st(slot):
            raise ValueError("Nonidentity P ST: " + name)
        p, desc = ext.resolve_texture(survey.PROJECT, ext.discover_texture_root(survey.PROJECT, slot), slot)
        frozen = source["frozenMaps"]["_PackedMap"]
        for key in ("textureGuid", "boundAssetSha256", "sourcePayloadSha256", "mip0Sha256", "pngTopIsUvV1"):
            if desc[key] != frozen[key]:
                raise ValueError("P provenance differs from frozen evidence: " + key)
        for file_key, hash_key in (("boundAsset", "boundAssetSha256"), ("sourcePayload", "sourcePayloadSha256"), ("sourcePng", "sourcePngSha256"), ("manifest", "manifestSha256")):
            capture(desc[file_key], desc[hash_key])
        combined = np.zeros((desc["height"], desc["width"]), dtype=np.uint8)
        for bound in all_bindings:
            combined |= np.asarray(ext.coverage_image(bound["mesh"], bound["slots"], desc["width"], desc["height"], desc["pngTopIsUvV1"]))
        mask_img = Image.fromarray(combined)
        mask = np.asarray(mask_img) > 0
        safe = np.asarray(mask_img.filter(ImageFilter.MinFilter(9))) > 0
        if not safe.any():
            raise ValueError("No guarded UV interior: " + name)
        folder = output / name
        folder.mkdir()
        Image.fromarray(safe.astype(np.uint8) * 255).save(folder / "packed-uv-interior-mask.png")
        summary.update({"status": "PASS", "packedProvenance": desc, "maskBeforeAdditionalErosionCount": int(mask.sum()),
                        "guardedMaskCount": int(safe.sum()), "interiorAtlasFraction": float(safe.mean()),
                        "mask": str(folder / "packed-uv-interior-mask.png"), "stats": metrics(p[safe]),
                        "preAdditionalErosionStats": metrics(p[mask])})
        results.append(summary)
        identity = (desc["sourcePayloadSha256"], desc["mip0Sha256"], desc["width"], desc["height"], desc["pngTopIsUvV1"])
        if identity in unique:
            unique[identity]["mask"] |= safe
            unique[identity]["materials"].append(name)
        else:
            unique[identity] = {"mask": safe.copy(), "pixels": p, "materials": [name], "provenance": desc}
        source["packedProvenance"] = desc
        loaded[name] = (source, p)
        candidates[name] = windows(safe, p)
        ext.write_json(folder / "material-values.json", summary)
        print(name, "PASS", summary["stats"]["texelCount"], json.dumps(summary["stats"]["metallicGroups"]), flush=True)
    union_records = []
    union_values = []
    for value in unique.values():
        a = value["pixels"][value["mask"]]
        union_values.append(a)
        union_records.append({"materials": value["materials"], "packedProvenance": value["provenance"], "stats": metrics(a)})
    pair_names = [n for n, c in candidates.items() if "lowR_minA" in c and "lowR_maxA" in c]
    pair_name = max(pair_names, key=lambda n: candidates[n]["lowR_maxA"]["meanA"] - candidates[n]["lowR_minA"]["meanA"])
    source, p = loaded[pair_name]
    examples = [save_roi(output, "same-material-low-A", source, candidates[pair_name]["lowR_minA"], p),
                save_roi(output, "same-material-high-A", source, candidates[pair_name]["lowR_maxA"], p)]
    metal_names = [n for n, c in candidates.items() if "highR_maxA" in c]
    if metal_names:
        metal_name = max(metal_names, key=lambda n: (candidates[n]["highR_maxA"]["size"], candidates[n]["highR_maxA"]["meanA"]))
        source, p = loaded[metal_name]
        examples.append(save_roi(output, "high-R-region", source, candidates[metal_name]["highR_maxA"], p))
    rehashed = {str(path): {"sha256": digest, "unchangedAfterAnalysis": capture(path, digest) == digest} for path, digest in list(SNAPSHOTS.items())}
    report = {"schema": "hozmd-private-uv-material-values-v1", "status": "PASS", "privateOnly": True, "mayRedistribute": False,
              "channelMeanings": MEANINGS, "domain": "Untransformed decoded source mip0 bytes / 255; no sRGB transform, histogram stretching, material scalar multiplication, lighting, or BRDF evaluation.",
              "sampling": "Union all distinct mesh/slot bindings for each exact material GUID across frozen 168-renderer inventory, plus scene-confirmed Endministrator fallback. UV0-covered P-resolution texels counted once per material, no triangle/geometry-area weighting. Reject nonidentity ST and UV outside [0,1]. Existing rasterizer removes 3px single-sided UV edges per binding; OR-union first, additional MinFilter9 erodes union by 4 pixels. Exact full-resolution mask is saved. Pre-erosion statistics permit boundary sensitivity checks.",
              "limits": "Local selected materials only; UV texels are not visible surface area. R-high means metallic-encoded region and may be trim; names containing cloth do not classify every atlas texel. Alpha cutoff, geometry visibility and coincident UV semantic ambiguity are not resolved. Decompressed BC7 byte values can contain compression deviations near intended plateaus.",
              "decoderValidation": validation, "inventory": str(inventory_path), "inventoryRendererCount": len(inventory["renderers"]), "materials": results, "uniqueTextureCount": len(union_records), "uniqueTextures": union_records,
              "uniqueTextureUvUnionAggregate": metrics(np.concatenate(union_values)),
              "materialTexelAggregateWithSharedAtlasTexelsRepeated": metrics(np.concatenate([loaded[r["materialName"]][1][np.asarray(Image.open(r["mask"])) > 0] for r in results if r["status"] == "PASS"])),
              "roiCandidates": candidates, "examples": examples, "inputVerification": {"status": "PASS", "sourceInputFilesUnchanged": True, "files": rehashed}}
    ext.write_json(output / "uv-material-values.json", report)
    print(json.dumps({"output": str(output), "materials": len(results), "uniqueTextureCount": len(union_records), "examples": [{"example": x["example"], "material": x["material"], "rect": x["rect"]} for x in examples]}), flush=True)


if __name__ == "__main__":
    main()
