"""Portable, read-only HoDynamics integration and HoMotion scheduling tests."""

import copy
import json
import os
from pathlib import Path
import re
import sys
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
SCRIPTS = ROOT / ".agents/skills/ho-live-motion/scripts"
sys.path.insert(0, str(SCRIPTS))
import motion_probe
from motion_dynamics import Dynamics, file_in, inspect, inputs, map_recipe, selection_plan, try_preview


def example():
    source = dict(
        fps=30, frames=7696, actors={"lead": "A", "partner": "B"}, roster=["A", "B"], inputs=["a.npz", "b.npz"]
    )
    return dict(
        version=1,
        clock={"fps": "60000/1001"},
        parts=[
            dict(role="lead", slot=4, actor="Y", cuts=[{"clip": "song"}]),
            dict(role="partner", slot=0, actor="X", cuts=[{"clip": "song"}]),
        ],
        takes={"song": source},
        sections=[dict(name="chorus", start="3730/30", end="3991/30")],
    )


class Show(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.path = self.root / "show.json"
        self.show = example()
        self.lead = self.show["parts"][0]
        self.take = self.show["takes"]["song"]

    def run_command(self, cmd, *values):
        self.path.write_text(json.dumps(self.show), encoding="utf-8")
        args = motion_probe.parser().parse_args([cmd, str(self.path), *map(str, values)])
        return motion_probe.probe(args)

    def locate(self, *values):
        return self.run_command("locate", "--role", "lead", *values)["location"]

    def test_section_and_inclusive_source_keys(self):
        loc = self.run_command("locate", "--slot", 4, "--section", "chorus")["location"]
        self.assertEqual(loc["performer"], "A")
        self.assertEqual(loc["sourceFrames"], [3730, 3990])
        self.assertEqual(loc["spans"][0]["role"], "lead")
        self.show["sections"].append(dict(name="chorus", start=0, end=2))
        with self.assertRaisesRegex(ValueError, "Ambiguous"):
            self.locate("--section", "chorus")
        self.assertEqual(self.locate("--section", "chorus", "--occurrence", 2), loc)
        self.assertEqual(self.locate("--section", "chorus", "--occurrence", 1)["sourceFrames"], [0, 59])

    def test_rational_frame_clock_and_end(self):
        loc = self.locate("--show-frames", 600, 1200)
        self.assertEqual(loc["sourceFrames"], [301, 600])
        self.assertEqual(self.locate("--seconds", "256.5", "7696/30")["sourceFrames"], [7695, 7695])
        self.assertEqual(self.locate("--frame", 1)["sourceFrames"], [1, 1])
        self.assertIn("no_source_key", self.locate("--frame", 2)["blocked"])
        self.assertIn("held_pose", self.locate("--seconds", 257, 260)["blocked"])
        self.assertEqual(self.locate("--seconds", 257, 260)["spans"][0]["main"][0]["sample"], [256.5] * 3)

    def test_three_clocks_and_non_invertible_stage(self):
        self.show["clock"] = dict(
            fps=60, clipIn="12928/60", stage=dict(origin=215.58, start=55.37, speed=0.8, bounds=[46, 89.3])
        )
        for frame, stage in [(355, 60.01266), (300, 59.27932), (0, 55.27932), (355, 60.01266)]:
            row = self.locate("--frame", frame)["spans"][0]
            self.assertAlmostEqual(row["show"][0], frame / 60)
            self.assertAlmostEqual(row["main"][0]["sample"][0], (12928 + frame) / 60)
            self.assertAlmostEqual(row["stage"][0], stage, delta=1e-4)
        self.assertEqual(self.locate("--frame", 3000)["spans"][0]["stage"], [89.3, 89.3])

    def test_source_time_holds_speed_joins_and_reuse(self):
        self.lead["cuts"] = [
            dict(clip="song", start=1, to=2),
            {"clip": "song", "start": 4, "from": 10, "to": 16, "speed": 2},
            dict(clip="song", start=7, to=3),
        ]
        loc = self.locate("--seconds", 4.5, 5)
        self.assertEqual((loc["sourceFrames"], loc["cutIndex"], loc["sameClipCuts"]), ([330, 359], 1, [0, 1, 2]))
        self.assertAlmostEqual(self.locate("--seconds", 3, 4)["spans"][0]["main"][0]["sample"][0], 2 - 1 / 30)
        self.assertEqual(self.locate("--seconds", 7, 8)["sourceFrames"], [0, 29])
        self.assertIn("multiple_cuts", self.locate("--seconds", 6, 8)["blocked"])
        self.assertIn("held_pose", self.locate("--seconds", 0, 1)["blocked"])

    def test_crossfade_layer_reference_and_duplicate_names(self):
        self.lead["cuts"] = [dict(clip="song", to=18), dict(clip="song", start=16, to=150)]
        self.lead["layers"] = [
            dict(
                name="Echo",
                blend="Additive",
                mask="LeftWrist",
                strength=0.5,
                strips=[dict(clip="song", reference="A", speed=0.7, start=16, fadeIn=2)],
            ),
            dict(name="Echo", mask="Head", strips=[dict(clip="song", speed=0.5, start=16, to=1)]),
        ]
        loc = self.locate("--seconds", 16, 18)
        self.assertEqual(set(loc["blocked"]), {"crossfade", "layered_pose", "multiple_cuts"})
        row = loc["spans"][0]
        self.assertEqual([x["weight"] for x in row["main"]], [[1, 0.5, 0], [0, 0.5, 1]])
        self.assertEqual([x["index"] for x in row["layers"]], [0, 1])
        strip = row["layers"][0]["strips"][0]
        self.assertEqual(strip["referenceSample"], [0, 0.7, 1.4])
        self.assertEqual(strip["weight"], [0, 0.25, 0.5])
        self.assertEqual(row["layers"][1]["strips"][0]["sample"][1], 0.5)
        r = self.run_command("preview", "--role", "lead", "--seconds", 16, 18, "--side", "L", "--preset", "wide")
        self.assertFalse(r["ok"])
        self.assertEqual(r["reason"], "ambiguous_source")
        self.lead["layers"][0]["muted"] = True
        self.assertFalse(self.locate("--seconds", 18, 19)["blocked"])

    def test_loop_and_motion_clamp(self):
        self.show["clock"] = dict(loopSeconds=3)
        self.assertEqual(self.locate("--seconds", 6, 7)["sourceFrames"], [0, 29])
        self.assertIn("loop_boundary", self.locate("--seconds", 2, 4)["blocked"])
        self.show["clock"] = dict(motion=dict(speed=0.5, bounds=[1, 8]))
        self.assertIn("held_pose", self.locate("--seconds", 1, 3)["blocked"])
        self.assertEqual(self.locate("--seconds", 3, 4)["sourceFrames"], [45, 59])

    def test_cast_change_and_duplicate_slot(self):
        self.show["cast"] = [
            dict(slot=2, role="partner", actor="X", start=0, end=10),
            dict(slot=2, role="lead", actor="A2", start=10, end=15),
        ]
        loc = self.run_command("locate", "--slot", 2, "--seconds", 9, 11)["location"]
        self.assertIn("cast_change", loc["blocked"])
        self.assertEqual([x["actor"] for x in loc["spans"]], ["X", "A2"])
        self.assertEqual(self.locate("--seconds", 10, 11)["performer"], "A")
        with self.assertRaises(ValueError):
            self.locate("--seconds", 11, 16)
        self.show["cast"][0]["end"] = 12
        with self.assertRaises(ValueError):
            self.run_command("locate", "--slot", 2, "--seconds", 10, 11)

    def test_do_not_promote_mismatched_clip_clocks(self):
        for fps, count in [(24, 6156), (30, 7695), (60, 7696)]:
            self.lead["cuts"][0].update(fps=fps, frames=count)
            report = self.run_command(
                "preview", "--role", "lead", "--seconds", 0, 2, "--side", "L", "--preset", "wide"
            )
            self.assertFalse(report["ok"])
            self.assertIn("clip_clock_mismatch", report["location"]["blocked"])
            clip = report["location"]["spans"][0]["main"][0]
            self.assertEqual(clip["takeClock"], dict(fps=30, frames=7696))
            self.assertNotIn("engine", report)

    def test_source_alignment_requires_all_neighbours_and_placement(self):
        def context():
            return self.run_command("locate", "--role", "lead", "--seconds", 2, 3)["sourceProxy"]

        peer = self.show["parts"][1]
        self.assertTrue(context()["aligned"])
        peer["cuts"][0]["offsetXZ"] = {"x": 0, "y": 0}
        self.assertTrue(context()["aligned"])
        peer["cuts"][0]["offsetXZ"] = [0.1, 0]
        self.assertIn("different_placement", context()["issues"])
        peer["cuts"][0] = dict(clip="song", start=1)
        self.assertIn("different_source_time", context()["issues"])
        peer["cuts"][0] = dict(clip="song")
        peer["formation"] = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0]
        self.assertIn("unknown_formation", context()["issues"])
        self.lead["formation"] = peer["formation"].copy()
        self.assertTrue(context()["aligned"])
        peer["formation"][3] = 0.1
        self.assertIn("different_formation", context()["issues"])
        peer["layers"] = [dict(strips=[dict(clip="song")])]
        self.assertIn("layered_pose", context()["issues"])
        self.show["parts"].pop()
        self.assertEqual(context()["missingPerformers"], ["B"])
        self.assertFalse(context()["aligned"])
        self.assertFalse(context()["audited"])
        result = self.run_command(
            "preview",
            "--role",
            "lead",
            "--seconds",
            2,
            3,
            "--preset",
            "punch",
            "--side",
            "L",
            "--require-neighbours",
        )
        self.assertEqual(result["reason"], "neighbours_unavailable")
        self.assertFalse(result["ok"])
        self.assertNotIn("engine", result)

    def test_clip_revision_and_performer_must_match(self):
        self.lead["cuts"][0]["sha256"] = "a" * 64
        self.assertIn("unverified_clip", self.locate("--seconds", 0, 1)["blocked"])
        self.take["clips"] = {"song": dict(performer="B", sha256="a" * 64)}
        self.assertIn("clip_performer_mismatch", self.locate("--seconds", 0, 1)["blocked"])
        self.take["clips"]["song"].update(performer="A", sha256="b" * 64)
        self.assertIn("clip_hash_mismatch", self.locate("--seconds", 0, 1)["blocked"])
        self.take["clips"]["song"]["sha256"] = "a" * 64
        self.assertFalse(self.locate("--seconds", 0, 1)["blocked"])

    def test_fbx_import_and_catalog_must_agree(self):
        clip = self.lead["cuts"][0]
        clip.update(path="Assets/Lead.fbx", sha256="a" * 64, metaSha256="b" * 64)
        record = dict(
            take="myTake",
            glb={"path": "dance.glb"},
            actors=[
                dict(name="A", id=1, fbx=dict(sha256="a" * 64), fbx_meta=dict(sha256="b" * 64)),
                dict(name="B", id=2),
            ],
        )
        catalog = dict(takes=[record], samples=7696, fps=30)
        (self.root / "catalog.json").write_text(json.dumps(catalog), encoding="utf-8")
        take = dict(catalog="catalog.json", take="myTake", actors=self.take["actors"])
        self.show["takes"]["song"] = take
        self.assertFalse(self.locate("--seconds", 0, 1)["blocked"])
        clip["metaSha256"] = "c" * 64
        take["clips"] = {"song": dict(performer="A", metaSha256="c" * 64)}
        self.assertIn("import_hash_mismatch", self.locate("--seconds", 0, 1)["blocked"])
        clip["metaSha256"] = "b" * 64
        self.assertIn("import_hash_mismatch", self.locate("--seconds", 0, 1)["blocked"])

    def test_shared_skill_example_can_be_located_without_tool(self):
        guide = (SCRIPTS.parent / "references/dynamics.md").read_text(encoding="utf-8")
        self.show = json.loads(re.search(r"```json\n(.*?)\n```", guide, re.S)[1])
        result = self.run_command("locate", "--role", "lead", "--section", "副歌", "--occurrence", 2)
        self.assertEqual(result["location"]["sourceFrames"], [1440, 1619])
        self.assertEqual(result["protections"], 3)
        self.assertEqual(result["pins"], [1498])

    def test_missing_optional_tool_and_config_paths(self):
        folder = self.root / "empty"
        folder.mkdir()
        config = self.root / "probe.json"
        config.write_text('{"dynamics":"empty"}', encoding="utf-8")
        with patch.dict(os.environ, {}, clear=True):
            cfg = motion_probe.settings(config)
            self.assertEqual(Path(cfg["dynamics"]), folder)
            doctor = Dynamics(cfg).doctor(cfg)
            self.assertTrue(doctor["locate"])
            self.assertFalse(doctor["dynamics"]["available"])
            self.assertIn("--dynamics", doctor["dynamics"]["error"])
            self.assertFalse(doctor["detected"]["ajian"])
            self.assertEqual(list(folder.iterdir()), [])

    def test_missing_or_swapped_rig(self):
        (self.root / "a.vmd").touch()
        (self.root / "rig.pmx").touch()
        with self.assertRaisesRegex(ValueError, "matching"):
            inputs(self.root, dict(inputs=["a.vmd"]))
        source, checks = inputs(self.root, dict(inputs=["a.vmd"], rig="rig.pmx"))

        class Engine:
            def call(self, op, **kwargs):
                return dict(
                    actors=[dict(actor="A")],
                    inputs=[dict(sha256=checks[self_path], rig_sha256="other", performers=["A"])],
                )

        self_path = self.root / "a.vmd"
        with self.assertRaisesRegex(ValueError, "rig hash"):
            inspect(Engine(), source, checks)

    def test_no_unknown_clip_promotion(self):
        p = self.root / "cast.json"
        p.write_text(json.dumps(dict(version=1, parts=self.show.pop("parts"))), encoding="utf-8")
        self.show["snapshot"] = p.name
        self.show["takes"]["song"]["clips"] = ["some-other-guid:100"]
        with self.assertRaises(ValueError):
            self.locate("--seconds", 0, 1)  # An unlinked clip also needs independent timing metadata.
        snapshot = json.loads(p.read_text())
        for row in snapshot["parts"]:
            row["cuts"][0].update(fps=30, frames=7696)
        p.write_text(json.dumps(snapshot))
        loc = self.locate("--seconds", 0, 1)
        self.assertIn("unmapped_clip", loc["blocked"])
        self.assertNotIn("sourceFrames", loc)

    def test_numeric_selectors_source_scope_and_partner_contacts(self):
        self.take.update(
            recipe=dict(
                actors=[1],
                sides="L",
                frames=[10, 90],
                pins=[33],
                protect=[[40, 41], dict(actors=[2], sides="R", frames=[66, 69])],
                layers=[dict(actors=[2], sides="R", frames=[12, 76])],
            ),
            contacts=[
                dict(
                    name="pair",
                    frames=[80, 85],
                    ends=[dict(actor=1, bone="LeftHand"), dict(actor=2, bone="RightHand")],
                )
            ],
        )
        before = copy.deepcopy(self.take)
        plan, events, names = map_recipe(self.root, self.take)
        self.assertEqual(self.take, before)
        self.assertEqual((plan["actors"], plan["layers"][0]["actors"]), (["A"], ["B"]))
        self.assertEqual(plan["protect"][:2], [[40, 41], dict(actors=["B"], sides="R", frames=[66, 69])])
        self.assertEqual([x["actor"] for x in events[0]["ends"]], ["A", "B"])
        self.assertEqual([x["sides"] for x in plan["protect"][2:]], ["L", "R"])
        self.assertEqual(names, {"A", "B"})
        loc = dict(sourceFrames=[10, 20], performer="A", fps=30)
        with self.assertRaises(ValueError):
            selection_plan(plan, loc, "L", False)
        del plan["layers"]
        self.assertEqual(selection_plan(plan, loc, "L", False)["pins"], [33])
        for who, sides, span in [("A", "R", [11, 20]), ("B", "L", [11, 20]), ("A", "L", [3, 15])]:
            with self.assertRaises(ValueError):
                selection_plan(plan, dict(loc, sourceFrames=span, performer=who), sides, False)
        del self.take["roster"]
        with self.assertRaisesRegex(ValueError, "original roster"):
            map_recipe(self.root, self.take)

    def test_data_boundary_and_stale_hash(self):
        with self.assertRaises(ValueError):
            file_in(self.root, str(Path(__file__).resolve()))
        self.path.write_text("x")
        with self.assertRaisesRegex(ValueError, "hash"):
            inputs(self.root, dict(inputs=[dict(path="show.json", sha256="old")]))
        self.take["cmd"] = "apply"
        with self.assertRaises(ValueError):
            self.locate("--seconds", 0, 1)
        with self.assertRaises(ValueError):
            Dynamics({}).call("apply")
        self.assertFalse((self.root / "Assets").exists())

    def test_ambiguous_roster_and_untrusted_request(self):
        self.take["recipe"] = dict(cmd="apply", plan=dict(actors=[1]))
        with self.assertRaisesRegex(ValueError, "tune/preview"):
            self.locate("--seconds", 0, 1)
        self.take["recipe"] = dict(actors=[1])
        self.take["roster"] = ["A", "A"]
        with self.assertRaisesRegex(ValueError, "original roster"):
            self.locate("--seconds", 0, 1)
        self.take["roster"] = ["A", "B"]
        self.take["actors"]["partner"] = "A"
        with self.assertRaisesRegex(ValueError, "Two roles"):
            self.locate("--seconds", 0, 1)


class Preview(unittest.TestCase):
    def setUp(self):
        self.calls = []
        self.args = motion_probe.parser().parse_args(
            "preview show.json --role lead --seconds 0 3 --side L --speed-pct 25 --max-mm 78 --details".split()
        )
        self.info = dict(
            actors=[dict(actor="A", fps=30, frames=90), dict(actor="B", fps=30, frames=90)], inputs=[]
        )
        self.plan = dict(actors=["A"], sides="L", frames=[0, 89], substeps=8, pins=[60], protect=[[23, 29]])
        self.replies = dict(
            tune=dict(
                read_only=True,
                inputs=[],
                target_met=True,
                recommended=True,
                goals={"speed_pct": 25},
                reason="within_tolerance",
                max_mm=78,
                window={},
                warnings=[],
                choice={},
                trials=[],
                tolerance_pct_points=dict(speed_pct=4),
                plan=dict(self.plan, power=0.3),
            ),
            preview=dict(
                verified=True,
                changed=True,
                frames=90,
                fps=30,
                subframe_audit=dict(steps=8, actors=2, intermediate_times_checked=21, risk={}),
                actors=[
                    dict(
                        actor="A",
                        changed_frames=40,
                        frozen_wrist_displacement_mm=0,
                        root_and_leg_displacement_mm=0,
                        speed_peak_ratio=1.25,
                        speed_peak_count=2,
                        max_wrist_travel_mm=75,
                    ),
                    dict(actor="B", changed_frames=0),
                ],
                new_or_worse_proxy_pairs=0,
            ),
        )

    def call(self, op, **kwargs):
        self.calls.append((op, kwargs))
        return self.replies[op]

    def attempt(self):
        return try_preview(self, dict(inputs=["dance.glb"]), self.info, self.plan, self.args)

    def test_success_never_applies(self):
        result = self.attempt()
        self.assertTrue(result["candidate"])
        self.assertEqual(result["reason"], "source_only")
        self.assertEqual([x[0] for x in self.calls], ["tune", "preview"])
        self.assertEqual(self.calls[-1][1]["plan"], self.replies["tune"]["plan"])
        self.assertNotIn("speed_pct", self.calls[0][1]["plan"])

    def test_no_silent_fallback(self):
        self.replies["tune"].update(target_met=False, reason="insufficient_samples", plan=None)
        self.assertFalse(self.attempt()["candidate"])
        self.assertEqual(len(self.calls), 1)

    def test_lost_guards_rejected(self):
        del self.replies["tune"]["plan"]["pins"]
        with self.assertRaisesRegex(ValueError, "guards"):
            self.attempt()
        self.assertEqual(len(self.calls), 1)

    def test_missing_actor_audit_and_request_mismatch(self):
        self.replies["preview"]["subframe_audit"]["actors"] = 1
        self.assertEqual(self.attempt()["reason"], "missing_subframe_audit")
        self.replies["tune"]["max_mm"] = None
        with self.assertRaisesRegex(ValueError, "wrist limit"):
            self.attempt()

    def test_invalid_goals_do_not_start_engine(self):
        for option, value in (("preset", "stage"), ("tries", 13), ("speed_pct", 0), ("max_mm", 0)):
            with patch.object(self.args, option, value), self.assertRaises(ValueError):
                self.attempt()
        self.assertEqual(self.calls, [])

    def test_worsening_or_other_performer(self):
        self.replies["preview"]["new_or_worse_proxy_pairs"] = 1
        self.assertFalse(self.attempt()["candidate"])
        self.replies["preview"]["actors"][1]["changed_frames"] = 1
        with self.assertRaisesRegex(ValueError, "performer"):
            self.attempt()

    def test_nonchanges_and_window_mismatch(self):
        self.replies["preview"]["changed"] = False
        self.assertEqual(self.attempt()["reason"], "unchanged")
        self.replies["preview"]["changed"] = True
        self.replies["preview"]["actors"][0]["max_wrist_travel_mm"] = 79
        self.assertEqual(self.attempt()["reason"], "wrist_limit")
        self.replies["preview"]["actors"][0]["speed_peak_count"] = 0
        self.assertEqual(self.attempt()["reason"], "preview_missed_goal")


if __name__ == "__main__":
    unittest.main()
