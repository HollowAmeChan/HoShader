#!/usr/bin/env python3
"""Verify UPM independence, distributable asset closure and swatch integrity."""
from __future__ import annotations
import argparse
import hashlib
import json
import re
from pathlib import Path

PACKAGE = Path(__file__).resolve().parent.parent
def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()
def read_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))

def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--gpu-report", type=Path)
    args = parser.parse_args()
    errors = []
    manifest = read_json(PACKAGE / "package.json")
    if manifest["dependencies"] != {"com.unity.render-pipelines.universal": "17.3.0"}:
        errors.append("Package dependencies must contain only URP 17.3.0.")
    sample_roots = [PACKAGE / sample["path"] for sample in manifest["samples"]]
    for sample_root in sample_roots:
        if not (sample_root / "Scenes" / (sample_root.name + ".unity")).is_file():
            errors.append("Registered sample scene is missing.")
    for name in ("derived_assets", "source_assets", "captures", "local_reports", "LocalReports", "PrivateDerivatives", "ReferenceCrops"):
        if (PACKAGE / name).exists(): errors.append("Private resource directory exists in UPM root: " + name)
    guids = {}
    for path in PACKAGE.rglob("*.meta"):
        match = re.search(r"^guid:\s*([0-9a-f]{32})", path.read_text(encoding="utf-8-sig"), re.M)
        if not match: errors.append("Missing GUID: " + str(path)); continue
        if match[1] in guids: errors.append("Duplicate GUID: " + str(path))
        guids[match[1]] = str(path.relative_to(PACKAGE))
    references = 0
    sample_root = PACKAGE / "Samples~/FabricLab"
    for path in (p for root in sample_roots for p in root.rglob("*")):
        if not path.is_file(): continue
        if path.name.startswith("T_actor_") or path.suffix in (".bytes", ".fbx"):
            errors.append("Unapproved source asset in sample: " + str(path))
        if path.suffix not in (".mat", ".asset", ".unity"): continue
        content = path.read_text(encoding="utf-8-sig")
        if "Assets/HoZmdFabricLabStaging" in content or "Assets/HoZmdSurfacePaletteStaging" in content or "EndfieldLocal" in content:
            errors.append("Local staging/source path leaked into sample: " + str(path))
        for value in re.findall(r"guid:\s*([0-9a-f]{32})", content):
            references += 1
            if value.startswith("0000000000000000"): continue  # Unity built-in resources
            if value not in guids: errors.append("External/unresolved sample GUID: " + value)
    weave = read_json(sample_root / "Textures/woven-swatch-manifest.json")
    for root in sample_roots:
        for entry in read_json(root / "sample-provenance.json")["files"]:
            path = root / entry["path"]
            if not path.is_file() or sha(path) != entry["sha256"]:
                errors.append("Sample provenance hash mismatch: " + str(path.relative_to(PACKAGE)))
    for filename, data in weave["maps"].items():
        path = sample_root / "Textures" / filename
        if sha(path) != data["sha256"]: errors.append("Swatch SHA mismatch: " + filename)
        if not data["tileValidation"]["passed"]: errors.append("Swatch tile check failed: " + filename)
        meta = path.with_name(path.name + ".meta").read_text()
        expected = "sRGBTexture: " + ("1" if data["srgb"] else "0")
        if expected not in meta or "textureType: 0" not in meta: errors.append("Import contract: " + filename)
    palette_path = PACKAGE / "Samples~/SurfacePalette/Textures/surface-palette-manifest.json"
    palette_maps = 0
    if palette_path.is_file():
        palette = read_json(palette_path)
        for filename, data in palette["maps"].items():
            palette_maps += 1
            path = palette_path.parent / filename
            if sha(path) != data["sha256"]: errors.append("Palette SHA mismatch: " + filename)
            meta = path.with_name(path.name + ".meta").read_text()
            expected = "sRGBTexture: " + ("1" if data["srgb"] else "0")
            if expected not in meta or "textureType: 0" not in meta or "textureCompression: 0" not in meta:
                errors.append("Palette import contract: " + filename)
    for path in (PACKAGE / "Editor").glob("*.asmdef"):
        if any("ZMDURP" in ref or "ZMD.Viewer" in ref for ref in read_json(path)["references"]):
            errors.append("Research assembly depends on production ZMD code.")
    shader = (PACKAGE / "Runtime/Shaders/HoZmdResearchFabric.shader").read_text()
    includes = re.findall(r'#include\s+"([^"]+)"', shader)
    if not includes or any(not p.startswith("Packages/com.unity.render-pipelines.universal/") for p in includes):
        errors.append("Research shader has an unexpected include dependency.")
    gpu = None
    if args.gpu_report:
        gpu = read_json(args.gpu_report)
        if not gpu["passed"] or gpu["nonFiniteValues"] or gpu["shaderErrors"] or not all(c["passed"] for c in gpu["checks"]):
            errors.append("GPU report is not fully passing.")
    print(json.dumps({"status": "PASS" if not errors else "FAIL", "package": manifest["name"],
        "registeredSampleScenes": len(manifest["samples"]), "sampleGuidReferencesChecked": references,
        "packageGuids": len(guids), "swatchMaps": len(weave["maps"]),
        "surfacePaletteMaps": palette_maps,
        "gpuChecks": len(gpu["checks"]) if gpu else None, "errors": errors}, indent=2))
    return int(bool(errors))
if __name__ == "__main__":
    raise SystemExit(main())
