using System;
using System.IO;
using System.Linq;
using HoShader.ZMD.Viewer;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMD.Viewer.Editor
{
    public static class EndfieldLifengCapturedOverlay
    {
        const string CharacterId = "chr_0015_lifeng";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string RendererPath = "Assets/EndfieldPreview/Viewer/LifengRenderer.asset";
        const string HairLayer = "Endfield Lifeng Late Hair";
        const string Evidence = "Lifeng capture 2 (030421), eye Overlay draws 85-86, HairT forward and outline 88-89, "
            + "hair Overlay predepth and multiply 90-91, then floor receiver 92.";
        const int HairTSlot = 1;

        public static void Configure(EndfieldViewerCharacter entry, string captureDirectory)
        {
            var actor = entry?.root;
            var camera = entry?.controls?.previewCamera;
            if (entry?.definition?.characterId != CharacterId || actor == null || camera == null
                || !actor.scene.IsValid() || actor.scene != camera.gameObject.scene || string.IsNullOrWhiteSpace(captureDirectory))
                throw new ArgumentException("Assign the saved Lifeng actor, its camera and capture 2.");
            var lighting = actor.GetComponent<EndfieldPunctualPublisher>();
            if (lighting == null || lighting.lights == null || lighting.lights.Length != 11)
                throw new InvalidDataException("Lifeng capture 2 lighting must be installed before the Overlay.");

            string pool = Path.Combine(captureDirectory, "deduped", "5f4995ff.buf");
            byte[] globals = EndfieldCapturedLightingInputs.ReadWindow(pool, 66048, 3328,
                "4b4151682b61a2a97f41931f1858e10b4422e3f1ec64ee7a16a9ab7d193e6e04");
            byte[] direction = EndfieldCapturedLightingInputs.ReadWindow(pool, 21760, 33024,
                "6669dd0b4ff1013aa36ca0df5dbbb43363781cccd8e98f36764102051f514599");
            if (BitConverter.ToSingle(globals, 83 * 16 + 8) > 0)
                throw new InvalidDataException("The capture requires an integrated scattering texture.");

            var meshes = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var eyes = meshes.Single(mesh => mesh.name == "S_actor_lifeng_eyeshadow_01_lod0");
            var hair = meshes.Single(mesh => mesh.name == "S_actor_lifeng_hair_01_lod0");
            var card = meshes.Single(mesh => mesh.name == "S_actor_lifeng_hairshadow_01_lod0");
            var eyeSlots = eyes.sharedMaterials;
            var hairSlots = hair.sharedMaterials;
            var cardSlots = card.sharedMaterials;
            if (eyeSlots.Length != 2 || hairSlots.Length != 2 || cardSlots.Length != 1
                || hairSlots[0] == null || hairSlots[0].name != "M_actor_lifeng_hair_01")
                throw new InvalidDataException("Lifeng Overlay requires the captured eye, Hair/HairT and shadow card slot order.");
            ValidateOverlay(eyeSlots[0], "M_eyewhiteshadow_common_01", "T_actor_common_eyeshadow_01_M");
            ValidateOverlay(eyeSlots[1], "M_eyeshadow_common_05", "T_actor_common_eyeshadow_01_M");
            ValidateOverlay(cardSlots[0], "M_hairshadow_common_05", "T_actor_common_hairshadow_02_M");
            var hairT = hairSlots[HairTSlot];
            if (hairT == null || hairT.name != "M_actor_lifeng_hairt_01" || hairT.shader == null
                || hairT.shader.name != CharacterShader || hairT.GetFloat("_MaterialType") != 3
                || hairT.GetFloat("_Surface") != 1 || hairT.FindPass("EndfieldLateHairOutline") < 0
                || hairT.FindPass("ForwardLit") < 0)
                throw new InvalidDataException("Lifeng HairT requires the captured transparent Character passes.");

            var receiver = camera.GetComponent<EndfieldCharacterReceiver>() ?? camera.gameObject.AddComponent<EndfieldCharacterReceiver>();
            receiver.subject = actor.transform;
            receiver.roleIndex = 0;
            receiver.generateReceivers = true;
            receiver.enabled = true;
            var overlay = camera.GetComponent<EndfieldCharacterOverlay>() ?? camera.gameObject.AddComponent<EndfieldCharacterOverlay>();
            overlay.subject = actor.transform;
            overlay.sourceDirectionalLightX = BitConverter.ToSingle(direction, 0);
            overlay.opaqueOcclusionTolerance = .0001f;
            overlay.SetFogContract(globals, lighting.sourceToWorld, Evidence);
            overlay.visualEnabled = true;
            overlay.enabled = true;
            camera.allowMSAA = false;
            EndfieldLaevatainSceneSetup.ConfigureLateHairRenderer(camera, hair, HairTSlot, overlay, RendererPath, HairLayer, Evidence);

            ConfigureOverlayMaterial(eyeSlots[0], eyeSlots[0].name);
            ConfigureOverlayMaterial(eyeSlots[1], eyeSlots[1].name);
            ConfigureOverlayMaterial(cardSlots[0], cardSlots[0].name);
            ConfigureHairTMaterial(hairT);
            EditorUtility.SetDirty(hairT);
            foreach (var helper in new[] { eyes, card })
            {
                helper.shadowCastingMode = ShadowCastingMode.Off;
                helper.receiveShadows = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(helper);
            }

            EditorUtility.SetDirty(receiver);
        }

        static void ValidateOverlay(Material material, string name, string texture)
        {
            if (material == null || material.name != name || material.shader == null || material.shader.name != CharacterShader
                || material.GetFloat("_MaterialType") != 5 || material.GetTexture("_BaseMap")?.name != texture
                || material.FindPass("EndfieldOverlay") < 0 || material.FindPass("EndfieldOverlayPreDepth") < 0)
                throw new InvalidDataException("Lifeng Overlay slot does not match " + name + " with " + texture + ".");
        }

        internal static void ConfigureHairTMaterial(Material material)
        {
            material.renderQueue = 2985;
            material.SetFloat("_ZWrite", 1);
            material.SetFloat("_ZTest", (float)CompareFunction.Less);
            // Lifeng draw 89 uses the same alpha program as Laevatain draw 85.
            material.SetFloat("_LateHairOutlineNativeAlpha", 1);
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.SetShaderPassEnabled("DepthOnly", false);
            material.SetShaderPassEnabled("DepthNormalsOnly", false);
        }

        [MenuItem("HoShader/Endfield Viewer/Repair Lifeng HairT outline alpha")]
        public static void RepairHairTOutlineAlpha()
        {
            const string path = "Assets/EndfieldLocal/Lifeng/Materials/M_actor_lifeng_hairt_01.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null || material.shader == null || material.shader.name != CharacterShader
                || material.GetFloat("_MaterialType") != 3 || material.GetFloat("_Surface") != 1)
                throw new InvalidDataException("Lifeng's saved transparent hair material is unavailable.");
            material.SetFloat("_LateHairOutlineNativeAlpha", 1);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            Debug.Log("ZMD_LIFENG_HAIRT_OUTLINE_ALPHA " + path);
        }

        internal static void ConfigureOverlayMaterial(Material material, string sourceName)
        {
            bool iris = sourceName == "M_eyeshadow_common_05";
            bool hairCard = sourceName == "M_hairshadow_common_05";
            if (!iris && !hairCard && sourceName != "M_eyewhiteshadow_common_01")
                throw new InvalidDataException("Unexpected Lifeng Overlay material " + sourceName + ".");
            material.SetFloat("_OverlayStencilRef", iris ? 20 : 4);
            material.SetFloat("_ShadowAngleRange", iris ? .0001f : 0);
            material.SetFloat("_EnablePreDepthPass", hairCard ? 1 : 0);
            material.SetFloat("_OverlayDisableDrawUnderHair", 1);
            material.SetFloat("_UseGrayAsAlpha", 1);
            material.SetFloat("_EnableSceneDepthClip", 0);
            material.renderQueue = hairCard ? 2990 : -1;
            EndfieldYvonneSceneSetup.ConfigureNativeOverlayMaterial(material);
            EditorUtility.SetDirty(material);
        }
    }
}
