"""Compatibility checks for the restored shadow authoring inputs and dedicated modes."""
import json
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]
OWNED = {
    'Effect_URP': 'EffectToon.shader',
    'Effect_BIRP': 'EffectToon.shader',
    'Fur_URP': 'FuzzUrp.shader',
    'Skin_URP_Commercial': 'SkinUrp.shader',
}
CONTRACT = json.loads(Path(__file__).with_name('three-band-contract.json').read_text(encoding='utf-8'))


def declared_value(line):
    value = line.split('=', 1)[1].strip()
    if value.startswith('"'):
        return re.match(r'"([^"]+)"', value)[1]
    if value.startswith('('):
        return [float(part) for part in value.strip('()').split(',')]
    return float(value)


class ShadowAuthoringCompatibility(unittest.TestCase):
    def test_all_dedicated_packages_keep_the_same_original_input_defaults(self):
        for package, shader in OWNED.items():
            text = (ROOT/package/'Runtime/Shaders'/shader).read_text(encoding='utf-8-sig')
            for prop in CONTRACT['properties']:
                with self.subTest(package=package, property=prop['name']):
                    lines = [line for line in text.splitlines()
                             if re.search(r'\b'+re.escape(prop['name'])+r'\s*\(', line)]
                    self.assertEqual(len(lines), 1, 'Each authoring property must have one visible declaration')
                    self.assertNotIn('HideInInspector', lines[0])
                    self.assertEqual(declared_value(lines[0]), prop['default'])

    def test_each_package_uses_an_identical_local_math_contract(self):
        kernels = [(ROOT/package/'ShaderLibrary/Shadow/HoThreeBandShadow.hlsl').read_bytes() for package in OWNED]
        self.assertTrue(all(kernel == kernels[0] for kernel in kernels))
        self.assertNotIn(b'TEXTURE2D', kernels[0], 'Sampling and owned texture declarations stay outside pure common math')

    def test_effects_do_not_retain_lut_or_legacy_decoder_inputs(self):
        retired = ('_ShadowResponseLUT', '_HasShadowResponseLUT', '_ShadowResponseVersion',
                   '_ShadowBorderMask', '_ShadowBlend', '_ShadowSoftLightMode')
        for package in ('Effect_URP', 'Effect_BIRP'):
            folder = ROOT/package/'Runtime/Shaders'
            source = '\n'.join(p.read_text(encoding='utf-8-sig') for p in folder.iterdir()
                               if p.suffix in ('.shader', '.hlsl'))
            for name in retired:
                self.assertNotIn(name, source, (package, name))

    def test_commercial_native_skin_remains_an_explicit_default_mode(self):
        source = (ROOT/'Skin_URP_Commercial/Runtime/Shaders/SkinUrp.shader').read_text(encoding='utf-8-sig')
        mode = next(line for line in source.splitlines() if re.search(r'\b_ShadowMode\s*\(', line))
        self.assertEqual(declared_value(mode), 0)
        self.assertIn('Native,0,ThreeBand,1', mode)
        for name in ('_ShadowCurveLUT', '_SkinResponseLUT'):
            self.assertTrue(any(re.search(r'\b'+name+r'\s*\(', line) for line in source.splitlines()))
        declaration = json.loads((ROOT/'Skin_URP_Commercial/Documentation~/MaterialContract.json').read_text(encoding="utf-8-sig"))
        self.assertEqual(declaration['threeBandShadow']['modes'], {'Native': 0, 'ThreeBand': 1})


if __name__ == '__main__':
    unittest.main()
