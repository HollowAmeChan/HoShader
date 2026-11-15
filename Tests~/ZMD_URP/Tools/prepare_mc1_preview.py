"""Prepare the user's local MC1 dependency and exact disabled-import manifest.

No Unity, game, UI or simulation is started. Default mode prints the plan.
Use --install explicitly to copy files into the isolated preview project.
"""
import argparse
import hashlib
import json
import shutil
from pathlib import Path


def relative_actor_path(path):
    root, separator, relative = path.partition("/")
    if root != "chr_0003_endminf_uimodel":
        raise ValueError(f"Unexpected source actor path: {path}")
    return relative if separator else ""


def flatten(value, path=""):
    if isinstance(value, dict):
        if "$ref" in value:
            return [{"path": path, "kind": "reference", "value": value["$ref"], "fileId": value["$file"]}]
        rows = []
        for key, item in value.items():
            if not path and key in ("m_GameObject", "m_Script", "m_Enabled", "m_Name"):
                continue
            rows.extend(flatten(item, f"{path}.{key}" if path else key))
        return rows
    if isinstance(value, list):
        rows = [{"path": path, "kind": "array", "value": str(len(value)), "fileId": 0}]
        for index, item in enumerate(value):
            rows.extend(flatten(item, f"{path}.Array.data[{index}]"))
        return rows
    if isinstance(value, bool):
        kind, literal = "boolean", str(value).lower()
    elif isinstance(value, (float, int)):
        kind, literal = "number", repr(value)
    elif isinstance(value, str):
        kind, literal = "string", value
    else:
        raise ValueError(f"Unsupported exact source value at {path}: {value!r}")
    return [{"path": path, "kind": kind, "value": literal, "fileId": 0}]


def build_manifest(source):
    records = []
    references = {}
    for cloth in source["cloths"]:
        for bone in cloth["bones"] + cloth["roots"]:
            if bone["pathId"] != "0":
                old = references.setdefault(bone["pathId"], bone["path"])
                if old != bone["path"]:
                    raise ValueError("Conflicting source Transform identity")
        for dependency in cloth["dependencies"].values():
            records.append({"pathId": dependency["pathId"], "className": dependency["className"],
                            "assetName": dependency["data"]["m_Name"], "hostPath": "", "parentPath": "",
                            "isComponent": False, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "scale": [1, 1, 1],
                            "fields": flatten(dependency["data"])})
        host = cloth["host"]
        records.append({"pathId": cloth["pathId"], "className": "MagicaBoneCloth", "assetName": cloth["name"],
                        "hostPath": relative_actor_path(host["path"]), "parentPath": relative_actor_path(host["parentPath"]),
                        "isComponent": True, "position": host["position"], "rotation": host["rotation"], "scale": host["scale"],
                        "fields": flatten(cloth["serialized"])})
    for collider in source["colliders"]:
        host = collider["host"]
        records.append({"pathId": collider["pathId"], "className": "MagicaCapsuleCollider", "assetName": collider["name"],
                        "hostPath": relative_actor_path(host["path"]), "parentPath": relative_actor_path(host["parentPath"]),
                        "isComponent": True, "position": host["position"], "rotation": host["rotation"], "scale": host["scale"],
                        "fields": flatten(collider["serialized"])})
    ids = [record["pathId"] for record in records]
    if len(set(ids)) != len(ids) or len(records) != 23:
        raise ValueError("Expected exactly five triples of original data assets plus eight components")
    declared = set(ids) | set(references) | {"0"}
    for record in records:
        for field in record["fields"]:
            if field["kind"] == "reference" and (field["fileId"] != 0 or field["value"] not in declared):
                raise ValueError(f"Unresolved source reference: {record['assetName']} {field}")
    return {"schema": "endfield-mc1-disabled-import-v1", "sourceCab": source["sourceCab"],
            "sourceBundleDirectory": source["sourceBundles"], "disabledImportOnly": True,
            "gameOnlyFields": source["gameOnlyRuntimeFields"], "records": records,
            "transforms": [{"pathId": key, "path": value} for key, value in sorted(references.items())]}


def main():
    tests = Path(__file__).resolve().parents[1]
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", type=Path, default=tests / "UnityProject")
    parser.add_argument("--source-manifest", type=Path, default=tests / "Research/MC1Integration_20261115/endminf-mc1-prepared.json")
    parser.add_argument("--plugin", type=Path, default=Path(r"D:\Unity_Project\Warudo\Assets\Warudo\Plugins\MagicaCloth"))
    parser.add_argument("--resources", type=Path, default=Path(r"D:\Unity_Project\Warudo\Assets\MagicaCloth\Res"))
    parser.add_argument("--manifest-output", type=Path, help="Explicit output outside the Unity project is permitted in plan mode")
    parser.add_argument("--install", action="store_true", help="Explicitly copy the local dependency and input manifest into the isolated project")
    args = parser.parse_args()
    project = args.project.resolve()
    source_file = args.source_manifest.resolve()
    source = json.loads(source_file.read_text(encoding="utf-8-sig"))
    manifest = build_manifest(source)
    manifest["sourceManifestPath"] = str(source_file)
    manifest["sourceManifestSha256"] = hashlib.sha256(source_file.read_bytes()).hexdigest().upper()
    destination = project / "Assets/EndfieldLocalThirdParty/MagicaCloth1"
    output = args.manifest_output.resolve() if args.manifest_output else project / "Assets/EndfieldLocal/MC1/endminf-mc1-import.json"
    if not (args.plugin / "MagicaCloth.asmdef").is_file() or not args.resources.is_dir():
        raise FileNotFoundError("The local MC1 source or resources are missing")
    plan = {"install": args.install, "pluginSource": str(args.plugin), "resourcesSource": str(args.resources),
            "destination": str(destination), "manifest": str(output), "records": len(manifest["records"]),
            "transformReferences": len(manifest["transforms"]), "componentState": "disabled",
            "buildOrSimulation": False, "gameOnlyFields": manifest["gameOnlyFields"]}
    if args.install:
        if not (project / "ProjectSettings/ProjectVersion.txt").is_file():
            raise ValueError("Install target must be an existing isolated Unity project")
        if destination.exists() and any(destination.iterdir()):
            raise FileExistsError(f"Preserve existing local dependency: {destination}")
        files = list(args.plugin.rglob("*"))
        copied = 0
        for file in files:
            if not file.is_file():
                continue
            relative = file.relative_to(args.plugin)
            normalized = relative.as_posix()
            if normalized.startswith("Scripts/Core/Test/") or normalized == "Scripts/Core/Test.meta" or ".git" in relative.parts:
                continue
            target = destination / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(file, target)
            copied += 1
        shutil.copytree(args.resources, destination / "Res")
        resource_meta = args.resources.with_suffix(".meta")
        if resource_meta.is_file():
            shutil.copy2(resource_meta, destination / "Res.meta")
        plan["copiedPluginFiles"] = copied
    elif args.manifest_output and output.is_relative_to(project):
        raise ValueError("Plan mode cannot write into the Unity project; use --install explicitly")
    if args.install or args.manifest_output:
        output.parent.mkdir(parents=True, exist_ok=True)
        output.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
        plan["manifestSha256"] = hashlib.sha256(output.read_bytes()).hexdigest().upper()
    print(json.dumps(plan, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
