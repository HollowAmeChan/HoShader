"""Check the files that actually enter the HoUrpExtension installer. No Unity import needed."""

import argparse
from collections import defaultdict
import graphlib
import hashlib
import json
from pathlib import Path, PurePosixPath
import posixpath
import re
import sys
import tarfile
from urllib.parse import unquote, urlsplit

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
# Keep the rejection list outside the package. The original MIT credit is mandatory.
ORIGINAL_CREDIT = "Copyright (c) 2026 lilToon URP Extensions contributors"
RETIRED = re.compile(r"liltoon|lilxyzw|(?:^|[^a-z0-9])lil(?:[._/-]|urp)|"
                     r"DebugHUD|ScreenProcess|ImageProcess|HoCharacterShadow(?:RendererFeature|Volume)|"
                     r"(?:^|[^a-z])SSGI\b|"
                     r"\bFormerlySerializedAs\b|(?<![\w:])[a-z]:[\\/](?!/)", re.I | re.M)
SYSTEMS = {"Core", "Surfaces", "Lighting", "RayTracing", "World", "Characters", "Transparency"}
GUIDES = {"README.md", "CHANGELOG.md", "Third Party Notices.md",
          "Documentation~/Renderer.md", "Documentation~/Post.md", "Documentation~/Output.md"}


def source_files(worktree=False):
    names, restore_lf = build_release.release_inputs(ROOT, worktree)
    return build_release.collect_package(ROOT, "HoUrpExtension", names, worktree, restore_lf)


def archive_files(path):
    files = {}
    with tarfile.open(path, "r:gz") as archive:
        for item in archive:
            if item.isdir():
                continue
            name = PurePosixPath(item.name)
            if (not item.isfile() or not item.name.startswith("package/") or ".." in name.parts
                    or "\\" in item.name or item.name != name.as_posix()):
                raise ValueError(f"Invalid package entry: {item.name}")
            relative = name.relative_to("package").as_posix()
            if relative in files:
                raise ValueError(f"Duplicate package entry: {relative}")
            files[relative] = archive.extractfile(item).read()
    return files


def check_names(files):
    errors = []
    for name, payload in files.items():
        if RETIRED.search(name):
            errors.append(f"Retired identifier or machine path in filename: {name}")
        if b"\0" in payload[:1024]:
            continue
        source = payload.decode("utf-8-sig", errors="replace")
        if name == "LICENSE":
            source = source.replace(ORIGINAL_CREDIT, "", 1)
        match = RETIRED.search(source)
        if match:
            errors.append(f"{name}: retired identifier or machine path {match[0].strip()}")
    return errors


def check_docs(files):
    errors = []
    for name in sorted(GUIDES):
        if not files.get(name, b"").strip():
            errors.append(f"Missing or empty package guide: {name}")
            continue
        for link in re.findall(r"\]\(([^)]+)\)", files[name].decode("utf-8-sig")):
            url = urlsplit(link)
            if url.scheme in ("https", "http") or not url.path:
                continue
            target = posixpath.normpath(posixpath.join(posixpath.dirname(name), unquote(url.path)))
            if url.scheme or url.netloc or target not in files:
                errors.append(f"{name}: unresolved package link {link}")
    return errors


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
            if path.parts[0] != "Documentation~":
                errors.append(f"Unexpected auxiliary directory: {name}")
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


def check_batch(folder, config, manifest):
    """Read each tarball after generation, before the release page is created."""
    batch = manifest["version"]
    if manifest["release_tag"] != "v" + batch or manifest["repository"] != config["repository"]:
        raise ValueError("Release repository or tag disagrees with the date batch")
    expected_paths = sorted(x["path"] for x in config["packages"])
    if sorted(p["path"] for p in manifest["packages"]) != expected_paths:
        raise ValueError("The release is missing a configured package or includes an unexpected one")
    checksums = {"release-manifest.json": hashlib.sha256((folder / "release-manifest.json").read_bytes()).hexdigest()}
    extension = None
    for item in manifest["packages"]:
        name = item["name"]
        filename = f"{name}-{batch}.tgz"
        if not re.fullmatch(r"[a-z0-9_.-]+-\d{8}-\d{6}\.tgz", filename) or filename in checksums:
            raise ValueError(f"Invalid or repeated package name: {filename}")
        for artifact in item["artifacts"]:
            file = artifact["file"]
            if file not in {filename, filename[:-4] + ".unitypackage"} or file in checksums:
                raise ValueError(f"Unexpected installer name: {file}")
            data = (folder / file).read_bytes()
            checksums[file] = hashlib.sha256(data).hexdigest()
            if artifact["sha256"] != checksums[file] or artifact["bytes"] != len(data):
                raise ValueError(f"Installer checksum or size mismatch: {file}")
        if filename not in checksums:
            raise ValueError(f"Missing tarball: {filename}")
        files = archive_files(folder / filename)
        package = json.loads(files["package.json"].decode("utf-8-sig"))
        metadata = json.loads(files["version_info.json"].decode("utf-8-sig"))
        if (package["name"] != name or metadata["package_name"] != name
                or package["version"] != item["package_version"]
                or package["version"] != metadata["package_version"]
                or package.get("dependencies", {}) != item["dependencies"]
                or item["content_sha256"] != metadata["content_sha256"]):
            raise ValueError(f"{name}: inconsistent Unity package manifest")
        for key in ("version", "release_tag", "release_name", "repository", "commit"):
            if manifest[key] != metadata[key]:
                raise ValueError(f"{name}: batch mismatch for {key}")
        if name == PACKAGE:
            extension = files
    # Older releases predate the standalone skill archive.
    if "skills" in manifest:
        build_release.skills_release.verify(folder, manifest)
        skills = manifest["skills"]
        checksums[skills["file"]] = skills["sha256"]
    actual = (folder / "SHA256SUMS.txt").read_text(encoding="utf-8").splitlines()
    if sorted(actual) != sorted(f"{digest}  {file}" for file, digest in checksums.items()):
        raise ValueError("SHA256SUMS does not match the installers and release manifest")
    shipped = {p.name for p in folder.iterdir() if p.suffix in {".tgz", ".unitypackage", ".zip"}}
    if shipped != checksums.keys() - {"release-manifest.json"}:
        raise ValueError("Release directory contains an unexpected installer")
    if extension is None:
        raise ValueError("Expected HoUrpExtension on the same release page")
    return extension


def release_files(folder):
    config = json.loads((ROOT / ".github/release-config.json").read_text(encoding="utf-8-sig"))
    manifest = json.loads((folder / "release-manifest.json").read_text(encoding="utf-8-sig"))
    files = check_batch(folder, config, manifest)
    expected = source_files(manifest["source_mode"] == "worktree")
    if files.keys() != expected.keys() or any(data != expected[name] for name, data in files.items()
                                              if name != "version_info.json"):
        raise ValueError("Extension payload differs from the current checkout")
    print(f"Verified {len(config['packages'])} installers for {manifest['release_tag']}.")
    return files


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sources = parser.add_mutually_exclusive_group()
    sources.add_argument("--release", type=Path, help="Verify one generated release directory against this checkout")
    sources.add_argument("--archive", type=Path, help="Verify an actual .tgz")
    sources.add_argument("--worktree", action="store_true", help="Also include local untracked files")
    opts = parser.parse_args()
    if opts.release:
        files = release_files(opts.release)
    else:
        files = archive_files(opts.archive) if opts.archive else source_files(opts.worktree)
    errors = check_names(files) + check_docs(files) + check_imports(files) + check_runtime(files)
    if errors:
        raise SystemExit("\n".join(errors))
    print(f"Verified {len(files)} installer files, guides, asset references, shader includes and runtime dependencies.")


if __name__ == "__main__":
    main()
