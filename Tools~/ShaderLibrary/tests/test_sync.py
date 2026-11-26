import copy
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

MODULE=Path(__file__).resolve().parents[1]/"sync.py"
spec=importlib.util.spec_from_file_location("shader_library_sync",MODULE)
sync=importlib.util.module_from_spec(spec);spec.loader.exec_module(sync)

class MirrorSafety(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root=Path(self.temp.name)
        (self.root/"ShaderLibrary~/Shadow").mkdir(parents=True)
        (self.root/"ShaderLibrary~/Shadow/Kernel.hlsl").write_bytes(b"float Common(){return 1;}\n")
        (self.root/"A").mkdir()
        (self.root/"A/package.json").write_text(json.dumps({"name":"com.example.a"}),encoding="utf-8")
        self.manifest={"schema":1,"packages":{"A":"com.example.a"},"entries":[{
            "id":"shadow.math","source":"ShaderLibrary~/Shadow/Kernel.hlsl","policy":"byte-identical",
            "mirrors":[{"package":"A","path":"ShaderLibrary/Shadow/Kernel.hlsl","guid":"1"*32}]
        }],"ownershipRecords":[{"id":"pipeline.rtgi","origin":"../../outside/NotRead.hlsl","automaticSync":False}]}
        self.target=self.root/"A/ShaderLibrary/Shadow/Kernel.hlsl"

    def snapshot(self):
        return {str(p.relative_to(self.root)):p.read_bytes() for p in self.root.rglob("*") if p.is_file()}

    def seed(self,data=b"stale\r\n"):
        self.target.parent.mkdir(parents=True,exist_ok=True)
        self.target.write_bytes(data)
        self.meta=Path(str(self.target)+".meta")
        self.meta.write_bytes(b"fileFormatVersion: 2\r\nguid: "+b"1"*32+b"\r\nDefaultImporter:\r\n  userData: keep-exact-bytes\r\n")

    def test_default_check_reports_missing_mirror_without_writes(self):
        before=self.snapshot()
        result=sync.synchronize(self.root,self.manifest)
        self.assertFalse(result["passed"])
        self.assertEqual(["A/ShaderLibrary/Shadow/Kernel.hlsl"],result["drift"])
        self.assertEqual(before,self.snapshot())

    def test_write_changes_only_mirror_and_preserves_existing_metadata_bytes(self):
        self.seed()
        metadata=self.meta.read_bytes()
        authority=(self.root/"ShaderLibrary~/Shadow/Kernel.hlsl").read_bytes()
        result=sync.synchronize(self.root,self.manifest,True)
        self.assertTrue(result["passed"])
        self.assertEqual(authority,self.target.read_bytes())
        self.assertEqual(metadata,self.meta.read_bytes())
        self.assertTrue(sync.synchronize(self.root,self.manifest)["passed"])
        (self.root/"ShaderLibrary~/Shadow/Kernel.hlsl").write_bytes(b"changed authority\n")
        sync.synchronize(self.root,self.manifest,True)
        self.assertEqual(b"changed authority\n",self.target.read_bytes())
        self.assertEqual(metadata,self.meta.read_bytes())

    def test_restore_missing_asset_uses_registered_guid_and_valid_folder_metadata(self):
        sync.synchronize(self.root,self.manifest,True)
        self.assertIn("guid: "+"1"*32,Path(str(self.target)+".meta").read_text())
        for folder in [self.root/"A/ShaderLibrary",self.root/"A/ShaderLibrary/Shadow"]:
            self.assertIn("folderAsset: yes",Path(str(folder)+".meta").read_text())

    def test_bad_metadata_in_later_entry_prevents_all_writes(self):
        self.seed()
        second=self.root/"A/ShaderLibrary/Shadow/Second.hlsl"
        second.write_bytes(b"also stale")
        Path(str(second)+".meta").write_text("guid: "+"3"*32+"\n")
        self.manifest["entries"][0]["mirrors"].append({"package":"A","path":"ShaderLibrary/Shadow/Second.hlsl","guid":"2"*32})
        before=self.snapshot()
        with self.assertRaisesRegex(ValueError,"GUID drift"):
            sync.synchronize(self.root,self.manifest,True)
        self.assertEqual(before,self.snapshot())

    def test_traversal_and_non_library_targets_are_rejected_before_writes(self):
        for unsafe in ["../escape.hlsl","ShaderLibrary/../../escape.hlsl","/outside.hlsl",
                       "C:/outside.hlsl",r"ShaderLibrary\escape.hlsl","Runtime/Shaders/Kernel.hlsl",
                       "ShaderLibrary/./Kernel.hlsl","ShaderLibrary//Kernel.hlsl"]:
            with self.subTest(path=unsafe):
                manifest=copy.deepcopy(self.manifest)
                manifest["entries"][0]["mirrors"][0]["path"]=unsafe
                with self.assertRaises(ValueError):sync.synchronize(self.root,manifest,True)
        self.assertFalse(self.target.exists())

    def test_existing_symlink_cannot_escape_through_code_or_metadata(self):
        with tempfile.TemporaryDirectory() as external:
            outside=Path(external)/"external.hlsl"
            outside.write_bytes(b"must survive")
            self.target.parent.mkdir(parents=True)
            try:self.target.symlink_to(outside)
            except OSError:self.skipTest("symlink privilege unavailable")
            with self.assertRaisesRegex(ValueError,"escapes"):
                sync.synchronize(self.root,self.manifest,True)
            self.target.unlink()
            Path(str(self.target)+".meta").symlink_to(Path(external)/"missing.meta")
            with self.assertRaisesRegex(ValueError,"escapes"):
                sync.synchronize(self.root,self.manifest,True)
            self.assertEqual(b"must survive",outside.read_bytes())
            self.assertFalse((Path(external)/"missing.meta").exists())

    def test_metadata_symlink_cannot_write_to_a_sibling_package(self):
        self.target.parent.mkdir(parents=True)
        sibling=self.root/"Other";sibling.mkdir()
        destination=sibling/"missing.meta"
        try:Path(str(self.target)+".meta").symlink_to(destination)
        except OSError:self.skipTest("symlink privilege unavailable")
        with self.assertRaisesRegex(ValueError,"escapes"):
            sync.synchronize(self.root,self.manifest,True)
        self.assertFalse(destination.exists())
        self.assertFalse(self.target.exists())

    def test_package_identity_and_duplicate_destinations_or_guids_are_rejected(self):
        manifest=copy.deepcopy(self.manifest)
        manifest["packages"]["A"]="com.other"
        with self.assertRaisesRegex(ValueError,"identity drift"):sync.plan(self.root,manifest)
        manifest=copy.deepcopy(self.manifest)
        manifest["entries"][0]["mirrors"].append(copy.deepcopy(manifest["entries"][0]["mirrors"][0]))
        with self.assertRaisesRegex(ValueError,"duplicate mirror target"):sync.plan(self.root,manifest)
        manifest["entries"][0]["mirrors"][1]["path"]="ShaderLibrary/Shadow/Other.hlsl"
        with self.assertRaisesRegex(ValueError,"duplicate mirror GUID"):sync.plan(self.root,manifest)

    def test_crlf_authority_is_rejected_even_when_mirrors_have_identical_bytes(self):
        self.seed(b"float Common(){return 1;}\r\n")
        authority=self.root/"ShaderLibrary~/Shadow/Kernel.hlsl"
        authority.write_bytes(self.target.read_bytes())
        before=self.snapshot()
        for write in (False,True):
            with self.assertRaisesRegex(ValueError,"canonical LF"):
                sync.synchronize(self.root,self.manifest,write)
        self.assertEqual(before,self.snapshot())

    def test_inventory_records_are_not_copied_and_cannot_become_executable(self):
        self.assertEqual(1,len(sync.plan(self.root,self.manifest)))
        self.manifest["ownershipRecords"][0]["automaticSync"]=True
        with self.assertRaisesRegex(ValueError,"must never enable"):sync.plan(self.root,self.manifest)

if __name__=="__main__":unittest.main()
