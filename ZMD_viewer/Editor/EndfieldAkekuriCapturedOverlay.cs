using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMD.Viewer.Editor
{
    public static class EndfieldAkekuriCapturedOverlay
    {
        const string CharacterId = "chr_0019_karin";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string FogPublisherName = "Akekuri Overlay Fog Publisher";
        const string Evidence = "Akekuri capture 2 (031607), white-eye94, iris95, hair PreDepth96/multiply97, before HairT99; PSb1 fog and VSb3 direction; Fog light6";
        static readonly Matrix4x4 NativeToImported = Matrix4x4.Scale(new Vector3(-1, 1, -1));

        public static void Configure(EndfieldViewerCharacter entry, string captureDirectory)
        {
            var actor = entry?.root;
            var camera = entry?.controls?.previewCamera;
            if (entry?.definition?.characterId != CharacterId || actor == null || camera == null
                || !actor.scene.IsValid() || actor.scene != camera.gameObject.scene || string.IsNullOrWhiteSpace(captureDirectory))
                throw new ArgumentException("Assign the saved Akekuri actor, its camera and capture 2 (031607).");

            string pool = Path.Combine(captureDirectory, "deduped", "f599c23e.buf");
            byte[] globals = EndfieldCapturedLightingInputs.ReadWindow(pool, 66048, 3328,
                "7ade50205a0ffc64a116be3c1d5dd665631acab8005c901fba72d79239694d93");
            byte[] lights = EndfieldCapturedLightingInputs.ReadWindow(pool, 21760, 33024,
                "7dfce674a379f50c2e8479aea10fa724ec42032c5fbc19425c0507cb3b4b218f");
            byte[] drawBytes = EndfieldCapturedLightingInputs.ReadWindow(pool, 129280, 64,
                "cffdfbd4cbdebbdf5e4ef91150b9ad06292f84eb3bd7802535714ed30e09514e");
            // Seven active source records; record six is the only Fog-kind entry.
            byte[] culling = EndfieldCapturedLightingInputs.ReadWindow(pool, 54784, 256,
                "5fb61da70953adf5fdb8897eb81c10ca4a0d59a89a736780efa294ab357f8fce");
            if (BitConverter.ToUInt32(culling, 0) != 7 || BitConverter.ToSingle(globals, 83 * 16 + 8) > 0)
                throw new InvalidDataException("Akekuri Overlay light count or volumetric-fog contract differs from capture 2.");
            for (int index = 0; index < 7; index++)
                if ((BitConverter.ToUInt32(lights, (6 + index * 8 + 3) * 16 + 12) == 4) != (index == 6))
                    throw new InvalidDataException("Akekuri's active Overlay Fog light is not the audited source record six.");
            var draw = new Matrix4x4();
            for (int index = 0; index < 16; index++) draw[index] = BitConverter.ToSingle(drawBytes, index * 4);
            Matrix4x4 sourceToPreview = actor.transform.localToWorldMatrix * NativeToImported * draw.inverse;

            var meshes = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var eyes = meshes.Single(mesh => mesh.name == "S_actor_karin_eyeshadow_01_lod0");
            var card = meshes.Single(mesh => mesh.name == "S_actor_karin_hairshadow_01_lod0");
            var hair = meshes.Single(mesh => mesh.name == "S_actor_karin_hair_01_lod0");
            var eyeSlots = eyes.sharedMaterials;
            var cardSlots = card.sharedMaterials;
            if (eyeSlots.Length != 2 || cardSlots.Length != 1 || eyes.sharedMesh == null || eyes.sharedMesh.subMeshCount != 1
                || card.sharedMesh == null || card.sharedMesh.subMeshCount != 1 || hair.sharedMaterials.Length != 2
                || hair.sharedMaterials[1]?.name != "M_actor_karin_hairt_01" || hair.sharedMaterials[1].renderQueue != 2985)
                throw new InvalidDataException("Akekuri requires the captured shared eye submesh, hair card, and ordinary HairT2985 route.");
            ValidateOverlay(eyeSlots[0], "M_eyewhiteshadow_common_01", "T_actor_common_eyeshadow_01_M");
            ValidateOverlay(eyeSlots[1], "M_eyeshadow_common_03", "T_actor_common_eyeshadow_02_M");
            ValidateOverlay(cardSlots[0], "M_hairshadow_common_03", null);

            var illumination = actor.GetComponent<EndfieldIlluminationPublisher>();
            if (illumination == null || !illumination.enabled || illumination.profile == null
                || illumination.profile.characterParams == null || illumination.profile.characterParams.Length != 17
                || illumination.profile.characterParams[12] != new Vector4(1, 1, 1, 0)
                || illumination.targetRenderers == null || !illumination.targetRenderers.Contains(eyes)
                || !illumination.targetRenderers.Contains(card))
                throw new InvalidDataException("Install Akekuri's captured CP profile on both Overlay helpers before configuring composition.");
            RequireRendererFeatures(camera);
            foreach (var material in hair.sharedMaterials)
            {
                EndfieldAkekuriHairState.Apply(material);
                EditorUtility.SetDirty(material);
            }
            var existingOverlay = camera.GetComponent<EndfieldCharacterOverlay>();
            if (existingOverlay != null && new SerializedObject(existingOverlay).FindProperty("lateHairRendererIndex").intValue >= 0)
                throw new InvalidDataException("Akekuri's captured sequence uses the normal Overlay route, not a late-Hair contract.");

            var helperRenderers = new Renderer[] { eyes, card };
            var child = actor.transform.Find(FogPublisherName);
            var fogPublisher = child == null ? null : child.GetComponent<EndfieldPunctualPublisher>();
            if (child != null && fogPublisher == null)
                throw new InvalidDataException("The reserved Akekuri Overlay Fog object is occupied by unrelated content.");
            foreach (var publisher in actor.GetComponentsInChildren<EndfieldPunctualPublisher>(true))
                if (publisher != fogPublisher && publisher.enabled && publisher.targetRenderers != null
                    && publisher.targetRenderers.Any(helperRenderers.Contains))
                    throw new InvalidDataException("Exclude Akekuri Overlay helpers from another punctual publisher to avoid competing Fog bindings.");
            var fogLight = EndfieldCapturedLightingInputs.ReadLight(lights, 6, 4, "Akekuri2:OverlayFog:nativeBufferIndex=");

            // Same-queue sorting preserves renderer slot order. The two eye
            // materials share one SMR; hair2910 then precedes ordinary HairT2985.
            for (int index = 0; index < 3; index++)
            {
                var material = index < 2 ? eyeSlots[index] : cardSlots[0];
                ConfigureMaterial(material);
                EditorUtility.SetDirty(material);
            }

            if (fogPublisher == null)
            {
                var owner = new GameObject(FogPublisherName);
                owner.transform.SetParent(actor.transform, false);
                fogPublisher = owner.AddComponent<EndfieldPunctualPublisher>();
            }
            fogPublisher.lights = new[] { fogLight };
            fogPublisher.targetRenderers = helperRenderers;
            fogPublisher.sourceToWorld = sourceToPreview;
            fogPublisher.orderMode = EndfieldPunctualPublisher.OrderMode.CapturedSequenceAdapter;
            fogPublisher.sourceEvidence = Evidence + "; seven active captured source records, only source record6 has Fog NPR kind4.";
            fogPublisher.orderEvidence = "One captured Fog entry for the two Overlay helper renderers only; no other light or inferred source priority is published.";
            fogPublisher.enabled = true;
            fogPublisher.Apply(camera);
            if (actor.activeInHierarchy && fogPublisher.LastPublishedCount != 1)
                throw new InvalidDataException("Akekuri Overlay Fog publication failed: " + fogPublisher.LastPublicationStatus);

            var receiver = camera.GetComponent<EndfieldCharacterReceiver>() ?? camera.gameObject.AddComponent<EndfieldCharacterReceiver>();
            receiver.subject = actor.transform;
            receiver.generateReceivers = true;
            receiver.enabled = true;
            var overlay = existingOverlay ?? camera.gameObject.AddComponent<EndfieldCharacterOverlay>();
            overlay.subject = actor.transform;
            overlay.sourceDirectionalLightX = BitConverter.ToSingle(lights, 0);
            overlay.opaqueOcclusionTolerance = .0001f;
            overlay.SetFogContract(globals, sourceToPreview, Evidence);
            overlay.SetEarlyPreDepthContract(true, Evidence
                + "; source draw93-100 share DSV c5057d7e without a clear/rebind: hair PreDepth96 remains visible to ordinary HairT99/outline100.");
            overlay.visualEnabled = true;
            overlay.enabled = true;
            camera.allowMSAA = false;
            camera.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
            foreach (var helper in new[] { eyes, card })
            {
                helper.shadowCastingMode = ShadowCastingMode.Off;
                helper.receiveShadows = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(helper);
            }
            illumination.Apply(camera);
            EditorUtility.SetDirty(receiver);
            EditorUtility.SetDirty(overlay);
            EditorUtility.SetDirty(fogPublisher);
            PrefabUtility.RecordPrefabInstancePropertyModifications(camera);
            Debug.Log("ZMD_AKEKURI_OVERLAY_CONFIGURED white-eye94/iris95/hair96-97 before HairT; helper-only captured Fog6 is published.");
        }

        internal static void ConfigureMaterial(Material material)
        {
            bool iris = material.name == "M_eyeshadow_common_03";
            bool hairCard = material.name == "M_hairshadow_common_03";
            if (!iris && !hairCard && material.name != "M_eyewhiteshadow_common_01")
                throw new InvalidDataException("Unexpected Akekuri Overlay material " + material.name);
            if (hairCard) material.SetTexture("_BaseMap", Texture2D.whiteTexture);
            material.SetFloat("_OverlayStencilRef", iris ? 20 : 4);
            material.SetFloat("_ShadowAngleRange", iris ? .0001f : 0);
            material.SetFloat("_EnablePreDepthPass", hairCard ? 1 : 0);
            material.SetFloat("_OverlayDisableDrawUnderHair", hairCard ? 0 : 1);
            material.SetFloat("_UseGrayAsAlpha", hairCard ? 0 : 1);
            material.SetFloat("_EnableSceneDepthClip", 0);
            material.SetFloat("_EnableVFXColorAdjustment", 0);
            material.renderQueue = hairCard ? 2910 : -1;
            EndfieldYvonneSceneSetup.ConfigureNativeOverlayMaterial(material);
        }

        static void ValidateOverlay(Material material, string name, string texture)
        {
            if (material == null || material.name != name || material.shader == null || material.shader.name != CharacterShader
                || material.GetFloat("_MaterialType") != 5 || material.FindPass("EndfieldOverlay") < 0
                || material.FindPass("EndfieldOverlayPreDepth") < 0
                || texture != null && material.GetTexture("_BaseMap")?.name != texture)
                throw new InvalidDataException("Akekuri Overlay does not match its source material/mask: " + name);
            if (texture == null && material.GetTexture("_BaseMap") != null && material.GetTexture("_BaseMap") != Texture2D.whiteTexture)
                throw new InvalidDataException("Akekuri's hair Overlay must retain its original default-white source input.");
        }

        static void RequireRendererFeatures(Camera camera)
        {
            var pipeline = UniversalRenderPipeline.asset;
            var current = camera.GetUniversalAdditionalCameraData().scriptableRenderer;
            ScriptableRendererData renderer = null;
            if (pipeline != null)
                for (int index = 0; index < pipeline.rendererDataList.Length; index++)
                    if (pipeline.rendererDataList[index] != null && ReferenceEquals(pipeline.GetRenderer(index), current))
                    { renderer = pipeline.rendererDataList[index]; break; }
            if (renderer == null || !renderer.rendererFeatures.OfType<EndfieldCharacterReceiverRendererFeature>().Any(feature => feature.isActive)
                || !renderer.rendererFeatures.OfType<EndfieldCharacterOverlayRendererFeature>().Any(feature => feature.isActive))
                throw new InvalidDataException("Akekuri's existing camera renderer requires active Receiver and Overlay features.");
        }
    }
}
