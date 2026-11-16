#!/usr/bin/env python3
"""Audit the local Laevatain formal source set without opening Unity.

This records provenance and completeness only. It does not claim that Unity
has imported the FBX, bound the clips, or reproduced the original frame.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path


EXPECTED_MATERIALS = {
    "Lavaet_Body", "Lavaet_Brow", "Lavaet_Cloth_01", "Lavaet_Cloth_02",
    "Lavaet_Cloth_03", "Lavaet_Cloth_05", "Lavaet_EyeShadow", "Lavaet_Face",
    "Lavaet_Hair", "Lavaet_HairShadow", "Lavaet_Iris", "Lavaet_Weapon",
}
EXPECTED_MODELS = ("laevat.fbx", "laevat_hairshadow.fbx")


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def audit(root: Path) -> dict:
    materials = sorted((root / "SourceMaterials").glob("*.mat"))
    textures = sorted((root / "SourceTextures").glob("*.png"))
    motions = sorted((root / "RawMotions").glob("*.anim"))
    missing = [name for name in EXPECTED_MODELS if not (root / name).is_file()]
    missing.extend(sorted(f"SourceMaterials/{name}.mat" for name in EXPECTED_MATERIALS
                          if not (root / "SourceMaterials" / f"{name}.mat").is_file()))
    manifest_path = root / "motion-manifest.json"
    manifest = json.loads(manifest_path.read_text(encoding="utf-8")) if manifest_path.is_file() else {}
    expected_motion_count = int(manifest.get("selectedCount", 0))
    if expected_motion_count and expected_motion_count != len(motions):
        missing.append(f"RawMotions count {len(motions)} != manifest selectedCount {expected_motion_count}")
    entries = []
    for path in [root / name for name in EXPECTED_MODELS] + materials + textures + motions:
        entries.append({"path": path.relative_to(root).as_posix(), "bytes": path.stat().st_size, "sha256": sha256(path)})
    return {
        "schema": "zmd-laevatain-formal-source-audit-v1",
        "root": str(root),
        "characterId": "chr_0016_laevat",
        "passed": not missing and len(materials) == len(EXPECTED_MATERIALS) and len(textures) == 44 and len(motions) == 23,
        "models": len(EXPECTED_MODELS) - sum((root / name).is_file() is False for name in EXPECTED_MODELS),
        "materials": len(materials),
        "textures": len(textures),
        "motions": len(motions),
        "missing": missing,
        "entries": entries,
        "boundary": "Offline source completeness only; Unity import, body hierarchy binding, camera/features and pixel parity remain separate.",
    }


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("root", type=Path, help="Assets/EndfieldLocal/Laevatain")
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    report = audit(args.root.resolve())
    payload = json.dumps(report, ensure_ascii=False, indent=2) + "\n"
    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(payload, encoding="utf-8")
    print(payload, end="")
    return 0 if report["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
