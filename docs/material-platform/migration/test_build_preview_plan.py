import copy
from pathlib import Path
import tempfile
import unittest

from build_preview_plan import ContainerStamps, active_silk, active_sss, build_plan, model_owner_evidence, sha256


SHADER_GUID = "f" * 32


def material(guid, name="unnamed", family=None, texture="", **inputs):
    return dict(guid=guid, name=name, path="Assets/" + name + ".mat", fileID=2100000,
                sha256="a" * 64, metaSha256="b" * 64, sourceSha256="c" * 64,
                shader="Hidden/lilToonOutline", shaderReference=dict(guid=SHADER_GUID),
                effectiveDeclaredInputs=inputs, savedFloats={}, savedTextures={
                    "_MainTex": dict(m_Texture=dict(guid=texture, fileID=2800000 if texture else 0), resolvedPath="")},
                mapping=dict(family=family))


def slot(material, role, container="Assets/a.prefab", slot_index=0):
    return dict(container=container, rendererPath="root[0]/" + role + "[0]", rendererGlobalId="native-" + role,
                rendererType="UnityEngine.SkinnedMeshRenderer", componentIndex=0, slot=slot_index,
                correspondingPrefab="", material=dict(guid=material["guid"], localId=2100000))


def plan(materials, slots, include=None, **options):
    native = dict(rendererSlots=slots, packages=[], materials=[dict(legacy=True,
                  asset=dict(guid=m["guid"]), shader=dict(guid=SHADER_GUID, path="Packages/jp.lilxyzw.liltoon/Shader/lts_o.shader")) for m in materials])
    return build_plan(dict(materials=materials), native, dict(materials=[]), project_root="D:/private",
                      batch_id="test", inventory_path="inventory.json", inventory_sha="a", native_path="native-v2.json", native_sha="b",
                      include_guids=include, stamp_container=lambda _: dict(containerGuid="e" * 32, containerSha256="d" * 64, containerMetaSha256="e" * 64), **options)


class PreviewPlanBoundaries(unittest.TestCase):
    def test_owner_policy_is_explicit_and_requires_native_resolution(self):
        m = material("1" * 32)
        ordinary = plan([m], [])
        self.assertFalse(ordinary["resolveReferenceOwners"])
        self.assertFalse(ordinary["retainMixedModelAnchors"])
        with self.assertRaises(ValueError):
            plan([m], [], retain_mixed_model_anchors=True)
        native = plan([m], [], resolve_reference_owners=True, retain_mixed_model_anchors=True)
        self.assertTrue(native["resolveReferenceOwners"])
        self.assertTrue(native["retainMixedModelAnchors"])
        self.assertFalse(native["createModelWrappers"])
        with self.assertRaises(ValueError):
            plan([m], [], create_model_wrappers=True)
        with self.assertRaises(ValueError):
            plan([m], [], resolve_reference_owners=True, create_model_wrappers=True)
        wrappers = plan([m], [], resolve_reference_owners=True, retain_mixed_model_anchors=True, create_model_wrappers=True)
        self.assertTrue(wrappers["createModelWrappers"])

    def test_shared_head_preserves_skin_guid_and_reuses_one_eye_fork(self):
        m = material("e5eebdfd8bd023d41b37d771d4580311", "head", "Skin_URP")
        result = plan([m], [slot(m, "Body"), slot(m, "瞳孔"), slot(m, "睫毛上")])
        row = result["rows"][0]
        self.assertEqual(row["targetFamily"], "Skin")
        self.assertTrue(row["requiresSlotFork"])
        self.assertEqual(result["slotActions"][0]["kind"], "retain-anchor")
        self.assertEqual(result["slotActions"][0]["targetAssetPath"], m["path"])
        eye = result["slotActions"][1:]
        self.assertEqual({a["targetFamily"] for a in eye}, {"Eye"})
        self.assertEqual(len({a["targetAssetPath"] for a in eye}), 1)
        self.assertTrue(all(a["targetSourceGuid"] == m["guid"] and not a["reviewed"] for a in eye))
        self.assertFalse(row["reviewed"])
        self.assertFalse(row["acceptFamilyModelChanges"])
        self.assertEqual(row["acceptedDifferences"], [])
        self.assertEqual(row["modelDecisions"], [])
        self.assertTrue(row["sourceShaderPath"].startswith("Packages/"))

    def test_uv7_ear_fork_is_explicitly_provisional_and_model_owner_is_not_mutated(self):
        m = material("0e322be4963a4a642a0a5fa5d5696af9", "UV7")
        result = plan([m], [slot(m, "围裙"), slot(m, "耳朵", "Assets/model.fbx")])
        self.assertEqual(result["rows"][0]["targetFamily"], "Cloth")
        self.assertTrue(result["rows"][0]["provisional"])
        action = result["slotActions"][1]
        self.assertEqual(action["kind"], "model-remap-review")
        self.assertEqual(action["targetFamily"], "Skin")
        self.assertIn("PROVISIONAL", action["rationale"][0])
        self.assertTrue(action["ownerReviewRequired"])

    def test_shared_prototype_has_four_families_and_sss_skin_anchor(self):
        m = material("cd56cdb86442ba84db81bd0785ca7a67", "generic", _UseSSS=1, _SSSStrength=.8)
        result = plan([m], [slot(m, r) for r in ("Body2", "瞳孔", "侧发", "发绳上", "裙子")])
        self.assertEqual(result["rows"][0]["targetFamily"], "Skin")
        self.assertEqual({a["targetFamily"] for a in result["slotActions"]}, {"Skin", "Eye", "Hair", "Cloth"})

    def test_exact_sofa_and_hair_tie_evidence_correct_old_name_guesses(self):
        sofa = material("d1367458569845849bc90c66acd12054", "01-沙发", "Hair_URP")
        tie = material("b86a160b5aa632942a884c4a02b389b6", "Hairtie", "Hair_URP")
        result = plan([sofa, tie], [slot(sofa, "沙发 mesh"), slot(tie, "发圈")])
        self.assertEqual([r["targetFamily"] for r in result["rows"]], ["Environment", "Cloth"])

    def test_dedicated_lashes_convert_original_guid_instead_of_forking_all_uses(self):
        m = material("1" * 32, "lash", "Skin_URP")
        result = plan([m], [slot(m, "睫毛")])
        self.assertEqual(result["rows"][0]["targetFamily"], "Eye")
        self.assertFalse(result["rows"][0]["requiresSlotFork"])
        self.assertEqual(result["slotActions"], [])

    def test_filename_and_retired_flags_do_not_establish_anatomy(self):
        m = material("1" * 32, "Hair_Skin_Eye")
        m["savedFloats"] = {"_UseHair": 1, "_UseSkinSSS": 1, "_UseSilk": 1}
        result = plan([m], [slot(m, "Generic Mesh")])
        row = result["rows"][0]
        self.assertEqual(row["targetFamily"], "Cloth")
        self.assertTrue(row["provisional"])
        self.assertIn("PROVISIONAL CLOTH FALLBACK", " ".join(row["rationale"]))
        self.assertFalse(active_sss(m))
        self.assertFalse(active_silk(m))

    def test_silk_requires_current_master_and_strengths(self):
        m = material("1" * 32, _UseSilk=1, _SilkStrength=.5, _SpecularStrength=1, _UseReflection=0)
        self.assertFalse(active_silk(m))
        m["effectiveDeclaredInputs"]["_UseReflection"] = 1
        self.assertTrue(active_silk(m))

    def test_texture_peer_is_guid_based_and_remains_provisional_in_small_batch(self):
        used = material("1" * 32, "Used", "Hair_URP", "4" * 32)
        unused = material("2" * 32, "Generic", None, "4" * 32)
        result = plan([used, unused], [slot(used, "前发")], include=[unused["guid"]])
        self.assertEqual(len(result["rows"]), 1)
        self.assertEqual(result["rows"][0]["targetFamily"], "Hair")
        self.assertTrue(result["rows"][0]["provisional"])
        self.assertIn(used["guid"], result["rows"][0]["rationale"][0])
        self.assertEqual(result["slotActions"], [])

    def test_ambiguous_texture_peer_falls_back_instead_of_choosing_first(self):
        a = material("1" * 32, "A", "Skin_URP", "4" * 32)
        b = material("2" * 32, "B", "Hair_URP", "4" * 32)
        c = material("3" * 32, "C", None, "4" * 32)
        result = plan([a, b, c], [slot(a, "Body"), slot(b, "前发")])
        self.assertEqual(result["rows"][-1]["targetFamily"], "Cloth")
        self.assertIn("PROVISIONAL CLOTH FALLBACK", result["rows"][-1]["rationale"][0])

    def test_imported_or_unknown_material_ids_are_rejected(self):
        m = material("1" * 32)
        with self.assertRaises(ValueError):
            plan([m], [], include=["9" * 32])
        imported = copy.deepcopy(m)
        imported["fileID"] = 2100001
        with self.assertRaises(ValueError):
            plan([imported], [])
        external_package = copy.deepcopy(m)
        external_package["path"] = "Packages/HoURP/Runtime/Materials/Lit.mat"
        with self.assertRaises(ValueError):
            plan([external_package], [])

    def test_container_hashes_are_original_bytes_and_package_resolution_is_explicit(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            source = root / "Assets/a.prefab"
            source.parent.mkdir()
            source.write_bytes(b"original\r\nbytes\x00")
            meta = Path(str(source) + ".meta")
            meta.write_text("guid: " + "3" * 32 + "\n", encoding="utf8")
            stamp = ContainerStamps(root, dict(packages=[]))
            result = stamp("Assets/a.prefab")
            self.assertEqual(result["containerSha256"], sha256(source))
            self.assertEqual(result["containerMetaSha256"], sha256(meta))
            self.assertEqual(result["containerGuid"], "3" * 32)
            with self.assertRaises(ValueError):
                stamp.resolve("Assets/../outside")

    def test_model_snapshot_keeps_all_source_keys_and_mixed_family_intents(self):
        m = material("1" * 32)
        actions = [dict(kind="model-remap-review", containerPath="Assets/a.fbx", expectedMaterialGuid=m["guid"],
                        expectedMaterialLocalId=2100000, targetFamily=family) for family in ("Skin", "Eye")]
        native = dict(importerRemaps=[dict(model="Assets/a.fbx", sourceType="UnityEngine.Material", sourceName=name,
                      target=dict(guid=m["guid"], localId=2100000)) for name in ("M_1", "M_2")])
        report = model_owner_evidence(native, actions)
        self.assertEqual(len(report), 1)
        self.assertEqual([k["sourceName"] for k in report[0]["sourceKeys"]], ["M_1", "M_2"])
        self.assertTrue(report[0]["ambiguousPerSlotSourceKey"])
        self.assertTrue(report[0]["mixedRendererFamilies"])
        self.assertEqual(report[0]["expandedIntentCount"], 2)
        self.assertEqual(report[0]["modelDefaultPolicy"], "UndecidedByGenerator")

    def test_unique_model_key_does_not_make_mixed_roles_globally_remappable(self):
        actions = [dict(kind="model-remap-review", containerPath="Assets/a.fbx", expectedMaterialGuid="1" * 32,
                        expectedMaterialLocalId=2100000, targetFamily=family) for family in ("Skin", "Eye")]
        native = dict(importerRemaps=[dict(model="Assets/a.fbx", sourceType="UnityEngine.Material", sourceName="Head",
                      target=dict(guid="1" * 32, localId=2100000))])
        result = model_owner_evidence(native, actions)[0]
        self.assertFalse(result["ambiguousPerSlotSourceKey"])
        self.assertTrue(result["wrapperMayBeRequired"])
        self.assertTrue(result["requiresNativeOwnerResolution"])


if __name__ == "__main__":
    unittest.main()
