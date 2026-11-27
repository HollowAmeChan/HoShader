import importlib.util
from pathlib import Path
import unittest

source = Path(__file__).resolve().parents[1] / "check_material_contracts.py"
spec = importlib.util.spec_from_file_location("contracts", source)
contracts = importlib.util.module_from_spec(spec)
spec.loader.exec_module(contracts)


class ContractBoundaries(unittest.TestCase):
    def test_advanced_blocks_cannot_be_split_by_other_groups_or_hidden_fields(self):
        source = ('[Main(AO)] _GUI_AO("AO", Float)=1\n'
                  '[Advanced(Baked)] _Map("Map", 2D)="white"{}\n'
                  '[Advanced(Baked)] _Strength("Strength", Float)=1\n'
                  '[Main(Other)] _GUI_Other("Other", Float)=1\n'
                  '[Advanced(Baked)] _Other("Other", Float)=1')
        self.assertEqual([], contracts.check_advanced_blocks(source, "fixture"))
        interrupted = source.replace('[Advanced(Baked)] _Strength',
                                     '[Hidden] _Inline("Inline", Float)=1\n[Advanced(Baked)] _Strength')
        self.assertTrue(contracts.check_advanced_blocks(interrupted, "fixture"))
        self.assertTrue(contracts.check_advanced_blocks(source.replace('[Advanced(Baked)] _Strength',
                                     '[Advanced(Realtime)] _Realtime("Realtime", Float)=1\n[Advanced(Baked)] _Strength'), "fixture"))

    def test_foldout_defaults_do_not_disable_enabled_material_components(self):
        source = ('[Main(Surface, _, off, off)] _GUI_Surface("Surface", Float) = 1\n'
                  '[Main(Specular, _EXISTING_KEYWORD, off, on)] _UseSpecular("Specular", Float) = 1')
        self.assertEqual([], contracts.check_foldout_defaults(source, "fixture"))
        opened = source.replace("Surface, _, off, off", "Surface, _, on, off")
        self.assertTrue(contracts.check_foldout_defaults(opened, "fixture"))
        # Short upstream constructors are closed; fourth-argument toggle visibility
        # and the authored material value of 1 do not make a header open.
        self.assertEqual([], contracts.check_foldout_defaults('[Main(Implicit, _)] _Enabled("Enabled", Float) = 1', "fixture"))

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
