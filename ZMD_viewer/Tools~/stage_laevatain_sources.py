"""Stage the audited Laevatain widget source set in the local Unity project.

The source is intentionally limited to the existing widget-only stage.  The
command validates the stage and every selected motion before copying, and it
never overwrites a differing local file.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import shutil
from pathlib import Path


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest().lower()


def read_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--stage", required=True, type=Path)
    parser.add_argument("--motion-manifest", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()

    repo = Path(__file__).resolve().parents[2]
    allowed = (repo / "Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal").resolve()
    output = args.output.resolve()
    if output == allowed or not output.is_relative_to(allowed):
        parser.error("Output must be an actor subdirectory in the ignored Unity project.")
    for ancestor in (args.output, *args.output.parents):
        is_junction = getattr(ancestor, "is_junction", lambda: False)()
        if ancestor.exists() and (ancestor.is_symlink() or is_junction):
            parser.error("Refusing a symlink/junction output ancestor.")

    stage = args.stage.resolve()
    report_path = stage / "stage-report.json"
    manifest_path = args.motion_manifest.resolve()
    report = read_json(report_path)
    manifest = read_json(manifest_path)
    if report.get("schema") != "zmd-laevatain-viewer-staged-assets-v1":
        raise ValueError("Unexpected Laevatain stage report schema.")
    if report.get("character_id") != "chr_0016_laevat":
        raise ValueError("Stage report is not for chr_0016_laevat.")
    if manifest.get("schema") != "zmd-laevatain-viewer-motion-staging-v1":
        raise ValueError("Unexpected Laevatain motion manifest schema.")
    motions = manifest.get("motions") or []
    if manifest.get("requested_count") != 23 or manifest.get("selected_count") != 23 or len(motions) != 23:
        raise ValueError("Require exactly the audited 23-motion Laevatain selection.")
    if manifest.get("missing"):
        raise ValueError("Laevatain motion manifest contains missing clips.")
    if len({m.get("name") for m in motions}) != len(motions):
        raise ValueError("Laevatain motion names are not unique.")
    if any(m.get("unknown_paths") != 0 for m in motions):
        raise ValueError("Laevatain motion path audit is not clean.")

    report_files = {item["name"]: item for item in report.get("files", [])}
    required = [report.get("root_name") + "_5239089814593039231.fbx",
                "T_item_widget_laevat_01_D.png", "T_item_widget_laevat_01_N.png",
                "T_item_widget_laevat_01_P.png"]
    required += [Path(m["source"]).name for m in motions]
    if len(report_files) != 27 or set(required) != set(report_files):
        raise ValueError("Stage report does not contain the expected 27 files.")

    staged = []

    def copy_file(source: Path, relative: str, expected_hash: str) -> None:
        if not source.is_file():
            raise FileNotFoundError(source)
        actual = sha256(source)
        if actual != expected_hash.lower():
            raise ValueError(f"Source hash mismatch: {source}")
        target = output / relative
        if not target.resolve().is_relative_to(output):
            raise ValueError("Staged relative path escaped actor root.")
        if target.exists():
            if sha256(target) != actual:
                raise FileExistsError(f"Differing existing asset is preserved: {target}")
        else:
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(source, target)
        staged.append({"source": str(source), "asset": relative,
                       "sha256": actual, "bytes": source.stat().st_size})

    fbx_name = required[0]
    fbx = stage / fbx_name
    copy_file(fbx, "model.fbx", report_files[fbx_name]["sha256"])
    for texture in required[1:4]:
        copy_file(stage / texture, "Textures/" + texture, report_files[texture]["sha256"])
    motion_entries = []
    for motion in motions:
        name = motion["name"]
        source_name = Path(motion["source"]).name
        source = stage / source_name
        relative = "RawMotions/" + source_name
        copy_file(source, relative, report_files[source_name]["sha256"])
        motion_entries.append({"name": name, "asset": relative,
                               "pathId": str(motion["path_id"]),
                               "sourceBundle": motion["source_bundle"],
                               "sha256": report_files[source_name]["sha256"],
                               "bytes": report_files[source_name]["bytes"]})

    def write_json(relative: str, value) -> None:
        target = output / relative
        content = (json.dumps(value, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
        if target.exists() and target.read_bytes() != content:
            raise FileExistsError(f"Differing existing sidecar is preserved: {target}")
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(content)

    write_json("motion-manifest.json", {
        "schema": "endfield-laevatain-motion-staging-v1",
        "characterId": "chr_0016_laevat",
        "sourceManifest": str(manifest_path),
        "sourceManifestSha256": sha256(manifest_path),
        "selectedCount": len(motion_entries),
        "motions": motion_entries,
        "scope": "Widget-only source staging. Full body, material parity, effects, MC1, IK, Timeline and root motion remain unverified interfaces.",
    })
    write_json("source-provenance.json", {
        "schema": "endfield-laevatain-source-staging-v1",
        "characterId": "chr_0016_laevat",
        "rootName": report["root_name"],
        "stageReport": str(report_path),
        "stageReportSha256": sha256(report_path),
        "files": staged,
        "motionCount": len(motion_entries),
        "widgetOnly": True,
        "boundaries": {
            "fullBodyModelVerified": False,
            "materialParityVerified": False,
            "effectAnimationVerified": False,
            "mc1Verified": False,
            "ikLookAtVerified": False,
            "timelineVerified": False,
            "rootMotionVerified": False,
        },
    })
    print(json.dumps({"character": "chr_0016_laevat", "stagedFiles": len(staged),
                      "motions": len(motion_entries), "output": str(output)}, ensure_ascii=False))


if __name__ == "__main__":
    main()
