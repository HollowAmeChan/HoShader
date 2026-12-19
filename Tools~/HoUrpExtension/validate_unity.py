"""Run the extension in a disposable Unity 6.3 HoURP project on Windows."""
import argparse
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import shutil
import subprocess
import sys
import tarfile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
FIXTURES = ROOT / "Tests~/HoUrpExtension"
PACKAGE = "com.hoshader.urp-extension"
PIPELINE = "com.unity.render-pipelines.universal"
CONFIG = PIPELINE + "-config"
CLOTH = "com.hoshader.cloth-urp"
HAIR = "com.hoshader.hair-urp"
GROUPS = {
    "camera": ("CameraBoundaryProbe.Run", 68, 24),
    "scale": ("CameraScaleProbe.Run", 478, 37),
    "history": ("TemporalBoundaryProbe.Run", 146, 4),
    "shadows": ("ShadowBoundaryProbe.Run", 29, 26),
}


def run(command, *, env=None, log=None):
    print("Running", (log.name if log else command[1]), flush=True)
    completed = subprocess.run([str(p) for p in command], env=env, timeout=3600,
                               capture_output=True, text=True, encoding="utf-8", errors="replace",
                               creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
    if completed.returncode:
        raise RuntimeError(f"Exit {completed.returncode}. See {log or command[0]}\n"
                           f"{completed.stdout[-1000:]}\n{completed.stderr[-1000:]}")
    return completed.stdout


def installed_editor(version):
    info = json.loads(run(["unity", "editors", "--installed", "--format", "json"]))
    for item in info["data"]["items"]:
        if item["version"] == version and Path(item["location"]).is_file():
            return Path(item["location"])
    raise RuntimeError(f"Unity {version} must already be installed.")


def template(editor, version, project):
    # Use the installed editor's untouched settings. Let Unity resolve packages for this editor. Avoid
    # registering a temporary project with Hub or copying a user's scene data.
    templates = editor.parent / "Data/Resources/PackageManager/ProjectTemplates"
    source, = templates.glob("com.unity.template.3d-cross-platform-*.tgz")
    prefix = "package/ProjectData~/"
    with tarfile.open(source, "r:gz") as archive:
        for member in archive:
            if not member.isfile() or not member.name.startswith(prefix):
                continue
            relative = member.name[len(prefix):]
            if not (relative.startswith(("Assets/Settings/", "ProjectSettings/")) or
                    relative == "Assets/Settings.meta"):
                continue
            dest = project / PurePosixPath(relative)
            if not dest.resolve().is_relative_to(project):
                raise ValueError(f"Invalid template path {relative}")
            dest.parent.mkdir(parents=True, exist_ok=True)
            with archive.extractfile(member) as src, dest.open("xb") as out:
                shutil.copyfileobj(src, out)
    for path in ["Assets/Settings/PC_RPAsset.asset", "ProjectSettings/GraphicsSettings.asset"]:
        if not (project / path).is_file():
            raise FileNotFoundError(path)
    (project / "Packages").mkdir()
    (project / "ProjectSettings/ProjectVersion.txt").write_text(f"m_EditorVersion: {version}\n", encoding="utf-8")
    (project / "HoValidationHost.txt").write_text("Disposable HoUrpExtension test host\n", encoding="utf-8")
    shutil.copytree(FIXTURES / "Bootstrap", project / "Assets/Editor/Bootstrap")


def dependency(project, source, expected, archives, *, tests=False):
    source = source.resolve(strict=True)
    if source.is_dir():
        info = json.loads((source / "package.json").read_text(encoding="utf-8-sig"))
    else:
        with tarfile.open(source, "r:gz") as archive:
            info = json.loads(archive.extractfile("package/package.json").read().decode("utf-8-sig"))
    if info["name"] != expected:
        raise ValueError(f"Expected {expected}, got {info['name']}")
    print(f"Using {expected}@{info['version']} from {source}", flush=True)
    if source.is_dir():
        if project.is_relative_to(source):
            raise ValueError("Output directory cannot be inside a package.")
        ignore = [".git", ".github", ".vs", ".vscode", "*~", "__pycache__"]
        if not tests:
            ignore += ["Tests", "Tests.meta"]
        shutil.copytree(source, project / "Packages" / expected, ignore=shutil.ignore_patterns(*ignore))
    else:
        archives[expected] = source


def install(editor, project, archives, stage):
    if not archives:
        return
    folder = project.parent
    paths = folder / f"{stage}.txt"
    paths.write_text("".join(str(p) + "\n" for p in archives.values()), encoding="utf-8")
    log = folder / f"{stage}.log"
    # unity run adds -quit. UPM must finish its async request before the installer exits.
    run([editor, "-batchmode", "-force-d3d12", "-projectPath", project, "-executeMethod",
         "HoValidationInstaller.Install", "-logFile", log],
        env={**os.environ, "HO_VALIDATION_ARCHIVES": str(paths)}, log=log)
    manifest = json.loads((project / "Packages/manifest.json").read_text(encoding="utf-8-sig"))
    for name, path in archives.items():
        value = manifest["dependencies"].get(name, "")
        if not value.startswith("file:") or (project / "Packages" / value[5:]).resolve() != path:
            raise RuntimeError(f"UPM did not install the requested {name}. See {log}")


def bootstrap(args):
    if os.name != "nt" or not args.version.startswith("6000.3."):
        raise RuntimeError("Use Windows and Unity 6000.3.")
    editor = installed_editor(args.version)
    project = args.out / "Project"
    if any((parent / "ProjectSettings/ProjectVersion.txt").exists() for parent in args.out.parents):
        raise ValueError("Choose a fresh location outside existing Unity projects.")
    if args.out.is_relative_to(ROOT):
        raise ValueError("Choose an output directory outside the repository.")
    args.out.mkdir(parents=True, exist_ok=False)
    template(editor, args.version, project)
    archives = {}
    dependency(project, args.hourp, PIPELINE, archives)
    dependency(project, args.config, CONFIG, archives)
    if args.source:
        dependency(project, ROOT / "HoUrpExtension", PACKAGE, archives, tests=True)
        dependency(project, ROOT / "Cloth_URP", CLOTH, archives)
        dependency(project, ROOT / "Hair_URP", HAIR, archives)
    else:
        if args.archive.suffix != ".tgz" or not args.archive.is_file():
            raise ValueError("Choose a released HoUrpExtension .tgz archive.")
        dependency(project, args.archive, PACKAGE, archives)
    install(editor, project, archives, "install")
    return editor, project


def method(args, project, label, entry):
    log = args.out / f"{label}.log"
    run(["unity", "run", project, "--editor-version", args.version, "--timeout", 3000,
         "--log-file", log, "--no-tail", "--format", "json", "--", "-force-d3d12",
         "-executeMethod", entry, "-outDir", args.out / label], log=log)


def edit_tests(args, project):
    xml = args.out / "editmode.xml"
    log = args.out / "editmode.log"
    run(["unity", "test", project, "--mode", "EditMode", "--editor-version", args.version,
         "--output", xml, "--timeout", 1800, "--format", "json", "--", "-force-d3d12",
         "-logFile", log], log=log)
    suite = ET.parse(xml).getroot()
    if suite.get("result") != "Passed" or int(suite.get("skipped")) or int(suite.get("passed")) < 202:
        raise RuntimeError(f"Incomplete EditMode run. See {xml}")
    return int(suite.get("passed"))


def compare(actual, expected):
    changed = [k for k in actual.keys() | expected.keys() if actual.get(k) != expected.get(k)]
    if changed:
        raise RuntimeError("Capture differences: " + ", ".join(sorted(changed)))


def graph_tests(args, project, reference):
    checks = 0
    images = {}
    for label, (entry, expected, captures) in GROUPS.items():
        method(args, project, label, entry)
        reports = args.out / label
        rows = (reports / "checks.tsv").read_text(encoding="utf-8-sig").splitlines()[1:]
        if len(rows) != expected or not all(row.startswith("1\t") for row in rows):
            raise RuntimeError(f"Expected {expected} passed assertions in {reports}")
        checks += len(rows)
        files = sorted(reports.glob("*.png"))
        if len(files) != captures:
            raise RuntimeError(f"Expected {captures} PNG files in {reports}")
        for file in files:
            key = f"{label}/{file.name}"
            images[key] = hashlib.sha256(file.read_bytes()).hexdigest()
    if reference:
        compare(images, reference["images"])
    return checks, images


def check_player_log(log):
    # Native resource finalizers can run after the Player probe reports success.
    failures = [line for line in log.read_text(encoding="utf-8", errors="replace").splitlines()
                if "GarbageCollector disposing of " in line]
    if failures:
        raise RuntimeError(f"{len(failures)} undisposed resources in {log}: {failures[0]}")


def player(args, editor, project):
    if not args.source:
        # The installed extension must pass the camera fixtures before a Ho
        # material is installed. Only the Player scene needs a real Cloth surface.
        suffix = args.archive.name.removeprefix(PACKAGE + "-")
        cloth = args.archive.with_name(f"{CLOTH}-{suffix}")
        archives = {}
        dependency(project, cloth, CLOTH, archives)
        install(editor, project, archives, "cloth")
    shutil.copytree(FIXTURES / "Player", project / "Assets/Player")
    method(args, project, "build", "HoPlayerBuilder.Build")
    results = args.out / "player"
    results.mkdir()
    log = results / "player.log"
    run([args.out / "build/HoValidation.exe", "-batchmode", "-force-d3d12",
         "-logFile", log, "-outDir", results], log=log)
    check_player_log(log)
    rows = (results / "player.txt").read_text(encoding="utf-8-sig").splitlines()
    checks = sum(row.startswith("PASS ") for row in rows)
    shaders = sum(row.startswith("PASS Shader ") for row in rows)
    images = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(results.glob("*.png"))}
    expected = {"off", "levels", "region", "raster", "warm", "sampling", "lighting", "disabled"}
    if (checks < 126 or shaders < 95 or set(images) != {f"{key}.png" for key in expected} or
            rows[-1] != f"[HoTest] checks={checks} failed=0"):
        raise RuntimeError(f"Incomplete Windows player run. See {results}")
    return checks, shaders, images


def lighting_bytes(folder):
    data = (folder / "player/lighting.rgba32").read_bytes()
    if len(data) != 256 * 144 * 4:
        raise ValueError(f"Missing pixels in {folder}/player/lighting.rgba32")
    return data


def compare_lighting(actual, expected):
    # Tolerances are for this 256x144 RGBA8 fixture on the same device, in byte units.
    if len(actual) != len(expected) or not actual or len(actual) % 4:
        raise ValueError("Expected matching RGBA8 captures")
    if actual[3::4] != expected[3::4]:
        raise RuntimeError("Lighting alpha changed")
    errors = [abs(a - b) for i, (a, b) in enumerate(zip(actual, expected)) if i % 4 != 3]
    mean, peak = sum(errors) / len(errors), max(errors)
    if mean > 0.1 or peak > 16:
        raise RuntimeError(f"Lighting RGB error exceeds tolerance: mean={mean}, max={peak}")
    return {"mean": mean, "max": peak}


def compare_player(actual, expected):
    # NRD uses unscaled time across frame boundaries. Keep the cross-frame capture
    # and report its exact match separately. All same-frame probes must reproduce.
    def stable(images):
        return {k: v for k, v in images.items() if k != "lighting.png"}

    compare(stable(actual), stable(expected))
    return actual["lighting.png"] == expected["lighting.png"]


def validate(args):
    reference = None
    if args.compare:
        reference = json.loads((args.compare / "results.json").read_text(encoding="utf-8"))
        if not reference.get("images"):
            raise ValueError("Expected previous graph test results.")
        if args.player:
            if not reference.get("player_images"):
                raise ValueError("Player comparison requires a reference built with --player.")
            reference_pixels = lighting_bytes(args.compare)
            if hashlib.sha256(reference_pixels).hexdigest() != reference.get("lighting_sha256"):
                raise ValueError("Reference lighting pixels do not match results.json.")
    editor, project = bootstrap(args)
    shutil.copytree(FIXTURES / "Editor", project / "Assets/Editor/Checks")
    method(args, project, "prepare", "HoValidationRenderer.Prepare")
    results = {"unity": args.version, "source": args.source}
    if args.source:
        results["editmode"] = edit_tests(args, project)
    else:
        results["archive"] = args.archive.name
        results["sha256"] = hashlib.sha256(args.archive.read_bytes()).hexdigest()
    results["checks"], images = graph_tests(args, project, reference)
    results["captures"] = len(images)
    if args.player:
        results["player"], results["shaders"], player_images = player(args, editor, project)
        pixels = lighting_bytes(args.out)
        results["lighting_sha256"] = hashlib.sha256(pixels).hexdigest()
        if reference:
            results["player_temporal_match"] = compare_player(player_images, reference["player_images"])
            results["player_temporal_rgb_error"] = compare_lighting(pixels, reference_pixels)
            results["player_stable_matches"] = len(player_images) - 1
    print(json.dumps(results, indent=2))
    if args.player:
        results["player_images"] = player_images
    results["images"] = images
    (args.out / "results.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", required=True, type=Path, help="New output directory outside this repository")
    parser.add_argument("--version", default="6000.3.15f1", help="Installed Unity Editor version")
    parser.add_argument("--hourp", required=True, type=Path, help="HoURP package directory or tarball")
    parser.add_argument("--config", required=True, type=Path, help="HoURP Config package directory or tarball")
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--source", action="store_true", help="Run embedded sources with EditMode tests, Cloth and Hair")
    mode.add_argument("--archive", type=Path, help="Test a standalone release tarball first")
    parser.add_argument("--compare", type=Path, help="Compare PNGs to results.json from a previous run")
    parser.add_argument("--player", action="store_true", help="Also test a Windows x64 Player with matching Cloth package")
    args = parser.parse_args()
    args.out = args.out.resolve()
    validate(args)


if __name__ == "__main__":
    try:
        main()
    except (OSError, RuntimeError, ValueError, subprocess.TimeoutExpired) as error:
        sys.exit(str(error))
