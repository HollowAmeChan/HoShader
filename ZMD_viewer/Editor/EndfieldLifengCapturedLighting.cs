using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Editor
{
    public static class EndfieldLifengCapturedLighting
    {
        const string CharacterId = "chr_0015_lifeng";
        const string CaptureEvidence = "Lifeng capture 2 (030421), Hair72 ForwardLit and character shadow resolve61";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string ProfilePath = "Assets/EndfieldLocal/Lifeng/CapturedIllumination.asset";
        const string CubemapPath = "Assets/EndfieldLocal/CharInfoCubemap/T_hdri_reflection_char_01.asset";
        const string Pelvis = "Root/Bip001/Bip001_Pelvis";
        const string Spine1 = Pelvis + "/Bip001_Spine/Bip001_Spine1";
        const string Spine2 = Spine1 + "/Bip001_Spine2";
        const string Head = Spine2 + "/Bip001_Neck/Bip001_Head/Head_Local";
        const string Ball = Spine2 + "/Bip001_R_Clavicle/Bip001_R_UpperArm/Bip001_R_Forearm/Bip001_R_Hand/Bip001_R_Finger0/ballA_jnt";
        const int RimLightIndex = 8;
        const int RimShadowIndex = 944;
        const int RimVisibilitySlice = 0;

        static readonly Matrix4x4 NativeToImported = Matrix4x4.Scale(new Vector3(-1, 1, -1));
        static readonly int[] PunctualKinds = { 0, 2, 2, 0, 3, 1, 0, 3, 3, 4, 4 };
        static readonly (string part, string bone, int slots)[] SourceFrames =
        {
            ("body_01", Spine1, 1),
            ("cloth_01", Pelvis, 1),
            ("cloth_02", Pelvis, 1),
            ("cloth_03", Ball, 1),
            ("eyebrow_01", Head, 1),
            ("eyeshadow_01", Head, 2),
            ("face_01", Head, 1),
            ("hair_01", Head, 2),
            ("hairshadow_01", Head, 1),
            ("iris_01", Head, 1),
            ("vfxpart_01", null, 1),
        };

        public static void Configure(EndfieldViewerCharacter entry, string captureDirectory,
            bool enableCapturedShadows = false)
        {
            var actor = entry?.root;
            var camera = entry?.controls?.previewCamera;
            if (entry?.definition?.characterId != CharacterId || actor == null || camera == null
                || string.IsNullOrWhiteSpace(captureDirectory) || !actor.scene.IsValid()
                || actor.scene != camera.gameObject.scene)
                throw new ArgumentException("Assign the saved Lifeng actor, its camera, and the capture 2 directory.");

            string pool = Path.Combine(captureDirectory, "deduped", "5f4995ff.buf");
            byte[] globals = EndfieldCapturedLightingInputs.ReadWindow(pool, 66048, 3328, "4b4151682b61a2a97f41931f1858e10b4422e3f1ec64ee7a16a9ab7d193e6e04");
            byte[] lights = EndfieldCapturedLightingInputs.ReadWindow(pool, 21760, 33024, "6669dd0b4ff1013aa36ca0df5dbbb43363781cccd8e98f36764102051f514599");
            byte[] shadow = EndfieldCapturedLightingInputs.ReadWindow(pool, 146688, 6400, "30e0b6c637c2b36048fcacc5ec102df010264dabfd11a7ebc51637be6510cd05");
            byte[] rimShadow = enableCapturedShadows
                ? EndfieldCapturedLightingInputs.ReadWindow(Path.Combine(captureDirectory, "deduped", "e0ac791b.buf"),
                    checked((int)EndfieldCapturedLightingInputs.Word(shadow, 65, 0) + RimShadowIndex * 96), 96,
                    "c91238b761b1482260de9466e166c8ea30ba2f82c2d1fb5dea5cbd16476d5f0d")
                : null;
            byte[] drawTransform = EndfieldCapturedLightingInputs.ReadWindow(pool, 143872, 64, "069a85ac3e7674d4f09871356a2b4bf4a38281f94471b593954c54ba50feb780");
            var entries = PunctualKinds.Select((kind, index) => EndfieldCapturedLightingInputs.ReadLight(
                lights, index, kind, "Lifeng2:nativeBufferIndex=", index == RimLightIndex ? RimShadowIndex : -1,
                RimVisibilitySlice)).ToArray();
            var draw = new Matrix4x4();
            for (int i = 0; i < 16; i++) draw[i] = BitConverter.ToSingle(drawTransform, i * 4);
            Matrix4x4 sourceToPreview = actor.transform.localToWorldMatrix * NativeToImported * draw.inverse;

            var meshes = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (meshes.Length != SourceFrames.Length)
                throw new InvalidDataException("Expected the eleven audited Lifeng renderers.");
            var byName = meshes.ToDictionary(mesh => mesh.name, StringComparer.Ordinal);
            var frames = SourceFrames.Select(binding =>
            {
                if (!byName.TryGetValue("S_actor_lifeng_" + binding.part + "_lod0", out var mesh)
                    || mesh.sharedMaterials.Length != binding.slots)
                    throw new InvalidDataException("Lifeng renderer or material slots differ from source: " + binding.part);
                var bone = binding.bone == null ? null : actor.transform.Find(binding.bone)
                    ?? throw new InvalidDataException("Missing Lifeng source reference bone " + binding.bone);
                return (binding.part, mesh, bone);
            }).ToArray();
            var materials = meshes.SelectMany(mesh => mesh.sharedMaterials)
                .Where(material => material != null && material.shader != null && material.shader.name == CharacterShader
                    && material.HasProperty("_NativeIllumination") && material.GetFloat("_MaterialType") < 4.5f
                    && !material.name.StartsWith("M_fx_", StringComparison.Ordinal)).Distinct().ToArray();
            if (materials.Length != 8)
                throw new InvalidDataException("All eight Lifeng surface materials, including HairT, must use the Character shader.");

            var cloth01 = byName["S_actor_lifeng_cloth_01_lod0"].sharedMaterial;
            var cloth02 = byName["S_actor_lifeng_cloth_02_lod0"].sharedMaterial;
            var cloth03 = byName["S_actor_lifeng_cloth_03_lod0"];
            var brow = byName["S_actor_lifeng_eyebrow_01_lod0"];
            var cutoutMaterials = new[] { cloth01, cloth02 };
            var excludedCasterMaterials = materials.Where(material => material.name == "M_actor_lifeng_hairt_01"
                || material.name == "M_actor_lifeng_iris_01").ToArray();
            if (enableCapturedShadows && (excludedCasterMaterials.Length != 2 || !materials.Contains(cloth01)
                || !materials.Contains(cloth02) || cloth01.name != "M_actor_lifeng_cloth_01"
                || cloth02.name != "M_actor_lifeng_cloth_02" || cloth03.sharedMaterial != cloth02
                || cutoutMaterials.Any(material => !material.HasProperty("_AtlasCasterCutout")
                    || material.GetTexture("_BaseMap") == null || material.GetFloat("_AlphaClip") != 0
                    || material.GetFloat("_Cutoff") != .5f || material.GetColor("_BaseColor").a != 1)))
                throw new InvalidDataException("Lifeng capture 2 requires its original caster slots and fixed cloth opacity/cutoff.");

            var cubemap = AssetDatabase.LoadAssetAtPath<Cubemap>(CubemapPath);
            if (cubemap == null || cubemap.width != 128 || cubemap.mipmapCount != 8 || cubemap.format != TextureFormat.BC6H)
                throw new InvalidDataException("The original CharInfo reflection cubemap must be installed: " + CubemapPath);
            var profile = EndfieldCapturedLightingInputs.CreateProfile(globals, lights, shadow, sourceToPreview, cubemap,
                "Lifeng captured illumination 2", CaptureEvidence,
                "Lifeng capture 2 Cloth01 draw69 PS t20 hash 2e9b2b86, shared CharInfo BC6H reflection cubemap.");
            profile.sceneInputEvidence = CaptureEvidence + "; PS b1 Globals, PS b3 LightData and resolve61 PS b3 ShadowData.";
            var existing = AssetDatabase.LoadAssetAtPath<EndfieldIlluminationProfile>(ProfilePath);
            if (existing == null) AssetDatabase.CreateAsset(profile, ProfilePath);
            else
            {
                EditorUtility.CopySerialized(profile, existing);
                UnityEngine.Object.DestroyImmediate(profile);
                profile = existing;
            }
            EditorUtility.SetDirty(profile);

            foreach (var (part, mesh, bone) in frames)
            {
                if (bone == null) continue;
                var skin = GetOrAdd<EndfieldSkinReferenceFrame>(mesh.gameObject);
                skin.referenceFrame = bone;
                skin.nativeToReference = NativeToImported;
                skin.sourceEvidence = "Lifeng uimodel PathID 1352880689557939516, original renderer rootBone PPtr in the audited imported bone basis.";
                skin.evidenceKind = EndfieldSkinReferenceFrame.FrameEvidence.SourceIdentified;
                skin.targetRenderers = new Renderer[] { mesh };
                skin.enabled = true;
                skin.Apply();
                EditorUtility.SetDirty(skin);
                if (part != "hair_01") continue;
                var hair = GetOrAdd<EndfieldHairReferenceFrame>(mesh.gameObject);
                hair.referenceFrame = bone;
                hair.nativeToReference = NativeToImported;
                hair.sourceEvidence = "Lifeng Hair SMR PathID -7228649829831465668 points to Head_Local PathID 7192554779334616380.";
                hair.targetRenderers = skin.targetRenderers;
                hair.enabled = true;
                hair.Apply();
                EditorUtility.SetDirty(hair);
            }

            var illumination = GetOrAdd<EndfieldIlluminationPublisher>(actor);
            illumination.profile = profile;
            illumination.targetRenderers = meshes;
            illumination.verifiedPaletteOrigin = frames.Single(frame => frame.part == "face_01").bone;
            illumination.verifiedPaletteOriginLocalOffset = Vector3.zero;
            illumination.paletteOriginEvidence = "Lifeng Face SMR PathID -4198927422329379524 points to Head_Local PathID 7192554779334616380.";
            illumination.permitGeometricProbeAdapter = false;
            illumination.enabled = true;
            illumination.Apply(camera);
            EditorUtility.SetDirty(illumination);

            var punctual = GetOrAdd<EndfieldPunctualPublisher>(actor);
            punctual.lights = entries;
            punctual.targetRenderers = meshes;
            punctual.sourceToWorld = sourceToPreview;
            punctual.orderMode = EndfieldPunctualPublisher.OrderMode.CapturedSequenceAdapter;
            punctual.verifiedPriorityDistanceSort = false;
            punctual.disableRimShadowOcclusionForPreview = !enableCapturedShadows;
            punctual.sourceEvidence = CaptureEvidence + "; all eleven records in the captured XY and depth-bin union."
                + (enableCapturedShadows ? " Rim index 8 uses native shadow record 944."
                    : " Rim index 8 keeps shadow record 944 metadata with explicit white visibility.");
            punctual.orderEvidence = CaptureEvidence + "; ascending captured indices, original positions and forward vectors.";
            punctual.enabled = true;
            punctual.Apply(camera);
            if (actor.activeInHierarchy && punctual.LastPublishedCount != entries.Length)
                throw new InvalidDataException(punctual.LastPublicationStatus);
            EditorUtility.SetDirty(punctual);

            if (enableCapturedShadows)
            {
                var receiver = GetOrAdd<EndfieldCharacterReceiver>(camera.gameObject);
                receiver.subject = actor.transform;
                receiver.roleIndex = 0;
                receiver.generateReceivers = true;
                receiver.enabled = true;
                EditorUtility.SetDirty(receiver);

                var occlusion = GetOrAdd<EndfieldCharacterShadow>(camera.gameObject);
                occlusion.SetCapturedRoleContract(shadow, sourceToPreview,
                    CaptureEvidence + "; resolve61 PS b3, role atlas 14555788 draws 15-20.");
                occlusion.SetCapturedPunctualContract(RimVisibilitySlice, rimShadow,
                    CaptureEvidence + "; Hair72 PS t2, index 8, native record 944, atlas 971957c7 draws 22-27.");
                occlusion.subject = actor.transform;
                occlusion.punctualPublisher = punctual;
                occlusion.enableRoleShadows = true;
                occlusion.enablePunctualShadows = true;
                occlusion.excludedCasterMaterials = excludedCasterMaterials;
                occlusion.roleExcludedCasters = new Renderer[] { brow };
                occlusion.punctualExcludedCasters = new Renderer[] { cloth03 };
                occlusion.excludeConfiguredCastersForDiagnostics = false;
                occlusion.enabled = true;
                EditorUtility.SetDirty(occlusion);
            }
            else if (camera.TryGetComponent(out EndfieldCharacterShadow oldOcclusion) && oldOcclusion.punctualPublisher == punctual)
            {
                oldOcclusion.enabled = false;
                EditorUtility.SetDirty(oldOcclusion);
            }

            foreach (var material in cutoutMaterials)
            {
                if (material == null || !material.HasProperty("_AtlasCasterCutout")) continue;
                material.SetFloat("_AtlasCasterCutout", enableCapturedShadows ? 1 : 0);
                EditorUtility.SetDirty(material);
            }

            foreach (var material in materials)
            {
                material.SetFloat("_NativeIllumination", 1);
                EditorUtility.SetDirty(material);
            }
        }

        static T GetOrAdd<T>(GameObject owner) where T : Component => owner.GetComponent<T>() ?? owner.AddComponent<T>();
    }
}
