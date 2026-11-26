import hashlib
import importlib.util
import json
from pathlib import Path
import unittest
import copy
import tempfile

ROOT=Path(__file__).resolve().parents[1]
spec=importlib.util.spec_from_file_location("three_band_contracts",ROOT/"check_three_band_contracts.py")
checks=importlib.util.module_from_spec(spec); spec.loader.exec_module(checks)
CONTRACT=json.loads((ROOT/"shadow-response-contract.json").read_text(encoding="utf-8"))
PLAIN=CONTRACT["cases"][0]
SKIN=next(c for c in CONTRACT["cases"] if c["shader"]=="Skin.shader")

def fixture(extra=""):
    rows=['_ShadowMode("Mode",Float)=0'] if "_ShadowMode" in extra else []
    rows += [p["name"]+'("Value",'+p["type"]+")="+p["shaderDefault"] for p in CONTRACT["properties"]]
    return 'Shader "Fixture" { Properties {\n'+"\n".join(rows)+"\n"+extra+"\n} SubShader{} }"

class ThreeBandBoundaries(unittest.TestCase):
    def test_all_common_inputs_have_matching_old_defaults(self):
        self.assertEqual([],checks.check_shader_source(fixture(),PLAIN,CONTRACT))
        self.assertEqual(28,len(CONTRACT["properties"]))
        self.assertEqual(23,len(CONTRACT["uniformTypes"]))
        self.assertEqual(5,len(CONTRACT["textures"]))

    def test_third_band_alpha_default_cannot_accidentally_enable_it(self):
        source=fixture().replace("(0,0,0,0)","(0,0,0,1)")
        self.assertTrue(any("_Shadow3rdColor: default drift" in e for e in checks.check_shader_source(source,PLAIN,CONTRACT)))

    def test_range_and_scalar_storage_types_cannot_drift(self):
        source=fixture().replace('_ShadowStrength("Value",Range(0, 1))','_ShadowStrength("Value",Range(0, 2))')
        self.assertTrue(any("type drift" in e for e in checks.check_shader_source(source,PLAIN,CONTRACT)))
        source=fixture().replace('_UseShadow("Value",Int)','_UseShadow("Value",Float)')
        self.assertTrue(checks.check_shader_source(source,PLAIN,CONTRACT))

    def test_native_ao_strength_does_not_replace_shadow_influence(self):
        source=fixture().replace("_ShadowAOInfluence","_AOStrength")
        self.assertTrue(any("missing shared property _ShadowAOInfluence" in e for e in checks.check_shader_source(source,PLAIN,CONTRACT)))

    def test_removed_advanced_fields_are_rejected(self):
        for name in CONTRACT["advancedProperties"]+["_ShadowResponseAOParams"]:
            self.assertTrue(checks.check_shader_source(fixture(name+'("Retired",Float)=0'),PLAIN,CONTRACT),name)

    def test_retired_runtime_identifier_cannot_hide_in_unreferenced_file(self):
        self.assertTrue(checks.runtime_errors("float _ShadowResponseMode;",CONTRACT))
        self.assertEqual([],checks.runtime_errors("// removed _ShadowResponseMode\nfloat _FaceSDFStrength;",CONTRACT))

    def test_native_sdf_is_a_supported_independent_skin_feature(self):
        extra='[SubEnum(Shadow, Native,0,ThreeBand,1)] _ShadowMode("Mode",Float)=0\n_FaceSDFMap("Face SDF",2D)="white" {}'
        source=fixture().replace("\n} SubShader","\n"+extra+"\n} SubShader")
        self.assertEqual([],checks.check_shader_source(source,SKIN,CONTRACT))

    def test_native_palette_requires_explicit_native_ui_guard(self):
        extra='[SubEnum(Shadow, Native,0,ThreeBand,1)] _ShadowMode("Mode",Float)=0\n[ShowIf(_ShadowMode, Less, 0.5)] _RampMap("Native",2D)="white" {}'
        source=fixture().replace("\n} SubShader","\n"+extra+"\n} SubShader")
        self.assertEqual([],checks.check_shader_source(source,SKIN,CONTRACT))
        self.assertTrue(checks.check_shader_source(source.replace("[ShowIf(_ShadowMode, Less, 0.5)]",""),SKIN,CONTRACT))
        self.assertTrue(checks.check_shader_source(source,PLAIN,CONTRACT))

    def test_native_selector_cannot_default_to_three_band(self):
        extra='[SubEnum(Shadow, Native,0,ThreeBand,1)] _ShadowMode("Mode",Float)=1'
        source=fixture().replace("\n} SubShader","\n"+extra+"\n} SubShader")
        self.assertTrue(any("default to Native0" in e for e in checks.check_shader_source(source,SKIN,CONTRACT)))

    def test_unity_branch_macro_is_not_a_function_boundary(self):
        source="half3 Native(float a){return a.xxx;} half3 Shade():SV_Target{ bool nativeShadow=_ShadowMode<=0.5; UNITY_BRANCH if(nativeShadow){return Native(1);} return 0;}"
        self.assertEqual([],checks.native_call_errors(source,["Native"],alias="nativeShadow"))
        self.assertTrue(checks.native_call_errors(source.replace("UNITY_BRANCH if(nativeShadow)","UNITY_BRANCH if(_UseShadow>0)"),["Native"],alias="nativeShadow"))

    def test_early_return_and_ternary_allow_native_lut_without_leaking(self):
        source="float SkinCurve(float x){return x;} float Shade(){if(_ShadowMode>0.5){return 1;} return SkinCurve(1);}"
        self.assertEqual([],checks.native_call_errors(source,["SkinCurve"]))
        source="float SkinCurve(float x){return x;} float Shade(){return _ShadowMode>0.5 ? 1 : SkinCurve(1);}"
        self.assertEqual([],checks.native_call_errors(source,["SkinCurve"]))
        self.assertTrue(checks.native_call_errors(source.replace("_ShadowMode>0.5 ? 1 : ",""),["SkinCurve"]))

    def test_conditional_early_return_does_not_prove_native_dominance(self):
        source="float Native(float x){return x;} float Shade(){if(_ShadowMode>0.5){if(_Extra>0){return 1;}} return Native(1);}"
        self.assertTrue(checks.native_call_errors(source,["Native"]))

    def test_kernel_copies_are_byte_stable_and_sampler_free(self):
        payload=b"float HoEvaluateThreeBandShadow(){return 0;}\n"
        expected=hashlib.sha256(payload).hexdigest()
        self.assertEqual([],checks.kernel_errors(payload,expected))
        self.assertTrue(checks.kernel_errors(payload+b"\n",expected))
        source=b"float Read(){return SAMPLE_TEXTURE2D(_Map,_Sampler,uv).r;}\n"
        self.assertTrue(checks.kernel_errors(source,hashlib.sha256(source).hexdigest()))


class LibraryAuthorities(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.addCleanup(self.temp.cleanup)
        self.root=Path(self.temp.name);self.contract=copy.deepcopy(CONTRACT)
        for section,payload in (("kernel",b"float Kernel(){return 1;}\n"),("parameters",b"float _UseShadow;\n")):
            entry=self.contract[section];entry["sha256"]=hashlib.sha256(payload).hexdigest()
            for path in [self.root/entry["authoritativeSource"],self.root/"A"/entry["file"]]:
                path.parent.mkdir(parents=True,exist_ok=True);path.write_bytes(payload)

    def test_authority_and_both_independent_mirrors_must_match(self):
        self.assertEqual([],checks.library_errors(self.root,self.contract,["A"]))
        path=self.root/"A"/self.contract["parameters"]["file"]
        path.write_bytes(path.read_bytes()+b"float _Unexpected;\n")
        errors=checks.library_errors(self.root,self.contract,["A"])
        self.assertTrue(any("parameters mirror differs from authoritative" in e for e in errors))
        self.assertTrue(any("contract hash" in e for e in errors))

    def test_changing_all_copies_does_not_silently_replace_contract_authority(self):
        entry=self.contract["kernel"]
        for path in [self.root/entry["authoritativeSource"],self.root/"A"/entry["file"]]:
            path.write_bytes(b"float Changed(){return 0;}\n")
        errors=checks.library_errors(self.root,self.contract,["A"])
        self.assertTrue(any("authority:" in e for e in errors))
        self.assertTrue(any("contract hash" in e for e in errors))

    def test_canonical_lf_is_required_even_if_contract_and_all_copies_match_crlf(self):
        for section in ("kernel","parameters"):
            entry=self.contract[section]
            payload=(self.root/entry["authoritativeSource"]).read_bytes().replace(b"\n",b"\r\n")
            entry["sha256"]=hashlib.sha256(payload).hexdigest()
            for path in [self.root/entry["authoritativeSource"],self.root/"A"/entry["file"]]:path.write_bytes(payload)
        errors=checks.library_errors(self.root,self.contract,["A"])
        self.assertTrue(any("kernel requires canonical LF" in e for e in errors))
        self.assertTrue(any("parameters requires canonical LF" in e for e in errors))

    def test_missing_authority_is_a_failure_even_when_package_copy_is_valid(self):
        (self.root/self.contract["parameters"]["authoritativeSource"]).unlink()
        self.assertTrue(checks.library_errors(self.root,self.contract,["A"]))
