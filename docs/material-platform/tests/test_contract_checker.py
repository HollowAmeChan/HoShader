import importlib.util
from pathlib import Path
import unittest

source = Path(__file__).resolve().parents[1] / "check_material_contracts.py"
spec = importlib.util.spec_from_file_location("contracts", source)
contracts = importlib.util.module_from_spec(spec)
spec.loader.exec_module(contracts)


class ContractBoundaries(unittest.TestCase):
    def test_environment_cannot_move_past_shadow(self):
        order = ["lighting", "environment", "shadow", "specular"]
        self.assertEqual([], contracts.check_order(order, order, "fixture"))
        self.assertTrue(contracts.check_order(["lighting", "shadow", "environment"], order, "fixture"))

    def test_family_sections_do_not_force_unimplemented_common_modules(self):
        expected = ["surface", "lighting", "environment", "rendering"]
        actual = ["surface", "family.flow", "lighting", "rendering"]
        self.assertEqual([], contracts.check_order(actual, expected, "hair"))
        self.assertTrue(contracts.check_order(["surface", "lighting", "lighting"], expected, "duplicate"))

    def test_source_must_reorder_when_contract_reorders(self):
        settings = {"kind": "anchors", "anchors": ['Draw("surface")', 'Draw("lighting")', 'Draw("environment")']}
        source = 'Draw("surface"); Draw("lighting"); Draw("environment");'
        self.assertEqual([], contracts.check_source_order(source, ["surface", "lighting", "environment"], settings, "fixture"))
        self.assertTrue(contracts.check_source_order(source.replace('Draw("lighting"); Draw("environment")', 'Draw("environment"); Draw("lighting")'), ["surface", "lighting", "environment"], settings, "fixture"))

    def test_declared_array_is_compared_to_actual_source(self):
        settings = {"kind": "string-array", "member": "Groups"}
        source = 'string[] Groups = { "surface", "lighting" };'
        self.assertEqual([], contracts.check_source_order(source, ["surface", "lighting"], settings, "fixture"))
        self.assertTrue(contracts.check_source_order(source, ["lighting", "surface"], settings, "fixture"))

    def test_stencil_state_cannot_leak_into_shadow_or_outline(self):
        defaults = {"Ref": 0, "ReadMask": 255, "WriteMask": 255, "Comp": 8, "Pass": 0, "Fail": 0, "ZFail": 0}
        properties = "\n".join(f'_Stencil{k}("{k}", Float) = {v}' for k, v in defaults.items())
        state = "Stencil { " + " ".join(f'{k} [_Stencil{k}]' for k in defaults) + " }"
        source = properties + ' Pass { Tags { "LightMode"="UniversalForward" } ' + state + ' } Pass { Tags { "LightMode"="ShadowCaster" } }'
        self.assertEqual([], contracts.check_camera_stencil(source, "fixture"))
        self.assertTrue(contracts.check_camera_stencil(source.replace('"ShadowCaster" }', '"ShadowCaster" } ' + state), "fixture"))
        self.assertTrue(contracts.check_camera_stencil(source.replace('"ShadowCaster" }', '"SRPDefaultUnlit" } ' + state), "fixture"))
        self.assertTrue(contracts.check_camera_stencil(source.replace('_StencilComp("Comp", Float) = 8', '_StencilComp("Comp", Float) = 3'), "fixture"))


if __name__ == "__main__":
    unittest.main()
