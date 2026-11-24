#!/usr/bin/env python3
"""Read-only numerical study of verified local source atlas regions.

Outputs are private reports outside the package. Supports the original crop-v1
schema and the explicitly checked SurfaceStudies survey schema separately.
No source pixels, material, mesh, or Unity session are changed.
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import json
from datetime import datetime
from pathlib import Path

import numpy as np
import PIL
from PIL import Image
import scipy
from scipy.ndimage import binary_erosion, gaussian_filter

import extract_reference_crops as ext
import survey_surface_sources as survey

PACKAGE = Path(__file__).resolve().parent.parent
PRIVATE = PACKAGE.parent / "Tests~" / "HoZmdTextureResearch"
PROJECT = PACKAGE.parent / "Tests~" / "ZMD_viewer" / "UnityProject"
INPUTS = [PRIVATE / "ReferenceCrops/reference-crops-20261124-final",
          PRIVATE / "ReferenceCrops/endministrator-cloth01-20261124",
          PRIVATE / "LocalReports/SurfaceStudies-20261124/source-survey-final"]
PERCENTILES = (5, 10, 25, 50, 75, 90, 95)
LABELS = {"M_actor_seraph_cloth_03_sample01": "S1", "M_actor_seraph_cloth_03_sample02": "S2",
          "M_actor_yvonne_cloth_03_sample01": "Y1", "M_actor_yvonne_cloth_03_sample02": "Y2",
          "M_actor_endminf_cloth_01_ZMD_sample01": "E1", "M_actor_endminf_cloth_01_ZMD_sample02": "E2"}
_GUID_INDEX = None


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def read(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def verify(path, expected, snapshots):
    path = Path(path).resolve()
    actual = snapshots.get(path)
    if actual is None:
        actual = sha(path)
        snapshots[path] = actual
    if expected is not None and actual.lower() != expected.lower():
        raise ValueError(f"Input hash mismatch: {path}")
    return actual


def stats(values):
    values = np.asarray(values, dtype=np.float64).reshape(-1)
    if not len(values) or not np.isfinite(values).all():
        raise ValueError("Empty/nonfinite measurement")
    out = {"count": len(values), "min": float(values.min()), "max": float(values.max()),
           "mean": float(values.mean()), "std": float(values.std())}
    out.update({f"p{p:02d}": float(v) for p, v in zip(PERCENTILES, np.percentile(values, PERCENTILES, method="linear"))})
    out["p90MinusP10"] = out["p90"] - out["p10"]
    return out


def byte_stats(values, semantic, authored=True):
    raw = stats(values)
    norm = {k: (v / 255 if k != "count" else v) for k, v in raw.items()}
    return {"semantic": semantic, "authoredChannel": authored, "code0To255": raw, "normalized0To1": norm}


def srgb_linear(v):
    return np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4)


def normal_metrics(pixels, mask):
    xy = pixels[..., :2].astype(np.float64) * (2 / 255) - 1
    xy2 = np.sum(xy * xy, axis=-1)
    z = np.sqrt(np.maximum(0, 1 - xy2))
    normal = np.dstack((xy, z))
    normal /= np.maximum(np.linalg.norm(normal, axis=-1, keepdims=True), 1e-20)
    selected = normal[mask]
    result = {"decode": "X=2*R/255-1; Y=2*G/255-1; Z=sqrt(max(0,1-X^2-Y^2)); normalize XYZ; positive-Z assumption",
              "angleToPositiveZDegrees": stats(np.degrees(np.arccos(np.clip(selected[:, 2], -1, 1)))),
              "xyVectorRms": float(np.sqrt(np.mean(np.sum(selected[:, :2] ** 2, axis=-1)))),
              "encodedXYOutsideUnitDiskFraction": float(np.mean(xy2[mask] > 1)),
              "gaussianResidualAngularDegrees": {}}
    for sigma in (4, 8):
        guard = 3 * sigma
        interior = binary_erosion(mask, structure=np.ones((3, 3), bool), iterations=guard, border_value=0)
        if not interior.any():
            result["gaussianResidualAngularDegrees"][str(sigma)] = {"status": "no guarded pixels", "guardPixels": guard}
            continue
        smooth = gaussian_filter(normal, sigma=(sigma, sigma, 0), mode="mirror", truncate=3)
        smooth /= np.maximum(np.linalg.norm(smooth, axis=-1, keepdims=True), 1e-20)
        angle = np.degrees(np.arccos(np.clip(np.sum(normal[interior] * smooth[interior], axis=-1), -1, 1)))
        result["gaussianResidualAngularDegrees"][str(sigma)] = {"guardPixels": guard, "rmsDegrees": float(np.sqrt(np.mean(angle ** 2))), **stats(angle)}
    result["scope"] = "Derived decoded normal direction, before material BumpScale. Gaussian angular residual measures directional detail at a texel scale, not physical height, rendered contribution, or fabric type."
    return result


def measure_map(slot, record, pixels, mask=None):
    if mask is None:
        mask = np.ones(pixels.shape[:2], bool)
    values = pixels[mask]
    semantics = ext.SLOTS[slot][1]
    result = {"textureName": record["textureName"], "sourcePng": record["sourcePng"],
              "sourcePngSha256": record["sourcePngSha256"], "format": record["format"], "srgb": record["srgb"],
              "width": pixels.shape[1], "height": pixels.shape[0], "measuredPixels": int(mask.sum()), "channels": {}}
    for index, channel in enumerate("RGBA"):
        authored = not (record["format"] == "BC5" and channel in "BA")
        semantic = semantics[index] if authored else f"PNG {channel} fill; BC5 authors RG only"
        result["channels"][channel] = byte_stats(values[:, index], semantic, authored)
    if slot == "_BaseMap":
        rgb = values[:, :3].astype(np.float64) / 255
        linear = srgb_linear(rgb) if record["srgb"] else rgb
        result["baseRGBLinear"] = {c: stats(linear[:, i]) for i, c in enumerate("RGB")}
        result["linearLuminanceRec709"] = stats(linear @ np.array([0.2126, 0.7152, 0.0722]))
        result["luminanceNote"] = "RGB channels above are separate raw encoded channels; linear luminance applies sRGB EOTF then Rec.709 weights. Luminance is not interchangeable with any RGB channel."
    elif slot == "_PackedMap":
        result["rawRoughnessOneMinusA"] = stats(1 - values[:, 3].astype(np.float64) / 255)
        metallic = values[:, 0].astype(np.float64) / 255
        result["metallicOccupancy"] = {"le0_01": float(np.mean(metallic <= .01)), "ge0_90": float(np.mean(metallic >= .9)),
                                       "between0_01And0_90": float(np.mean((metallic > .01) & (metallic < .9)))}
    elif slot == "_BumpMap":
        result["derivedNormal"] = normal_metrics(pixels, mask)
    return result


def original_context(metadata, snapshots):
    report_path = Path(metadata["bindingReport"])
    verify(report_path, metadata["bindingReportSha256"], snapshots)
    report = read(report_path)
    if report.get("schema") != "hozmd-reference-uv-export-v1":
        raise ValueError("Unexpected binding schema")
    matches = [(mesh, mat) for mesh in report["meshes"] for mat in mesh.get("materials", [])
               if mat.get("materialGuid") == metadata["materialGuid"] and mesh.get("meshGuid") == metadata["meshGuid"]]
    if len(matches) != 1:
        raise ValueError("Ambiguous original mesh/material binding")
    mesh, mat = matches[0]
    associations = ext.material_associations(mesh, mat)
    slots = {r["materialSlot"] for r in associations}
    project = Path(report["projectRoot"])
    material_path = project / mat["materialAssetPath"]
    verify(material_path, metadata["materialAssetSha256"], snapshots)
    # Read the exact hash-frozen local .mat to include scalars omitted by old exporter.
    _, _, root = next(survey.docs(material_path))
    properties = root["Material"]["m_SavedProperties"]
    floats = {k: float(v) for e in properties["m_Floats"] for k, v in e.items()}
    colors = {k: {c: float(v) for c, v in value.items()} for e in properties["m_Colors"] for k, value in e.items()}
    exported_floats = {p['propertyName']: p['value'] for p in mat['silkAndCoatParameters']}
    for key, value in exported_floats.items():
        if key in floats and not np.isclose(floats[key], value, atol=1e-7, rtol=1e-6):
            raise ValueError(f"Saved material value differs from binding report: {key}")
    frozen = {"materialName": metadata["materialName"], "materialGuid": metadata["materialGuid"],
              "materialAssetPath": str(material_path), "materialAssetSha256": sha(material_path),
              "shaderKeywords": metadata["materialKeywords"], "floats": floats, "colors": colors,
              "resolvedExportedParameters": exported_floats,
              "frozenBindingReport": str(report_path), "frozenBindingReportSha256": sha(report_path)}
    verify(project / mesh["meshAssetPath"], None, snapshots)
    coverage = []
    for candidate in report['meshes']:
        for material in candidate.get('materials', []):
            if material.get('materialGuid') == metadata['materialGuid']:
                associated = ext.material_associations(candidate, material)
                coverage.append((candidate, {r['materialSlot'] for r in associated}))
    return mesh, slots, frozen, coverage


def survey_context(path, metadata, snapshots):
    global _GUID_INDEX
    evidence_path = path.parent.parent / "source-evidence.json"
    survey_path = path.parents[2] / "survey-report.json"
    inventory_path = path.parents[2] / "material-inventory.json"
    for p in (evidence_path, survey_path, inventory_path):
        verify(p, None, snapshots)
    evidence, report, inventory = read(evidence_path), read(survey_path), read(inventory_path)
    if report.get("schema") != "hozmd-private-surface-source-survey-v1" or report.get("status") != "PASS" or evidence.get("status") != "PASS":
        raise ValueError("Unverified surface study")
    matching = [s for s in evidence["samples"] if s["sampleId"] == metadata["sampleId"]]
    if matching != [metadata]:
        raise ValueError("Survey sample not identical to evidence snapshot")
    if not any(r.get("evidence") == str(evidence_path) and r.get("status") == "PASS" for r in report["results"]):
        raise ValueError("Evidence not a passing survey entry")
    mat, mesh, renderer = evidence["material"], evidence["mesh"], evidence["renderer"]
    candidates = [m["material"] for r in inventory["renderers"] for m in r["materialSlots"]
                  if m["materialGuid"] == mat["materialGuid"]]
    if not candidates or any(m != mat for m in candidates):
        raise ValueError("Material differs from frozen source inventory")
    verify(PROJECT / mat["materialAssetPath"], mat["sourceFileSha256"], snapshots)
    verify(PROJECT / mesh["meshAssetPath"], mesh["sourceFileSha256"], snapshots)
    verify(PROJECT / renderer["prefabPath"], renderer["prefabSha256"], snapshots)
    frozen = {**mat, "materialAssetPath": str(PROJECT / mat["materialAssetPath"]),
              "materialAssetSha256": mat["sourceFileSha256"], "sourceEvidence": str(evidence_path),
              "sourceEvidenceSha256": sha(evidence_path), "sourceInventory": str(inventory_path), "sourceInventorySha256": sha(inventory_path)}
    coverage, seen = [], set()
    for renderer_record in inventory['renderers']:
        selected_slots = {m['slot'] for m in renderer_record['materialSlots'] if m['materialGuid'] == mat['materialGuid']}
        if not selected_slots:
            continue
        verify(PROJECT / renderer_record['prefabPath'], renderer_record['prefabSha256'], snapshots)
        key = (renderer_record['meshGuid'], tuple(sorted(selected_slots)))
        if key in seen:
            continue
        seen.add(key)
        if renderer_record['meshGuid'] == mesh['meshGuid']:
            bound_mesh = mesh
        else:
            if _GUID_INDEX is None:
                _GUID_INDEX = survey.guid_index()
            mesh_path = _GUID_INDEX[renderer_record['meshGuid']]
            verify(mesh_path, None, snapshots)
            verify(mesh_path.with_name(mesh_path.name + '.meta'), None, snapshots)
            bound_mesh = survey.mesh_uv(mesh_path)
            if bound_mesh['meshLocalFileId'] != renderer_record['meshLocalFileId']:
                raise ValueError('Additional material renderer mesh local file ID mismatch')
        coverage.append((bound_mesh, selected_slots))
    return mesh, {evidence["slot"]}, frozen, coverage


def load_sample(path, snapshots):
    verify(path, None, snapshots)
    metadata = read(path)
    if not metadata.get("privateOnly") or metadata.get("mayRedistribute") or metadata.get("tileable"):
        raise ValueError("Incompatible reference policy")
    if metadata.get("schema") == "hozmd-private-reference-crop-v1" and metadata.get("status") == "verified-reference-not-tileable":
        context = original_context(metadata, snapshots)
    elif "schema" not in metadata and path.parents[2] == INPUTS[2]:
        context = survey_context(path, metadata, snapshots)
    else:
        raise ValueError(f"Unknown sample schema: {path}")
    maps = {}
    for slot, record in metadata["maps"].items():
        for key in ("boundAsset", "sourcePayload", "sourcePng", "manifest"):
            verify(record[key], record[key + "Sha256"], snapshots)
        crop_path = path.parent / record["output"]
        verify(crop_path, record["outputSha256"], snapshots)
        with Image.open(crop_path) as image:
            crop = np.asarray(image.convert("RGBA"))
        with Image.open(record["sourcePng"]) as image:
            exact = np.asarray(image.convert("RGBA").crop(record["pixelRect"]))
        if not np.array_equal(crop, exact):
            raise ValueError(f"Crop differs from unmodified source rectangle: {crop_path}")
        if record.get("transformST") != [1, 1, 0, 0] or record["decodeVerification"]["maxAbsoluteByteError"] != 0:
            raise ValueError("ST/decode proof not supported")
        maps[slot] = {**measure_map(slot, record, crop), "pixelRect": record["pixelRect"],
                      "cropSha256": record["outputSha256"], "cropPath": str(crop_path), "sourceRectanglePixelEquality": True}
    return {"sampleId": metadata["sampleId"], "label": LABELS.get(metadata["sampleId"], metadata["sampleId"]),
            "materialName": context[2]["materialName"], "metadata": str(path), "metadataSha256": snapshots[path],
            "uvRect": metadata["uvRect"], "selection": metadata["selection"], "maps": maps}, metadata, context


def table(report):
    lines = ["# Private source atlas numerical study", "", "Raw source values; no rendered appearance claim. Bands are P10 / P50 / P90 in 0..1; normal columns are degrees. P=metallic / reflectivity / shadow-AO / smoothness. Source files were verified unchanged.", "",
             "| Sample | P.R | P.G | P.B | P.A | ΔS P90−P10 | Normal angle P50 | σ4 residual RMS | σ8 residual RMS | Base RGB P50 (encoded) |", "|---|---|---|---|---|---:|---:|---:|---:|---|"]
    for sample in report["samples"]:
        maps = sample["maps"]
        packed = maps.get("_PackedMap")
        bands = []
        for c in "RGBA":
            q = packed["channels"][c]["normalized0To1"] if packed else None
            bands.append(" / ".join(f"{q[k]:.3f}" for k in ("p10", "p50", "p90")) if q else "unbound")
        n = maps["_BumpMap"]["derivedNormal"]
        rgb = ", ".join(f"{maps['_BaseMap']['channels'][c]['normalized0To1']['p50']:.3f}" for c in "RGB")
        residual = n["gaussianResidualAngularDegrees"]
        delta = f"{packed['channels']['A']['normalized0To1']['p90MinusP10']:.3f}" if packed else "—"
        r4, r8 = (f"{residual[str(s)]['rmsDegrees']:.2f}" if 'rmsDegrees' in residual[str(s)] else "n/a: no guarded pixels" for s in (4, 8))
        lines.append(f"| {sample['label']} | " + " | ".join(bands) + f" | {delta} | {n['angleToPositiveZDegrees']['p50']:.2f} | {r4} | {r8} | {rgb} |")
    lines += ["", "## UV union of each bound material", "", "Each atlas texel counted once per material using confirmed material submesh UV triangles. The existing rasterizer removes single-sided UV edges. This avoids detail-ranked crop selection, but is texture-area weighted, not body-surface weighted. Reused/overlapping UVs do not receive extra weight. No padding/background outside the UV mask is measured.", "",
              "| Material | UV texels at P resolution | M<=.01 % | M>=.9 % | M middle % | Smoothness P10 / P50 / P90 |", "|---|---:|---:|---:|---:|---|"]
    for material in report["materials"]:
        p = material["uvUnionMaps"].get("_PackedMap")
        if p:
            occ, a = p["metallicOccupancy"], p["channels"]["A"]["normalized0To1"]
            lines.append(f"| {material['materialName']} | {p['measuredPixels']} | {100*occ['le0_01']:.2f} | {100*occ['ge0_90']:.2f} | {100*occ['between0_01And0_90']:.2f} | {a['p10']:.3f} / {a['p50']:.3f} / {a['p90']:.3f} |")
        else:
            lines.append(f"| {material['materialName']} | — | — | — | — | unbound, _UsePackedMap=0 |")
    lines += ["", "All local imported material scalar/color snapshots are in material-scalars.json. They are the current hash-frozen HoShader consumer state, not a capture of original-game material constants. Disabled silk/coat/ramp features must be interpreted through their gates. BC5 B/A are PNG fill; no authored normal B/A value is inferred.", "",
              "normal σ4/8 residual: angular difference between normalized decoded positive-Z XYZ and the normalized Gaussian XYZ vector, radius=3σ, reflect-without-repeating-edge padding. Only pixels >=3σ inside the crop/UV mask are used. This is directional signal at a native texel scale, not a height measurement. No maps are resampled.", "",
              f"Verified {report['verification']['sampleCount']} sample metadata, {report['verification']['cropCount']} crop images and {report['verification']['inputFileCount']} unique input files; all hashes rechecked after analysis. Detailed min/max/P05/P10/P25/P50/P75/P90/P95/mean/std, byte and normalized domains, roughness=1−A, linear RGB/luminance, normal occupancy, and provenance are in measurements.json and channels.csv."]
    for sample in report['samples']:
        if '_ClearCoatMask' in sample['maps']:
            r = sample['maps']['_ClearCoatMask']['channels']['R']['normalized0To1']
            lines.append(f"\n{sample['label']} CoatMask.R P10/P50/P90 = {r['p10']:.3f}/{r['p50']:.3f}/{r['p90']:.3f}; authored coverage, not the coat material scalar.")
    return "\n".join(lines) + "\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=PRIVATE / "LocalReports/MaterialValues-20261124")
    args = parser.parse_args()
    out = args.output.resolve()
    if not ext.inside(out, (PRIVATE / "LocalReports").resolve()) or out.exists():
        raise ValueError("Choose a new private LocalReports directory; preserve prior results")
    snapshots, samples, groups = {}, [], {}
    paths = [p.resolve() for root in INPUTS for p in sorted(root.rglob("sample.json"))]
    if len(paths) != 23:
        raise ValueError(f"Expected the 4 + 2 + 17 verified study samples, found {len(paths)}")
    for path in paths:
        measured, metadata, context = load_sample(path, snapshots)
        samples.append(measured)
        name = measured["materialName"]
        if name not in groups:
            groups[name] = {"metadata": metadata, "mesh": context[0], "slots": context[1], "frozen": context[2], "coverage": context[3]}
        print("CROP", measured["label"], flush=True)
    materials = []
    for name, group in groups.items():
        maps = {}
        for slot, record in group["metadata"]["maps"].items():
            with Image.open(record["sourcePng"]) as image:
                pixels = np.asarray(image.convert("RGBA"))
            mask = np.zeros(pixels.shape[:2], bool)
            for bound_mesh, material_slots in group['coverage']:
                mask |= np.asarray(ext.coverage_image(bound_mesh, material_slots, pixels.shape[1], pixels.shape[0], record["pngTopIsUvV1"])) > 0
            maps[slot] = measure_map(slot, record, pixels, mask)
        materials.append({"materialName": name, "sampleCount": sum(s['materialName'] == name for s in samples), "uvUnionMaps": maps,
                          "uvUnionMeshBindings": [{"meshGuid": m['meshGuid'], "meshName": m['meshName'], "materialSlots": sorted(slots)} for m, slots in group['coverage']],
                          "frozenMaterialScalars": group["frozen"]})
        print("UNION", name, flush=True)
    for path, digest in snapshots.items():
        if sha(path) != digest:
            raise ValueError(f"Input changed while analyzing: {path}")
    report = {"schema": "hozmd-private-material-region-values-v1", "status": "PASS", "createdAt": datetime.now().astimezone().isoformat(),
              "privateOnly": True, "mayRedistribute": False,
              "method": {"percentiles": "NumPy percentile(method=linear), all pixels in exact crop or material UV union",
                         "domains": "Raw decoded PNG 0..255 and /255 values. Data maps are numerical linear values. Base RGB is encoded sRGB only where recorded srgb=true; derived RGB linear and Rec.709 luminance are separately labeled.",
                         "union": "Existing exact UV triangle rasterizer, single-sided edges excluded at 3px; one weight per covered texel, separate masks at each native map size. Not surface area or body-part weighted.",
                         "normal": "Reconstruct positive-Z from RG, normalize; angular delta to normalized Gaussian XYZ at native sigma=4/8 pixels, truncate=3, mirror padding, guard=ceil(3*sigma). BC5 B/A are un-authored PNG fills.",
                         "limits": ["No physical fabric classifier or rendered contribution measurement", "Detail-ranked crop values are not representative whole-atlas statistics", "UV union removes crop selection bias but weights atlas texels, not surface area", "Material scalars are current imported consumer snapshots, not raw original-game constant capture", "No Unity/GPU run; no input images or assets changed"]},
              "tool": {"path": str(Path(__file__).resolve()), "sha256": sha(__file__), "numpy": np.__version__, "pillow": PIL.__version__, "scipy": scipy.__version__},
              "verification": {"sampleCount": len(samples), "materialCount": len(materials), "cropCount": sum(len(s["maps"]) for s in samples),
                               "inputFileCount": len(snapshots), "sourceRectanglePixelEquality": True, "allInputFilesRehashedUnchanged": True},
              "samples": samples, "materials": materials,
              "inputFiles": [{"path": str(p), "sha256BeforeAndAfter": s} for p, s in sorted(snapshots.items())]}
    out.mkdir(parents=True)
    (out / "measurements.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    (out / "material-scalars.json").write_text(json.dumps({"scope": "Hash-frozen local imported material consumer values; not original-game constant capture", "materials": [g["frozen"] for g in groups.values()]}, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    (out / "numeric-study.md").write_text(table(report), encoding="utf-8")
    columns = ["scope", "id", "map", "channel", "semantic", "authored", "domain", "count", "min", "max", "p05", "p10", "p25", "p50", "p75", "p90", "p95", "mean", "std", "p90MinusP10"]
    with (out / "channels.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=columns)
        writer.writeheader()
        for scope, entries in (("crop", samples), ("material_uv_union", materials)):
            for entry in entries:
                for slot, record in entry["maps" if scope == "crop" else "uvUnionMaps"].items():
                    for channel, values in record["channels"].items():
                        for domain in ("code0To255", "normalized0To1"):
                            writer.writerow({"scope": scope, "id": entry.get("sampleId", entry["materialName"]), "map": slot, "channel": channel,
                                             "semantic": values["semantic"], "authored": values["authoredChannel"], "domain": domain, **values[domain]})
    print(json.dumps({"status": "PASS", **report["verification"], "output": str(out)}, ensure_ascii=False))


if __name__ == "__main__":
    main()
