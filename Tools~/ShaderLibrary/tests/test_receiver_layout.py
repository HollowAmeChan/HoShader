import json
from pathlib import Path
import re
import unittest

ROOT=Path(__file__).resolve().parents[3]
PACKAGES=("Cloth_URP","Skin_URP","Environment_URP")
NAMES=("HoShadowCastShaderContract.hlsl","HoRTShadowSampling.hlsl","HoRendererIdentity.hlsl",
       "HoShadowCastSampling.hlsl","HoCharacterShadowSampling.hlsl")
COMMON={name: set(PACKAGES) for name in NAMES[:3]}
SCREEN_PACKAGES=set(PACKAGES)|{"Hair_URP","Effect_URP"}
COMMON["HoRendererIdentity.hlsl"]=SCREEN_PACKAGES
COMMON["HoShadowsScreenReceiver.hlsl"]=SCREEN_PACKAGES
COMMON["HoShadowsLayeredReceiver.hlsl"]={"Skin_URP","Cloth_URP","Hair_URP"}

class ReceiverLibraryLayout(unittest.TestCase):
    def test_complete_receiver_library_preserves_asset_identity_and_retires_old_location(self):
        for package in PACKAGES:
            base=ROOT/package
            self.assertFalse((base/"Runtime/Shaders/HoShadowReceiver").exists(),package)
            self.assertFalse((base/"Runtime/Shaders/HoShadowReceiver.meta").exists(),package)
            library=base/"ShaderLibrary/Shadow/Receiver"
            self.assertTrue(Path(str(library)+".meta").is_file(),package)
            for name in NAMES:
                path=library/name
                self.assertTrue(path.is_file(),str(path))
                self.assertNotIn(b"\r",path.read_bytes(),str(path))
                self.assertRegex(Path(str(path)+".meta").read_text(),r"(?m)^guid: [0-9a-f]{32}$")

    def test_only_equal_protocol_headers_are_registered_for_receiver_mirroring(self):
        manifest=json.loads((ROOT/"Tools~/ShaderLibrary/manifest.json").read_text())
        entries=[e for e in manifest["entries"] if e["source"].startswith("ShaderLibrary~/Shadow/Receiver/")]
        self.assertEqual(set(COMMON),{Path(e["source"]).name for e in entries})
        for entry in entries:
            self.assertEqual(COMMON[Path(entry["source"]).name],{m["package"] for m in entry["mirrors"]})
            expected=(ROOT/entry["source"]).read_bytes()
            for mirror in entry["mirrors"]:
                self.assertEqual("ShaderLibrary/Shadow/Receiver/"+Path(entry["source"]).name,mirror["path"])
                self.assertEqual(expected,(ROOT/mirror["package"]/mirror["path"]).read_bytes())
        # PCF expansion and floor adaptation stay family-owned; synchronization must never erase them.
        for entry in entries:
            self.assertNotIn(Path(entry["source"]).name,{"HoShadowCastSampling.hlsl","HoCharacterShadowSampling.hlsl"})

    def test_runtime_receiver_includes_resolve_inside_their_package_library(self):
        for package in sorted(SCREEN_PACKAGES):
            base=ROOT/package;found=0
            for path in (base/"Runtime/Shaders").rglob("*.hlsl"):
                source=path.read_text(encoding="utf-8")
                self.assertNotIn('include "HoShadowReceiver/',source,str(path))
                for include in re.findall(r'#include\s+"([^"]*ShaderLibrary/Shadow/Receiver/[^"]+)"',source):
                    target=(path.parent/include).resolve()
                    self.assertTrue(target.is_relative_to((base/"ShaderLibrary/Shadow/Receiver").resolve()))
                    self.assertTrue(target.is_file(),str(target))
                    found+=1
            self.assertGreaterEqual(found,2 if package in PACKAGES else 1,package+" receiver includes were lost")

if __name__=="__main__":unittest.main()
