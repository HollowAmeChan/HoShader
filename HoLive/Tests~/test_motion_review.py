"""Compare actual index/tape pairs offline, including changes to the cast or timebase."""
import argparse
import copy
import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / ".agents/skills/ho-live-motion/scripts"))
from motion_review import compare

try:
    import numpy as np
except ImportError:
    np = None


@unittest.skipUnless(np is not None, "NumPy required")
class Review(unittest.TestCase):
    def setUp(self):
        box = tempfile.TemporaryDirectory()
        self.addCleanup(box.cleanup)
        base = Path(box.name)
        self.args = argparse.Namespace(before=base/"before", after=base/"after", undo=base/"undo",
                                       expect=["left"], fixed=["other"], strict=False, contact=[],
                                       protect=[(14,15)], near_mm=3., tolerance_mm=.05)
        regions = [dict(key=x, renderer="actor/"+x+str(i), mesh="render", selection="triangles",
                        vertices=3, triangles=1) for i,x in enumerate(("left","left","other"))]
        self.report = dict(version=1, setup="live", fps=60000, denominator=1001, floorY=1., limitMm=20.,
                           regions=regions, queries=[dict(id="hands", a="left", b="other"),
                                                     dict(id="shoe", a="other", b="")])
        self.xyz = np.zeros((5,9,3), dtype="<f4")
        self.xyz[1,5,:] = [.003, .004, 0]
        self.capture("before")
        self.capture("after", True)
        self.capture("undo")

    def capture(self, name, edit=False, modify=None):
        data = copy.deepcopy(self.report)
        frames = [10,11,12,14,15]
        heights = [2.,-1.,-2.,0.,2.]
        gaps = [20.,0.,0.,5.,7.] if not edit else [2.,0.,3.,5.,0.]
        data.update(variant=name, samples=[dict(frame=f, mm=[g,h], crossing=[g == 0,False])
                                          for f,g,h in zip(frames,gaps,heights)])
        xyz = self.xyz.copy() if edit else np.zeros_like(self.xyz)
        if modify:
            modify(data,xyz)
        folder = getattr(self.args, name)
        folder.mkdir(exist_ok=True)
        (folder/"index.json").write_text(json.dumps(data), encoding="utf-8")
        xyz.tofile(folder/"world.f32")

    def test_same_cast_introduced_retained_cleared(self):
        result = compare(self.args)
        self.assertTrue(result["ok"])
        self.assertEqual(result["intervals"], [[10,13],[14,16]])
        self.assertEqual(result["fps"], [60000,1001])
        self.assertEqual(result["reviewFrames"], [10,15])
        self.assertEqual(result["regions"]["left"], ["actor/left0","actor/left1"])
        self.assertAlmostEqual(result["changes"]["left"]["mm"],5.,places=5)
        self.assertEqual(result["rollback"]["maxMm"],0.)
        pair = result["pairs"]["hands"]
        self.assertEqual(pair["introduced"], [[15,16]])
        self.assertEqual(pair["retained"], [[11,12]])
        self.assertEqual(pair["retainedWhileMoving"], [[11,12]])
        self.assertEqual(result["changedContactFrames"], [11])
        self.assertEqual(result["pairs"]["shoe"]["retainedWhileMoving"], [])
        self.assertEqual(pair["cleared"], [[12,13]])
        self.assertEqual(result["pairs"]["shoe"]["retained"], [[11,13]])
        self.args.strict = True
        self.assertFalse(compare(self.args)["ok"])

    def test_intended_contact_can_close_but_not_cross_unnoticed(self):
        self.args.contact = [("hands",10,12), ("hands",14,16)]
        result = compare(self.args)
        self.assertEqual(result["pairs"]["hands"]["contactGap"], [[14,15]])
        self.assertEqual(result["reviewFrames"], [14,15])

    def test_setup_changes_or_missing_coverage_require_new_baseline(self):
        for field,new in [("setup","outfit"), ("fps",30), ("floorY",0.), ("limitMm",40.)]:
            self.capture("after", True, lambda data,_: data.update({field:new}))
            with self.assertRaisesRegex(ValueError, field):
                compare(self.args)
        self.capture("after",True,lambda data,_: data["regions"][0].update(selection="other"))
        with self.assertRaisesRegex(ValueError, "regions"):
            compare(self.args)
        self.capture("after",True,lambda data,_: data["samples"][-1].update(frame=17))
        with self.assertRaisesRegex(ValueError, "Frame lists"):
            compare(self.args)

    def test_different_shapes_even_when_marks_unchanged(self):
        self.capture("undo",False,lambda _,xyz: xyz.fill(.0001))
        result = compare(self.args)
        self.assertFalse(result["ok"])
        self.assertFalse(result["rollback"]["matched"])
        self.args.undo = None
        self.assertIsNone(compare(self.args)["rollback"])

    def test_disabled_layer_and_wrong_region(self):
        self.capture("after")
        self.assertFalse(compare(self.args)["ok"])
        self.capture("after",True,lambda _,xyz: xyz[:,7,2].fill(.01))
        self.assertFalse(compare(self.args)["ok"])
        self.args.fixed = ["missing"]
        with self.assertRaises(ValueError):
            compare(self.args)

    def test_protected_and_missing_frames(self):
        self.args.protect = [(10,12)]
        self.assertFalse(compare(self.args)["ok"])
        self.args.protect = [(10,15)]
        with self.assertRaisesRegex(ValueError, "Missing samples"):
            compare(self.args)

    def test_floor_and_culling(self):
        def change(data, xyz):
            for r in data["samples"]:
                r["mm"][0], r["crossing"][0] = 20., False
            data["samples"][0]["mm"][1] = -1.5
        self.capture("after",True,change)
        result = compare(self.args)
        self.assertEqual(result["pairs"]["hands"]["after"],{"atLeastMm":20.})
        self.assertEqual(result["pairs"]["shoe"]["introduced"],[[10,11]])

    def test_truncated_or_nonfinite_data(self):
        self.capture("after",True,lambda _,xyz: xyz.fill(float("nan")))
        with self.assertRaisesRegex(ValueError,"Invalid vertices"):
            compare(self.args)
        (self.args.after/"world.f32").write_bytes(b"short")
        with self.assertRaisesRegex(ValueError,"Truncated"):
            compare(self.args)
        self.capture("after",True,lambda data,_: data["samples"][0]["mm"].clear())
        with self.assertRaisesRegex(ValueError,"Missing pair"):
            compare(self.args)


if __name__ == "__main__":
    unittest.main()
