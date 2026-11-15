#!/usr/bin/env python3
"""Exercise strict dataset/source failure cases without editing any resource."""
import argparse
import copy
import functools
import hashlib
import json
from pathlib import Path
from unittest.mock import patch
import native_preview as native

parser = argparse.ArgumentParser()
parser.add_argument("--dataset-root", required=True)
parser.add_argument("--manifest", required=True)
parser.add_argument("--report", required=True)
args = parser.parse_args()
root, manifest_path = Path(args.dataset_root).resolve(), Path(args.manifest).resolve()
original_read = native.read_json
original_pin = native.pin
cached_pin = functools.lru_cache(maxsize=None)(original_pin)
original = original_read(manifest_path)
source = original_read(native.SOURCE_ROOT / "source-manifest.json")
results = []

with patch.object(native, "pin", cached_pin):
    positive = native.validate_dataset(root, manifest_path)[3]
    def rejected(name, transform=None, recipe_transform=None, source_transform=None):
        mutated = copy.deepcopy(original)
        mutated_source = copy.deepcopy(source)
        if transform:
            transform(mutated)
        if source_transform:
            source_transform(mutated_source)
        recipes = {}
        if recipe_transform:
            for row in original["recipes"]:
                if row["id"] == original["entryRecipe"]:
                    path = native.within(root, row["path"])
                    value = original_read(path)
                    recipe_transform(value)
                    recipes[str(path)] = value
        def read(path):
            path = Path(path).resolve()
            if path == manifest_path:
                return mutated
            if path == native.SOURCE_ROOT / "source-manifest.json":
                return mutated_source
            return recipes.get(str(path), original_read(path))
        reason = None
        with patch.object(native, "read_json", read):
            try:
                native.validate_dataset(root, manifest_path)
            except (ValueError, OSError, KeyError, TypeError) as error:
                reason = str(error)
        if reason is None:
            raise AssertionError("Bad input accepted: " + name)
        results.append({"name": name, "rejected": True, "reason": reason})

    rejected("relative traversal", lambda d: d["files"][0].update(path="../escaped.bin"))
    rejected("rooted resource path", lambda d: d["files"][0].update(path="X:/escaped.bin"))
    rejected("wrong byte length", lambda d: d["files"][0].update(bytes=d["files"][0]["bytes"] + 1))
    rejected("wrong raw SHA256", lambda d: d["files"][0].update(sha256="0" * 64))
    rejected("duplicate ID", lambda d: d["files"].append(copy.deepcopy(d["files"][0])))
    rejected("unqualified Unity version", lambda d: d.update(unityVersion="unknown"))
    rejected("executable dataset overlay", lambda d: d["assets"][0].update(target="Assets/Injected.cs"))
    rejected("duplicate asset target", lambda d: d["assets"].append(copy.deepcopy(d["assets"][0])))
    rejected("missing referenced pin", recipe_transform=lambda d: d.update(stageConfiguration={"$pin": "absent"}))
    rejected("cyclic recipe", recipe_transform=lambda d: d.update(stageConfiguration={"$pin": original["entryRecipe"]}))
    rejected("unknown materialization token", recipe_transform=lambda d: d.update(project={"$unknown": True}))
    rejected("unsupported portable post mode", recipe_transform=lambda d: d.update(postMode=1))
    rejected("absolute user path in recipe", recipe_transform=lambda d: d.update(project="X:/per-user-project"))
    rejected("source mutation", source_transform=lambda d: d["files"][0].update(sha256="0" * 64))
    rejected("legacy dataset schema", lambda d: d.update(schema="endfield-native-preview-external-dataset-v1"))
    rejected("missing PlayerSettings", lambda d: d.update(projectSettings=[r for r in d["projectSettings"] if r["target"] != native.PROJECT_SETTINGS_TARGET]))
    rejected("missing Linear project contract", lambda d: d.pop("projectConfiguration"))
    rejected("Gamma project contract", lambda d: d["projectConfiguration"].update(requiredColorSpace="Gamma"))
    rejected("wrong PlayerSettings identity", lambda d: d["projectConfiguration"].update(playerSettingsFile="absent"))
    rejected("mutable initial import ownership", lambda d: d["projectConfiguration"].update(initialImportOwnership="RepinAfterImport"))
    rejected("asset in settings section", lambda d: d["projectSettings"][0].update(target="Assets/Injected.asset"))

player_header = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!129 &1\nPlayerSettings:\n  serializedVersion: 28\n"
player_cases = [("missing color space", player_header), ("Gamma player bytes", player_header + "  m_ActiveColorSpace: 0\n"), ("duplicate color space", player_header + "  m_ActiveColorSpace: 1\n  m_ActiveColorSpace: 1\n"), ("wrong nested color space", player_header + "    m_ActiveColorSpace: 1\n"), ("multiple PlayerSettings objects", player_header + "  m_ActiveColorSpace: 1\n--- !u!129 &1\nPlayerSettings:\n")]
for name, text in player_cases:
    try:
        native.require_linear_player_settings(text)
    except ValueError as error:
        results.append({"name": name, "rejected": True, "reason": str(error)})
    else:
        raise AssertionError("Bad PlayerSettings accepted: " + name)
native.need(native.require_linear_player_settings(player_header + "  m_ActiveColorSpace: 1\n") == "Linear", "Explicit Linear player settings rejected.")

extractions = []
for row in source["extractions"]:
    origin = native.REPO_ROOT / row["origin"]
    text = origin.read_text(encoding="utf-8-sig")
    start = text.index(row["firstToken"])
    # The recorded source slice includes its actual leading indentation.
    start = text.rfind("\n", 0, start) + 1
    end = text.index(row["stopBefore"], start)
    end = text.rfind("\n", 0, end) + 1
    fragment = text[start:end]
    candidate = (native.SOURCE_ROOT / row["path"]).read_text(encoding="utf-8-sig")
    native.need(fragment in candidate, "Extracted declaration characters changed.")
    native.need(hashlib.sha256(fragment.encode()).hexdigest().upper() == row["exactSliceSha256"], "Original source slice identity changed.")
    extractions.append({"path": row["path"], "exactSourceSlice": True, "sha256": row["exactSliceSha256"]})

guids = {}
for folder in ("Runtime", "Editor"):
    for path in (native.SOURCE_ROOT / folder).rglob("*.meta"):
        text = path.read_text(encoding="utf-8-sig")
        guid = next(line[6:] for line in text.splitlines() if line.startswith("guid: "))
        native.need(guid not in guids, "Duplicate native source GUID.")
        guids[guid] = path.relative_to(native.SOURCE_ROOT).as_posix()
report = {"schema": "endfield-native-preview-cpu-contract-check-v1", "passed": True, "positivePreflight": positive, "negativeCases": results, "extractedDeclarationAudits": extractions, "uniqueSourceMetaGuids": len(guids), "unityLaunched": False, "gpuCreated": False, "existingProjectsWritten": False}
native.write_json(args.report, report)
print(json.dumps({"passed": True, "negativeCases": len(results), "exactDeclarationSlices": len(extractions), "uniqueMetaGuids": len(guids)}, indent=2))
