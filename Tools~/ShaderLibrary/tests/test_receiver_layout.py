import json
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[3]
RECEIVER = Path("ShaderLibrary/Shadow/Receiver")
SCREEN_PACKAGES = {"Cloth_URP", "Skin_URP", "Environment_URP", "Hair_URP", "Effect_URP"}
LAYERED_PACKAGES = {"Cloth_URP", "Skin_URP", "Hair_URP"}
COMMON = {
    "HoRendererIdentity.hlsl": SCREEN_PACKAGES,
    "HoShadowsScreenReceiver.hlsl": SCREEN_PACKAGES,
    "HoShadowsLayeredReceiver.hlsl": LAYERED_PACKAGES,
}
RETIRED_CAST = {
    "HoShadowCastShaderContract.hlsl",
    "HoShadowCastSampling.hlsl",
}
RETIRED = RETIRED_CAST | {
    "HoCharacterShadowSampling.hlsl",
    "HoRTShadowSampling.hlsl",
}

class ReceiverLibraryLayout(unittest.TestCase):
    def test_retired_cast_headers_are_absent_from_canonical_library(self):
        library = ROOT / "ShaderLibrary~/Shadow/Receiver"
        for name in RETIRED_CAST:
            self.assertFalse((library / name).exists(), name)
            self.assertFalse((library / (name + ".meta")).exists(), name)

    def test_complete_receiver_library_preserves_asset_identity_and_retires_old_location(self):
        for package in sorted(SCREEN_PACKAGES):
            base = ROOT / package
            self.assertFalse((base / "Runtime/Shaders/HoShadowReceiver").exists(), package)
            self.assertFalse((base / "Runtime/Shaders/HoShadowReceiver.meta").exists(), package)
            library = base / RECEIVER
            self.assertTrue(library.with_suffix(".meta").is_file(), package)
            expected = {name for name, packages in COMMON.items() if package in packages}
            self.assertEqual(expected, {path.name for path in library.glob("*.hlsl")}, package)
            for name in expected:
                path = library / name
                self.assertNotIn(b"\r", path.read_bytes(), str(path))
                self.assertRegex(path.with_suffix(".hlsl.meta").read_text(), r"(?m)^guid: [0-9a-f]{32}$")
            for name in RETIRED:
                self.assertFalse((library / (name + ".meta")).exists(), package)

    def test_only_equal_protocol_headers_are_registered_for_receiver_mirroring(self):
        manifest = json.loads((ROOT / "Tools~/ShaderLibrary/manifest.json").read_text(encoding="utf-8"))
        entries = [entry for entry in manifest["entries"]
                   if entry["source"].startswith("ShaderLibrary~/Shadow/Receiver/")]
        self.assertEqual(set(COMMON), {Path(entry["source"]).name for entry in entries})
        for entry in entries:
            name = Path(entry["source"]).name
            self.assertEqual(COMMON[name], {mirror["package"] for mirror in entry["mirrors"]})
            expected = (ROOT / entry["source"]).read_bytes()
            for mirror in entry["mirrors"]:
                self.assertEqual((RECEIVER / name).as_posix(), mirror["path"])
                self.assertEqual(expected, (ROOT / mirror["package"] / mirror["path"]).read_bytes())
        for record in manifest["ownershipRecords"]:
            self.assertFalse(RETIRED.intersection(Path(path).name for path in record.get("currentCopies", ())))

    def test_runtime_receiver_includes_resolve_inside_their_package_library(self):
        for package in sorted(SCREEN_PACKAGES):
            base = ROOT / package
            found = set()
            for path in (base / "Runtime/Shaders").rglob("*"):
                if path.suffix not in {".hlsl", ".shader"}:
                    continue
                source = path.read_text(encoding="utf-8")
                self.assertNotIn('include "HoShadowReceiver/', source, str(path))
                self.assertNotIn("_HO_SHADOWS_SCREEN_PREVIEW", source, str(path))
                for include in re.findall(r'#include\s+"([^"]*ShaderLibrary/Shadow/Receiver/[^"]+)"', source):
                    target = (path.parent / include).resolve()
                    self.assertTrue(target.is_relative_to((base / RECEIVER).resolve()))
                    self.assertTrue(target.is_file(), str(target))
                    found.add(target.name)
            self.assertIn("HoShadowsScreenReceiver.hlsl", found, package)
            self.assertEqual(package in LAYERED_PACKAGES, "HoShadowsLayeredReceiver.hlsl" in found, package)

if __name__ == "__main__":
    unittest.main()
