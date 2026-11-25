"""Copy reviewed source inputs into an existing disposable migration project.

Never changes the source project. Existing destination files must be byte-identical.
The clone deliberately omits scenes/models: this is a material conversion preview,
not evidence that a reference rewrite or a model import has succeeded.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def clone(plan_path, source, destination, report_path, batch_id):
    source, destination = source.resolve(), destination.resolve()
    if source == destination or source in destination.parents or destination in source.parents:
        raise ValueError("Use an independent disposable project outside the source project.")
    if not (destination / "Packages/manifest.json").is_file():
        raise ValueError("Prepare the disposable Unity project first.")
    if report_path.exists():
        raise FileExistsError(report_path)
    plan = json.loads(plan_path.read_text(encoding="utf-8-sig"))
    index = {}
    for meta in (source / "Assets").rglob("*.meta"):
        match = re.search(r"^guid: ([a-f0-9]{32})$", meta.read_text(encoding="utf-8-sig", errors="replace"), re.M)
        if match:
            index[match[1]] = Path(str(meta)[:-5])
    pending, copied, unresolved = [], {}, set()
    for row in plan["rows"]:
        path = source / row["assetPath"]
        if digest(path) != row["sourceSha256"] or digest(Path(str(path) + ".meta")) != row["sourceMetaSha256"]:
            raise ValueError("Source changed since inventory: " + row["assetPath"])
        pending.append(path)
    while pending:
        path = pending.pop()
        relative = path.relative_to(source).as_posix()
        if relative in copied:
            continue
        if not path.is_file():
            raise FileNotFoundError(path)
        # Do not turn a material-only preview into a model/scene import implicitly.
        if path.suffix.lower() in {".fbx", ".pmx", ".pmd", ".unity", ".prefab"}:
            raise ValueError("Unexpected non-material dependency: " + relative)
        for src in (path, Path(str(path) + ".meta")):
            rel = src.relative_to(source).as_posix()
            dst = destination / rel
            sha = digest(src)
            if dst.exists() and (not dst.is_file() or digest(dst) != sha):
                raise ValueError("Destination contains different input: " + rel)
            dst.parent.mkdir(parents=True, exist_ok=True)
            if not dst.exists():
                shutil.copy2(src, dst)
            copied[rel] = {"sha256": sha, "bytes": src.stat().st_size}
        # Text serializations may refer to profiles and secondary textures. Raster
        # files are opaque; their importer settings are already copied verbatim.
        if path.suffix.lower() in {".mat", ".asset"}:
            data = path.read_bytes()
            if data.startswith(b"%YAML"):
                for guid in re.findall(rb"guid: ([a-f0-9]{32})", data):
                    key = guid.decode("ascii")
                    if key in index:
                        pending.append(index[key])
                    else:
                        unresolved.add(key)  # Package shaders/resources resolve via the host manifest.
    clone_plan = json.loads(json.dumps(plan))
    clone_plan["projectRoot"] = destination.as_posix()
    clone_plan["batchId"] = batch_id
    # Keep fork proposal requests without requiring production containers in the
    # preview host. Apply remains impossible while rows/actions are unreviewed.
    plan_out = report_path.with_name(report_path.stem + "-plan.json")
    if plan_out.exists():
        raise FileExistsError(plan_out)
    report_path.parent.mkdir(parents=True, exist_ok=True)
    plan_out.write_text(json.dumps(clone_plan, ensure_ascii=False, indent=2), encoding="utf-8")
    report = {"sourceProject": source.as_posix(), "project": destination.as_posix(),
              "sourcePlan": plan_path.resolve().as_posix(), "sourcePlanSha256": digest(plan_path),
              "previewPlan": plan_out.as_posix(), "files": copied,
              "fileCount": len(copied), "bytes": sum(v["bytes"] for v in copied.values()),
              "packageOrUnresolvedGuids": sorted(unresolved),
              "limitation": "Material inputs only. No reference rewrite or model import validation."}
    report_path.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    return report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--plan", type=Path, required=True)
    parser.add_argument("--source", type=Path, required=True)
    parser.add_argument("--destination", type=Path, required=True)
    parser.add_argument("--report", type=Path, required=True)
    parser.add_argument("--batch-id", required=True)
    args = parser.parse_args()
    report = clone(args.plan, args.source, args.destination, args.report, args.batch_id)
    print(json.dumps({key: report[key] for key in ("fileCount", "bytes", "previewPlan")}, ensure_ascii=False))


if __name__ == "__main__":
    main()
