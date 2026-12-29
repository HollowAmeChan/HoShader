"""Standalone verification of the optional motion skill. No Blender or avatar needed."""
import contextlib
import json
import math
import os
from pathlib import Path
import struct
import sys
import tempfile
import time
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / ".agents/skills/ho-live-motion/scripts"))
from confidence_plan import propose, read_csv
from ho_motion import make_plan, outputs, parser, perform
from motion_host import Host

try:
    import numpy as np
    from export_fbx import read_take, rot
    from ajian_candidate import engine, grid_for, solve
except ModuleNotFoundError as e:
    if e.name not in ("numpy", "scipy"):
        raise
    np = None


@contextlib.contextmanager
def scratch_project():
    scratch = tempfile.TemporaryDirectory()
    try:
        yield Path(scratch.name)
    finally:
        # Windows helpers occasionally release their last directory handle just after Unity exits.
        deadline = time.monotonic() + 12
        while True:
            try:
                scratch.cleanup()
                break
            except PermissionError:
                if os.name != "nt" or time.monotonic() >= deadline:
                    raise
                time.sleep(.2)


class OfflineTest(unittest.TestCase):
    def test_shortcuts(self):
        p = parser()
        spec = vars(p.parse_args("edit src.fbx --range 1 3 --hand soft,point,soft --keys 0 .4 1 --draft --out b.anim".split()))
        layer = make_plan(spec, {"target": "LeftDigits"}, ROOT, {})["layers"][0]
        self.assertEqual(layer["target"], "LeftDigits")
        self.assertEqual(layer["keys"][1]["u"], .4)
        self.assertEqual(layer["keys"][1]["values"], [.74, .02, .90, .91, .90, .08])
        request = {"target": "LeftDigits"}
        plan = make_plan({"heal": True, "range": [10, 10.4], "pin": "peace"}, request, ROOT, {})
        self.assertAlmostEqual(request["at"], 10.2)
        self.assertEqual(plan["layers"][0]["fade"], 0)
        self.assertIsNone(make_plan({"borrow": "other.anim", "range": [10, 11], "from": [2, 1]},
                                    request, ROOT, {}))
        self.assertEqual(request["from"], [2, 1])
        for invalid in [{"range": [2, 1], "hand": "open"}, {"range": [1, 2], "hand": "unknown"},
                        {"range": [1, 2], "heal": True, "smooth": 2}]:
            with self.assertRaises(ValueError):
                make_plan(invalid, request, ROOT, {})

    def test_private_cache_and_create_only(self):
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            cfg = {"cache": str(base), "engine": str(ROOT / "HoLive/Editor/Motion")}
            user = base / "user.anim"
            user.write_bytes(b"user work")
            with self.assertRaises(ValueError), Host(cfg).session():
                self.fail("Reused nonempty cache")
            self.assertEqual(list(base.iterdir()), [user])
            with self.assertRaises(FileExistsError):
                outputs({"out": "user.anim"}, base)
            cfg["cache"] = str(base / "private")
            with Host(cfg).session() as host:
                with self.assertRaises(ValueError):
                    host.stage(user, "human")
                ref = base / "ref.anim"
                ref.write_bytes(b"%YAML 1.1\nasset: {guid: 0123456789abcdef0123456789abcdef}")
                with self.assertRaises(ValueError):
                    host.stage(ref, "human")
            self.assertEqual(user.read_bytes(), b"user work")

    @unittest.skipUnless(np is not None and os.environ.get("HOLIVE_CONTACT_TEST_PLAN"),
                         "Optional Unity 6 contact round trip on a calibrated character")
    def test_real_contact_both_bindings(self):
        from motion_host import settings
        plan = Path(os.environ["HOLIVE_CONTACT_TEST_PLAN"]).resolve()
        with scratch_project() as base:
            config = settings()
            config["cache"] = str(base / "private")
            with Host(config).session() as host:
                try:
                    case = dict(action="contact", plan=str(plan), out="result", strict=True, anim="both")
                    trial = perform(host, case, base)
                    self.assertTrue(trial["ok"] and trial["verified"] and trial["met"],trial)
                    folder = base/"result"
                    report = json.loads((folder/"report.json").read_bytes())
                    stage = json.loads((folder/"stage.json").read_bytes())
                    self.assertTrue(report["playback"]["met"] and stage["met"])
                    for role in stage["actors"]:
                        metadata = report["input"][role["actor"]]
                        self.assertEqual(role["avatarSha256"],metadata.get("modelSha256",metadata["sourceSha256"]))
                        self.assertLess(metadata["generic"]["worstMm"], .1)
                        self.assertTrue((folder/role["human"]).is_file())
                        self.assertTrue((folder/role["generic"]).is_file())
                finally:
                    host.stop()

    @unittest.skipUnless(os.environ.get("HOLIVE_MOTION_TEST_ANIM"), "Optional Unity 6 integration with a local Humanoid")
    def test_real_headless(self):
        from motion_host import settings
        source = Path(os.environ["HOLIVE_MOTION_TEST_ANIM"]).resolve()
        with scratch_project() as base:
            config = settings()
            config["cache"] = str(base / "private")
            with Host(config).session() as host:
                try:
                    case = dict(source=str(source), hand="soft,peace,soft", range=[.3, 1.7], out="demo.anim", draft=True)
                    trial = perform(host, case, base)
                    self.assertTrue(trial["ok"] and trial["verified"], trial)
                    self.assertEqual(trial["changed"], 20)
                    self.assertFalse(perform(host, case, base)["ok"])
                    final = perform(host, dict(source=str(source), plan="demo.motion.json", out="final.anim"), base)
                    self.assertTrue(final["ok"] and final["verified"] and not final["cold"], final)
                    self.assertLess(final["maxOutside"], .001)
                finally:
                    host.stop()


class ConfidenceTest(unittest.TestCase):
    def test_edge_long_bounded_and_two_hands(self):
        rows = [dict(left=float(i not in (0, 1, 4, 10)), right=float(i not in (2, 3, 4, 5, 8)))
                for i in range(11)]
        motion, gaps = propose(rows, 30, .5, 2 / 30)
        self.assertEqual([g["action"] for g in gaps], ["edge", "proposed", "edge", "long", "proposed"])
        self.assertEqual([(l["target"], l["start"], l["end"]) for l in motion["layers"]],
                         [("LeftDigits", 3 / 30, 5 / 30), ("RightDigits", 7 / 30, 9 / 30)])
        for fps in [0, -1, math.inf, math.nan]:
            with self.assertRaises(ValueError):
                propose(rows, fps)

    def test_csv(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "capture.csv"
            for value in ["0,.1,.9", "1,nan,.9", "1,.1,2", "1,0,.5"]:
                path.write_text("frame,left,right\n0,1,.8\n" + value + "\n2,.8,.7\n", "utf-8-sig")
                if value == "1,0,.5":
                    plan, _ = propose(read_csv(path), 30)
                    self.assertEqual(plan["layers"][0]["target"], "LeftDigits")
                else:
                    with self.assertRaises(ValueError):
                        read_csv(path)


@unittest.skipUnless(np is not None, "Install NumPy and SciPy for the optional adapters")
class MotionAdapterTest(unittest.TestCase):
    def test_grid(self):
        for n in range(3, 22):
            for u in [np.linspace(0, 1, n), np.r_[0, np.arange(1, n-1) * .00011, 1]]:
                ticks = grid_for(u)
                self.assertEqual((ticks[0], ticks[-1]), (0, 40))
                self.assertTrue((np.diff(ticks) >= 2).all())
        for u in [[0, 1], [0, 0, 1], [0, .2, .8], [0, np.nan, 1], np.linspace(0, 1, 22)]:
            with self.assertRaises(ValueError):
                grid_for(u)

    def test_take(self):
        header = b"HOTAKE01" + struct.pack("<iif", 1, 2, 30) + struct.pack("<i", 4) + b"Bone"
        pose = struct.pack("<7f", .25, 1, 0, 0, 0, 0, 1)
        data = header + struct.pack("<i", -1) + pose * 3
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "test.hotake"
            path.write_bytes(data)
            names, parents, fps, q = read_take(path)
            self.assertEqual((names, parents, fps), (["Bone"], [-1], 30))
            self.assertEqual(q[1, 0, 0], -.25)
            np.testing.assert_allclose(rot(q[0, :, 3:])[0], np.eye(3))
            for wrong in [b"BAD", data[:-1], header + struct.pack("<i", 0) + pose * 3,
                          data[:-4] + struct.pack("<f", 0)]:
                path.write_bytes(wrong)
                with self.assertRaises(ValueError):
                    read_take(path)

    @unittest.skipUnless(os.environ.get("HOLIVE_AJIAN"), "Set HOLIVE_AJIAN to a trusted Ajian 6.3 checkout")
    def test_real_solver_extremes(self):
        with engine(os.environ["HOLIVE_AJIAN"]) as (rebuild, rig):
            for n, seconds, fps in [(3, .1, 24), (21, .1, 60), (6, 1, 60), (21, 30, 240)]:
                for u in (np.linspace(0, 1, n), np.r_[0, np.arange(1, n-1) * .00011, 1]):
                    keys = [{"u": float(t), "values": [float(i % 3 != 2)] * 6} for i, t in enumerate(u)]
                    layer = dict(mode="hand", target="RightDigits", start=0, end=seconds, keys=keys)
                    solve(layer, rebuild, rig, fps)
                    c = layer["candidate"]
                    self.assertEqual(c["anchors"], keys)
                    self.assertGreater(len(c["samples"]), n)
                    for key in keys:
                        self.assertIn(key, c["samples"])
                    ts = [s["u"] for s in c["samples"]]
                    self.assertTrue(np.all(np.diff(np.asarray(ts, dtype=np.float32)) >= 1e-6))
                    for k in c["samples"]:
                        i = max(0, np.searchsorted(u, k["u"]) - 1)
                        lo, hi = sorted([keys[i]["values"][0], keys[i+1]["values"][0]])
                        self.assertTrue(all(lo <= v <= hi for v in k["values"]))
                    json.dumps(layer, allow_nan=False)


if __name__ == "__main__":
    unittest.main()
