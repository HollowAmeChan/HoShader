"""Contract checks for the shipped post examples and optional Python authoring tool."""

from copy import deepcopy
from importlib.util import find_spec, module_from_spec, spec_from_file_location
import json
from pathlib import Path
import re
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
POST = ROOT / "HoUrpExtension/Runtime/Post"
GUIDES = ROOT / "HoUrpExtension/Documentation~"
SPEC = spec_from_file_location("check_post_timeline", ROOT / "Tools~/HoUrpExtension/check_post_timeline.py")
tool = module_from_spec(SPEC)
SPEC.loader.exec_module(tool)


def read(path):
    return path.read_text(encoding="utf-8-sig")


def examples():
    stage = read(GUIDES / "PostTimeline.md").split("```json\n", 1)[1].split("```", 1)[0]
    return json.loads(stage), tool.load(GUIDES / "StageScreen.example.json")


class PostManualTests(unittest.TestCase):
    def test_visible_labels_and_stable_ids_match_the_effect_table(self):
        catalog = read(POST / "HoPostCatalog.cs")
        enum = read(POST / "HoPostEffect.cs").split("public enum HoPostEffect", 1)[1].split("}", 1)[0]
        ids = dict(re.findall(r"(\w+)\s*=\s*(\d+)", enum))
        visible = re.findall(r'new\(HoPostEffect\.(\w+),\s*"([^"]+)",\s*"', catalog)
        text = read(GUIDES / "Effects.md")
        rows = re.findall(r"^\| ([^|]+) \| `(\w+)` (\d+) \|", text, re.M)
        self.assertGreater(len(visible), 40)
        self.assertCountEqual(rows, [(label, name, ids[name]) for name, label in visible])
        self.assertIn(f"浏览器公开 {len(visible)} 项", text)

    def test_example_bindings(self):
        stage, screen = examples()
        self.assertEqual({track["layerId"] for track in stage["tracks"]}, {"stage-id"})
        self.assertEqual({track["layerId"] for track in screen["tracks"]},
                         {"scan-id", "split-id", "glow-id", "noise-id"})
        self.assertEqual(len(screen["tracks"]), 13)
        for track in screen["tracks"]:
            self.assertEqual([(key["start"], key["end"]) for key in track["clips"]], [(30, 60)])
        fields = read(POST / "Animation/HoPostFields.cs")
        for script in (stage, screen):
            for track in script["tracks"]:
                self.assertIn(f'[HoPostEffect.{track["effect"]}]', fields)
                self.assertIn('"' + track["field"] + '"', fields)

    def test_filter_reference_and_cue_use_visible_writable_effects(self):
        catalog = read(POST / "HoPostCatalog.cs")
        names = dict(re.findall(r'new\(HoPostEffect\.(\w+),\s*"([^"]+)",\s*"', catalog))
        excluded = {"RTGI", "RTDI", "CustomMaterial", "SurfaceMaterial"}
        rows = re.findall(r"^\| (.+?) `(\w+)` \| ([^|]+) \| ([^|]+) \|$",
                          read(GUIDES / "PostFilterFields.md"), re.MULTILINE)
        self.assertCountEqual([effect for _, effect, _, _ in rows], names.keys() - excluded)
        fields = {}
        for label, effect, normal, steps in rows:
            self.assertEqual(names[effect], label)
            keys = re.findall(r"`(\w+)`", normal + " " + steps)
            self.assertTrue(keys, effect)
            self.assertEqual(len(keys), len(set(keys)), effect)
            fields[effect] = set(keys) | {"intensity"}
        script = tool.load(GUIDES / "PostFilterCue.example.json")
        self.assertEqual({t["layerId"] for t in script["tracks"]}, {"wash-id", "flare-id", "bars-id"})
        for track in script["tracks"]:
            self.assertIn(track["field"], fields[track["effect"]])

    def test_reject_duplicate_keys_and_nonfinite_input(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "invalid.json"
            for data in ('{"a": 1, "a": 2}', '{"a": 1e400}', '{"a": NaN}', '{"a": -Infinity}'):
                path.write_text(data, encoding="utf-8")
                with self.assertRaises(ValueError, msg=data):
                    tool.load(path)


@unittest.skipUnless(find_spec("jsonschema"), "Strict validation uses the optional jsonschema 4 dependency")
class PostPreflightTests(unittest.TestCase):
    def setUp(self):
        self.script = examples()[0]
        self.layer = {
            "layerId": "stage-id", "effect": "StageGrade", "access": "fields", "enabled": True,
            "mask": False, "history": False, "fields": [
                {"field": "exposureEV", "kind": "Number", "min": -10, "max": 10, "value": [0]},
                {"field": "lightACenter", "kind": "Pair", "min": -2, "max": 3, "value": [0, 0]},
            ],
        }
        self.inventory = {"version": 1, "enabled": True, "overridesLayers": True, "layers": [self.layer]}

    def test_schema_and_examples(self):
        from jsonschema import Draft202012Validator
        schema = tool.load(tool.SCHEMA)
        Draft202012Validator.check_schema(schema)
        for example in (*examples(), tool.load(GUIDES / "PostFilterCue.example.json")):
            Draft202012Validator(schema).validate(example)
        self.assertEqual(tool.check(self.script, self.inventory),
                         {"ok": True, "tracks": 2, "clips": 3, "warnings": []})

    def test_ambiguous_or_invalid_bindings_fail(self):
        for update, error in [
            (lambda s, t, c: s.update(version=1.0), "SCHEMA"),
            (lambda s, t, c: t.update(priority=True), "SCHEMA"),
            (lambda s, t, c: c.update(fadeInn=5), "SCHEMA"),
            (lambda s, t, c: c.update(start=.25), "SCHEMA"),
            (lambda s, t, c: c.update(weight=-1), "SCHEMA"),
            (lambda s, t, c: t.update(layerId="gone"), "LAYER_NOT_FOUND"),
            (lambda s, t, c: t.update(effect="Glow"), "EFFECT_MISMATCH"),
            (lambda s, t, c: t.update(field="enabled"), "UNAVAILABLE_FIELD"),
            (lambda s, t, c: c.update(value=[22]), "FIELD_OUT_OF_RANGE"),
            (lambda s, t, c: c.update(value=[1, 2]), "FIELD_TYPE_MISMATCH"),
            (lambda s, t, c: c.update(fadeIn=61), "INVALID_INTERVAL"),
            (lambda s, t, c: s["tracks"].append(t), "DUPLICATE_TRACK_ID"),
            (lambda s, t, c: t["clips"].append(c), "DUPLICATE_CLIP_ID"),
        ]:
            script = deepcopy(self.script)
            track = script["tracks"][0]
            update(script, track, track["clips"][0])
            with self.assertRaisesRegex(ValueError, "^" + error):
                tool.check(script, self.inventory)
        self.inventory["layers"].append(self.layer)
        with self.assertRaisesRegex(ValueError, "^INVALID_LAYER_ID"):
            tool.check(self.script, self.inventory)

    def test_inactive_modes_and_dependencies_warn_without_rewriting_keys(self):
        self.inventory["enabled"] = False
        self.layer.update(enabled=False, mask=True, maskPreview=True)
        self.layer["fields"][1]["activeInMode"] = False
        original = deepcopy(self.script)
        self.assertCountEqual(tool.check(self.script, self.inventory)["warnings"], [
            "SOURCE_VOLUME_INACTIVE", "LAYER_MUTED stage-id", "CHECK_REGION_INPUT stage-id",
            "MASK_PREVIEW stage-id", "FIELD_INACTIVE_IN_MODE stage-id lightACenter",
        ])
        self.assertEqual(original, self.script)

    def test_stage_notes_are_local_and_only_resolved_when_referenced(self):
        self.script["version"] = 2
        note = "舞台 / 镜头 主光"
        self.layer["bindingKey"] = note
        second = deepcopy(self.layer)
        second.update(layerId="spare", enabled=False)
        self.inventory["layers"].append(second)
        self.assertTrue(tool.check(self.script, self.inventory)["ok"])
        track = self.script["tracks"][0]
        del track["layerId"]
        track.update(bindingKey=note, optional=True)
        with self.assertRaisesRegex(ValueError, "^AMBIGUOUS_BINDING_KEY"):
            tool.check(self.script, self.inventory)
        second["bindingKey"] = ""
        track["bindingKey"] = "   " + note
        self.assertEqual(tool.check(self.script, self.inventory)["warnings"], [])
        track["bindingKey"] = "missing"
        self.assertEqual(tool.check(self.script, self.inventory)["warnings"],
                         [f"OPTIONAL_LAYER_MISSING {track['id']} 'missing'"])
        track["optional"] = False
        with self.assertRaisesRegex(ValueError, "^LAYER_NOT_FOUND"):
            tool.check(self.script, self.inventory)
        track.update(layerId="stage-id")
        with self.assertRaisesRegex(ValueError, "^SCHEMA"):
            tool.check(self.script, self.inventory)

    def test_relative_operands_and_versions(self):
        track = self.script["tracks"][0]
        clip = track["clips"][0]
        clip.update(op="multiply", value=[12])
        with self.assertRaisesRegex(ValueError, "^SCHEMA"):
            tool.check(self.script, self.inventory)
        self.script["version"] = 2
        for op in ("add", "subtract", "multiply"):
            clip["op"] = op
            self.assertTrue(tool.check(self.script, self.inventory)["ok"])
        clip.update(value=[1e100])
        with self.assertRaisesRegex(ValueError, "^NONFINITE_NUMBER"):
            tool.check(self.script, self.inventory)
        clip.update(value=[1])
        self.layer["fields"][0]["kind"] = "Step"
        with self.assertRaisesRegex(ValueError, "^DISCRETE_OPERATION"):
            tool.check(self.script, self.inventory)
        clip["op"] = "typo"
        with self.assertRaisesRegex(ValueError, "^SCHEMA"):
            tool.check(self.script, self.inventory)

    def test_shared_cue_chooses_the_lens_and_allows_a_missing_lamp_layer(self):
        script = tool.load(GUIDES / "PostStageCue.example.json")

        def layer(key, note, effect, names):
            fields = [dict(field=n, kind="Number", min=0, max=1, value=[.25]) for n in names]
            return dict(layerId=key, bindingKey=note, name="same", effect=effect,
                        enabled=True, history=False, mask=False, access="fields", fields=fields)

        layers = [layer("a", "灯饰柔光", "Glow", ["intensity"]),
                  layer("b", "镜头辉光", "Glow", ["intensity", "threshold", "gain"]),
                  layer("c", "上下渐变", "Gradient", ["opacity"]),
                  layer("d", "远景雾", "DepthFog", ["intensity"])]
        self.inventory["layers"] = layers
        self.assertEqual(tool.check(script, self.inventory),
                         {"ok": True, "tracks": 7, "clips": 8, "warnings": []})
        layers.pop(0)
        layers.reverse()
        self.assertEqual(tool.check(script, self.inventory)["warnings"],
                         ["OPTIONAL_LAYER_MISSING lamps '灯饰柔光'"])
