"""Regression limits for the Windows validation scene."""

import importlib.util
from pathlib import Path
import tempfile
import unittest


RUNNER = Path(__file__).resolve().parents[2] / "Tools~/HoUrpExtension/validate_unity.py"
SPEC = importlib.util.spec_from_file_location("ho_extension_validation", RUNNER)
validation = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(validation)


class CaptureTests(unittest.TestCase):
    def test_finalizers_after_success_do_not_pass_validation(self):
        with tempfile.TemporaryDirectory() as root:
            log = Path(root) / "player.log"
            log.write_text("Shutdown complete\n")
            validation.check_player_log(log)
            log.write_text("Shutdown complete\nGarbageCollector disposing of GraphicsBuffer.\n")
            with self.assertRaisesRegex(RuntimeError, "undisposed resources"):
                validation.check_player_log(log)

    def test_same_frame_captures_must_match_exactly(self):
        baseline = {"sampling.png": "a", "lighting.png": "b"}
        self.assertTrue(validation.compare_player(baseline, baseline))
        self.assertFalse(validation.compare_player({**baseline, "lighting.png": "c"}, baseline))
        with self.assertRaisesRegex(RuntimeError, "sampling"):
            validation.compare_player({**baseline, "sampling.png": "c"}, baseline)

    def test_minor_temporal_noise_has_a_bounded_error(self):
        baseline = bytes([40, 50, 90, 255] * 100)
        actual = bytes([40, 52, 90, 255]) + baseline[4:]
        errors = validation.compare_lighting(actual, baseline)
        self.assertEqual(errors["max"], 2)
        self.assertAlmostEqual(errors["mean"], 2 / 300)

    def test_large_local_error_global_shift_alpha_and_missing_data_are_rejected(self):
        baseline = bytes([40, 50, 90, 255] * 100)
        for change in [bytes([40, 50, 110, 255]) + baseline[4:],
                       bytes([41, 50, 90, 255] * 100),
                       bytes([40, 50, 90, 254]) + baseline[4:]]:
            with self.subTest(change=change[:4]), self.assertRaises(RuntimeError):
                validation.compare_lighting(change, baseline)
        with self.assertRaises(ValueError):
            validation.compare_lighting(baseline[:-4], baseline)
