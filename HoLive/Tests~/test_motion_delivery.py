"""Opt-in integration with private copies of the external three-person HoDynamics 1.2.2 sample."""

from copy import deepcopy
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory
import unittest

DELIVERY = os.getenv("HOLIVE_MOTION_TEST_DELIVERY")
PROBE = Path(__file__).resolve().parents[2] / ".agents/skills/ho-live-motion/scripts/motion_probe.py"


@unittest.skipUnless(DELIVERY, "Set HOLIVE_MOTION_TEST_DELIVERY for the offline three-person regression")
class ThreePerformers(unittest.TestCase):
    def test_same_guards_and_results_after_reordering(self):
        delivery = Path(DELIVERY).resolve()
        with TemporaryDirectory(prefix="Motion probe 空间 ") as folder:
            root = Path(folder)

            def copy_data(rel):
                src = (delivery / rel).resolve(strict=True)
                self.assertTrue(src.is_relative_to(delivery))
                dest = root / src.relative_to(delivery)
                dest.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(src, dest)
                return dest

            sample = json.loads(copy_data("Examples/TuneLeft.json").read_text(encoding="utf-8-sig"))
            catalog = json.loads(copy_data("Motion/Takes.json").read_text(encoding="utf-8-sig"))
            (record,) = [t for t in catalog["takes"] if t["take"] == "03_Refined"]
            copy_data(record["glb"]["path"])
            names = [a["name"] for a in record["actors"]]
            self.assertEqual(len(names), 3)
            for actor in record["actors"]:
                copy_data(actor["rig"]["path"])
            expected = deepcopy(sample["plan"]["protect"])
            for guard in expected:
                if isinstance(guard, dict) and "actors" in guard:
                    guard["actors"] = [names[i - 1] for i in guard["actors"]]
            roles = dict(zip(("lead", "partner", "support"), names, strict=True))
            take = dict(
                catalog="Motion/Takes.json", take=record["take"], recipe="Examples/TuneLeft.json", actors=roles
            )
            show = dict(
                version=1,
                parts=[dict(role=k, actor=v, cuts=[dict(clip="dance")]) for k, v in roles.items()],
                takes=dict(dance=take),
            )
            engine = os.getenv("HOLIVE_MOTION_DYNAMICS") or str(delivery / "HoDynamics")
            cmd = [
                sys.executable,
                "-B",
                str(PROBE),
                "preview",
                "show.json",
                "--dynamics",
                engine,
                "--seconds",
                "3730/30",
                "3991/30",
                "--role",
                "lead",
                "--side",
                "L",
                "--details",
                "--require-neighbours",
                "--sweep-pct",
                "10",
                "--speed-pct",
                "25",
                "--max-mm",
                "78",
                "--fast",
            ]
            for order in (names, [names[2], names[0], names[1]]):
                if order != names:
                    take["order"] = order
                (root / "show.json").write_text(json.dumps(show), encoding="utf-8")
                p = subprocess.run(cmd, capture_output=True, cwd=root, timeout=240)
                result = json.loads(p.stdout)
                self.assertEqual(p.returncode, 0, result.get("error") or result.get("reason"))
                self.assertTrue(result["candidate"] and result["sourceProxy"]["audited"])
                self.assertFalse(result["finalCastVerified"])
                self.assertEqual(result["currentRoster"], order)
                self.assertEqual(result["sourceActorIndex"], order.index(names[0]) + 1)
                self.assertEqual(result["plan"]["actors"], names[:1])
                self.assertEqual(result["plan"]["protect"], expected)
                self.assertEqual(result["plan"]["pins"], [3800])
                self.assertEqual(result["plan"]["frames"], [3730, 3990])
                actors = {a["actor"]: a for a in result["preview"]["actors"]}
                self.assertEqual([actors[n]["changed_frames"] for n in names], [142, 0, 0])
                self.assertAlmostEqual(actors[names[0]]["max_wrist_travel_mm"], 75.0751, delta=0.01)
                self.assertEqual(result["preview"]["new_or_worse_proxy_pairs"], 0)
                self.assertEqual(result["preview"]["subframe_audit"]["intermediate_times_checked"], 1036)
                # The input files and every output live inside this temporary workspace.
                tag = "glb" if order == names else "npz"
                (root / f"{tag}.json").write_bytes(p.stdout)
                script = [sys.executable, "-B", str(PROBE.with_name("motion_take.py"))]
                write = subprocess.run(
                    [
                        *script,
                        "apply",
                        "show.json",
                        "--preview",
                        f"{tag}.json",
                        "--out",
                        tag,
                        "--dynamics",
                        engine,
                    ],
                    capture_output=True,
                    cwd=root,
                    timeout=300,
                )
                self.assertEqual(write.returncode, 0, write.stdout[-500:] or write.stderr[-500:])
                candidate = json.loads(write.stdout)
                self.assertEqual(candidate["actor"], names[0])
                self.assertFalse(candidate["finalCastVerified"])
                report = json.loads((root / tag / "data/bundle/report.json").read_text("utf-8"))
                self.assertEqual(report["plan"], result["plan"])
                self.assertEqual(
                    Path(candidate["file"]).name,
                    record["glb"]["path"].split("/")[-1]
                    if tag == "glb"
                    else Path(record["actors"][0]["rig"]["path"]).name,
                )
                verified = subprocess.run(
                    [*script, "verify", f"{tag}/take.json", "--engine", "--dynamics", engine],
                    capture_output=True,
                    cwd=root,
                    timeout=120,
                )
                self.assertEqual(verified.returncode, 0, verified.stdout[-500:])
                self.assertEqual(json.loads(verified.stdout)["id"], candidate["id"])


if __name__ == "__main__":
    unittest.main()
