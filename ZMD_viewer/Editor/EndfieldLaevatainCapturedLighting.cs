using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Editor
{
    internal static class EndfieldLaevatainCapturedLighting
    {
        const string CaptureEvidence = "Laevatain capture 2 (030231), Hair67 ForwardLit and character shadow resolve55";
        const string ProfilePath = "Assets/EndfieldLocal/Laevatain/CapturedIllumination.asset";
        const string CubemapPath = "Assets/EndfieldLocal/CharInfoCubemap/T_hdri_reflection_char_01.asset";
        const string Pelvis = "Root/Bip001/Bip001_Pelvis";
        const string Spine = Pelvis + "/Bip001_Spine";
        const string Head = Spine + "/Bip001_Spine1/Bip001_Spine2/Bip001_Neck/Bip001_Head/Head_Local";
        static readonly Matrix4x4 NativeToImported = Matrix4x4.Scale(new Vector3(-1, 1, -1));
        static readonly int[] PunctualKinds = { 0, 3, 0, 3, 2, 3, 0, 0, 4 };
        static readonly (string part, string bone)[] SourceFrames =
        {
            ("body_01", Pelvis),
            ("cloth_01", Spine),
            ("cloth_02", Pelvis),
            ("cloth_03", Spine + "/dress_base_L_a_01_jnt"),
            ("cloth_04", "Root/quan_jnt"),
            ("cloth_05", Pelvis + "/beijia_jnt"),
            ("eyebrow_01", Head),
            ("eyeshadow_01", Head),
            ("face_01", Head),
            ("hair_01", Head),
            ("hairshadow_01", Head),
            ("iris_01", Head),
            ("vfxpart_01", Pelvis + "/beijia_jnt"),
        };

        internal static void Configure(GameObject actor, Camera camera, string captureDirectory)
        {
            if (actor == null || camera == null || string.IsNullOrWhiteSpace(captureDirectory)
                || !actor.scene.IsValid() || actor.scene != camera.gameObject.scene)
                throw new ArgumentException("Assign the saved Laevatain actor, its camera, and the capture 2 directory.");

            string pool = Path.Combine(captureDirectory, "deduped", "2032999e.buf");
            byte[] globals = EndfieldCapturedLightingInputs.ReadWindow(pool, 66048, 3328, "2c5e63adb1d129a170d23a901d8ededbff7d3089767ea545a12602fb83d3fea2");
            byte[] lights = EndfieldCapturedLightingInputs.ReadWindow(pool, 21760, 33024, "8d5809c632d9c719174d3ec1e08e50e36c6c6ff6b000dca8004ba6381b87eb53");
            byte[] shadow = EndfieldCapturedLightingInputs.ReadWindow(pool, 140800, 6400, "9230d455de827507d9b058f70c8ed0dd3eedd583cc456e603e7cd124c82f9143");
            byte[] drawTransform = EndfieldCapturedLightingInputs.ReadWindow(pool, 155136, 64, "8078b0844c69eca5036bda272a896b9bc99ad24f0ce98ea31899b7b6ce0cd1c8");
            var entries = PunctualKinds.Select((kind, index) => EndfieldCapturedLightingInputs.ReadLight(lights, index, kind, "Laevatain2:nativeBufferIndex=")).ToArray();
            Matrix4x4 draw = new Matrix4x4();
            for (int i = 0; i < 16; i++) draw[i] = BitConverter.ToSingle(drawTransform, i * 4);
            Matrix4x4 sourceToPreview = actor.transform.localToWorldMatrix * NativeToImported * draw.inverse;

            var meshes = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (meshes.Length != SourceFrames.Length || meshes.Sum(mesh => mesh.sharedMaterials.Length) != 15)
                throw new InvalidDataException("Expected the audited thirteen Laevatain renderers and fifteen original slots.");
            var byName = meshes.ToDictionary(mesh => mesh.name, StringComparer.Ordinal);
            var frames = SourceFrames.Select(binding =>
            {
                if (!byName.TryGetValue("S_actor_laevat_" + binding.part + "_lod0", out var mesh))
                    throw new InvalidDataException("Missing Laevatain source renderer " + binding.part);
                return (binding.part, mesh, bone: actor.transform.Find(binding.bone)
                    ?? throw new InvalidDataException("Missing Laevatain source reference bone " + binding.bone));
            }).ToArray();
            var materials = meshes.SelectMany(mesh => mesh.sharedMaterials)
                .Where(material => material != null && material.shader.name == "HoShader/Endfield/URP/Character"
                    && material.HasProperty("_NativeIllumination") && material.GetFloat("_MaterialType") < 4.5f
                    && !material.name.StartsWith("M_fx_", StringComparison.Ordinal)).Distinct().ToArray();
            if (materials.Length != 11)
                throw new InvalidDataException("All eleven Laevatain surface materials, including HairT, must use the Character shader.");

            var cubemap = AssetDatabase.LoadAssetAtPath<Cubemap>(CubemapPath);
            if (cubemap == null || cubemap.width != 128 || cubemap.mipmapCount != 8 || cubemap.format != TextureFormat.BC6H)
                throw new InvalidDataException("The original CharInfo reflection cubemap must be installed: " + CubemapPath);
            var profile = EndfieldCapturedLightingInputs.CreateProfile(globals, lights, shadow, sourceToPreview, cubemap,
                "Laevatain captured illumination 2", CaptureEvidence,
                "Laevatain capture 2 Cloth01 PS t21 hash 2e9b2b86, shared CharInfo BC6H reflection cubemap.");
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
                if (part == "vfxpart_01") continue;
                var skin = mesh.GetComponent<EndfieldSkinReferenceFrame>() ?? mesh.gameObject.AddComponent<EndfieldSkinReferenceFrame>();
                skin.referenceFrame = bone;
                skin.nativeToReference = NativeToImported;
                skin.sourceEvidence = "Laevatain uimodel PathID 2646101520071399814, original renderer rootBone PPtr in imported basis.";
                skin.evidenceKind = EndfieldSkinReferenceFrame.FrameEvidence.SourceIdentified;
                skin.targetRenderers = new Renderer[] { mesh };
                skin.enabled = true;
                skin.Apply();
                EditorUtility.SetDirty(skin);
                if (part != "hair_01") continue;
                var hair = mesh.GetComponent<EndfieldHairReferenceFrame>() ?? mesh.gameObject.AddComponent<EndfieldHairReferenceFrame>();
                hair.referenceFrame = bone;
                hair.nativeToReference = NativeToImported;
                hair.sourceEvidence = "Hair SMR PathID 2011573174534543750 points to Head_Local PathID 4293294537086081414.";
                hair.targetRenderers = skin.targetRenderers;
                hair.enabled = true;
                hair.Apply();
                EditorUtility.SetDirty(hair);
            }

            var illumination = actor.GetComponent<EndfieldIlluminationPublisher>() ?? actor.AddComponent<EndfieldIlluminationPublisher>();
            illumination.profile = profile;
            illumination.targetRenderers = meshes;
            illumination.verifiedPaletteOrigin = frames.Single(frame => frame.part == "face_01").bone;
            illumination.verifiedPaletteOriginLocalOffset = Vector3.zero;
            illumination.paletteOriginEvidence = "Face SMR PathID -5701574621720340090 points to Head_Local PathID 4293294537086081414.";
            illumination.permitGeometricProbeAdapter = false;
            illumination.enabled = true;
            illumination.Apply(camera);
            EditorUtility.SetDirty(illumination);

            var punctual = actor.GetComponent<EndfieldPunctualPublisher>() ?? actor.AddComponent<EndfieldPunctualPublisher>();
            punctual.lights = entries;
            punctual.targetRenderers = meshes;
            punctual.sourceToWorld = sourceToPreview;
            punctual.orderMode = EndfieldPunctualPublisher.OrderMode.CapturedSequenceAdapter;
            punctual.verifiedPriorityDistanceSort = false;
            punctual.disableRimShadowOcclusionForPreview = false;
            punctual.sourceEvidence = CaptureEvidence + "; all nine PS b3 entries in the tile and depth-bin union.";
            punctual.orderEvidence = CaptureEvidence + "; ascending captured indices, original position and light direction.";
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
    }
}
