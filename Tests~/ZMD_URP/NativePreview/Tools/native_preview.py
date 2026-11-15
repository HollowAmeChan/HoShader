#!/usr/bin/env python3
"""CPU-only, explicit external-dataset bootstrap for the native Editor preview.

This tool never starts Unity, attaches to a game, creates a graphics device, or
changes an existing Unity project. `install` requires a new destination.
"""
from __future__ import annotations

import argparse
import copy
import hashlib
import json
import re
import shutil
import sys
from pathlib import Path, PurePosixPath

SOURCE_ROOT = Path(__file__).resolve().parents[1]
REPO_ROOT = SOURCE_ROOT.parents[2]
DATASET_SCHEMA = "endfield-native-preview-external-dataset-v2"
SOURCE_SCHEMA = "endfield-native-preview-source-manifest-v1"
PROJECT_SETTINGS_TARGET = "ProjectSettings/ProjectSettings.asset"


def need(condition, message):
    if not condition:
        raise ValueError(message)


def digest(data):
    return hashlib.sha256(data).hexdigest().upper()


def pin(path):
    path = Path(path).resolve()
    data = path.read_bytes()
    return {"path": str(path), "bytes": len(data), "sha256": digest(data)}


def read_json(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def write_json(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def json_bytes(value):
    return (json.dumps(value, ensure_ascii=False, indent=2) + "\n").encode("utf-8")


def relative_path(value):
    need(isinstance(value, str) and value and "\\" not in value, "A nonempty forward-slash relative path is required.")
    path = PurePosixPath(value)
    need(not path.is_absolute() and not re.match(r"^[A-Za-z]:", value) and ".." not in path.parts and "." not in path.parts, "Unsafe relative path: " + value)
    return path


def within(root, relative):
    root = Path(root).resolve()
    target = root.joinpath(*relative_path(relative).parts).resolve()
    need(target.is_relative_to(root), "Path leaves the declared root: " + str(relative))
    return target


def verify_pin(path, expected):
    actual = pin(path)
    need(actual["bytes"] == expected["bytes"] and actual["sha256"] == expected["sha256"], "Changed file: " + str(path))
    return actual


def require_linear_player_settings(text):
    """Reject missing/ambiguous color space before Unity can create a project."""
    need(isinstance(text, str), "PlayerSettings text is required.")
    need(len(re.findall(r"(?m)^--- !u!129 &1\s*$", text)) == 1
         and len(re.findall(r"(?m)^--- !u!", text)) == 1
         and len(re.findall(r"(?m)^PlayerSettings:\s*$", text)) == 1,
         "A single serialized Unity PlayerSettings object is required.")
    values = re.findall(r"(?m)^[ \t]*m_ActiveColorSpace:[ \t]*([^\r\n]*)$", text)
    need(values == ["1"] and re.search(r"(?m)^  m_ActiveColorSpace: 1\s*$", text),
         "Pinned PlayerSettings must explicitly declare exactly one Linear m_ActiveColorSpace: 1.")
    return "Linear"


def project_configuration(player_settings_file):
    return {"schema": "endfield-native-preview-project-configuration-v1",
            "requiredColorSpace": "Linear", "playerSettingsTarget": PROJECT_SETTINGS_TARGET,
            "playerSettingsFile": player_settings_file,
            "editorQualityPlatformDefaults": "EmptyMapKeepCurrentQualityAndLevels",
            "initialImportOwnership": "ExactPreparedInputsNoRepinDuringRendering"}


def normalize_editor_quality_settings(data):
    """Match Unity 6000.3.15f1's observed Editor-only platform-map migration.

    Keep current quality, every level and every pipeline/resource byte. The
    template's unused per-platform defaults are the sole authored projection.
    No installed project is edited or repinned after Unity starts.
    """
    text = data.decode("utf-8-sig")
    need(len(re.findall(r"(?m)^--- !u!47 &1\s*$", text)) == 1
         and len(re.findall(r"(?m)^QualitySettings:\s*$", text)) == 1,
         "A serialized Unity QualitySettings object is required.")
    need(len(re.findall(r"(?m)^  m_CurrentQuality: [0-9]+\s*$", text)) == 1,
         "Explicit Editor current quality is required.")
    pattern = r"(?m)^  m_PerPlatformDefaultQuality:(?:[ \t]*\{\})?[ \t]*(?:\r?\n(?:    [^\r\n]*\r?\n)*)?"
    matches = list(re.finditer(pattern, text))
    need(len(matches) == 1, "Exactly one quality platform-default map is required.")
    newline = "\r\n" if "\r\n" in text else "\n"
    changed = text[:matches[0].start()] + "  m_PerPlatformDefaultQuality: {}" + newline + text[matches[0].end():]
    return changed.encode("utf-8")


def audit_source():
    manifest_path = SOURCE_ROOT / "source-manifest.json"
    manifest = read_json(manifest_path)
    need(manifest.get("schema") == SOURCE_SCHEMA, "Unexpected source manifest schema.")
    names = set()
    for row in manifest["files"]:
        need(row["path"] not in names, "Duplicate source manifest path.")
        names.add(row["path"])
        verify_pin(within(SOURCE_ROOT, row["path"]), row)
    for row in manifest.get("packageFiles", []):
        verify_pin(within(REPO_ROOT, row["path"]), row)
    actual = {p.relative_to(SOURCE_ROOT).as_posix() for folder in ("Runtime", "Editor") for p in (SOURCE_ROOT / folder).rglob("*") if p.is_file()}
    need(actual <= names, "Unmanifested native source files: " + str(sorted(actual - names)))
    projects = list((SOURCE_ROOT / "Compile").glob("*.csproj")) + list((SOURCE_ROOT / "Compile").glob("*.props"))
    for project in projects:
        text = project.read_text(encoding="utf-8-sig")
        need("Assembly-CSharp" not in text and "HoShader.ZMDURP.Runtime.dll" not in text, "CPU compile may not use a previous default or package assembly.")
    return {"schema": "endfield-native-preview-source-audit-v1", "passed": True, "files": len(names), "packageFiles": len(manifest.get("packageFiles", [])), "manifest": pin(manifest_path), "unityLaunched": False, "gpuCreated": False, "defaultAssemblyReference": False}


def validate_dataset(dataset_root, manifest_path):
    root = Path(dataset_root).resolve()
    manifest_path = Path(manifest_path).resolve()
    need(manifest_path.is_relative_to(root), "Dataset manifest must be inside DatasetRoot.")
    source = audit_source()
    data = read_json(manifest_path)
    need(data.get("schema") == DATASET_SCHEMA, "Unexpected external dataset schema.")
    need(data.get("unityVersion") == "6000.3.15f1" and data.get("urpVersion") == "17.3.0", "Explicit qualified Unity/URP versions are required.")
    ids = {}
    size = 0
    for row in data["files"]:
        need(row["id"] not in ids and re.fullmatch(r"[A-Za-z0-9_.-]+", row["id"]), "Duplicate/unsafe dataset ID.")
        verify_pin(within(root, row["path"]), row)
        ids[row["id"]] = row
        size += row["bytes"]
    recipes = {}
    for row in data["recipes"]:
        need(row["id"] not in ids and row["id"] not in recipes, "Duplicate recipe ID.")
        verify_pin(within(root, row["path"]), row)
        recipes[row["id"]] = read_json(within(root, row["path"]))
    need(data["entryRecipe"] in recipes, "Missing entry recipe.")
    need(recipes[data["entryRecipe"]].get("postMode") == 3,
         "This portable NativePreview closure supports only explicit NativeSizeBloom352 postMode=3; other inherited research modes are not qualified here.")
    used = set()
    visiting = set()

    def inspect(value):
        if isinstance(value, list):
            for item in value:
                inspect(item)
        elif isinstance(value, dict):
            if "$pin" in value:
                need(set(value) == {"$pin"}, "Pin token has unexpected fields.")
                ref = value["$pin"]
                need(ref in ids or ref in recipes, "Missing dataset reference: " + str(ref))
                if ref in recipes:
                    need(ref not in visiting, "Cyclic recipe dependency: " + ref)
                    if ref not in used:
                        visiting.add(ref)
                        inspect(recipes[ref])
                        visiting.remove(ref)
                used.add(ref)
            elif any(k.startswith("$") for k in value):
                need(set(value) in ({"$project"}, {"$evidence"}, {"$sourceManifest"}, {"$datasetManifest"}, {"$installedSources"}, {"$preparedAssetInputs"}, {"$currentPackagePins"}, {"$assetPin"}), "Unknown materialization token.")
                if "$assetPin" in value:
                    need(value["$assetPin"] in {row["target"] for row in data["assets"]}, "Missing installed asset pin.")
            else:
                for item in value.values():
                    inspect(item)
        elif isinstance(value, str):
            need(not re.match(r"^[A-Za-z]:[\\/]", value) and not value.startswith("\\\\"), "Absolute user resource leaked into portable recipe.")

    inspect(recipes[data["entryRecipe"]])
    targets = set()
    for row in data["assets"] + data.get("projectSettings", []):
        target = relative_path(row["target"]).as_posix()
        need(target.startswith("Assets/") or target.startswith("ProjectSettings/"), "Asset target must remain inside generated Assets/ProjectSettings.")
        need(not target.lower().endswith((".cs", ".dll", ".asmdef")), "Dataset may not overlay executable source or assemblies.")
        need(row["file"] in ids and target not in targets, "Missing/duplicate prepared asset target.")
        targets.add(target)
    need(all(row["target"].startswith("Assets/") for row in data["assets"]), "Prepared assets must remain inside Assets.")
    need(all(row["target"].startswith("ProjectSettings/") for row in data.get("projectSettings", [])), "Project settings must remain inside ProjectSettings.")
    player_rows = [row for row in data.get("projectSettings", []) if row["target"] == PROJECT_SETTINGS_TARGET]
    need(len(player_rows) == 1, "Exactly one pinned ProjectSettings/ProjectSettings.asset is required.")
    player_id = player_rows[0]["file"]
    need(data.get("projectConfiguration") == project_configuration(player_id), "An explicit pinned Linear project configuration is required.")
    require_linear_player_settings(within(root, ids[player_id]["path"]).read_text(encoding="utf-8-sig"))
    quality_rows = [row for row in data.get("projectSettings", []) if row["target"] == "ProjectSettings/QualitySettings.asset"]
    need(len(quality_rows) == 1, "Exactly one pinned QualitySettings asset is required.")
    quality_data = within(root, ids[quality_rows[0]["file"]]["path"]).read_bytes()
    need(normalize_editor_quality_settings(quality_data) == quality_data,
         "Editor-only quality platform defaults must be explicitly normalized before pinning.")
    need(any(t.endswith(".unity") for t in targets), "Prepared animated template scene is required.")
    return data, ids, recipes, {"schema": "endfield-native-preview-external-dataset-preflight-v2", "passed": True, "datasetManifest": pin(manifest_path), "sourceManifest": source["manifest"], "projectConfiguration": data["projectConfiguration"], "rawFiles": len(ids), "recipes": len(recipes), "preparedAssets": len(data["assets"]), "bytes": size, "unityLaunched": False, "gpuCreated": False, "playerSupported": False}


def install(dataset_root, manifest_path, project, package_root, apply=False):
    data, files, recipes, report = validate_dataset(dataset_root, manifest_path)
    root, project, package_root = Path(dataset_root).resolve(), Path(project).resolve(), Path(package_root).resolve()
    need(not project.exists(), "A genuinely new generated project directory is required; existing projects are never overlaid.")
    need(not project.is_relative_to(root) and not root.is_relative_to(project), "DatasetRoot and generated project must be separate directories.")
    need((package_root / "package.json").is_file(), "Explicit local UPM package root is required.")
    source_manifest = read_json(SOURCE_ROOT / "source-manifest.json")
    package_pins = []
    for row in source_manifest.get("packageFiles", []):
        relative = PurePosixPath(row["path"]).relative_to("ZMD_URP").as_posix()
        package_pins.append(verify_pin(within(package_root, relative), row))
    report.update({"project": str(project), "willWrite": apply, "entryMethod": "HoShader.ZMDURP.NativePreview.Editor.EndfieldNativePreviewEntry.RunBatch", "manualEntry": "HoShader.ZMDURP.NativePreview.Editor.EndfieldNativePreviewEntry.OpenManual"})
    if apply:
        project.mkdir(parents=True)
        for folder in ("Runtime", "Editor"):
            shutil.copytree(SOURCE_ROOT / folder, project / "Assets/NativePreview" / folder)
        for row in data["assets"] + data.get("projectSettings", []):
            destination = within(project, row["target"])
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(within(root, files[row["file"]]["path"]), destination)
        packages = {"com.hoshader.zmd-urp": "file:" + package_root.as_posix(), "com.unity.render-pipelines.universal": data["urpVersion"]}
        packages.update({"com.unity.modules." + module: "1.0.0" for module in ("animation", "imageconversion", "imgui", "jsonserialize", "physics", "ui", "uielements")})
        write_json(project / "Packages/manifest.json", {"dependencies": packages})
        version = project / "ProjectSettings/ProjectVersion.txt"
        version.parent.mkdir(parents=True, exist_ok=True)
        version.write_text("m_EditorVersion: " + data["unityVersion"] + "\n", encoding="utf-8")
    generated = {}

    def materialize(value):
        if isinstance(value, list):
            return [materialize(x) for x in value]
        if not isinstance(value, dict):
            return value
        if "$pin" in value:
            name = value["$pin"]
            if name in generated:
                return generated[name]
            if name in files:
                generated[name] = pin(within(root, files[name]["path"]))
            else:
                destination = project / ".nativepreview/Inputs" / (name + ".json")
                content = json_bytes(materialize(recipes[name]))
                if apply:
                    destination.parent.mkdir(parents=True, exist_ok=True)
                    destination.write_bytes(content)
                generated[name] = {"path": str(destination), "bytes": len(content), "sha256": digest(content)}
            return generated[name]
        if "$project" in value:
            return str(project)
        if "$assetPin" in value:
            asset = next(row for row in data["assets"] if row["target"] == value["$assetPin"])
            resource = files[asset["file"]]
            return {"path": str(within(project, value["$assetPin"])), "bytes": resource["bytes"], "sha256": resource["sha256"]}
        if "$evidence" in value:
            return str(project / "TestResults/NativePreview-CharInfoEnv-v1")
        if "$sourceManifest" in value:
            return pin(SOURCE_ROOT / "source-manifest.json")
        if "$datasetManifest" in value:
            return pin(manifest_path)
        if "$currentPackagePins" in value:
            return package_pins
        if "$installedSources" in value:
            return [{"relativePath": row["path"], "source": pin(within(SOURCE_ROOT, row["path"]))} for row in source_manifest["files"] if row["path"].startswith(("Runtime/", "Editor/"))]
        if "$preparedAssetInputs" in value:
            return [{"relativePath": row["target"], "source": pin(within(root, files[row["file"]]["path"]))} for row in data["assets"] + data.get("projectSettings", [])]
        return {key: materialize(item) for key, item in value.items()}

    config = materialize({"$pin": data["entryRecipe"]})
    launch = {"schema": "endfield-native-preview-local-launch-v1", "configurationPath": config["path"], "configurationSha256": config["sha256"], "datasetManifest": pin(manifest_path), "sourceClosureManifest": pin(SOURCE_ROOT / "source-manifest.json"), "editorPreviewOnly": True, "playerSupported": False}
    content = json_bytes(launch)
    report.update({"configuration": config, "launch": {"path": str(project / ".nativepreview/launch.json"), "bytes": len(content), "sha256": digest(content)}, "written": apply, "generatedRecipePins": generated})
    if apply:
        write_json(project / ".nativepreview/launch.json", launch)
        write_json(project / ".nativepreview/install-receipt.json", report)
    return report


# Serializable DTO field projections. Extra history/provenance fields are not
# runtime inputs. Every consumed numeric/string/array field is retained exactly.
FILE = "FILE"
STREAM = {key: None for key in ("attribute", "format", "dimension", "stream", "stride")}
STREAM["data"] = FILE
MESH = {"vertexCount": None, "indexCount": None, "indexFormat": None, "streams": [STREAM], "indices": FILE}
CONSTANT = {key: None for key in ("stage", "name", "slot", "declaredBytes", "capturedBytes")}
CONSTANT["data"] = FILE
ROW = {key: None for key in ("event", "meshName", "observedStencilReference", "stencilReadMask", "stencilWriteMask", "shaderName", "stencilCompare", "requiredTextureSlots")}
ROW.update(mesh=MESH, constants=[CONSTANT], skinMatrices=FILE)
MANIFEST = {"schema": None, "status": None, "rows": [ROW]}
TEXTURE = {key: None for key in ("slot", "width", "height", "mipCount", "name", "format", "cube", "subresources")}
TEXTURE["data"] = FILE
FORWARD_ROW = {key: None for key in ("event", "matchingPreGBEvent", "shaderName", "omittedInactiveResources")}
FORWARD_ROW.update(mesh=MESH, constants=[CONSTANT], palette=FILE, resources=[{"slot": None, "stride": None, "kind": None, "name": None, "property": None, "data": FILE, "texture": TEXTURE}])
FORWARD = {"schema": None, "status": None, "rows": [FORWARD_ROW], "inactiveProofs": [FILE]}
FLOOR = {key: None for key in ("shaderAssetPath", "controlledSampler", "sourceCull", "sourceStencilRef", "invertCulling")}
FLOOR.update(shaderSource=FILE, sourceVertices=FILE, sourceIndices=FILE, sourceIncludes=[FILE], vertexConstants=[FILE], pixelConstants=[FILE], textures=[{"slot": None, "width": None, "height": None, "mipCount": None, "payload": FILE}])
OUTLINE_ROW = dict(ROW, requiredVertexTextureSlots=None, authoredCull=None)
OUTLINE = {"schema": None, "status": None, "rows": [OUTLINE_ROW]}


class Exporter:
    def __init__(self, source_project, output):
        self.project, self.output = Path(source_project).resolve(), Path(output).resolve()
        need(not self.output.exists(), "A new external dataset directory is required.")
        self.output.mkdir(parents=True)
        self.files, self.recipes, self.assets, self.settings = {}, {}, {}, {}
        self.guids = None
        self.skipped_scripts = []
        self.unresolved_guids = set()

    def resource(self, path, expected=None):
        path = Path(path).resolve()
        actual = verify_pin(path, expected) if expected else pin(path)
        ident = "raw-" + actual["sha256"]
        if ident not in self.files:
            name = re.sub(r"[^A-Za-z0-9_.-]", "_", path.name)
            relative = "blobs/" + actual["sha256"][:2] + "/" + actual["sha256"] + "-" + name
            destination = self.output / relative
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(path, destination)
            self.files[ident] = {"id": ident, "path": relative, "bytes": actual["bytes"], "sha256": actual["sha256"]}
        return {"$pin": ident}

    def resource_bytes(self, name, data):
        sha = digest(data)
        ident = "raw-" + sha
        if ident not in self.files:
            relative = "blobs/" + sha[:2] + "/" + sha + "-" + name
            destination = self.output / relative
            destination.parent.mkdir(parents=True, exist_ok=True)
            destination.write_bytes(data)
            self.files[ident] = {"id": ident, "path": relative, "bytes": len(data), "sha256": sha}
        return {"$pin": ident}

    def project_value(self, value, spec):
        if value is None:
            return None
        if spec == FILE:
            if not value or not value.get("path"):
                return value
            return self.resource(value["path"], value)
        if spec is None:
            self.scan_asset_strings(value)
            return copy.deepcopy(value)
        if isinstance(spec, list):
            return [self.project_value(item, spec[0]) for item in value]
        return {key: self.project_value(value[key], child) for key, child in spec.items() if key in value}

    def recipe(self, name, value):
        need(name not in self.recipes, "Duplicate exported recipe.")
        path = self.output / "recipes" / (name + ".json")
        write_json(path, value)
        p = pin(path)
        self.recipes[name] = {"id": name, "path": path.relative_to(self.output).as_posix(), "bytes": p["bytes"], "sha256": p["sha256"]}
        return {"$pin": name}

    def load(self, identity):
        verify_pin(identity["path"], identity)
        return read_json(identity["path"])

    def json_recipe(self, name, identity, spec):
        return self.recipe(name, self.project_value(self.load(identity), spec))

    def scan_asset_strings(self, value):
        if isinstance(value, str) and value.startswith("Assets/"):
            path = self.project / value
            if path.is_file():
                self.asset(value)
        elif isinstance(value, list):
            for item in value:
                self.scan_asset_strings(item)
        elif isinstance(value, dict):
            for item in value.values():
                self.scan_asset_strings(item)

    def guid_index(self):
        if self.guids is None:
            self.guids = {}
            for path in (self.project / "Assets").rglob("*.meta"):
                match = re.search(r"(?m)^guid: ([0-9a-f]{32})", path.read_text(encoding="utf-8-sig", errors="ignore"))
                if match:
                    self.guids[match[1]] = Path(str(path)[:-5])
        return self.guids

    def asset(self, target):
        target = relative_path(target).as_posix()
        if target in self.assets:
            return
        path = self.project / target
        need(path.is_file(), "Missing prepared Unity asset: " + target)
        if path.suffix.lower() in (".cs", ".dll", ".asmdef"):
            self.skipped_scripts.append(target)
            return
        token = self.resource(path)
        self.assets[target] = {"target": target, "file": token["$pin"]}
        meta = Path(str(path) + ".meta")
        if meta.is_file():
            token = self.resource(meta)
            self.assets[target + ".meta"] = {"target": target + ".meta", "file": token["$pin"]}
        if path.stat().st_size < 16_000_000 and path.suffix.lower() in (".unity", ".asset", ".mat", ".controller", ".overridecontroller", ".prefab", ".shader", ".hlsl", ".compute", ".cginc"):
            text = path.read_text(encoding="utf-8-sig", errors="ignore")
            for guid in re.findall(r"guid: ([0-9a-f]{32})", text):
                dependency = self.guid_index().get(guid)
                if dependency and dependency.is_file():
                    self.asset(dependency.relative_to(self.project).as_posix())
                elif guid != "00000000000000000000000000000000":
                    self.unresolved_guids.add(guid)
            for include in re.findall(r'#\s*include\s+"([^"]+)"', text):
                if include.startswith("Packages/"):
                    continue
                dependency = self.project / include if include.startswith("Assets/") else path.parent / include
                if dependency.is_file():
                    self.asset(dependency.resolve().relative_to(self.project).as_posix())

    def finish(self, configuration):
        self.recipe("continuous-preview", configuration)
        player_settings = self.project / PROJECT_SETTINGS_TARGET
        need(player_settings.is_file(), "Source project requires explicit pinned PlayerSettings; Gamma defaults are not accepted.")
        require_linear_player_settings(player_settings.read_text(encoding="utf-8-sig"))
        for name in ("ProjectSettings.asset", "GraphicsSettings.asset", "QualitySettings.asset", "EditorSettings.asset", "TagManager.asset", "TimeManager.asset"):
            path = self.project / "ProjectSettings" / name
            if not path.is_file():
                continue
            token = self.resource_bytes(name, normalize_editor_quality_settings(path.read_bytes())) if name == "QualitySettings.asset" else self.resource(path)
            self.settings[name] = {"target": "ProjectSettings/" + name, "file": token["$pin"]}
            for guid in re.findall(r"guid: ([0-9a-f]{32})", path.read_text(encoding="utf-8-sig", errors="ignore")):
                dependency = self.guid_index().get(guid)
                if dependency and dependency.is_file():
                    self.asset(dependency.relative_to(self.project).as_posix())
        manifest = {"schema": DATASET_SCHEMA, "unityVersion": "6000.3.15f1", "urpVersion": "17.3.0", "entryRecipe": "continuous-preview", "files": list(self.files.values()), "recipes": list(self.recipes.values()), "assets": list(self.assets.values()), "projectSettings": list(self.settings.values()), "projectConfiguration": project_configuration(self.settings["ProjectSettings.asset"]["file"]), "history": {"topFrozenInputsExported": False, "stageLockedInputsExported": False, "historicalFrameRawExported": False}, "qualification": "Prepared animated Editor-only native material scene. Current resource bytes are strict; original full-scene/GUI orientation/Player acceptance is not asserted.", "skippedLegacyScripts": sorted(set(self.skipped_scripts)), "packageOrBuiltinGuids": sorted(self.unresolved_guids)}
        write_json(self.output / "dataset-manifest.json", manifest)
        return pin(self.output / "dataset-manifest.json")


def export_candidate(config_path, source_project, output, outline_manifest):
    ex = Exporter(source_project, output)
    c = read_json(config_path)
    need(c["schema"] == "endfield-natural-continuous-native-configured-dof-preview-config-v2c", "Expected explicit baseline configured-native config.")
    stage = ex.load(c["stageConfiguration"])
    base_spec = {key: None for key in ("schema", "projectPath", "installedAssetRoot", "explicitStateConfirmed", "invertCulling", "fullStencilSeed", "halfStencilSeed")}
    base_spec.update(depthConstants=FILE, draws=[{"event": None, "sourceCull": None, "textures": [{"slot": None, "assetPath": None, "sourceFile": FILE}]}])
    baseline = ex.project_value(ex.load(stage["baselineConfig"]), base_spec)
    baseline["projectPath"] = {"$project": True}
    for draw in baseline["draws"]:
        ex.asset(baseline["installedAssetRoot"] + "/Shaders/NativeSceneInput" + str(draw["event"]) + ".shader")
    ex.asset(baseline["installedAssetRoot"] + "/Depth/NativeSceneDepthBridge.shader")
    stage["baselineConfig"] = ex.recipe("baseline", baseline)
    stage["originalPreGbManifest"] = ex.json_recipe("pregb", stage["originalPreGbManifest"], MANIFEST)
    role = ex.load(stage["roleConfig"])
    role_spec = {"schema": None, "installedAssetRoot": None, "receiverConstants": [FILE], "casterTextures": [{"event": None, "width": None, "height": None, "mips": None, "srgb": None, "sourceRaw": FILE}], "sourceInvertCulling": None}
    role_value = ex.project_value(role, role_spec)
    role_value["casterManifest"] = ex.json_recipe("role-manifest", role["casterManifest"], MANIFEST)
    for event in range(15, 24):
        ex.asset(role["installedAssetRoot"] + "/Shaders/NativeRoleCaster" + str(event) + ".shader")
    ex.asset(role["installedAssetRoot"] + "/Shaders/RoleAtlasBridge.shader")
    stage["roleConfig"] = ex.recipe("role-config", role_value)
    stage["forwardManifest"] = ex.json_recipe("forward", stage["forwardManifest"], FORWARD)
    for event in range(78, 86):
        ex.asset(stage["forwardAssetRoot"] + "/Shaders/NativeForward" + str(event) + ".shader")
    stage["sourceBinding"] = ex.resource(stage["sourceBinding"]["path"], stage["sourceBinding"])
    stage["capsuleLocalManifest"] = ex.resource(stage["capsuleLocalManifest"]["path"], stage["capsuleLocalManifest"])
    stage["visibilityConfig"] = ex.json_recipe("visibility", stage["visibilityConfig"], {"visibility": {"shaderAssetPath": None, "constants": [FILE], "sphereVertices": FILE, "sphereIndices": FILE, "logShLut": FILE}})
    stage["floorConfig"] = ex.json_recipe("floor", stage["floorConfig"], {"floor54": FLOOR, "floor87": FLOOR})
    stage["receiverSetup"] = ex.json_recipe("receiver-setup", stage["receiverSetup"], {"tenTemplates": [FILE], "staticTemplateSha256": None, "fixedWorldLightPrefix": FILE, "sourceVertices": FILE, "sourceIndices": FILE})
    stage["receiverResources"] = ex.json_recipe("receiver-resources", stage["receiverResources"], {"abLut": FILE, "neutralCsmAsm": FILE, "neutralCloud": FILE})
    punctual = ex.load(stage["punctualConfiguration"])
    punctual_spec = {"schema": None, "roleShaderAssetRoot": None, "bridgeShaderAssetPath": None, "alphaTextures": [{"punctualEvents": None, "width": None, "height": None, "mips": None, "srgb": None, "sourceRaw": FILE}], "explicitInvertCulling": None}
    punctual_value = ex.project_value(punctual, punctual_spec)
    punctual_row = {key: None for key in ("sourceEvent", "roleEvent", "receiverIndex", "group", "meshName", "shaderName", "requiredTextureSlots", "viewport", "scissor")}
    punctual_row.update(constants=[CONSTANT], skinMatrices=FILE, fixedWorldViewProjection=FILE)
    punctual_original = ex.load(punctual["manifest"])
    punctual_materialized = ex.project_value(punctual_original, {"schema": None, "status": None, "fixedSourceWorldLightQualification": None, "installedRoleShaderRoot": None, "bridgeShaderName": None, "width": None, "height": None, "rows": [punctual_row], "palette": FILE})
    for original, materialized in zip(punctual_original["rows"], punctual_materialized["rows"]):
        materialized["roleCompatibleManifest"] = ex.json_recipe("punctual-role-" + str(original["sourceEvent"]), original["roleCompatibleManifest"], MANIFEST)
    punctual_value["manifest"] = ex.recipe("punctual-manifest", punctual_materialized)
    punctual_value["sourceBinding"] = stage["sourceBinding"]
    stage["punctualConfiguration"] = ex.recipe("punctual-config", punctual_value)
    for key in ("readbackSource", "forwardQualification"):
        stage[key] = ex.resource(stage[key]["path"], stage[key])
    for key in ("frames", "lockedInputs"):
        stage[key] = []
    keep = ("schema", "project", "outputDirectory", "installedAssetRoot", "forwardAssetRoot", "receiverShaderAssetPath", "punctualFactoryType", "baselineConfig", "originalPreGbManifest", "roleConfig", "forwardManifest", "sourceBinding", "capsuleLocalManifest", "visibilityConfig", "floorConfig", "receiverSetup", "receiverResources", "punctualConfiguration", "readbackSource", "forwardQualification", "lockedInputs", "frames", "rendererNames", "explicitCapsuleSelection", "capsuleSelectionProvenance", "includeVisor")
    stage = {key: stage[key] for key in keep if key in stage}
    stage["project"], stage["outputDirectory"] = {"$project": True}, {"$evidence": True}
    ex.asset(stage["installedAssetRoot"] + "/Shaders/NativeAnimatedStageReadbackV2.compute")
    c["stageConfiguration"] = ex.recipe("stage", stage)
    wall_spec = {key: None for key in ("schema", "meshAsset", "width", "height", "textureWidth", "textureHeight", "textureMips", "textureSRGB")}
    wall_spec.update(texture=FILE, controlledNoise=FILE, vertexConstants=[FILE], pixelConstants=[FILE])
    c["wallInput"] = ex.json_recipe("wall", c["wallInput"], wall_spec)
    # The exact ShaderLab already includes the production Packages program. Its
    # package source hashes are refreshed independently in source-manifest.json.
    ex.asset("Assets/ResearchNativeAnimatedContinuousPreviewV1_20261115/Shaders/SamePacketWall86V1.shader")
    for key in ("cameraProvenance", "cameraTransform", "cameraGlobal", "wallStateEvidence", "wallShaderSource", "doFProfile", "postProfile", "charInfoEnvLut", "migratedEnvLut"):
        c[key] = ex.resource(c[key]["path"], c[key])
    template = Path(c["templateScene"]["path"]).resolve().relative_to(ex.project).as_posix()
    ex.asset(template)
    c["templateScene"] = {"$pin": ex.assets[template]["file"]}
    # ReadConfig needs a template path inside the generated Assets, not the
    # external raw blob path. $assetPin resolves to the installed exact asset.
    c["templateScene"] = {"$assetPin": template}
    for key in ("nativeSizeBridgeComputeAssetPath", "decodeShaderAssetPath"):
        ex.asset(c[key])
    missing = read_json(outline_manifest)
    missing["rows"] = [row for row in missing["rows"] if row["event"] in (50, 51, 52)]
    c["outlineManifest"] = ex.recipe("outlines", ex.project_value(missing, OUTLINE))
    overlay_delivery = Path(outline_manifest).parents[2] / "ContinuousOutlineCandidate-v1/continuous-outline-source-overlay-cpu-delivery-v1.json"
    c["outlineProofPins"] = ex.resource(overlay_delivery)
    c["outlineShaderAssetPaths"] = ["Assets/ResearchMissingPrebufferContributionV1_20261115/Shaders/MissingPrebuffer" + str(event) + "V1.shader" for event in (50, 51, 52)]
    c["outlineTextureAssetPaths"] = ["Assets/EndfieldLocal/Original/NativeTextures/" + name + ".asset" for name in ("T_actor_endminf_cloth_03_D", "T_actor_endminf_hair_01_sw_M", "T_actor_endminf_hair_01_ST")]
    for asset in c["outlineShaderAssetPaths"] + c["outlineTextureAssetPaths"]:
        ex.asset(asset)
    for key in ("qualification",):
        c.pop(key, None)
    c.update(project={"$project": True}, installedAssetRoot="Assets/NativePreview", outputScene="Assets/NativePreviewScenes/CharInfoEnv-v1/NativeAnimatedWallOutlineDoF.unity", evidenceRootDirectory={"$evidence": True}, frozenInputs={"$currentPackagePins": True}, installedInputs={"$installedSources": True}, preparedAssetInputs={"$preparedAssetInputs": True}, sourceClosureManifest={"$sourceManifest": True}, datasetManifest={"$datasetManifest": True}, postMode=3, postEnvironment=0)
    return ex.finish(c)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("command", choices=("audit-source", "preflight", "plan", "install", "export-candidate"))
    parser.add_argument("--dataset-root")
    parser.add_argument("--manifest")
    parser.add_argument("--project")
    parser.add_argument("--package-root", default=str(REPO_ROOT / "ZMD_URP"))
    parser.add_argument("--configuration")
    parser.add_argument("--source-project")
    parser.add_argument("--outline-manifest")
    parser.add_argument("--report")
    args = parser.parse_args()
    if args.command == "audit-source":
        result = audit_source()
    elif args.command == "export-candidate":
        result = export_candidate(args.configuration, args.source_project, args.dataset_root, args.outline_manifest)
    elif args.command == "preflight":
        result = validate_dataset(args.dataset_root, args.manifest)[3]
    else:
        result = install(args.dataset_root, args.manifest, args.project, args.package_root, args.command == "install")
    if args.report:
        write_json(args.report, result)
    print(json.dumps({key: value for key, value in result.items() if key != "generatedRecipePins"}, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    try:
        main()
    except (ValueError, OSError, KeyError, TypeError) as error:
        print("NativePreview preflight failed: " + str(error), file=sys.stderr)
        raise SystemExit(2)
