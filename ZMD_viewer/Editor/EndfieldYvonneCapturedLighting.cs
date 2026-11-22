using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Editor
{
    internal static class EndfieldYvonneCapturedLighting
    {
        const string CaptureEvidence = "Yvonne capture 2 (031414), opaque Hair79 ForwardLit and character shadow resolve67";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string ProfilePath = "Assets/EndfieldLocal/Yvonne/CapturedIllumination.asset";
        const string CubemapPath = "Assets/EndfieldLocal/CharInfoCubemap/T_hdri_reflection_char_01.asset";
        const string PelvisPath = "Root/Bip001/Bip001_Pelvis";
        const string SpinePath = PelvisPath + "/Bip001_Spine/Bip001_Spine1";
        const string HeadPath = SpinePath + "/Bip001_Spine2/Bip001_Neck/Bip001_Head/Head_Local";
        const int RimLightIndex = 3;
        const int RimShadowIndex = 944;
        const int RimVisibilitySlice = 0;
        static readonly int[] PunctualKinds = { 3, 1, 0, 3, 0, 2, 2, 0, 4 };
        static readonly string[] RendererParts =
        {
            "body_01", "brow_01", "cloth_01", "cloth_02", "cloth_03", "cloth_04",
            "eyeshadow_01", "face_01", "hair_01", "hairshadow_01", "iris_01", "vfxpart_01"
        };
        static readonly Matrix4x4 NativeToImported = Matrix4x4.Scale(new Vector3(-1, 1, -1));
        static readonly Vector3 CapturedDrawOrigin = new Vector3(-300, 300, -300);

        internal static Matrix4x4 CreateSourceToPreview(Transform actor)
        {
            if (actor == null) throw new ArgumentNullException(nameof(actor));
            // Opaque Hair79 VS b2 rows 0..3, in Unity column order.
            const float sourceTilt = 1.3315805347247078e-7f;
            Matrix4x4 draw = Matrix4x4.identity;
            draw.SetColumn(1, new Vector4(0, 1, sourceTilt, 0));
            draw.SetColumn(2, new Vector4(0, -sourceTilt, 1, 0));
            draw.SetColumn(3, new Vector4(CapturedDrawOrigin.x, CapturedDrawOrigin.y, CapturedDrawOrigin.z, 1));
            return actor.localToWorldMatrix * NativeToImported * draw.inverse;
        }

        internal static void Configure(GameObject actor, Camera camera, Matrix4x4 sourceToPreview,
            string captureDirectory, bool enableCapturedShadows = false)
        {
            if (actor == null || camera == null || string.IsNullOrWhiteSpace(captureDirectory))
                throw new ArgumentException("Assign Yvonne, her camera, and the capture 2 directory.");
            if (!actor.scene.IsValid() || actor.scene != camera.gameObject.scene || !IsRigid(sourceToPreview)
                || Vector3.Distance(sourceToPreview.MultiplyPoint3x4(CapturedDrawOrigin), actor.transform.position) > .001f)
                throw new InvalidDataException("Yvonne lighting requires actor and camera in the same scene and a rigid map rebasing capture origin (-300,300,-300) to the actor.");

            string pool = Path.Combine(captureDirectory, "deduped", "eb1b06f3.buf");
            byte[] globals = EndfieldCapturedLightingInputs.ReadWindow(pool, 66048, 3328, "6e154f9053fde70f0dce017f1db28eea1a62c75206418369ee7a5fabfe88a964");
            byte[] lights = EndfieldCapturedLightingInputs.ReadWindow(pool, 21760, 33024, "ccbdd90db1737c100099b298b6fa4b903b564eab9bdbaa34b9563501c8f79231");
            byte[] shadow = EndfieldCapturedLightingInputs.ReadWindow(pool, 151040, 6400, "685fd8e1953ad24e2cc82b9578af70a165b029002b275a61d71382a18b524d27");
            byte[] rimShadow = enableCapturedShadows
                ? EndfieldCapturedLightingInputs.ReadWindow(Path.Combine(captureDirectory, "deduped", "d136f023.buf"),
                    checked((int)EndfieldCapturedLightingInputs.Word(shadow, 65, 0) + RimShadowIndex * 96), 96,
                    "cb6bf8a34f3ecd2999a808bb1a1dad094eab2781df68980af8c20824f219a0f9")
                : null;
            var entries = Enumerable.Range(0, PunctualKinds.Length).Select(index => EndfieldCapturedLightingInputs.ReadLight(
                lights, index, PunctualKinds[index], "Yvonne2:nativeBufferIndex=", index == RimLightIndex ? RimShadowIndex : -1, RimVisibilitySlice)).ToArray();

            Transform head = RequireBone(actor, HeadPath);
            Transform spine = RequireBone(actor, SpinePath);
            Transform pelvis = RequireBone(actor, PelvisPath);
            var meshes = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var rendererNames = new HashSet<string>(meshes.Select(mesh => mesh.name), StringComparer.Ordinal);
            if (meshes.Length != RendererParts.Length || !rendererNames.SetEquals(RendererParts.Select(part => "S_actor_yvonne_" + part + "_lod0")))
                throw new InvalidDataException("Expected the full audited twelve-renderer Yvonne prefab.");
            var materials = meshes.SelectMany(mesh => mesh.sharedMaterials).Where(material => material != null
                && material.shader != null && material.shader.name == CharacterShader
                && material.HasProperty("_NativeIllumination") && material.GetFloat("_MaterialType") < 4.5f
                && !material.name.StartsWith("M_fx_", StringComparison.Ordinal)).Distinct().ToArray();
            if (materials.Length != 10)
                throw new InvalidDataException("All ten Yvonne surface materials, including HairT, must use the formal Character shader.");
            var cloth03 = meshes.Single(mesh => mesh.name == "S_actor_yvonne_cloth_03_lod0");
            var cloth03Material = cloth03.sharedMaterials.Single();
            if (enableCapturedShadows && !cloth03Material.HasProperty("_AtlasCasterDitherAlpha"))
                throw new InvalidDataException("Yvonne Cloth03 requires the captured dithered atlas caster path.");

            var cubemap = AssetDatabase.LoadAssetAtPath<Cubemap>(CubemapPath);
            if (cubemap == null || cubemap.width != 128 || cubemap.mipmapCount != 8 || cubemap.format != TextureFormat.BC6H)
                throw new InvalidDataException("The original CharInfo reflection cubemap must be installed: " + CubemapPath);
            var profile = EndfieldCapturedLightingInputs.CreateProfile(globals, lights, shadow, sourceToPreview, cubemap,
                "Yvonne captured illumination 2", CaptureEvidence,
                "Yvonne capture 2 Cloth PS cubemap hash 2e9b2b86 matches the shared CharInfo BC6H resource.");
            var existingProfile = AssetDatabase.LoadAssetAtPath<EndfieldIlluminationProfile>(ProfilePath);
            if (existingProfile == null) AssetDatabase.CreateAsset(profile, ProfilePath);
            else
            {
                EditorUtility.CopySerialized(profile, existingProfile);
                UnityEngine.Object.DestroyImmediate(profile);
                profile = existingProfile;
            }
            EditorUtility.SetDirty(profile);

            foreach (var mesh in meshes)
            {
                if (mesh.name == "S_actor_yvonne_vfxpart_01_lod0") continue;
                Transform sourceRoot = mesh.name == "S_actor_yvonne_cloth_03_lod0" ? spine
                    : mesh.name.StartsWith("S_actor_yvonne_cloth_", StringComparison.Ordinal) || mesh.name == "S_actor_yvonne_body_01_lod0" ? pelvis : head;
                var skin = GetOrAdd<EndfieldSkinReferenceFrame>(mesh.gameObject);
                skin.referenceFrame = sourceRoot;
                skin.nativeToReference = NativeToImported;
                skin.sourceEvidence = "Yvonne uimodel PathID 9040000568069456470, original SMR rootBone PPtr; audited imported-bone basis C=diag(-1,1,-1).";
                skin.evidenceKind = EndfieldSkinReferenceFrame.FrameEvidence.SourceIdentified;
                skin.targetRenderers = new Renderer[] { mesh };
                skin.enabled = true;
                skin.Apply();
                EditorUtility.SetDirty(skin);
                if (mesh.name != "S_actor_yvonne_hair_01_lod0") continue;
                var hair = GetOrAdd<EndfieldHairReferenceFrame>(mesh.gameObject);
                hair.referenceFrame = head;
                hair.nativeToReference = NativeToImported;
                hair.sourceEvidence = skin.sourceEvidence + " Hair SMR PathID 8197430152890745430 points to Head_Local PathID -837437758971575722.";
                hair.targetRenderers = skin.targetRenderers;
                hair.enabled = true;
                hair.Apply();
                EditorUtility.SetDirty(hair);
            }

            var illumination = GetOrAdd<EndfieldIlluminationPublisher>(actor);
            illumination.profile = profile;
            illumination.targetRenderers = meshes;
            illumination.verifiedPaletteOrigin = head;
            illumination.verifiedPaletteOriginLocalOffset = Vector3.zero;
            illumination.paletteOriginEvidence = "Yvonne face SMR PathID 5955868793705071190 points to Head_Local Transform PathID -837437758971575722.";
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
            punctual.sourceEvidence = CaptureEvidence + "; nine actual binned PS b3 lights, frozen source positions and forward vectors.";
            punctual.orderEvidence = CaptureEvidence + "; native buffer indices 0 through 8 in captured order; 944 given slice 0 for this capture only.";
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
                occlusion.SetCapturedRoleContract(shadow, sourceToPreview, CaptureEvidence + "; body casters from draws 15–23. Widget omitted.");
                occlusion.SetCapturedPunctualContract(RimVisibilitySlice, rimShadow, CaptureEvidence + "; Hair79 PS t2, index 3, native record 944. Body casters from draws 26–34. Widget and second proxy omitted.");
                occlusion.subject = actor.transform;
                occlusion.punctualPublisher = punctual;
                occlusion.enableRoleShadows = true;
                occlusion.enablePunctualShadows = true;
                occlusion.excludedCasterMaterials = materials.Where(material => material.name == "M_actor_yvonne_iris_01"
                    || material.name == "M_actor_yvonne_hairt_01").ToArray();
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
            if (cloth03Material.HasProperty("_AtlasCasterDitherAlpha"))
            {
                cloth03Material.SetFloat("_AtlasCasterDitherAlpha", enableCapturedShadows ? 1 : 0);
                EditorUtility.SetDirty(cloth03Material);
            }

            foreach (var material in materials)
            {
                material.SetFloat("_NativeIllumination", 1);
                EditorUtility.SetDirty(material);
            }
        }


        static T GetOrAdd<T>(GameObject owner) where T : Component => owner.GetComponent<T>() ?? owner.AddComponent<T>();

        static Transform RequireBone(GameObject actor, string path) => actor.transform.Find(path)
            ?? throw new InvalidDataException("Yvonne source rootBone path missing: " + path);


        static bool IsRigid(Matrix4x4 map)
        {
            for (int i = 0; i < 16; i++) if (!float.IsFinite(map[i])) return false;
            Vector3 x = map.GetColumn(0), y = map.GetColumn(1), z = map.GetColumn(2);
            return Mathf.Abs(x.sqrMagnitude - 1) < 1e-4f && Mathf.Abs(y.sqrMagnitude - 1) < 1e-4f
                && Mathf.Abs(z.sqrMagnitude - 1) < 1e-4f && Mathf.Abs(Vector3.Dot(x, y)) < 1e-4f
                && Mathf.Abs(Vector3.Dot(x, z)) < 1e-4f && Mathf.Abs(Vector3.Dot(y, z)) < 1e-4f
                && Mathf.Abs(Vector3.Dot(Vector3.Cross(x, y), z) - 1) < 1e-4f
                && Mathf.Abs(map.m30) + Mathf.Abs(map.m31) + Mathf.Abs(map.m32) + Mathf.Abs(map.m33 - 1) < 1e-4f;
        }
    }
}
