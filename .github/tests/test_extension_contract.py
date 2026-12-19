"""Negative fixtures for the HoUrpExtension release checks."""

import importlib.util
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
