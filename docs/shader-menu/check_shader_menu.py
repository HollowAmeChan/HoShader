#!/usr/bin/env python3
"""Read-only public Shader menu contract and stale-reference checks."""

from __future__ import annotations

import argparse
import json
import os
from pathlib import Path
import re
import subprocess


HERE = Path(__file__).resolve().parent
CODE_SUFFIXES = {".cs", ".py", ".shader", ".hlsl", ".shadergraph"}


def read_text(path: Path) -> str:
    data = path.read_bytes()
    if data.startswith((b"\xff\xfe", b"\xfe\xff")):
        return data.decode("utf-16")
    # Some existing pipeline sources use local ANSI comments. Preserve every
    # ASCII shader identifier without rewriting or normalising those files.
    return data.decode("utf-8-sig", errors="surrogateescape")


def shader_name(text: str) -> str | None:
    match = re.search(r'^\s*Shader\s+"([^"]+)"', text, re.MULTILINE)
    return match[1] if match else None


def public_shader_name(path: Path) -> str | None:
    if path.suffix == ".shader":
        value = shader_name(read_text(path))
    elif path.suffix == ".shadergraph":
        paths = re.findall(r'"m_Path"\s*:\s*"([^"]*)"', read_text(path))
        if len(paths) != 1:
            raise ValueError(f"ShaderGraph must declare one visible m_Path: {path}")
        value = paths[0].rstrip("/") + "/" + path.stem
    else:
        return None
    return value if value and not value.startswith("Hidden/") else None


def identifier_pattern(name: str) -> re.Pattern:
    # Exclude an old public name inside an unrelated Hidden/... identifier.
    # Allow /Pass at the right so public UsePass references are checked too.
    return re.compile(r"(?<![A-Za-z0-9_/])" + re.escape(name) + r"(?![A-Za-z0-9_])")


def excluded(path: Path, root: Path, contract: dict) -> bool:
    relative = path.relative_to(root)
    return (bool(set(relative.parts) & set(contract["excludedParts"]))
            or any(relative.as_posix().startswith(prefix) for prefix in contract["retiredPaths"])
            or path.name in contract["retiredFiles"])


def source_files(root: Path, contract: dict):
    if (root / ".git").exists():
        tracked = subprocess.check_output(["git", "-C", str(root), "ls-files", "-z", "--cached", "--others", "--exclude-standard"])
        candidates = [root / name for name in tracked.decode("utf-8").split("\0") if name]
    else:
        candidates = []
    for directory, directories, files in ([] if candidates else os.walk(root)):
        directories[:] = [name for name in directories if name not in set(contract["excludedParts"]) | {"UnityProject", "PackageCache", "__pycache__"}
                          and not excluded(Path(directory) / name, root, contract)]
        candidates.extend(Path(directory) / name for name in files)
    for path in candidates:
        if not path.is_file() or excluded(path, root, contract):
            continue
        relative = path.relative_to(root)
        if path.suffix in CODE_SUFFIXES:
            yield path
        elif path.name in {"MaterialContract.json", "EndfieldTextureRegistry.json"}:
            yield path
        elif relative.as_posix() == "docs/material-platform/contract.json":
            yield path


def stale_references(text: str, previous_names: list[str]) -> list[str]:
    return [name for name in previous_names if name in text and identifier_pattern(name).search(text)]


def verify_declaration(root: Path, path_string: str, name: str, guid: str | None) -> list[str]:
    path = root / path_string
    if not path.is_file():
        return [f"Missing shader declaration: {path}"]
    errors = []
    if public_shader_name(path) != name:
        errors.append(f"Shader menu mismatch: {path}: expected {name}")
    if guid:
        meta = path.with_name(path.name + ".meta")
        match = re.search(r"^guid: ([0-9a-f]+)\r?$", read_text(meta), re.MULTILINE) if meta.is_file() else None
        if match is None or match[1] != guid:
            errors.append(f"Shader GUID changed or missing: {meta}")
    return errors


def check(shader_root: Path, ho_tools_root: Path | None = None, mmd_source_root: Path | None = None,
          pipeline_root: Path | None = None) -> dict:
    contract = json.loads((HERE / "contract.json").read_text(encoding="utf-8"))
    errors = []
    registered = {}
    names = set()
    previous = [entry["previousName"] for entry in contract["shaders"] + contract["externalMmdShaders"]
                if entry.get("previousName")]
    for entry in contract["shaders"]:
        name = entry["name"]
        if not name.startswith(contract["menuRoot"]) or name in names:
            errors.append(f"Invalid or duplicate contracted menu name: {name}")
        names.add(name)
        for declaration in entry["declarations"]:
            registered[declaration["path"]] = name
            errors.extend(verify_declaration(shader_root, declaration["path"], name, declaration.get("guid")))
        for fixture in entry.get("fixtureDeclarations", []):
            errors.extend(verify_declaration(shader_root, fixture, name, None))

    discovered = {}
    checked_sources = 0
    roots = [shader_root] + ([ho_tools_root] if ho_tools_root and ho_tools_root.is_dir() else [])
    if pipeline_root and pipeline_root.is_dir():
        roots.append(pipeline_root)
        mmd_template = pipeline_root / "Tools~/MmdStages/Unity"
        if mmd_template.is_dir():
            for entry in contract["externalMmdShaders"]:
                errors.extend(verify_declaration(mmd_template, entry["path"], entry["name"], entry.get("guid")))
    for root in roots:
        for path in source_files(root, contract):
            checked_sources += 1
            text = read_text(path)
            for old in stale_references(text, previous):
                errors.append(f"Retired public Shader identifier {old}: {path}")
            if re.search(r'"HoShader/"\s*\+|HoShader/\{(?:family|item\.targetFamily)\}', text):
                errors.append(f"Retired dynamic Shader naming expression: {path}")
            if path.suffix not in {".shader", ".shadergraph"} or any(part.endswith("~") for part in path.relative_to(root).parts):
                continue
            name = public_shader_name(path)
            if name:
                if root != shader_root:
                    errors.append(f"Uncontracted public Shader in optional tools: {path}: {name}")
                elif registered.get(path.relative_to(shader_root).as_posix()) != name:
                    errors.append(f"Uncontracted public Shader: {path}: {name}")
                if name in discovered:
                    errors.append(f"Duplicate active public Shader name {name}: {discovered[name]} and {path}")
                discovered[name] = str(path)

    if mmd_source_root:
        for entry in contract["externalMmdShaders"]:
            errors.extend(verify_declaration(mmd_source_root, entry["path"], entry["name"], entry.get("guid")))
        for path in source_files(mmd_source_root, contract):
            checked_sources += 1
            for old in stale_references(read_text(path), previous):
                errors.append(f"Retired public Shader identifier {old}: {path}")

    return {"passed": not errors, "publicPackageShaders": len(discovered),
            "externalMmdShaders": len(contract["externalMmdShaders"]) if mmd_source_root else 0,
            "sourceFilesChecked": checked_sources, "errors": errors}


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--shader-root", type=Path, default=HERE.parents[1])
    parser.add_argument("--ho-tools-root", type=Path)
    parser.add_argument("--mmd-source-root", type=Path, help="Optional project-local MMD tool owner containing Runtime/ and Editor/")
    parser.add_argument("--pipeline-root", type=Path, help="Optional Ho render-pipeline adapters; defaults to a sibling checkout when present")
    args = parser.parse_args()
    tools = args.ho_tools_root or args.shader_root.parent / "HoUnityTools"
    pipeline = args.pipeline_root or args.shader_root.parent / "lilToon-URP-Extensions"
    result = check(args.shader_root.resolve(), tools.resolve(), args.mmd_source_root.resolve() if args.mmd_source_root else None,
                   pipeline.resolve() if pipeline.is_dir() else None)
    print(json.dumps(result, ensure_ascii=True, indent=2))
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
