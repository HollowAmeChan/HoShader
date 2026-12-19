"""Check the files that actually enter the HoUrpExtension installer. No Unity import needed."""

import argparse
from collections import defaultdict
import graphlib
import json
from pathlib import Path, PurePosixPath
import posixpath
import re
import subprocess
import sys
import tarfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / ".github/scripts"))
import build_release  # noqa: E402

PACKAGE = "com.hoshader.urp-extension"
ENGINE_INCLUDES = {"UnityRayTracingMeshUtils.cginc", "UnityRayQuery.cginc"}
SHADERS = {".shader", ".hlsl", ".hlsli", ".compute", ".raytrace", ".cginc"}
YAML = {".asset", ".meta", ".mat", ".prefab", ".unity", ".shadervariants"}
INCLUDE = re.compile(r'^\s*#\s*include(?:_with_pragmas)?\s*["<]([^">]+)[">]', re.M)
GUID = re.compile(r"\bguid:\s*([0-9a-f]{32})\b")
CS_COMMENTS_AND_STRINGS = re.compile(r'/\*.*?\*/|//[^\n]*|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"', re.S)
TYPE = re.compile(r"\b(?:class|struct|enum|interface)\s+((?:Ho|IHo|WeightedOIT)\w+)")
OLD_EXECUTION = re.compile(r"\boverride\s+void\s+(?:Execute|Configure|OnCameraSetup|OnCameraCleanup|SetupRenderPasses)\s*\(")
SYSTEMS = {"Core", "Surfaces", "Lighting", "RayTracing", "World", "Characters", "Transparency"}


def source_files(worktree=False):
    args = ["git", "-C", str(ROOT), "ls-files", "-z", "--cached"]
    if worktree:
        args += ["--others", "--exclude-standard"]
    names = subprocess.check_output(args).decode().rstrip("\0").split("\0")
    return build_release.collect_package(ROOT, "HoUrpExtension", names, worktree)


def archive_files(path):
    with tarfile.open(path, "r:gz") as archive:
        return {item.name.removeprefix("package/"): archive.extractfile(item).read()
                for item in archive if item.isfile()}


def check_imports(files):
    errors = []
    manifest = json.loads(files["package.json"].decode("utf-8-sig"))
    if manifest["name"] != PACKAGE:
        errors.append("Unexpected package identity")
    allowed = set(manifest["dependencies"]) | {PACKAGE}
    assets = {}
    for name, data in files.items():
        path = PurePosixPath(name)
        if any(p.endswith("~") for p in path.parts):
            continue
        if path.parts[0] in {"Tests", "Tests.meta", "Tools", "Tools.meta"}:
            errors.append(f"Source-only file in installer: {name}")
        if name.endswith(".meta"):
            m = re.search(rb"^guid: ([0-9a-f]{32})\b", data, re.M)
            if not m:
                errors.append(f"Missing GUID: {name}")
                continue
            guid = m[1].decode()
            if guid in assets:
                errors.append(f"Duplicate GUID: {name} and {assets[guid]}")
            assets[guid] = name
        elif name + ".meta" not in files:
            errors.append(f"Missing .meta: {name}")

    for name, data in files.items():
        suffix = PurePosixPath(name).suffix
        if suffix in YAML:
            for guid in GUID.findall(data.decode("utf-8-sig", errors="ignore")):
                if guid not in assets and not guid.startswith("0000000000000000"):
                    errors.append(f"{name}: unresolved asset GUID {guid}")
        elif suffix in SHADERS:
            for header in INCLUDE.findall(data.decode("utf-8-sig")):
                if header in ENGINE_INCLUDES:
                    continue
                if header.startswith("Packages/"):
                    _, package, relative = header.split("/", 2)
                    if package not in allowed:
                        errors.append(f"{name}: undeclared dependency {package}")
                    if package != PACKAGE:
                        continue
                else:
                    relative = posixpath.normpath(posixpath.join(posixpath.dirname(name), header))
                if relative not in files:
                    errors.append(f"{name}: missing include {header}")
    return errors


def module(name, detailed):
    parts = PurePosixPath(name).parts[1:]
    return "/".join(parts[:2]) if detailed and len(parts) > 2 and parts[0] in SYSTEMS else parts[0]


def check_runtime(files):
    # Fast source guard for uniquely named project types, including those used without
    # using directives. Compilation and rendering tests cover the actual C# semantics.
    errors = []
    types = defaultdict(set)
    identifiers = {}
    for name, data in files.items():
        if not name.startswith("Runtime/") or not name.endswith(".cs"):
            continue
        code = CS_COMMENTS_AND_STRINGS.sub(" ", data.decode("utf-8-sig"))
        if OLD_EXECUTION.search(code):
            errors.append(f"{name}: renderer pass must use RecordRenderGraph")
        for typename in TYPE.findall(code):
            types[typename].add(name)
        identifiers[name] = set(re.findall(r"\b[A-Za-z_]\w*", code))

    for detailed in (False, True):
        edges = defaultdict(set)
        reasons = {}
        for name, words in identifiers.items():
            source = module(name, detailed)
            for word in sorted(words.intersection(types)):
                targets = {module(item, detailed) for item in types[word]}
                if len(targets) != 1 or source in targets:
                    continue
                target = targets.pop()
                edges[source].add(target)
                reasons[source, target] = f"{name} uses {word}"
        try:
            graphlib.TopologicalSorter(edges).prepare()
        except graphlib.CycleError as exc:
            path = list(reversed(exc.args[1]))
            details = "\n".join(reasons[a, b] for a, b in zip(path, path[1:]))
            errors.append(f"Runtime dependency cycle: {' -> '.join(path)}\n{details}")
    return errors


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sources = parser.add_mutually_exclusive_group()
    sources.add_argument("--archive", type=Path, help="Verify an actual .tgz")
    sources.add_argument("--worktree", action="store_true", help="Also include local untracked files")
    opts = parser.parse_args()
    files = archive_files(opts.archive) if opts.archive else source_files(opts.worktree)
    errors = check_imports(files) + check_runtime(files)
    if errors:
        raise SystemExit("\n".join(errors))
    print(f"Verified {len(files)} installer files, asset references, shader includes and runtime dependencies.")


if __name__ == "__main__":
    main()
