import importlib.util
from pathlib import Path
import tempfile
import unittest
import zipfile

SPEC = importlib.util.spec_from_file_location("scan_project", Path(__file__).with_name("scan_project.py"))
scan = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(scan)


class SerializedInventoryBoundaries(unittest.TestCase):
    def test_unquoted_numeric_names_and_string_tag_values_are_preserved(self):
        result = scan.load_yaml("m_Name: 001\nguid: 00000000000000000000000000000000\nstringTagMap:\n  HO_PMX_MaterialIndex: 01\n")
        self.assertEqual("001", result["m_Name"])
        self.assertEqual("0" * 32, result["guid"])
        self.assertEqual("01", result["stringTagMap"]["HO_PMX_MaterialIndex"])

    def test_empty_authored_name_does_not_promote_filename_to_family_proof(self):
        material = {"name": "", "path": "Hair.mat", "shader": "lilToon", "parent": None}
        self.assertIsNone(scan.proposed_family(material, [])["family"])

    def test_shared_head_and_eye_material_requires_per_slot_review(self):
        material = {"name": "Hero_Head", "path": "Head.mat", "shader": "lilToon", "parent": None}
        refs = [
            {"asset": "Model.prefab", "kind": "renderer-slot", "slot": 0, "slotCount": 1, "objectPath": "Model/Face",
             "hoPartCandidates": [{"groupFileID": 1, "index": 0, "tags": 67, "assignmentMode": 1}]},
            {"asset": "Model.prefab", "kind": "renderer-slot", "slot": 0, "slotCount": 1, "objectPath": "Model/Eyelash",
             "hoPartCandidates": [{"groupFileID": 1, "index": 1, "tags": 11, "assignmentMode": 1}]},
        ]
        result = scan.proposed_family(material, refs)
        self.assertEqual("HoShader/Skin URP", result["shader"])
        self.assertTrue(result["requiresPerSlotVariantReview"])
        self.assertFalse(result["readyToApply"])
        self.assertEqual({"HoShader/Skin URP", "HoShader/Eye URP"}, {r["shader"] for r in result["perReferenceRoles"]})

    def test_disabled_silk_flag_is_not_family_evidence_by_itself(self):
        material = {"name": "Unknown", "path": "Unknown.mat", "shader": "lilToon", "parent": None,
                    "effectiveDeclaredInputs": {"_UseSilk": 1, "_UseSpecular": 0, "_SpecularStrength": 1, "_SilkStrength": 1}}
        self.assertIsNone(scan.proposed_family(material, [])["family"])

    def test_renderer_slot_retains_parent_object_path_and_prefab_override(self):
        text = """%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!1 &1
GameObject:
  m_Name: Root
--- !u!4 &2
Transform:
  m_GameObject: {fileID: 1}
  m_Father: {fileID: 0}
--- !u!1 &10
GameObject:
  m_Name: Hair
--- !u!4 &11
Transform:
  m_GameObject: {fileID: 10}
  m_Father: {fileID: 2}
--- !u!137 &12
SkinnedMeshRenderer:
  m_GameObject: {fileID: 10}
  m_Materials:
  - {fileID: 2100000, guid: abcdefabcdefabcdefabcdefabcdefab, type: 2}
--- !u!1001 &15
PrefabInstance:
  m_SourcePrefab: {fileID: 100100000, guid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa, type: 3}
  m_Modification:
    m_Modifications:
    - target: {fileID: 12, guid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa, type: 3}
      propertyPath: m_Materials.Array.data[3]
      objectReference: {fileID: 2100000, guid: bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb, type: 2}
"""
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            path = root / "Example.prefab"
            path.write_text(text, encoding="utf-8")
            refs, instances = scan.scan_reference_file(path, root)
        self.assertEqual("Root/Hair", refs[0]["objectPath"])
        self.assertEqual("SkinnedMeshRenderer", refs[0]["rendererType"])
        self.assertEqual(0, refs[0]["slot"])
        self.assertEqual("prefab-material-override", refs[1]["kind"])
        self.assertEqual(3, refs[1]["slot"])
        self.assertEqual(1, len(instances))

    def test_saved_retired_flags_do_not_become_declared_features(self):
        text = """--- !u!21 &2100000
Material:
  m_Name: Author name
  m_Shader: {fileID: 4800000, guid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa, type: 3}
  m_SavedProperties:
    m_Floats:
    - _Metallic: 0
    - _UseRetiredHair: 1
    m_Colors: []
    m_TexEnvs: []
"""
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            path = root / "Example.mat"
            path.write_text(text)
            shaders = {"a" * 32: {"name": "lilToon", "properties": {"_Metallic": {"default": 0.5}, "_Smoothness": {"default": 0.4}}}}
            record = scan.material_record(path, root, shaders)
        self.assertEqual({"_Metallic": 0, "_Smoothness": 0.4}, record["effectiveDeclaredInputs"])
        self.assertEqual(["_UseRetiredHair"], record["undeclaredSavedProperties"])
        self.assertEqual(1, record["savedFloats"]["_UseRetiredHair"])

    def test_multi_slot_body_renderer_does_not_classify_every_material_as_skin(self):
        material = {"name": "Unknown", "path": "SomeHairFile.mat", "shader": "lilToon", "parent": None}
        references = [{"kind": "renderer-slot", "slotCount": 9, "objectPath": "Model/Body"}]
        result = scan.proposed_family(material, references)
        self.assertIsNone(result["family"])
        self.assertFalse(result["readyToApply"])

    def test_backup_is_exact_and_cannot_silently_replace_earlier_originals(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            output = root / "backup"
            output.mkdir()
            (root / "Mat.mat").write_bytes(b"original\r\n")
            (root / "Mat.mat.meta").write_bytes(b"guid: original\n")
            result = scan.backup_candidates(root, [{"path": "Mat.mat"}], output)
            with zipfile.ZipFile(result["path"]) as archive:
                self.assertEqual(b"original\r\n", archive.read("Mat.mat"))
            scan.backup_candidates(root, [{"path": "Mat.mat"}], output)
            (root / "Mat.mat").write_bytes(b"changed")
            with self.assertRaisesRegex(RuntimeError, "backup exists and differs"):
                scan.backup_candidates(root, [{"path": "Mat.mat"}], output)

    def test_implicit_pmx_profile_is_reported_as_legacy_not_invented_materials(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            path = root / "Body.pmx.meta"
            path.write_text("fileFormatVersion: 2\nguid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\nScriptedImporter:\n  materialSettings: []\n  externalObjects: {}\n")
            model = scan.read_model_remaps(path, root)
        self.assertTrue(model["implicitLegacyPmxProfile"])
        self.assertEqual(0, model["effectiveMaterialProfile"])
        self.assertTrue(model["requiresNativeEmbeddedAudit"])


if __name__ == "__main__":
    unittest.main()
