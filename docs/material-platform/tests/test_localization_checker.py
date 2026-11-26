import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

source = Path(__file__).resolve().parents[1] / 'check_localization.py'
spec = importlib.util.spec_from_file_location('localization_checker', source)
localization = importlib.util.module_from_spec(spec)
spec.loader.exec_module(localization)


def shader(properties):
    return 'Shader "Ho/Fixture" { Properties {\n' + properties + '\n} SubShader { Pass {} } }'


def entry(source, translation='中文', **extra):
    return dict(source=source, translation=translation, **extra)


class LocalizationBoundaries(unittest.TestCase):
    def package(self, directory, properties, entries, editor=''):
        root = Path(directory) / 'Fixture'
        (root / 'Runtime').mkdir(parents=True)
        (root / 'Editor/Localization').mkdir(parents=True)
        (root / 'Runtime/Fixture.shader').write_text(shader(properties), encoding='utf-8')
        (root / localization.CATALOG).write_text(json.dumps({'entries': entries}), encoding='utf-8')
        if editor:
            (root / 'Editor/Enums.cs').write_text(editor, encoding='utf-8')
        return root

    def test_new_visible_property_requires_catalogue_update(self):
        with tempfile.TemporaryDirectory() as directory:
            root = self.package(directory, '_Base("Base Map", 2D)="white" {}', [entry('Base Map')])
            self.assertEqual([], localization.check_package(root)['errors'])
            path = root / 'Runtime/Fixture.shader'
            path.write_text(shader('_Base("Base Map", 2D)="white" {}\n_Strength("Coat Strength", Float)=1'), encoding='utf-8')
            self.assertTrue(any("missing translation 'Coat Strength'" in error for error in localization.check_package(root)['errors']))

    def test_hidden_companion_is_covered_but_retired_hidden_inputs_are_not(self):
        props = ('[Tex(G, _Tint)] _Map("Map", 2D)="white" {}\n'
                 '[Hidden] _Tint("Tint", Color)=(1,1,1,1)\n'
                 '[Hidden] _Unused("Retired Color", Color)=(1,1,1,1)\n'
                 '[HideInInspector] _Other("Internal", Float)=0')
        required, count, errors = localization.requirements(shader(props))
        self.assertEqual({'Map', 'Tint'}, set(required))
        self.assertEqual(2, count)
        self.assertEqual([], errors)

    def test_duplicate_and_conflicting_keys_are_rejected(self):
        for translation in ['颜色', '别的颜色']:
            with self.subTest(translation=translation):
                _, errors = localization.catalogue({'entries': [entry('Color', '颜色'), entry('Color', translation)]})
                self.assertTrue(any('duplicate source: Color' in error for error in errors))

    def test_blank_translation_cannot_count_as_coverage(self):
        for translation in ['', '  ', None, 1]:
            with self.subTest(translation=translation):
                _, errors = localization.catalogue({'entries': [entry('Color', translation)]})
                self.assertTrue(any('blank or invalid translation' in error for error in errors))

    def test_chinese_authored_labels_require_clean_english_override(self):
        for english in [None, '', '颜色 Color', '色相']:
            with self.subTest(english=english):
                _, errors = localization.catalogue({'entries': [entry('主色', english=english)]})
                self.assertTrue(any('Chinese source needs' in error for error in errors))
        self.assertEqual([], localization.catalogue({'entries': [entry('主色', english='Base Color')]})[1])

    def test_button_commands_never_become_translation_keys(self):
        text = shader('[Button(G)] _Action("Run@C#:Example.Run(中文参数)@Docs@URL:https://example.com", Float)=0')
        required, _, errors = localization.requirements(text)
        self.assertEqual({'Run', 'Docs'}, set(required))
        self.assertEqual([], errors)
        self.assertIn('C#:Example.Run(中文参数)', text)
        _, errors = localization.catalogue({'entries': [entry('C#:Example.Run()')]})
        self.assertTrue(any('command identifiers' in error for error in errors))

    def test_custom_reflected_enum_evolution_is_detected(self):
        with tempfile.TemporaryDirectory() as directory:
            root = self.package(directory, '[SubEnum(G, Example.Mode)] _Mode("Mode", Float)=0',
                                [entry('Mode'), entry('Opaque'), entry('Cutout')],
                                'namespace Example { public enum Mode { Opaque=0, Cutout=1 } }')
            self.assertEqual([], localization.check_package(root)['errors'])
            (root / 'Editor/Enums.cs').write_text('namespace Example { enum Mode { Opaque, Cutout, Iridescent } }', encoding='utf-8')
            self.assertTrue(any("missing translation 'Iridescent'" in error for error in localization.check_package(root)['errors']))

    def test_runtime_owned_custom_enum_is_supported(self):
        with tempfile.TemporaryDirectory() as directory:
            root = self.package(directory, '[SubEnum(G, Example.DebugView)] _Mode("Debug", Float)=0',
                                [entry('Debug'), entry('Normal'), entry('Albedo')])
            (root / 'Runtime/DebugView.cs').write_text(
                'namespace Example { public enum DebugView { Normal=0, Albedo=1 } }', encoding='utf-8')
            self.assertEqual([], localization.check_package(root)['errors'])

    def test_technical_rendering_enum_does_not_require_unity_source(self):
        required, _, errors = localization.requirements(shader('[SubEnum(G, UnityEngine.Rendering.CullMode)] _Cull("Cull", Float)=2'))
        self.assertEqual({'Cull'}, set(required))
        self.assertEqual([], errors)
        self.assertEqual([], localization.catalogue({'entries': [entry('Cull', 'Cull')]})[1])

    def test_explicit_options_and_semantic_channels_are_display_names(self):
        text = shader('[SubEnum(G, Base_UV,0,Second_UV,1)] _Mode("UV Mode", Float)=0\n'
                      '[PackedVector(G, Scale_U,Neg4,4,Offset_V,Neg1,1)] _UV("UV", Vector)=(1,1,0,0)')
        required, _, errors = localization.requirements(text)
        self.assertEqual({'UV Mode', 'Base UV', 'Second UV', 'UV', 'Scale U', 'Offset V'}, set(required))
        self.assertEqual([], errors)

    def test_keyword_enum_translates_names_without_consuming_keyword_identifiers(self):
        text = shader('[KWEnum(G, Warm_Wool,_WOOL,Silk,_SILK)] _Fabric("Fabric", Float)=0\n'
                      '[KWEnum(Glossy,_GLOSSY,Rough,_ROUGH)] _Finish("Finish", Float)=0')
        required, _, errors = localization.requirements(text)
        self.assertEqual({'Fabric', 'Warm Wool', 'Silk', 'Finish', 'Glossy', 'Rough'}, set(required))
        self.assertEqual([], errors)

    def test_encoded_hints_attributes_and_multiline_properties_are_covered(self):
        text = shader('// _Fake("Ignore", Float)=0\n'
                      '[Title(Repo Shader)]\n[Tooltip("Alpha, beta")]\n[Helpbox(Use_linear_data)]\n'
                      '_P(\n"Normal#Property hint%Property help", Float)=0\n'
                      '/* _Old("Ignore too", Float)=0 */')
        required, _, errors = localization.requirements(text)
        self.assertEqual({'Normal', 'Property hint', 'Property help', 'Alpha, beta', 'Use linear data'}, set(required))
        self.assertEqual([], errors)

    def test_unresolved_custom_enum_and_invalid_source_fail_closed(self):
        _, _, errors = localization.requirements(shader('[SubEnum(G, Example.Missing)] _Mode("Mode", Float)=0'))
        self.assertTrue(any('unresolved custom enum' in error for error in errors))
        with self.assertRaisesRegex(ValueError, 'unterminated'):
            localization.properties('Shader "Ho/Fixture" { Properties { _A("A", Float)=0')


if __name__ == '__main__':
    unittest.main()
