"""Source contract checks; numerical shader parity is verified in the Unity host."""
from pathlib import Path
import json
import re
import unittest
PACKAGE = Path(__file__).resolve().parents[1]
SHADERS = PACKAGE / "Runtime/Shaders"
NAME = "Cloth" if PACKAGE.name == "Cloth_URP" else "Hair"
class ThreeBandContract(unittest.TestCase):
    def test_exact_inputs_and_sensitive_old_defaults(self):
        doc=json.loads((PACKAGE/"Documentation~/MaterialContract.json").read_text(encoding="utf-8-sig"))
        fields=doc["threeBandShadow"]["fields"]
        self.assertEqual(28,len(fields)); self.assertEqual(28,len(set(fields)))
        self.assertIn("_ShadowAOInfluence",fields)
        rows={r["property"]:r for r in doc["properties"]}
        shader=(SHADERS/(NAME+".shader")).read_text(encoding="utf-8-sig")
        for name in fields:
            actual=re.findall(r"\b"+name+r'\s*\(\s*"[^"]*"\s*,\s*(.*?)\)\s*=\s*([^\r\n]+)',shader)
            self.assertEqual([(rows[name]["type"],rows[name]["default"])],actual,name)
        self.assertEqual("0",rows["_UseShadow"]["default"])
        self.assertEqual("1",rows["_ShadowAOInfluence"]["default"])
        self.assertEqual("(0.68,0.66,0.79,1)",rows["_Shadow2ndColor"]["default"])
        self.assertEqual("(0,0,0,0)",rows["_Shadow3rdColor"]["default"])
        self.assertEqual("0.25",rows["_Shadow3rdBorder"]["default"])
        for name in ["_ShadowReceive","_Shadow2ndReceive","_Shadow3rdReceive","_BackfaceForceShadow"]:
            self.assertEqual("0",rows[name]["default"])
    def test_no_retired_runtime_path(self):
        for folder in ["Runtime","Editor"]:
            for p in (PACKAGE/folder).rglob("*"):
                if p.suffix in [".shader",".hlsl",".cs"]:
                    self.assertNotRegex(p.read_text(encoding="utf-8-sig"),r"_ShadowResponse|_ShadowRamp|_ShadowTint|_ShadowFloor",str(p))
    def test_portable_math_and_alpha_roles(self):
        text=(PACKAGE/"ShaderLibrary/Shadow/HoThreeBandShadow.hlsl").read_text(encoding="utf-8-sig")
        self.assertNotRegex(text,r"\b(?:TEXTURE2D|SAMPLER|SAMPLE_TEXTURE2D|GetMainLight|GetAdditionalLight|normalize)\s*\(")
        self.assertIn("HoThreeBandCoordinates",text)
        self.assertIn("HoEvaluateThreeBandShadow",text)
        self.assertIn("0.305306011",text)
        self.assertIn("_ShadowAOInfluence",text)
        for name in ["_AOStrength","_ShadowColor.a","_ShadowBorderColor.a"]:
            self.assertNotIn(name,text)
