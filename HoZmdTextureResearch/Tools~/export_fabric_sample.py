#!/usr/bin/env python3
"""Publish procedural FabricLab or SurfacePalette staging assets into a UPM Sample.

Unity must have built Assets/HoZmdFabricLabStaging first. GUIDs are remapped so
staging and imported sample can coexist. No game asset directories are read.
"""
from __future__ import annotations
import argparse
import hashlib
import json
import re
import uuid
from pathlib import Path

PACKAGE = Path(__file__).resolve().parent.parent
NAMESPACE = uuid.UUID("506ece67-72db-4a3b-91d6-944f62d9c7c0")

def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()

def guid(path: Path) -> str:
    match = re.search(r"^guid:\s*([0-9a-f]{32})", path.read_text(encoding="utf-8-sig"), re.M)
    if not match:
        raise ValueError(f"Missing Unity GUID: {path}")
    return match[1]

def folder_meta(path: Path) -> None:
    meta = path.with_name(path.name + ".meta")
    if not meta.exists():
        value = uuid.uuid5(NAMESPACE, path.relative_to(PACKAGE).as_posix()).hex
        meta.write_text(f"fileFormatVersion: 2\nguid: {value}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n", encoding="utf-8", newline="\n")

def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sample", choices=("FabricLab", "SurfacePalette"), default="FabricLab")
    parser.add_argument("--staging", type=Path, default=None)
    args = parser.parse_args()
    staging = (args.staging or PACKAGE.parent / ("Tests~/HoZmdTextureResearch/UnityProject/Assets/HoZmd" + args.sample + "Staging")).resolve()
    sample = PACKAGE / "Samples~" / args.sample
    allowed = {"Materials": {".mat"}, "Meshes": {".asset"}, "Scenes": {".unity"}, "Textures": {".png"}}
    files = [p for category, extensions in allowed.items() for p in sorted((staging / category).glob("*")) if p.suffix in extensions]
    if len(list((staging / "Scenes").glob(args.sample + ".unity"))) != 1 or len(files) < 10:
        raise ValueError("Build the complete " + args.sample + " staging scene before exporting.")
    if not all((p.with_name(p.name + ".meta")).is_file() for p in files):
        raise ValueError("Staging import metadata is incomplete.")
    mapping = {}
    for p in files:
        relative = p.relative_to(staging)
        dest = sample / relative
        meta = dest.with_name(dest.name + ".meta")
        if p.name in ("Woven_BaseColor.png", "Woven_Normal.png", "Woven_Properties.png") or (args.sample == "SurfacePalette" and p.suffix == ".png"):
            if not dest.is_file() or sha(p) != sha(dest):
                raise ValueError(f"Staging {p.name} differs from generator output. Rebuild staging first.")
        seed = relative.as_posix() if args.sample == "FabricLab" else args.sample + "/" + relative.as_posix()
        mapping[guid(p.with_name(p.name + ".meta"))] = (guid(meta) if meta.exists() else uuid.uuid5(NAMESPACE, seed).hex)
    for p in files:
        dest = sample / p.relative_to(staging)
        dest.parent.mkdir(parents=True, exist_ok=True)
        if p.suffix == ".png":
            dest.write_bytes(p.read_bytes())
        else:
            text = p.read_text(encoding="utf-8-sig")
            for old, new in mapping.items():
                text = text.replace(old, new)
            text = "\n".join(line.rstrip() for line in text.splitlines()).rstrip() + "\n"
            dest.write_text(text, encoding="utf-8", newline="\n")
        meta = dest.with_name(dest.name + ".meta")
        if not meta.exists():
            content = p.with_name(p.name + ".meta").read_text(encoding="utf-8-sig")
            content = re.sub(r"^guid:\s*[0-9a-f]{32}", "guid: " + mapping[guid(p.with_name(p.name + ".meta"))], content, flags=re.M)
            content = "\n".join(line.rstrip() for line in content.splitlines()).rstrip() + "\n"
            meta.write_text(content, encoding="utf-8", newline="\n")
    for directory in [sample, *sorted(p for p in sample.rglob("*") if p.is_dir())]:
        folder_meta(directory)
    provenance = {
        "schema": "hozmd-fabric-lab-sample-v1",
        "origin": "Original procedural fabric, generated curved grid, Unity built-in sphere/font. No Endfield assets.",
        "shader": "HoShader/Research/Fabric Lab",
        "files": [{"path": p.relative_to(sample).as_posix(), "sha256": sha(p)} for p in sorted(sample.rglob("*")) if p.is_file() and p.suffix != ".meta" and p.name != "sample-provenance.json"],
        "guidRemap": "Staging GUIDs translated to package-sample GUIDs; no Assets/HoZmdFabricLabStaging references remain."
    }
    (sample / "sample-provenance.json").write_text(json.dumps(provenance, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(json.dumps({"status": "PASS", "assetCount": len(files), "sample": str(sample)}, indent=2))
    return 0

if __name__ == "__main__":
    raise SystemExit(main())
