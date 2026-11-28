from pathlib import Path
import re
import unittest


SHADERS = Path(__file__).resolve().parents[1] / "Runtime" / "Shaders"


class PlanarProbeTest(unittest.TestCase):
    def test_retains_shader_roles_and_same_forward_variants(self):
        ordinary = (SHADERS / "Environment.shader").read_text(encoding="utf-8")
        transparent = (SHADERS / "EnvironmentPlanarProbeTransparent.shader").read_text(encoding="utf-8")
        self.assertIn('"HoPlanarProbeTransparent" = "1"', transparent)
        self.assertNotIn('"HoPlanarProbeTransparent" = "1"', ordinary)
        self.assertIn('"HoPlanarProbeReceiver" = "1"', ordinary)
        self.assertIn('"HoPlanarProbeReceiver" = "1"', transparent)
        forward_pragmas = lambda text: re.findall(r"(?m)^\s*#pragma .+$", text.split("ENDHLSL", 1)[0])
        self.assertEqual(forward_pragmas(ordinary), forward_pragmas(transparent))
        ordinary_passes = re.findall(r'(?m)^\s*Name "([^"]+)"', ordinary)
        shared_passes = re.findall(r'(?m)^\s*UsePass "Ho/Environment/URP/Lit/([^"]+)"', transparent)
        self.assertEqual(["ForwardLit"] + shared_passes, ordinary_passes)
        self.assertNotIn("HoOIT", transparent)
        self.assertNotIn("_UsePlanarReflection", transparent)

    def test_binding_reuses_one_texture_and_the_linear_clamp_sampler(self):
        bound = (SHADERS / "EnvironmentPlanarProbe.hlsl").read_text(encoding="utf-8")
        shared = (SHADERS / "EnvironmentForward.hlsl").read_text(encoding="utf-8")
        self.assertEqual(["_HoPLRCapture"], re.findall(r"^TEXTURE2D\(([^)]+)\);", bound, re.M))
        self.assertNotIn("SAMPLER(", bound)
        self.assertIn("SAMPLE_TEXTURE2D_LOD(_HoPLRCapture, sampler_LinearClamp", bound)
        self.assertIn("_HoPLRCaptureValid < 0.5", bound)
        self.assertIn('#include "EnvironmentPlanarProbe.hlsl"', shared)
        self.assertIn("lerp(specularRadiance, planarRadiance, planarWeight)", shared)
        self.assertIn("out half weight", bound)


if __name__ == "__main__":
    unittest.main()
