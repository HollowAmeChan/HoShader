import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

TOOL=Path(__file__).resolve().parents[1]/"check_ho_pass_encoding.py"
spec=importlib.util.spec_from_file_location("ho_pass_mirror_checker",TOOL)
checker=importlib.util.module_from_spec(spec);spec.loader.exec_module(checker)

class PipelineMirrorReadOnly(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.addCleanup(self.temp.cleanup)
        self.base=Path(self.temp.name);self.root=self.base/"HoShader";self.pipeline=self.base/"Pipeline"
        relative="HoPass/Encoding/HoBufferEncoding.hlsl"
        self.authority=self.root/"ShaderLibrary~"/relative
        self.local=self.root/"A/ShaderLibrary"/relative
        self.external=self.pipeline/"ShaderLibrary"/relative
        data=b"float PureEncoding(float x){return x;}\n"
        for path in (self.authority,self.local,self.external):path.parent.mkdir(parents=True,exist_ok=True);path.write_bytes(data)
        for path,guid in ((self.local,"1"*32),(self.external,"2"*32)):
            Path(str(path)+".meta").write_text("guid: "+guid+"\n")
        (self.pipeline/"package.json").write_text(json.dumps({"name":"com.example.pipeline"}))
        manifest={"entries":[{"id":"ho-pass.encoding","source":"ShaderLibrary~/"+relative,
            "mirrors":[{"package":"A","path":"ShaderLibrary/"+relative,"guid":"1"*32}]}],
            "ownershipRecords":[{"id":"pipeline.ho-pass-wire-abi","automaticSync":False,
                "externalMirror":{"package":"com.example.pipeline","path":"ShaderLibrary/"+relative,"guid":"2"*32}}]}
        path=self.root/"Tools~/ShaderLibrary/manifest.json";path.parent.mkdir(parents=True);path.write_text(json.dumps(manifest))
    def snapshot(self):
        return {p.relative_to(self.base).as_posix():p.read_bytes() for p in self.base.rglob("*") if p.is_file()}
    def test_equal_internal_and_external_mirrors_pass_without_writing(self):
        before=self.snapshot();result=checker.check(self.root,self.pipeline)
        self.assertTrue(result["passed"]);self.assertEqual("read-only",result["mode"]);self.assertEqual(2,result["mirrors"])
        self.assertEqual(before,self.snapshot())
    def test_external_byte_guid_or_package_drift_fail_without_repair(self):
        original=self.external.read_bytes()
        self.external.write_bytes(b"different code\n")
        before=self.snapshot()
        with self.assertRaisesRegex(AssertionError,"mirror drift"):checker.check(self.root,self.pipeline)
        self.assertEqual(before,self.snapshot())
        self.external.write_bytes(original)
        meta=Path(str(self.external)+".meta");meta.write_text("guid: "+"3"*32+"\n")
        before=self.snapshot()
        with self.assertRaisesRegex(AssertionError,"identity drift"):checker.check(self.root,self.pipeline)
        self.assertEqual(before,self.snapshot())
        (self.pipeline/"package.json").write_text(json.dumps({"name":"com.other"}))
        before=self.snapshot()
        with self.assertRaisesRegex(AssertionError,"package identity"):checker.check(self.root,self.pipeline)
        self.assertEqual(before,self.snapshot())

if __name__=="__main__":unittest.main()
