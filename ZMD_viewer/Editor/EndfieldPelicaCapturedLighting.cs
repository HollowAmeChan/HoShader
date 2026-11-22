using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Editor
{
    public static class EndfieldPelicaCapturedLighting
    {
        const string CharacterId = "chr_0004_pelica";
        const string CaptureEvidence = "Pelica capture 2 (030542), Hair68 ForwardLit and character shadow resolve56";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string ProfilePath = "Assets/EndfieldLocal/Pelica/CapturedIllumination.asset";
        const string CubemapPath = "Assets/EndfieldLocal/CharInfoCubemap/T_hdri_reflection_char_01.asset";
        const string Pelvis = "Root/Bip001/Bip001_Pelvis";
        const string Spine2 = Pelvis + "/Bip001_Spine/Bip001_Spine1/Bip001_Spine2";
        const string Head = Spine2 + "/Bip001_Neck/Bip001_Head/Head_Local";
        const string Cloth03 = Spine2 + "/qunbai02_01_M_b_01_jnt_ctrl";

        static readonly Matrix4x4 NativeToImported = Matrix4x4.Scale(new Vector3(-1, 1, -1));
        static readonly int[] PunctualKinds = { 0, 0, 0, 3, 0, 0, 3, 1, 4 };
        static readonly (string part, string bone, int slots)[] SourceFrames =
        {
            ("body_01", Spine2, 1),
            ("cloth_01", Spine2, 1),
            ("cloth_02", Pelvis, 1),
            ("cloth_03", Cloth03, 1),
            ("cloth_04", Pelvis, 1),
            ("eyebrow_l_01", Head, 1),
            ("eyebrow_r_01", Head, 1),
            ("eyeshadow_01", Head, 2),
            ("face_01", Head, 1),
            ("hair_01", Head, 2),
            ("hairshadow_01", Head, 1),
            ("iris_01", Head, 1),
        };

        public static void Configure(EndfieldViewerCharacter entry, string captureDirectory)
        {
            var actor = entry?.root;
            var camera = entry?.controls?.previewCamera;
            if (entry?.definition?.characterId != CharacterId || actor == null || camera == null
                || string.IsNullOrWhiteSpace(captureDirectory) || !actor.scene.IsValid()
                || actor.scene != camera.gameObject.scene)
                throw new ArgumentException("Assign the saved Pelica actor, its camera, and the capture 2 directory.");

            string pool = Path.Combine(captureDirectory, "deduped", "709098f3.buf");
            byte[] globals = EndfieldCapturedLightingInputs.ReadWindow(pool, 66048, 3328,
                "bb3f4dcf61f7c0cce42154ba3b5976cda889eb9b28f50f0699b663cd00c382f9");
            byte[] lights = EndfieldCapturedLightingInputs.ReadWindow(pool, 21760, 33024,
                "f73529a3227796309bf5e3f05b53473489a7d54ca705e10bd13188e5a10b9ef7");
            byte[] shadow = EndfieldCapturedLightingInputs.ReadWindow(pool, 141568, 6400,
                "bcbf2afdb431e0b19800870a3749812ab1644deb96c02007df2b10e0fdbe9b82");
            byte[] drawTransform = EndfieldCapturedLightingInputs.ReadWindow(pool, 152320, 64,
                "8078b0844c69eca5036bda272a896b9bc99ad24f0ce98ea31899b7b6ce0cd1c8");
            var entries = PunctualKinds.Select((kind, index) => EndfieldCapturedLightingInputs.ReadLight(
                lights, index, kind, "Pelica2:nativeBufferIndex=")).ToArray();
            var draw = new Matrix4x4();
            for (int i = 0; i < 16; i++) draw[i] = BitConverter.ToSingle(drawTransform, i * 4);
            Matrix4x4 sourceToPreview = actor.transform.localToWorldMatrix * NativeToImported * draw.inverse;

            var meshes = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (meshes.Length != SourceFrames.Length)
                throw new InvalidDataException("Expected the twelve audited Pelica renderers.");
            var byName = meshes.ToDictionary(mesh => mesh.name, StringComparer.Ordinal);
            var frames = SourceFrames.Select(binding =>
            {
                if (!byName.TryGetValue("S_actor_pelica_" + binding.part + "_lod0", out var mesh)
                    || mesh.sharedMaterials.Length != binding.slots)
                    throw new InvalidDataException("Pelica renderer or material slots differ from source: " + binding.part);
                var bone = actor.transform.Find(binding.bone)
                    ?? throw new InvalidDataException("Missing Pelica source reference bone " + binding.bone);
                return (binding.part, mesh, bone);
            }).ToArray();
            var materials = meshes.SelectMany(mesh => mesh.sharedMaterials)
                .Where(material => material != null && material.shader != null && material.shader.name == CharacterShader
                    && material.HasProperty("_NativeIllumination") && material.GetFloat("_MaterialType") < 4.5f)
                .Distinct().ToArray();
            if (materials.Length != 10)
                throw new InvalidDataException("All ten Pelica surface materials, including HairT, must use the Character shader.");

            var cubemap = AssetDatabase.LoadAssetAtPath<Cubemap>(CubemapPath);
            if (cubemap == null || cubemap.width != 128 || cubemap.mipmapCount != 8 || cubemap.format != TextureFormat.BC6H)
                throw new InvalidDataException("The original CharInfo reflection cubemap must be installed: " + CubemapPath);
            var profile = EndfieldCapturedLightingInputs.CreateProfile(globals, lights, shadow, sourceToPreview, cubemap,
                "Pelica captured illumination 2", CaptureEvidence,
                "Pelica capture 2 Cloth02 draw62 PS t20 hash 2e9b2b86, shared CharInfo BC6H reflection cubemap.");
            profile.sceneInputEvidence = CaptureEvidence + ". PS b1 Globals, PS b3 LightData and resolve56 PS b3 ShadowData.";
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
                var skin = GetOrAdd<EndfieldSkinReferenceFrame>(mesh.gameObject);
                skin.referenceFrame = bone;
                skin.nativeToReference = NativeToImported;
                skin.sourceEvidence = "Pelica uimodel PathID -6727969293054765245. Original renderer rootBone PPtr in the audited imported bone basis.";
                skin.evidenceKind = EndfieldSkinReferenceFrame.FrameEvidence.SourceIdentified;
                skin.targetRenderers = new Renderer[] { mesh };
                skin.enabled = true;
                skin.Apply();
                EditorUtility.SetDirty(skin);
                if (part != "hair_01") continue;
                var hair = GetOrAdd<EndfieldHairReferenceFrame>(mesh.gameObject);
                hair.referenceFrame = bone;
                hair.nativeToReference = NativeToImported;
                hair.sourceEvidence = "Pelica Hair SMR PathID 2124112335716685635 points to Head_Local PathID 2831620034017498947.";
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
            illumination.paletteOriginEvidence = "Pelica Face SMR PathID -8053723125344037053 points to Head_Local PathID 2831620034017498947.";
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
            punctual.disableRimShadowOcclusionForPreview = false;
            punctual.sourceEvidence = CaptureEvidence + ". Nine records in the captured XY and depth-bin union over the displayed actor.";
            punctual.orderEvidence = CaptureEvidence + ". Ascending captured indices 0 through 8 and original source positions and axes.";
            punctual.enabled = true;
            punctual.Apply(camera);
            if (actor.activeInHierarchy && punctual.LastPublishedCount != entries.Length)
                throw new InvalidDataException(punctual.LastPublicationStatus);
            EditorUtility.SetDirty(punctual);

            foreach (var material in materials)
            {
                material.SetFloat("_NativeIllumination", 1);
                EditorUtility.SetDirty(material);
            }
        }

        static T GetOrAdd<T>(GameObject owner) where T : Component => owner.GetComponent<T>() ?? owner.AddComponent<T>();
    }
}
