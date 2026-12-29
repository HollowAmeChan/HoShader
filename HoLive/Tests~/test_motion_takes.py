"""Portable versioning and single-placement regressions. No Unity license or external solver required."""

from copy import deepcopy
import json
from pathlib import Path
import sys
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

SCRIPTS = Path(__file__).resolve().parents[2] / ".agents/skills/ho-live-motion/scripts"
sys.path.insert(0, str(SCRIPTS))
from motion_host import digest
from motion_probe import fingerprint
from motion_take import parser, run
from motion_versions import build_take, repeat_preview


class MotionTakes(unittest.TestCase):
    def setUp(self):
        folder = TemporaryDirectory(prefix="Motion take 空格 ")
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name).resolve()
        self.source = self.root / "base.anim"
        self.source.write_bytes(b"original")
        self.rig = self.root / "Bind.fbx"
        self.rig.write_bytes(b"rig")
        self.clip = "1" * 32 + ":7400000"
        self.candidate = self.root / "v.anim"
        self.candidate.write_bytes(b"hand edit")
        plan = self.save("plan.json", dict(layers=[dict(start=0.4, end=2.5)]))
        self.report = dict(
            action="edit",
            verified=True,
            ok=True,
            sourceSha256=digest(self.source),
            clip=dict(fps=30, seconds=89 / 30),
            sourceRange=[0, 89 / 30],
            maxOutside=0,
            maxChange=0.3,
            changed=["Left"],
            files=dict(plan=plan.name, anim=self.candidate.name),
            sha256=dict(plan=digest(plan), anim=digest(self.candidate)),
        )
        main = dict(
            clip=self.clip,
            path="Assets/base.anim",
            sha256=digest(self.source),
            start=0,
            to=-1,
            speed=1,
            offsetXZ={"x": 0, "y": 0},
            capturedPath=True,
            fps=30,
            frames=90,
            **{"from": 0},
        )
        self.part = dict(
            role="lead",
            actor="M",
            slot=4,
            avatar="Assets/Bind.fbx",
            formation=[1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0],
            layers=[],
            cuts=[dict(main, start=3 * i) for i in range(3)],
        )
        self.shot = dict(
            version=1,
            choreography="2" * 32 + ":11400000",
            choreographySha256="c" * 64,
            motions=["same"] * 3,
            bindings=["performer-id"],
            parts=[self.part],
        )
        source = dict(
            actors={"lead": "A"},
            clips={self.clip: dict(performer="A", sha256=digest(self.source))},
            inputs=["base.anim"],
            rig="Bind.fbx",
            fps=30,
            frames=90,
        )
        self.show = dict(
            version=1,
            clock={"fps": 60},
            takes=dict(song=source),
            snapshot="shot.json",
            sections=[dict(name="x", start=i * 3, end=(i + 1) * 3) for i in range(3)],
        )
        self.place = "place show.json --slot 4 --take B/take.json --out ticket.json"
        self.layer = self.place.replace("place ", "layer ") + " --mask LeftFingers --blend additive"
        self.verify = "verify B/take.json"

    def save(self, name, data):
        path = self.root / name
        path.write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")
        return path

    def call(self, cmd):
        self.save("show.json", self.show)
        self.save("shot.json", self.shot)
        self.save("report.json", self.report)
        return run(parser().parse_args(cmd.split() + ["--workspace", str(self.root)]))

    def collect(self):
        return self.call("collect report.json --source base.anim --actor A --rig Bind.fbx --out B")

    def test_layer_only_second_occurrence_and_three_separate_clocks(self):
        self.collect()
        self.show["clock"].update(clipIn=1, motion=dict(speed="3/2"))
        self.part["cuts"][1].update(speed=.75)
        result = self.call(self.layer + " --seconds 1 5/2 --fade 1/5 1/10 --strength 1/2")
        t = json.loads(Path(result["ticket"]).read_bytes())
        self.assertEqual((t["track"], t["indexAfter"], t["motion"]), ("layer", 1, [3, 5.25]))
        self.assertEqual(t["source"], [0, 1.6875])
        spec = t["layer"]
        self.assertEqual((spec["donor"], spec["speed"], spec["strength"]), (t["source"], .75, .5))
        self.assertAlmostEqual(spec["fadeIn"], .30)
        self.assertAlmostEqual(spec["fadeOut"], .15)
        self.assertEqual((spec["blend"], spec["mask"]), ("Additive", "LeftFingers"))
        self.assertNotIn("keepFingers", spec)
        self.assertEqual(t["version"], 2)
        self.assertEqual(spec["basisSha256"], digest(self.source))
        self.assertEqual(Path(result["basis"]), self.source)
        self.assertFalse(result["finalCastVerified"])

    def test_held_digits_are_explicit_scoped_and_require_a_new_template(self):
        self.collect()
        cmd = self.layer + " --section x --occurrence 2 --keep-fingers"
        for option, error in (("RightIndex", "subset"), ("LeftRing LeftRing", "Duplicate"),
                              ("LeftIndex LeftRing LeftMiddle LeftThumb LeftLittle", "subset")):
            with self.assertRaisesRegex(ValueError, error):
                self.call(cmd + " " + option)
        result = self.call(cmd + " LeftLittle --keep-fingers LeftRing")
        t = json.loads(Path(result["ticket"]).read_bytes())
        self.assertEqual(t["version"], 3)
        self.assertEqual(t["layer"]["keepFingers"], ["LeftRing", "LeftLittle"])
        self.assertEqual(t["layer"]["mask"], "LeftFingers")

    def test_different_base_requires_explicit_donor_and_keeps_both_clocks(self):
        self.collect()
        target = self.show["takes"]["song"]
        for c in self.part["cuts"]:
            c.update(sha256="a" * 64, fps=60, frames=180)
        target.update(fps=60, frames=180)
        target["clips"][self.clip]["sha256"] = "a" * 64
        cmd = self.layer + " --section x --occurrence 2"
        with self.assertRaisesRegex(ValueError, "donor-frames"):
            self.call(cmd)
        result = self.call(cmd + " --donor-frames 12 71")
        t = json.loads(Path(result["ticket"]).read_bytes())
        self.assertEqual((t["fps"], t["frames"], t["keys"]), (60, 180, [0, 179]))
        self.assertEqual(t["sha256"], "a" * 64)
        spec = result["layer"]
        self.assertEqual((spec["fps"], spec["frames"], spec["donor"]), (30, 90, [.4, 2.4]))
        self.assertAlmostEqual(spec["speed"], 2 / 3)

    def test_layer_rejects_duplicate_wrong_source_and_bad_time(self):
        self.collect()
        cmd = self.layer + " --section x --occurrence 2"
        for extra, message in [
            ("--fade 2 2", "fade"), ("--fade -1 0", "fade"),
            ("--donor-frames -1 0", "outside"), ("--donor-frames 0 90", "outside"),
            ("--donor-frames 20 19", "outside"), ("--donor-frames 0 5", "No edited"),
            ("--donor-actor wrong", "Wrong donor"), ("--strength 2", "strength"),
            ("--strength nan", "finite"), ("--strength 0", "strength"),
        ]:
            with self.subTest(extra=extra), self.assertRaisesRegex(ValueError, message):
                self.call(cmd + " " + extra)
        value = digest(self.candidate)
        self.part["cuts"][1].update(sha256=value)
        self.show["takes"]["song"]["clips"][self.clip]["sha256"] = value
        with self.assertRaisesRegex(ValueError, "already contains"):
            self.call(cmd + " --donor-frames 12 71")
        self.assertFalse((self.root / "ticket.json").exists())

    def test_layer_cross_actor_requires_exact_source_actor(self):
        self.call("collect report.json --source base.anim --actor guest --rig Bind.fbx --out B")
        cmd = self.layer + " --seconds 3 6"
        with self.assertRaisesRegex(ValueError, "donor-actor"):
            self.call(cmd)
        result = self.call(cmd + " --donor-actor guest")
        self.assertEqual((result["role"], result["layer"]["actor"]), ("lead", "guest"))

    def test_layer_preserves_other_hand_and_never_relaxes_main_track(self):
        self.collect()
        layer = dict(name="existing", mask="Fingers", strips=[dict(clip=self.clip, start=4, to=.2)])
        self.part["layers"] = [layer]
        with self.assertRaisesRegex(ValueError, "Overlapping"):
            self.call(self.layer + " --seconds 3 6")
        layer["mask"] = "RightFingers, LeftWrist"
        with self.assertRaisesRegex(ValueError, "layered_pose"):
            self.call(self.place + " --seconds 3 6")
        result = self.call(self.layer.replace("additive", "override") + " --seconds 3 6")
        self.assertEqual((result["motion"], result["layer"]["blend"]), ([3, 6], "Override"))

    def test_layer_checks_target_pins_protected_sides_and_contact_partners(self):
        self.collect()
        take = self.show["takes"]["song"]
        take["roster"] = ["guest", "A"]
        cmd = self.layer + " --seconds 3 4 --donor-frames 31 60"
        for guard in ([27, 30], {"actors": [2], "sides": "L", "seconds": [.9, 1.5]}):
            take["recipe"] = dict(protect=[guard])
            with self.assertRaisesRegex(ValueError, "Protected target"):
                self.call(cmd)
        take["recipe"] = dict(pins=[29])
        with self.assertRaisesRegex(ValueError, "Target pin"):
            self.call(cmd)
        # The donor range is unrelated to the target's protected window.
        take["recipe"] = dict(pins=[30], protect=[dict(actors=[1], frames=[10, 22]), [31, 40]])
        contact = dict(name="high-five", ends=[dict(actor=2, bone="LeftHand")], frames=[12, 14])
        take["contacts"] = [contact]
        with self.assertRaisesRegex(ValueError, "contact"):
            self.call(cmd)
        contact["ends"][0].update(bone="RightHand")
        result = self.call(cmd)
        self.assertEqual(result["layer"]["donor"], [31 / 30, 61 / 30])

    def test_layer_exposes_unmapped_neighbour_in_warnings(self):
        self.collect()
        peer = deepcopy(self.part)
        peer.update(role="partner", slot=5, actor="Co-star")
        self.shot["parts"].append(peer)
        self.shot["bindings"].append("other-id")
        result = self.call(self.layer + " --section x --occurrence 2")
        self.assertIn("unmapped_performer", result["neighbours"]["partner"])
        self.assertTrue(any("partner" in message for message in result["warnings"]))

    def test_layer_window_and_finite_loop_are_unambiguous(self):
        self.collect()
        self.part["cuts"][1].update(start=2.6)
        with self.assertRaisesRegex(ValueError, "crossfade"):
            self.call(self.layer + " --seconds 2.5 3.5")
        self.part["cuts"] = self.part["cuts"][:1]
        self.show["clock"]["loopSeconds"] = 3
        with self.assertRaisesRegex(ValueError, "finite"):
            self.call(self.layer + " --seconds 3 6")
        result = self.call(self.layer + " --section x --occurrence 2 --cycles 3")
        self.assertEqual((result["cycle"], result["indexAfter"], result["motion"]), (1, 1, [0, 3]))

    def test_archive_sources_and_edit_then_bind_only_second_use(self):
        result = self.collect()
        self.assertTrue(result["fullLength"])
        self.assertFalse(result["finalCastVerified"])
        self.candidate.unlink()
        self.assertEqual(self.call(self.verify)["id"], result["id"])
        with self.assertRaisesRegex(ValueError, "Ambiguous"):
            self.call(self.place + " --section x")
        selection = self.call(self.place + " --section x --occurrence 2")
        path = Path(selection["ticket"])
        t = json.loads(path.read_text("utf8"))
        self.assertEqual(selection["ticketSha256"], digest(path))
        self.assertEqual((t["index"], t["indexAfter"], t["show"], t["keys"]), (1, 1, [3, 6], [0, 89]))
        self.assertEqual((t["clip"], t["performer"], t["slot"]), (self.clip, "A", 4))
        with self.assertRaisesRegex(ValueError, "overwrite"):
            self.call(self.place + " --section x --occurrence 3")
        with self.assertRaisesRegex(ValueError, "overwrite"):
            self.collect()
        self.assertEqual(self.source.read_bytes(), b"original")
        self.assertEqual(Path(result["file"]).read_bytes(), b"hand edit")

    def test_cycle_uses_transformed_motion_clock_not_section_count(self):
        self.collect()
        self.part["cuts"] = self.part["cuts"][:1]
        self.show.update(clock=dict(loopSeconds=3, motion=dict(speed=2), clipIn="3/2"))
        self.show["sections"] = [dict(name="bridge", start=0, end="3/2")]
        with self.assertRaisesRegex(ValueError, "finite"):
            self.call(self.place + " --section bridge")
        with self.assertRaisesRegex(ValueError, "loop_boundary"):
            self.call(self.place + " --seconds 1 2 --cycles 3")
        ticket = self.call(self.place + " --section bridge --cycles 3")
        self.assertEqual((ticket["cutIndex"], ticket["cycle"], ticket["indexAfter"]), (0, 1, 1))
        with self.assertRaisesRegex(ValueError, "outside"):
            self.call(self.place + " --seconds 3 4 --cycles 3")

    def test_travel_source_changed_and_partial_windows_are_blocked(self):
        self.collect()
        with self.assertRaisesRegex(ValueError, "complete edited"):
            self.call(self.place + " --seconds 3 4")
        self.rig.write_bytes(b"wrong rig")
        with self.assertRaisesRegex(ValueError, "Input changed"):
            self.call(self.verify)
        self.rig.write_bytes(b"rig")
        self.source.write_bytes(b"new")
        with self.assertRaisesRegex(ValueError, "Input changed"):
            self.call(self.place + " --seconds 3 6")

    def test_wrong_origin_cast_crossfade_and_layer_abstain(self):
        self.collect()
        old = self.part["cuts"][1]
        old.update(start=2.7)
        with self.assertRaisesRegex(ValueError, "crossfade"):
            self.call(self.place + " --seconds 2.8 3.5")
        old.update(start=3)
        self.part["layers"] = [dict(name="override", strips=[dict(clip=self.clip, start=3)])]
        with self.assertRaisesRegex(ValueError, "layered_pose"):
            self.call(self.place + " --seconds 3 6")
        self.part["layers"] = []
        self.show["cast"] = [dict(role="lead", slot=4, actor="other", start=0, end=9)]
        with self.assertRaisesRegex(ValueError, "cast"):
            self.call(self.place + " --seconds 3 6")
        self.show.pop("cast")
        for c in self.part["cuts"]:
            c["sha256"] = "e" * 64
        self.show["takes"]["song"]["clips"][self.clip]["sha256"] = "e" * 64
        with self.assertRaisesRegex(ValueError, "different source"):
            self.call(self.place + " --seconds 3 6")

    def test_asset_snapshot_cannot_change_while_candidate_is_verified(self):
        self.collect()
        from motion_versions import check_take

        def change(root, path):
            checked = check_take(root, path)
            self.save("shot.json", dict(self.shot, bindings=["different-player"]))
            return checked

        with patch("motion_placement.check_take", side_effect=change):
            with self.assertRaisesRegex(ValueError, "changed snapshot"):
                self.call(self.place + " --seconds 3 6")
        self.assertFalse((self.root / "ticket.json").exists())

    def test_wrong_performer_and_arbitrary_glb_are_not_native_replacements(self):
        self.call("collect report.json --actor other --source base.anim --rig Bind.fbx --out B")
        with self.assertRaisesRegex(ValueError, "performer differs"):
            self.call(self.place + " --seconds 3 6")

        def write_glb(folder):
            (folder / "new.glb").write_bytes(b"motion")
            return dict(
                tool="HoDynamics", actor="A", file="new.glb", source="base.anim", fullLength=True, warnings=[]
            ), {self.source: digest(self.source)}

        build_take(self.root, "C", write_glb)
        with self.assertRaisesRegex(ValueError, "implicit conversion"):
            self.call(self.place.replace("B/take", "C/take") + " --seconds 3 6")

    def test_edited_evidence_manifest_and_missing_files_fail(self):
        out = self.collect()
        folder = Path(out["take"]).parent
        copy = folder / "data/report.json"
        orig = copy.read_bytes()
        copy.write_bytes(b"{}")
        with self.assertRaisesRegex(ValueError, "evidence"):
            self.call(self.verify)
        copy.write_bytes(orig)
        manifest = json.loads(Path(out["take"]).read_text("utf8"))
        self.save("B/take.json", dict(manifest, actor="other"))
        with self.assertRaisesRegex(ValueError, "manifest"):
            self.call(self.verify)
        self.save("B/take.json", manifest)
        Path(out["file"]).unlink()
        with self.assertRaisesRegex(ValueError, "evidence"):
            self.call(self.verify)

    def test_reject_bad_edits_before_commit_and_keep_cropped_for_review(self):
        for values in [dict(changed=[]), dict(maxOutside=0.3), dict(verified=False), dict(sourceSha256="0" * 64)]:
            old = self.report
            self.report = dict(old, **values)
            with self.assertRaises(ValueError):
                self.collect()
            self.assertFalse((self.root / "B").exists())
            self.report = old
        self.report["sourceRange"] = [0.1, 2.75]
        self.assertFalse(self.collect()["fullLength"])
        with self.assertRaisesRegex(ValueError, "cropped"):
            self.call(self.place + " --seconds 3 6")

    def test_bad_output_paths_interruption_and_competing_writer(self):
        def fail(folder):
            (folder / "made.anim").write_bytes(b"partial")
            raise OSError("interrupted")

        with self.assertRaisesRegex(OSError, "interrupted"):
            build_take(self.root, "B", fail)
        self.assertFalse((self.root / "B").exists())
        with self.assertRaisesRegex(ValueError, "workspace"):
            build_take(self.root, "../elsewhere", fail)
        with self.assertRaisesRegex(ValueError, "outside"):
            build_take(self.root, "Assets/new", fail)

        def compete(folder):
            (folder / "new.anim").write_bytes(b"alternative")
            (self.root / "B").mkdir()
            (self.root / "B/owner").write_bytes(b"other")
            return dict(file="new.anim", source="base.anim"), {self.source: digest(self.source)}

        with self.assertRaises(FileExistsError):
            build_take(self.root, "B", compete)
        self.assertEqual((self.root / "B/owner").read_bytes(), b"other")
        self.assertFalse((self.root / "B/take.json").exists())
        self.assertEqual(list(self.root.glob(".ho-take-*")), [])

    def test_group_contact_archived_without_detaching_partner(self):
        names = ["A", "B"]
        plan = self.save(
            "contact.json", dict(actors={k: dict(source="base.anim", model="Bind.fbx") for k in names})
        )
        stage = self.save(
            "stage.json",
            dict(
                met=True,
                actors=[dict(actor=k, human=k + ".anim", fps=30, samples=90, duration=89 / 30) for k in names],
            ),
        )
        files = [plan, stage]
        for k in names:
            f = self.root / (k + ".anim")
            f.write_bytes(b"verified " + k.encode())
            files.append(f)
        actor = dict(
            sourceSha256=digest(self.source),
            modelSha256=digest(self.rig),
            clip=dict(fps=30, seconds=89 / 30),
            sourceRange=[0, 89 / 30],
        )
        self.report = dict(
            ok=True,
            action="contact",
            verified=True,
            met=True,
            playback=dict(met=False),
            files={p.name: p.name for p in files},
            sha256={p.name: digest(p) for p in files},
            input={k: actor for k in names},
        )
        cmd = "collect report.json --source base.anim --actor A --out B"
        with self.assertRaisesRegex(ValueError, "written animation"):
            self.call(cmd)
        self.report["playback"]["met"] = True
        self.assertTrue(self.call(cmd)["fullLength"])
        self.assertTrue((self.root / "B/data/bundle/B.anim").is_file())
        with self.assertRaisesRegex(ValueError, "group"):
            self.call(self.place + " --seconds 3 6")

    def test_preview_cannot_supply_executable_or_drop_protections(self):
        clean = dict(
            action="preview",
            readOnly=True,
            ok=True,
            candidate=True,
            sourceProxy=dict(audited=True),
            showHash=fingerprint(self.show),
            preview=dict(elapsed_seconds=1, compute_seconds=2),
            request=dict(role="lead", seconds=["3", "6"], side="L", preset="wide", fast=True),
            plan=dict(pins=[45]),
        )
        args = parser().parse_args("apply show.json --preview approved.json --out X".split())
        self.save("show.json", self.show)
        with patch("motion_versions.probe", return_value=deepcopy(clean)) as replay:
            with self.assertRaisesRegex(ValueError, "Unknown"):
                repeat_preview(self.root, args, self.show, dict(clean, request=dict(config="bad")))
            replay.assert_not_called()
            with self.assertRaisesRegex(ValueError, "accepted"):
                repeat_preview(self.root, args, self.show, dict(clean, candidate=False))
            with self.assertRaisesRegex(ValueError, "Show changed"):
                repeat_preview(self.root, args, self.show, dict(clean, showHash="stale"))
            with self.assertRaisesRegex(ValueError, "differs"):
                repeat_preview(self.root, args, self.show, dict(deepcopy(clean), plan=dict(pins=[])))
            approved = deepcopy(clean)
            approved["preview"]["elapsed_seconds"] = 25
            actual = repeat_preview(self.root, args, self.show, approved)
            self.assertEqual(actual["plan"], clean["plan"])
            self.assertTrue(replay.call_args.args[0].details)


if __name__ == "__main__":
    unittest.main()
