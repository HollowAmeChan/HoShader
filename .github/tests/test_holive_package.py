"""Check the serialized references that cross HoLive's UPM package boundaries."""

import importlib.util
import json
from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("build_release", ROOT / ".github/scripts/build_release.py")
release = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(release)


class HoLivePackageTests(unittest.TestCase):
    def test_stock_and_sample_references_ship_together(self):
        config = json.loads((ROOT / ".github/release-config.json").read_bytes())
        modules = {}
        for entry in config["packages"]:
            path = entry["path"]
            package = json.loads((ROOT / path / "package.json").read_bytes())
            modules[package["name"]] = path

        tracked, _ = release.release_inputs(ROOT, worktree=True)
        files = release.collect_package(ROOT, modules["com.hollow.holive"], tracked, worktree=True)
        package = json.loads(files["package.json"])
        self.assertIn("Runtime/Stock/Fixtures.asset", files)
        self.assertIn("Documentation~/HoLiveCue.schema.json", files)
        self.assertIn(package["samples"][0]["path"] + "/Equipment Stage.prefab", files)
        self.assertFalse(any(path.startswith("Tests~/") for path in files))

        # A valid prefab can still have a missing script or shader when installed alone.
        guids = set()
        for module in [files] + [
            release.collect_package(ROOT, modules[name], tracked, worktree=True)
            for name in package["dependencies"] if name.startswith("com.hoshader.")
        ]:
            for path, data in module.items():
                if path.endswith(".meta"):
                    match = re.search(rb"(?m)^guid: ([a-f0-9]{32})", data)
                    self.assertIsNotNone(match, path)
                    self.assertNotIn(match[1], guids, path)
                    guids.add(match[1])

        for path, data in files.items():
            if path.endswith((".prefab", ".asset", ".mat")):
                for guid in re.findall(rb"guid: ([a-f0-9]{32})", data):
                    if not guid.startswith(b"0000000000000000"):
                        self.assertIn(guid, guids, path)
