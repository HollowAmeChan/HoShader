using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Installs the verified Akekuri captured light inputs; shadow production is a separate contract.</summary>
    public static class EndfieldAkekuriCapturedLighting
    {
        const string CharacterId = "chr_0019_karin";
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string ProfilePath = "Assets/EndfieldLocal/Akekuri/CapturedIllumination.asset";
        const string CubemapPath = "Assets/EndfieldLocal/CharInfoCubemap/T_hdri_reflection_char_01.asset";
        const string Evidence = "Akekuri capture 2 (031607), fur ForwardLit draw102; PS b1 Globals, PS b3 LightData, PS b5 ShadowData";
        const string Pelvis = "Root/Bip001/Bip001_Pelvis";
        const string Spine = Pelvis + "/Bip001_Spine";
        const string Spine2 = Spine + "/Bip001_Spine1/Bip001_Spine2";
        const string Head = Spine2 + "/Bip001_Neck/Bip001_Head/Head_Local";
        static readonly Matrix4x4 NativeToImported = Matrix4x4.Scale(new Vector3(-1, 1, -1));
        static readonly (string part, string bone, string rendererId, string rootBoneId, int slots)[] SourceFrames =
        {
            ("body_01", Spine2, "6214991559388438719", "-9024168629992742721", 1),
            ("brow_01", Head, "-408692193624514369", "-5223016769504534337", 1),
            ("cloth_01", Pelvis, "-8639961664697917249", "-2205786719205449537", 1),
            ("cloth_02", Spine2, "7539238856799756479", "-9024168629992742721", 1),
            ("eyeshadow_01", Head, "-6039975980332015425", "-5223016769504534337", 2),
            ("face_01", Head, "-927281924813807425", "-5223016769504534337", 1),
            ("fur_01", Spine, "703483745482907839", "9191894473389908159", 2),
            ("hair_01", Head, "-181016641503813441", "-5223016769504534337", 2),
            ("hairshadow_01", Head, "141945750542098623", "-5223016769504534337", 1),
            ("iris_01", Head, "8556840695011549375", "-5223016769504534337", 1),
        };

        [MenuItem("HoShader/Endfield Viewer/Install Akekuri captured lighting")]
        public static void InstallBatch()
        {
            try
            {
                string capture = Environment.GetEnvironmentVariable("ENDFIELD_AKEKURI_CAPTURE");
                if (string.IsNullOrWhiteSpace(capture))
                    throw new InvalidDataException("Set ENDFIELD_AKEKURI_CAPTURE to the audited Akekuri capture 2 (031607) directory.");
                for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                    if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                        throw new InvalidOperationException("Save open scene changes before installing Akekuri's captured lighting.");
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                var entry = viewer?.characters?.SingleOrDefault(actor => actor?.definition?.characterId == CharacterId);
                Configure(entry, capture);
                string boundary = "Akekuri capture 2 publishes CP0-16, native directional globals, seven captured local lights, shared BC6H cubemap and SampleBias -1; role/Rim shadows and source postprocessing remain separate.";
                if (!(entry.renderContractEvidence ?? string.Empty).Contains(boundary))
                    entry.renderContractEvidence = (entry.renderContractEvidence + " " + boundary).Trim();
                EditorUtility.SetDirty(viewer);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Akekuri's captured lighting.");
                AssetDatabase.SaveAssets();
                Debug.Log("ZMD_AKEKURI_CAPTURED_LIGHTING_INSTALLED CP0-16; native direction; seven source local lights; BC6H cube; surface SampleBias=-1; no shadow feature installation.");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        public static void Configure(EndfieldViewerCharacter entry, string captureDirectory)
        {
            var actor = entry?.root;
            var camera = entry?.controls?.previewCamera;
            if (entry?.definition?.characterId != CharacterId || actor == null || camera == null
                || string.IsNullOrWhiteSpace(captureDirectory) || !actor.scene.IsValid()
                || actor.scene != camera.gameObject.scene)
                throw new ArgumentException("Assign the saved Akekuri actor, its camera and the audited capture 2 directory.");

            // D3D11.1 constant offsets in draw102, all in 16-byte registers.
            // The files are whole pools, so slicing the first bytes of the draw symlinks would be incorrect.
            string pool = Path.Combine(captureDirectory, "deduped", "f599c23e.buf");
            byte[] globals = EndfieldCapturedLightingInputs.ReadWindow(pool, 66048, 3328,
                "7ade50205a0ffc64a116be3c1d5dd665631acab8005c901fba72d79239694d93");
            byte[] lights = EndfieldCapturedLightingInputs.ReadWindow(pool, 21760, 33024,
                "7dfce674a379f50c2e8479aea10fa724ec42032c5fbc19425c0507cb3b4b218f");
            byte[] shadow = EndfieldCapturedLightingInputs.ReadWindow(pool, 151040, 6400,
                "461c11656e081a4ea24c99c20cb32ebd40966487a1f66c811fcd14e3af81fffe");
            byte[] drawTransform = EndfieldCapturedLightingInputs.ReadWindow(pool, 131328, 64,
                "cffdfbd4cbdebbdf5e4ef91150b9ad06292f84eb3bd7802535714ed30e09514e");
            var draw = new Matrix4x4();
            for (int i = 0; i < 16; i++) draw[i] = BitConverter.ToSingle(drawTransform, i * 4);
            if (Vector3.Distance(draw.GetColumn(3), new Vector3(-300, 300, -300)) > .0001f
                || Mathf.Abs(draw.determinant - 1f) > .0001f)
                throw new InvalidDataException("Akekuri's captured instance transform differs from the audited rigid frame.");
            // The strict model's imported basis is C=diag(-1,1,-1). VS draw102 indexes cb2[instanceID*16]
            // with SV_InstanceID=0, so cb2 rows0-3 are the source-to-world matrix above, not a bone matrix.
            Matrix4x4 sourceToPreview = actor.transform.localToWorldMatrix * NativeToImported * draw.inverse;

            var meshes = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (meshes.Length != SourceFrames.Length)
                throw new InvalidDataException("Expected the ten audited Akekuri renderers.");
            var byName = meshes.ToDictionary(mesh => mesh.name, StringComparer.Ordinal);
            var frames = SourceFrames.Select(binding =>
            {
                if (!byName.TryGetValue("S_actor_karin_" + binding.part + "_lod0", out var mesh)
                    || mesh.sharedMaterials.Length != binding.slots)
                    throw new InvalidDataException("Akekuri renderer or material slots differ from source: " + binding.part);
                var bone = actor.transform.Find(binding.bone)
                    ?? throw new InvalidDataException("Missing Akekuri source reference bone " + binding.bone);
                return (binding, mesh, bone);
            }).ToArray();
            var materials = meshes.SelectMany(mesh => mesh.sharedMaterials)
                .Where(material => material != null && material.shader != null && material.shader.name == CharacterShader
                    && material.HasProperty("_NativeIllumination") && material.GetFloat("_MaterialType") < 4.5f)
                .Distinct().ToArray();
            if (materials.Length != 10)
                throw new InvalidDataException("All ten Akekuri surface materials, including the fur pair and HairT, must use the Character shader.");

            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(CubemapPath);
            if (cube == null || cube.width != 128 || cube.mipmapCount != 8 || cube.format != TextureFormat.BC6H)
                throw new InvalidDataException("The original CharInfo BC6H reflection cubemap must be installed: " + CubemapPath);
            var profile = EndfieldCapturedLightingInputs.CreateProfile(globals, lights, shadow, sourceToPreview, cube,
                "Akekuri captured illumination 2", Evidence,
                "Akekuri capture 2 fur draw102 PS t21 hash2e9b2b86, shared CharInfo reflection, BC6H_UF16 128x128 6 faces 8 mips.");
            profile.sceneInputEvidence = Evidence + "; forced directional visibility is 1. Role/Rim shadow production remains separate.";
            string reason = null;
            if (!profile.nativeSurfaceMipBiasEnabled || profile.nativeSurfaceMipBias != -1f || !profile.CanPublish(out reason))
            {
                Object.DestroyImmediate(profile);
                throw new InvalidDataException("Akekuri profile did not preserve its verified SampleBias -1: " + reason);
            }
            var existing = AssetDatabase.LoadAssetAtPath<EndfieldIlluminationProfile>(ProfilePath);
            if (existing == null) AssetDatabase.CreateAsset(profile, ProfilePath);
            else
            {
                EditorUtility.CopySerialized(profile, existing);
                Object.DestroyImmediate(profile);
                profile = existing;
            }
            EditorUtility.SetDirty(profile);

            foreach (var (binding, mesh, bone) in frames)
            {
                string source = "Akekuri uimodel PathID -4367567866694065985; source SMR PathID " + binding.rendererId
                    + " rootBone -> Transform PathID " + binding.rootBoneId + ". Imported strict model basis C=diag(-1,1,-1).";
                var skin = GetOrAdd<EndfieldSkinReferenceFrame>(mesh.gameObject);
                skin.referenceFrame = bone;
                skin.nativeToReference = NativeToImported;
                skin.sourceEvidence = source;
                skin.evidenceKind = EndfieldSkinReferenceFrame.FrameEvidence.SourceIdentified;
                skin.targetRenderers = new Renderer[] { mesh };
                skin.enabled = true;
                skin.Apply();
                EditorUtility.SetDirty(skin);
                if (binding.part != "hair_01") continue;
                var hair = GetOrAdd<EndfieldHairReferenceFrame>(mesh.gameObject);
                hair.referenceFrame = bone;
                hair.nativeToReference = NativeToImported;
                hair.sourceEvidence = source;
                hair.targetRenderers = skin.targetRenderers;
                hair.enabled = true;
                hair.Apply();
                EditorUtility.SetDirty(hair);
            }

            var illumination = GetOrAdd<EndfieldIlluminationPublisher>(actor);
            illumination.profile = profile;
            illumination.targetRenderers = meshes;
            illumination.verifiedPaletteOrigin = frames.Single(frame => frame.binding.part == "face_01").bone;
            illumination.verifiedPaletteOriginLocalOffset = Vector3.zero;
            illumination.paletteOriginEvidence = "Akekuri Face SMR PathID -927281924813807425 rootBone -> Head_Local Transform PathID -5223016769504534337.";
            illumination.permitGeometricProbeAdapter = false;
            illumination.enabled = true;
            illumination.Apply(camera);
            EditorUtility.SetDirty(illumination);

            byte[] binning = EndfieldCapturedLightingInputs.ReadWindow(
                Path.Combine(captureDirectory, "deduped", "1278182c.buf"), 0, 213632,
                "14cd2aa36b65c1b2b37424c251d0aec2e781a205810380f24da1ff0e0311365d");
            byte[] culling = EndfieldCapturedLightingInputs.ReadWindow(pool, 54784, 256,
                "5fb61da70953adf5fdb8897eb81c10ca4a0d59a89a736780efa294ab357f8fce");
            if (BitConverter.ToUInt32(culling, 0) != 7 || binning.Length != 213632)
                throw new InvalidDataException("Akekuri's seven-light captured binning contract changed.");
            int[] kinds = { 0, 0, 3, 0, 1, 3, 4 };
            var localLights = kinds.Select((kind, index) => EndfieldCapturedLightingInputs.ReadLight(
                lights, index, kind, "Akekuri2:nativeBufferIndex=", index == 2 ? 944 : index == 5 ? 945 : -1,
                index == 5 ? 1 : 0)).ToArray();
            var punctual = GetOrAdd<EndfieldPunctualPublisher>(actor);
            punctual.lights = localLights;
            // Overlay suppression owns its Fog-only helper publisher. Keep one
            // writer per renderer's punctual property block.
            punctual.targetRenderers = meshes.Where(mesh => mesh.name != "S_actor_karin_eyeshadow_01_lod0"
                && mesh.name != "S_actor_karin_hairshadow_01_lod0").ToArray();
            punctual.sourceToWorld = sourceToPreview;
            punctual.orderMode = EndfieldPunctualPublisher.OrderMode.CapturedSequenceAdapter;
            punctual.verifiedPriorityDistanceSort = false;
            var existingShadow = camera.GetComponent<HoShader.ZMDURP.Universal.EndfieldCharacterShadow>();
            bool retainCapturedShadows = existingShadow != null && existingShadow.enabled
                && existingShadow.punctualPublisher == punctual && existingShadow.enablePunctualShadows
                && (existingShadow.capturedRoleEvidence ?? "").StartsWith("Akekuri capture 2", StringComparison.Ordinal);
            punctual.disableRimShadowOcclusionForPreview = !retainCapturedShadows;
            punctual.sourceEvidence = Evidence + "; capture bin union contains exactly indices0-6, NPR kinds0/0/3/0/1/3/4."
                + (retainCapturedShadows ? " Existing source Rim atlas contracts944/945 remain enabled."
                    : " Source Rim records944/945 remain metadata; white visibility is an explicit preview policy until their atlases are installed.");
            punctual.orderEvidence = "Ascending captured buffer index; source live priority/distance sorting is not reconstructed by this frozen input adapter.";
            punctual.enabled = true;
            punctual.Apply(camera);
            if (actor.activeInHierarchy && punctual.LastPublishedCount != localLights.Length)
                throw new InvalidDataException("Akekuri local-light publication failed: " + punctual.LastPublicationStatus);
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
