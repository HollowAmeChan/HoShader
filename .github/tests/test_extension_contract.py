"""Negative fixtures for the HoUrpExtension release checks."""

import importlib.util
import json
import subprocess
import tempfile
from pathlib import Path
import unittest


CHECK = Path(__file__).resolve().parents[2] / "Tools~/HoUrpExtension/check_package.py"
SPEC = importlib.util.spec_from_file_location("ho_extension_contract", CHECK)
contract = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(contract)


class ExtensionContractTests(unittest.TestCase):
    def setUp(self):
        self.files = {
            "package.json": b'{"name":"com.hoshader.urp-extension","dependencies":{}}',
            "package.json.meta": b"guid: " + b"1" * 32,
        }

    def add(self, name, data, guid):
        self.files[name] = data
        self.files[name + ".meta"] = b"guid: " + guid * 32

    def test_omitted_shader_reference(self):
        self.add("Runtime/Example.mat", b"m_Shader: {guid: " + b"a" * 32 + b"}", b"2")
        self.assertIn("unresolved asset GUID", contract.check_imports(self.files)[0])
        self.add("Runtime/Example.shader", b"", b"a")
        self.assertEqual(contract.check_imports(self.files), [])

    def test_duplicate_guids_and_missing_meta(self):
        self.add("Runtime/Example.asset", b"", b"1")
        self.files["Runtime/Missing.shader"] = b""
        errors = contract.check_imports(self.files)
        self.assertTrue(any("Duplicate GUID" in error for error in errors))
        self.assertTrue(any("Missing .meta" in error for error in errors))

    def test_check_package_and_relative_includes_case_sensitively(self):
        self.add("Runtime/Test.shader", b'#include "Packages/com.hoshader.urp-extension/Headers/Surface.hlsl"', b"2")
        self.add("Headers/Surface.hlsl", b'#include "../Runtime/Mask.hlsl"', b"3")
        self.add("Runtime/mask.hlsl", b"", b"4")
        self.assertIn("missing include", contract.check_imports(self.files)[0])
        self.add("Runtime/Mask.hlsl", b'#include "Packages/com.example.unlisted/Support.hlsl"', b"5")
        self.assertIn("undeclared dependency", contract.check_imports(self.files)[0])

    def test_detect_directory_cycle_inside_surfaces(self):
        self.files["Runtime/Surfaces/GeometryBuffer/Writer.cs"] = b"class HoWriter { HoShared a; }"
        self.files["Runtime/Surfaces/Regions/Reader.cs"] = b"class HoReader { HoWriter a; }"
        self.files["Runtime/Core/Frame/Shared.cs"] = b'class HoShared { string s = "HoReader"; } // HoReader'
        self.assertEqual(contract.check_runtime(self.files), [])
        self.files["Runtime/Surfaces/GeometryBuffer/Writer.cs"] = b"class HoWriter { HoReader a; }"
        errors = contract.check_runtime(self.files)
        self.assertEqual(len(errors), 1)
        self.assertIn("Surfaces/GeometryBuffer", errors[0])
        self.assertIn("Surfaces/Regions", errors[0])

    def test_detect_multi_system_cycle_and_old_execution(self):
        self.files.update({
            "Runtime/World/Sky.cs": b"class HoSky { HoLight a; }",
            "Runtime/Lighting/Light.cs": b"class HoLight { HoRay b; }",
            "Runtime/RayTracing/View.cs": b"class HoRay { HoSky c; }",
            "Runtime/Post/Pass.cs": b"class HoPass { public override void Execute() {} }",
        })
        errors = contract.check_runtime(self.files)
        self.assertTrue(any("RecordRenderGraph" in error for error in errors))
        self.assertTrue(any("Runtime dependency cycle" in error for error in errors))

    def test_retired_names_and_machine_paths_do_not_enter_package(self):
        files = {"LICENSE": contract.ORIGINAL_CREDIT.encode(), "README.md": b"https://docs.unity3d.com/"}
        self.assertEqual(contract.check_names(files), [])
        for name, content in [("Runtime/LilToonBridge.cs", b""),
                              ("Runtime/A.cs", b'const string Path = "D:/Dev/Assets";'),
                              ("Editor/M.cs", b"[FormerlySerializedAs(\"Deprecated\")]"),
                              ("Runtime/Core.hlsl", b"#define LIL_OLD 1"),
                              ("Runtime/Post/ImageProcess.cs", b""),
                              ("Runtime/Shadow.cs", b"class HoCharacterShadowVolume {}"),
                              ("Runtime/Old.cs", b"class DebugHUD {}")]:
            with self.subTest(name=name):
                self.assertTrue(contract.check_names({name: content}))

    def test_package_guides_survive_install_and_resolve_inside_package(self):
        files = dict.fromkeys(contract.GUIDES, b"Guide")
        files["Third Party Notices.md"] = b"Credits"
        files["Documentation~/Post.md"] = (
            b"[guide](Renderer.md#section) [notices](../Third%20Party%20Notices.md) "
            b"[online](https://example.com/test) [here](#details)"
        )
        self.assertEqual(contract.check_docs(files), [])
        del files["CHANGELOG.md"]
        files["README.md"] = b"[typo](Documentation~/post.md) [outside](../README.md)"
        self.assertEqual(len(contract.check_docs(files)), 3)

    def test_runtime_documentation_and_source_only_directories(self):
        self.files["Documentation~/Guide.md"] = b"Usage"
        self.assertEqual(contract.check_imports(self.files), [])
        self.files["Tools~/scratch.cs"] = b""
        self.assertTrue(contract.check_imports(self.files))


class ReleaseBatchTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        root = Path(temp.name)
        self.folder = root / "dist"
        subprocess.run(["git", "init", "-q", str(root)], check=True)
        self.config = {"repository": "example/Renderer", "packages": []}
        for path, name, version in [("Extension", contract.PACKAGE, "0.1.0"), ("Cloth", "com.example.cloth", "2.3.4")]:
            self.config["packages"].append({"path": path})
            package = root / path
            package.mkdir()
            (package / "package.json").write_text(json.dumps({"name": name, "version": version}))
            (package / "version_info.json").write_text("{}")
            (package / "version_info.json.meta").write_text("guid: " + "3" * 32 + "\n")
        (root / ".github").mkdir()
        (root / ".github/release-config.json").write_text(json.dumps(self.config))
        subprocess.run(["git", "-C", str(root), "add", "."], check=True, capture_output=True)
        self.manifest = contract.build_release.build(root, self.folder, "20261219-121314", "a" * 40)

    def verify(self):
        return contract.check_batch(self.folder, self.config, self.manifest)

    def test_different_unity_versions_on_one_release(self):
        extension = self.verify()
        info = json.loads(extension["version_info.json"])
        self.assertEqual((info["version"], info["package_version"]), ("20261219-121314", "0.1.0"))

    def test_cross_batch_metadata_is_rejected(self):
        self.manifest["commit"] = "b" * 40
        with self.assertRaisesRegex(ValueError, "batch mismatch"):
            self.verify()

    def test_overwritten_installer_and_unexpected_asset(self):
        stale = self.folder / "stale.tgz"
        stale.write_bytes(b"extra")
        with self.assertRaisesRegex(ValueError, "unexpected installer"):
            self.verify()
        stale.unlink()
        (self.folder / self.manifest["packages"][1]["artifacts"][0]["file"]).write_bytes(b"changed")
        with self.assertRaisesRegex(ValueError, "checksum"):
            self.verify()
