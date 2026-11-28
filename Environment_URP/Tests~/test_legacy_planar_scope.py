import json
from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[1]
SHADERS = ROOT / "Runtime" / "Shaders"
DEFINE = "HO_ENVIRONMENT_LEGACY_PLANAR"
LEGACY_SHADER = "Hidden/Ho/Environment/URP/Legacy Planar Reflection"
LEGACY_TAG = ' "HoEnvironmentLegacyPlanarReflection" = "1"'


class LegacyPlanarScopeTest(unittest.TestCase):
    def test_shader_wrappers_share_the_common_passes_and_properties(self):
        regular = (SHADERS / "Environment.shader").read_text(encoding="utf-8")
        compatibility = (SHADERS / "EnvironmentLegacyPlanarReflection.shader").read_text(encoding="utf-8")
        normalized = compatibility.replace(LEGACY_SHADER, "Ho/Environment/URP/Lit", 1).replace(LEGACY_TAG, "", 1)
        normalized = normalized.replace(f"\n        HLSLINCLUDE\n        #define {DEFINE} 1\n        ENDHLSL\n", "", 1)
        normalized, removed = re.subn(r"(?m)^.*\[Advanced\(Planar Reflection\)\].*\n", "", normalized)
        self.assertEqual(8, removed)
        self.assertEqual(regular, normalized)
        self.assertEqual(1, compatibility.count(DEFINE))

    def test_ordinary_hlsl_excludes_the_legacy_capture_binding(self):
        condition = rf"#if defined\({DEFINE}\)\n.*?#endif\n"
        input_source = (SHADERS / "EnvironmentInput.hlsl").read_text(encoding="utf-8")
        ho_source = (SHADERS / "EnvironmentHoLighting.hlsl").read_text(encoding="utf-8")
        regular_input = re.sub(condition, "", input_source, flags=re.S)
        regular_ho = re.sub(condition, "", ho_source, flags=re.S)
        self.assertNotIn("PlanarReflection", regular_input)
        self.assertNotIn("Planar", regular_ho)
        self.assertIn('include "EnvironmentLegacyPlanarReflection.hlsl"', ho_source)
        self.assertIn("_LILPBRPlanarReflectionTexture",
                      (SHADERS / "EnvironmentLegacyPlanarReflection.hlsl").read_text(encoding="utf-8"))

    def test_compatibility_contract_preserves_ordinary_guid_and_scope(self):
        contract_path = ROOT / "Documentation~" / "MaterialContract.json"
        contract = json.loads(contract_path.read_text(encoding="utf-8"))
        regular = next(shader for shader in contract["shaders"] if shader["role"] == "surface")
        legacy = next(shader for shader in contract["shaders"] if shader["role"] == "legacy-planar-reflection")
        self.assertEqual("5ea23785c5b5b7548993ba4fe47eaaa6", regular["guid"])
        self.assertEqual(LEGACY_SHADER, legacy["name"])
        self.assertNotEqual(regular["guid"], legacy["guid"])
        for shader in (regular, legacy):
            meta = Path(str(ROOT / shader["source"]) + ".meta").read_text(encoding="utf-8")
            self.assertIn(f"guid: {shader['guid']}\n", meta)
        common_properties = {item["property"] for item in contract["properties"]}
        legacy_properties = {item["property"] for item in legacy["properties"]}
        self.assertEqual(8, len(legacy_properties))
        self.assertTrue(common_properties.isdisjoint(legacy_properties))


if __name__ == "__main__":
    unittest.main()
