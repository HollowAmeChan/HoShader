"""Offline coverage for the video handoff. No model runtime, GPU or service required."""
import argparse
import hashlib
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / ".agents/skills/ho-live-motion/scripts"))
import motion_capture as capture

try:
    import numpy as np
except ImportError:
    np = None


class Capture(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.home = self.root / "local tool"
        self.home.mkdir()
        self.video = self.root / "彩排 one.mp4"
        self.video.write_bytes(b"local-only")
        self.args = argparse.Namespace(video=self.video, role=["lead"], camera="fixed",
                                       seed=7, steps=20, frames=None, flowhmr=self.home,
                                       python=sys.executable, config=None, timeout=20,
                                       out=self.root / "work",
                                       confirm_local=hashlib.sha256(self.video.read_bytes()).hexdigest())

    def fake_tool(self):
        for key in [*capture.MODELS, capture.BODIES[0]]:
            path = self.home / "models" / key
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(b"fixture")
        path = self.home / "flowhmr/pipeline/v2m_inference.py"
        path.parent.mkdir(parents=True)
        path.write_bytes(b"# fixture")
        (self.home / "FlowHMR-Version.txt").write_text("0.5.1", encoding="utf-8")
        (self.home / capture.ENTRY).write_text("""
import sys
from pathlib import Path
import shutil
OUTPUT_ROOT = "output"
def main():
    assert "--static_camera" in sys.argv and "--overwrite" not in sys.argv
    assert sys.argv[sys.argv.index("--seed")+1] == "7"
    out = Path(OUTPUT_ROOT) / Path(sys.argv[1]).stem
    out.mkdir()
    shutil.copyfile("fixture.npz", out/"flowhmr_latest_seed7.npz")
""", encoding="utf-8")

    def test_plan_never_imports_solver_and_converts_end(self):
        (self.home / capture.ENTRY).write_text("raise Exception()", encoding="utf-8")
        self.args.frames = (3730, 3991)
        self.args.role.append("other")
        out = capture.plan(self.args)
        self.assertFalse(out["inferenceStarted"])
        self.assertFalse(out["singleClipCli"])
        self.assertEqual(out["mcpImport"]["selection_policy"], "explicit")
        self.assertEqual(out["mcpImport"]["params"]["end_frame"], 3990)
        self.assertFalse(out["local"]["cliFilesPresent"])
        self.assertFalse(self.args.out.exists())

    def test_plan_unknown_runtime_and_scope(self):
        self.assertFalse(capture.installation({})["configured"])
        self.args.frames = (4, 4)
        with self.assertRaises(ValueError):
            capture.plan(self.args)
        self.args.frames = None
        self.args.role = ["A", "a"]
        with self.assertRaises(ValueError):
            capture.plan(self.args)

    def test_reject_unapproved_source_and_multi_before_execution(self):
        self.fake_tool()
        self.video.write_bytes(b"changed")
        with self.assertRaisesRegex(ValueError, "confirm local"):
            capture.run_local(self.args)
        self.args.role.append("peer")
        with self.assertRaisesRegex(ValueError, "single"):
            capture.run_local(self.args)
        self.assertFalse(self.args.out.exists())

    @unittest.skipUnless(np is not None, "NumPy required")
    def test_single_isolated_backend_and_fresh_destination(self):
        self.fake_tool()
        np.savez(self.home/"fixture.npz", poses=np.zeros((20,52,3)),
                 trans=np.zeros((20,3)), mocap_framerate=30, num_frames=20)
        made = capture.run_local(self.args)
        self.assertEqual(made["take"]["frames"], 20)
        self.assertEqual(made["take"]["fps"], 30)
        self.assertEqual(Path(made["take"]["path"]).parents[1], self.args.out.resolve())
        self.assertTrue((self.args.out / "capture.json").is_file())
        self.assertFalse((self.home / "output").exists())
        with self.assertRaises(FileExistsError):
            capture.run_local(self.args)


@unittest.skipUnless(np is not None, "NumPy required")
class Audit(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        root = Path(temp.name)
        self.path = root / "one.npz"
        self.other = root / "two.npz"
        self.data = dict(poses=np.zeros((6,52,3)), trans=np.zeros((6,3)), num_frames=6, mocap_framerate=30)
        np.savez(self.path, **self.data)
        np.savez(self.other, **self.data, stage_pelvis=np.zeros((6,3)), stage_joints=np.zeros((6,52,3)))
        self.args = argparse.Namespace(actor=[("M", self.path), ("R", self.other)], start=2, frames=(3,7),
                                      tracks=root/"tracks.npz", columns=[2,0], timing=root/"clock.npz", identity_min=.6)
        visible = np.ones((9,3),dtype=bool)
        hidden = ~visible
        visible[2:5,2] = False
        hidden[5:8,0] = True
        identity = np.ones(visible.shape)
        identity[6,2] = .2
        np.savez(self.args.tracks, visible=visible, hidden=hidden, identity_conf=identity)
        np.savez(self.args.timing, t=np.arange(9)/30, ids=[0,1,2,3,3,4,5,6,7], original_pts=np.arange(8)/29.97)

    def test_reorder_partial_clip_and_vfr(self):
        out = capture.inspect(self.args)
        self.assertEqual(out["takeLocalFrames"], [1,5])
        self.assertEqual(out["timing"]["repeatedFrames"], 1)
        a, b = out["actors"]
        self.assertEqual(a["review"], [[3,5]])
        self.assertEqual(b["review"], [[5,7]])
        self.assertEqual(a["identityReview"], [[6,7]])
        self.assertFalse(a["stageFields"])
        self.assertTrue(b["stageFields"])
        self.assertFalse(out["sharedStageVerified"])

    def test_invalid_or_partial_npz(self):
        for key, value in [("poses", np.zeros((6,51,3))), ("trans", np.full((6,3), np.inf)),
                           ("num_frames",5), ("stage_pelvis", np.zeros((6,3))), ("poses", np.array([object()]))]:
            np.savez(self.path, **{**self.data,key:value})
            with self.subTest(key=key), self.assertRaises(ValueError):
                capture.inspect(self.args)

    def test_require_unique_tracking_mapping(self):
        for columns in (None,[1,1],[0,3],[0]):
            self.args.columns = columns
            with self.assertRaises(ValueError):
                capture.inspect(self.args)

    def test_time_conflicts(self):
        self.args.frames = (1,8)
        with self.assertRaises(ValueError):
            capture.inspect(self.args)
        self.args.frames = None
        np.savez(self.args.timing, t=np.arange(9)/30, ids=[0,1,2,1,3,4,5,6,7], original_pts=np.arange(8)/30)
        with self.assertRaisesRegex(ValueError, "time map"):
            capture.inspect(self.args)
        self.args.timing = None
        np.savez(self.path, **{**self.data,"mocap_framerate":60})
        with self.assertRaisesRegex(ValueError, "clock"):
            capture.inspect(self.args)


if __name__ == "__main__":
    unittest.main()
