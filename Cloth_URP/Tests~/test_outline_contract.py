"""Guard the two package-local implementations of the migrated outline contract."""
import json
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]


class OutlineContract(unittest.TestCase):
    def test_each_outline_and_stencil_label_matches_its_own_property(self):
        expected = {}
        for family in ("Cloth", "Hair"):
            root = ROOT / f"{family}_URP"
            shader = (root / f"Runtime/Shaders/{family}.shader").read_text(encoding="utf-8")
            props = json.loads((root / "Documentation~/MaterialContract.json").read_text(encoding="utf-8"))["properties"]
            for row in props:
                name = row["property"]
                if not name.startswith(("_Outline", "_Stencil")):
                    continue
                if name == "_OutlineEnabled":
                    continue
                description = re.search(r'\b' + re.escape(name) + r'\s*\(\s*"([^"]+)"', shader).group(1)
                self.assertEqual(description, row["english"], (family, name))
                if family == "Hair":
                    self.assertEqual(expected[name], row["english"], name)
                else:
                    expected[name] = row["english"]

    def test_camera_passes_use_the_correct_stencil_state(self):
        private_receivers = {"HoTransparentShadowReceiver", "HoEarlyTransparentShadowReceiver", "HoOITShadowReceiver"}
        expected_camera_passes = (
            "Forward", "HO_OIT", "Outline", "ShadowCaster", "DepthOnly", "DepthNormals",
            "HO_GEOMETRY_BUFFER", "HoGeometryCoverage", "HO_OBJECT_BUFFER", "HoGeometrySurfaceUnified",
            "HO_SURFACE_SEMANTIC", "HO_SURFACE_CORRELATED_V1", "HO_OUTLINE_NORMAL_DEPTH", "MotionVectors", "Meta",
        )
        for family in ("Cloth", "Hair"):
            shader = (ROOT / f"{family}_URP/Runtime/Shaders/{family}.shader").read_text(encoding="utf-8")
            passes = re.split(r"(?m)^\s*Pass\s*\n\s*\{", shader)[1:]
            camera_passes = []
            for source in passes:
                name = re.search(r'Name\s+"([^"]+)"', source).group(1)
                light_mode = re.search(r'"LightMode"\s*=\s*"([^"]+)"', source)
                if light_mode and light_mode.group(1) in private_receivers:
                    self.assertNotRegex(source, r"\bStencil\s*\{", (family, name))
                    continue
                camera_passes.append(name)
                if name in ("ShadowCaster", "Meta"):
                    self.assertNotIn("Stencil\n", source, (family, name))
                    continue
                prefix = "_OutlineStencil" if name in ("Outline", "HO_OUTLINE_NORMAL_DEPTH") else "_Stencil"
                block = re.search(r"Stencil\s*\{([^}]+)\}", source).group(1)
                for field in ("Ref", "ReadMask", "WriteMask", "Comp", "Pass", "Fail", "ZFail"):
                    self.assertRegex(block, rf"\b{field}\s*\[{prefix}{field}\]", (family, name, field))
            self.assertCountEqual(camera_passes, expected_camera_passes, family)

    def test_new_material_defaults_preserve_pixel_outlines_and_neutral_stencil(self):
        for family in ("Cloth", "Hair"):
            root = ROOT / f"{family}_URP"
            shader = (root / f"Runtime/Shaders/{family}.shader").read_text(encoding="utf-8")
            declaration = json.loads((root / "Documentation~/MaterialContract.json").read_text(encoding="utf-8"))
            props = {p["property"]: p for p in declaration["properties"]}
            defaults = {"_OutlineWidthMode": "0", "_OutlineVertexR2Width": "0"}
            for prefix in ("_Stencil", "_OutlineStencil"):
                defaults.update({prefix + field: value for field, value in {
                    "Ref": "0", "ReadMask": "255", "WriteMask": "255", "Comp": "8", "Pass": "0", "Fail": "0", "ZFail": "0"
                }.items()})
            for prop, value in defaults.items():
                self.assertRegex(shader, rf"\b{prop}\s*\([^\n]+\)\s*=\s*{value}\s*(?:\n|$)")
                self.assertEqual(props[prop]["default"], value, (family, prop))

    def test_gd_variants_are_available_for_both_outline_consumers(self):
        for family in ("Cloth", "Hair"):
            shader = (ROOT / f"{family}_URP/Runtime/Shaders/{family}.shader").read_text(encoding="utf-8")
            for source in re.split(r"(?m)^\s*Pass\s*\n\s*\{", shader)[1:]:
                name = re.search(r'Name\s+"([^"]+)"', source).group(1)
                if name in ("Outline", "HO_OUTLINE_NORMAL_DEPTH"):
                    self.assertIn("#pragma shader_feature_local_vertex _HO_GD_OUTLINE", source)
                    self.assertIn("#pragma target 4.5 _HO_GD_OUTLINE", source)
                    self.assertIn(f"#pragma vertex {family}OutlineVertex", source)


if __name__ == "__main__":
    unittest.main()
