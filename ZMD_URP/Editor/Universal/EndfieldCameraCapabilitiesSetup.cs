using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal.Editor
{
    /// <summary>Explicit local-preview setup. Proprietary recovered bytes are
    /// copied only when Configure is called, into the caller's ignored Assets
    /// workspace. Nothing is installed or saved merely by loading this class.</summary>
    public static class EndfieldCameraCapabilitiesSetup
    {
        const string Package = "Packages/com.hoshader.zmd-urp";
        const string Destination = "Assets/EndfieldLocal/CameraCapabilities";
        [Serializable] public sealed class Report
        {
            public string originalDoFProfile, localCapsules, originalShLut, originalAbLut, receiverMaterial;
            public string floor, nativeAoBoundary, nativeDoFBoundary;
            public bool urpSsaoDisabled, urpGaussianDisabled, explicitSubjectFocusAdapter, explicitAlignedSizeAdapter;
        }

        /// <summary>Configures one formal renderer, current camera and character.
        /// Leaves saving, rendering, A/B readback and Editor lifetime to the caller.
        /// Native optical kernels are untouched. The far-range adapter and aligned
        /// size adapter are explicitly enabled for this menu's current camera.</summary>
        public static Report Configure(Camera camera, Transform subject, UniversalRendererData rendererData, VolumeProfile profile)
        {
            if (camera == null || subject == null || rendererData == null || profile == null) throw new ArgumentNullException("Camera, animated subject, renderer and existing profile are required.");
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(EndfieldCameraNativeDepthOfFieldRendererFeature).Assembly);
            if (package == null) throw new InvalidOperationException("Resolve the installed Endfield UPM first.");
            string research = Path.GetFullPath(Path.Combine(package.resolvedPath, "../Tests~/ZMD_URP/Research"));
            if (!Directory.Exists(research)) throw new DirectoryNotFoundException("Original local research workspace unavailable: " + research);
            Directory.CreateDirectory(Destination);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var report = new Report();
            var profile160 = ImportBytes(Path.Combine(research, "NativeDoFSamePacketRuntimeAdapterV1_20261115/CapturedProfiles-v1/original-014649-event116-sharedDoF160.bin"),
                "original-014649-sharedDoF160.bytes", 160, "ED02F2C971588C4440EEDFF8B6E804D179F69A18CDA36FCA7D8894206F3438AA");
            var localCapsules = ImportBytes(Path.Combine(research, "NativeDynamicCapsuleFromBoneV1_20261115/Diagnostic-v1/source-capsule-local-bindings-v1.json"),
                "source-capsule-local-bindings-v1.bytes", null, "7C7E018503540736994C0ABB8E92EE848A11CF38114B32BAB17EA9B266B0C8B9");
            var material64 = ImportBytes(Path.Combine(research, "NativeReceiver105SceneV1_20261115/Prepared-v1/source105-ps-b6.bin"),
                "original-receiver105-material64.bytes", 64, "AF7DBF7523CF2ED5289FE17A8644DCEC76524F823B73DAEC898FEC0F56D20A80");
            var sh = ImportLut(Path.Combine(research, "NativeVisibilitySH_20261115/original-resources-v1/visibility_sh_lut.rgba8"),
                "original-visibility-log-sh-lut.asset", "3E5D7D50ED14AB927676CB638EEBCEDFB8E02766B8E0D01164105D519D925BF3");
            var ab = ImportLut(Path.Combine(research, "NativeVisibilitySH_20261115/original-resources-v1/visibility_ab_lut.rgba8"),
                "original-visibility-ab-lut.asset", "CA1A648D1A19434B41A9DBBE9F6AD0191C4C4E7F088341761725895748F33ED0");
            var floor = camera.GetComponent<EndfieldStageShadow>()?.floor;
            if (floor == null)
            {
                var candidates = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                    .Where(r => r.gameObject.scene == camera.gameObject.scene && r.sharedMaterial != null && r.sharedMaterial.shader != null
                        && r.sharedMaterial.shader.name == "HoShader/Endfield/URP/MenuFloor").ToArray();
                if (candidates.Length != 1) throw new InvalidOperationException("Select one original MenuFloor through this camera's EndfieldStageShadow.floor.");
                floor = candidates[0];
            }
            var contact = camera.GetComponent<EndfieldGroundContactOcclusion>();
            if (contact == null) contact = camera.gameObject.AddComponent<EndfieldGroundContactOcclusion>();
            contact.subject = subject; contact.floor = floor; contact.sourceLocalCapsules = localCapsules;
            contact.originalLogShLut = sh; contact.originalAbLut = ab; contact.receiverMaterial64 = material64;
            contact.sourceLocalToImportedBone = Matrix4x4.Scale(new Vector3(-1, 1, -1));
            contact.visualEnabled = true; contact.enabled = true;
            contact.sourceEvidence = "Original helper source-local records SHA256 7C7E0185…C8B9; original event69 LogSH LUT and event105 AB LUT/material64; live imported-bone Y180 basis adapter. Planar floor-only consuming domain.";
            var copy = Shader.Find("Hidden/HoShader/Endfield/CameraCapabilityCopy");
            var contactShader = Shader.Find("Hidden/HoShader/Endfield/GroundContactSH");
            if (copy == null || contactShader == null) throw new InvalidOperationException("Camera capability copy/contact shaders are missing.");
            var aoFeature = EnsureFeature<EndfieldGroundContactOcclusionRendererFeature>(rendererData, "Endfield original capsule SH floor AO");
            aoFeature.settings.contactShader = contactShader; aoFeature.settings.copyShader = copy; aoFeature.Create();

            var dof = camera.GetComponent<EndfieldCameraNativeDepthOfField>();
            if (dof == null) dof = camera.gameObject.AddComponent<EndfieldCameraNativeDepthOfField>();
            dof.capturedProfile160 = profile160; dof.subject = subject;
            dof.allowAlignedResolutionAdapter = true; dof.adaptFarRangeToSubject = true;
            dof.subjectSharpPadding = .25f; dof.farTransitionLength = 11f; dof.visualEnabled = true; dof.enabled = true;
            dof.sourceEvidence = "Original 014649 event116 shared160 SHA256 ED02F2C9…F3438AA. Original107–117 arithmetic; every-frame temporal reset, dry shared depth, explicit aligned-size and subject-protecting far-distance adapters.";
            var dofFeature = EnsureFeature<EndfieldCameraNativeDepthOfFieldRendererFeature>(rendererData, "Endfield original camera DoF107–117");
            dofFeature.settings.cocDownsample = Compute("EndfieldNativeDepthOfField.compute");
            dofFeature.settings.verticalNear = Compute("EndfieldNativeDepthOfFieldVertical.compute");
            dofFeature.settings.horizontalNear = Compute("EndfieldNativeDepthOfFieldNearFilters.compute");
            dofFeature.settings.seededNear = Compute("EndfieldNativeDepthOfFieldSeeded.compute");
            dofFeature.settings.farComposition = Compute("EndfieldNativeDepthOfFieldFarComposition.compute");
            dofFeature.settings.copyShader = copy; dofFeature.Create();
            // Same pass event: preserve transparent cloth's depth completion before
            // the native chain, and preserve the original display feature afterward.
            var transparent = EnsureFeature<EndfieldTransparentDepthRendererFeature>(rendererData, "Endfield transparent cloth post depth");
            rendererData.rendererFeatures.Remove(transparent); rendererData.rendererFeatures.Remove(dofFeature);
            rendererData.rendererFeatures.Add(transparent); rendererData.rendererFeatures.Add(dofFeature);
            foreach (var ssao in rendererData.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>())
            { ssao.SetActive(false); EditorUtility.SetDirty(ssao); }
            var stageFocus = camera.GetComponent<EndfieldStageDepthOfField>();
            if (stageFocus != null) { stageFocus.subject = subject; stageFocus.enabled = false; EditorUtility.SetDirty(stageFocus); }
            if (profile.TryGet<DepthOfField>(out var urpDoF)) { urpDoF.active = false; EditorUtility.SetDirty(urpDoF); }
            var cameraExtra = camera.GetUniversalAdditionalCameraData();
            cameraExtra.requiresDepthTexture = true; cameraExtra.renderPostProcessing = true;
            UpdateFeatureMap(rendererData);
            rendererData.SetDirty();
            foreach (var value in new UnityEngine.Object[] { contact, dof, cameraExtra, rendererData, profile, aoFeature, dofFeature, transparent }) EditorUtility.SetDirty(value);
            report.originalDoFProfile = AssetDatabase.GetAssetPath(profile160); report.localCapsules = AssetDatabase.GetAssetPath(localCapsules);
            report.originalShLut = AssetDatabase.GetAssetPath(sh); report.originalAbLut = AssetDatabase.GetAssetPath(ab); report.receiverMaterial = AssetDatabase.GetAssetPath(material64);
            report.floor = floor.name; report.urpSsaoDisabled = true; report.urpGaussianDisabled = true;
            report.explicitSubjectFocusAdapter = true; report.explicitAlignedSizeAdapter = true;
            report.nativeAoBoundary = "Exact original capsule integrator PS + AB floor receiver; current skeleton, actual opaque depth, planar floor normal. Fullscreen domain replaces source sphere hull/stencil; only original MenuFloor receives AO; no directional shadow term.";
            report.nativeDoFBoundary = "All original107–117 compute stages on current HDR/depth. Every-frame temporal reset; current dry depth shared with water input. Explicit 64-alignment resample when needed and explicit subject-protecting far transition; no game history/motion or pixel parity claim.";
            return report;
        }
        static ComputeShader Compute(string name)
        {
            var value = AssetDatabase.LoadAssetAtPath<ComputeShader>(Package + "/Runtime/Shaders/" + name);
            if (value == null) throw new InvalidOperationException("Original DoF module missing: " + name); return value;
        }
        static T EnsureFeature<T>(UniversalRendererData renderer, string name) where T : ScriptableRendererFeature
        {
            var matches = renderer.rendererFeatures.OfType<T>().ToArray();
            if (matches.Length > 1) throw new InvalidOperationException("Duplicate capability feature: " + typeof(T).Name);
            var feature = matches.FirstOrDefault();
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<T>(); feature.name = name;
                if (AssetDatabase.Contains(renderer)) AssetDatabase.AddObjectToAsset(feature, renderer);
                renderer.rendererFeatures.Add(feature);
            }
            feature.SetActive(true); return feature;
        }
        static byte[] Verified(string source, int? length, string sha)
        {
            byte[] bytes = File.ReadAllBytes(source);
            using (var algorithm = SHA256.Create())
                if (length.HasValue && bytes.Length != length.Value || BitConverter.ToString(algorithm.ComputeHash(bytes)).Replace("-", "") != sha)
                    throw new InvalidDataException("Original capability source hash/extent mismatch: " + source);
            return bytes;
        }
        static TextAsset ImportBytes(string source, string name, int? length, string sha)
        {
            byte[] bytes = Verified(source, length, sha); string path = Destination + "/" + name;
            if (File.Exists(path) && !File.ReadAllBytes(path).SequenceEqual(bytes)) throw new InvalidDataException("Local source asset already exists with different bytes: " + path);
            if (!File.Exists(path)) File.WriteAllBytes(path, bytes);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<TextAsset>(path) ?? throw new InvalidOperationException("Import failed: " + path);
        }
        static Texture2D ImportLut(string source, string name, string sha)
        {
            byte[] bytes = Verified(source, 1024, sha); string path = Destination + "/" + name;
            var lut = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (lut == null)
            {
                lut = new Texture2D(256, 1, TextureFormat.RGBA32, false, true) { name = Path.GetFileNameWithoutExtension(name),
                    filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0, mipMapBias = 0 };
                lut.LoadRawTextureData(bytes); lut.Apply(false, false); AssetDatabase.CreateAsset(lut, path);
            }
            else if (!lut.isReadable || !lut.GetRawTextureData().SequenceEqual(bytes)) throw new InvalidDataException("Existing original LUT asset differs: " + path);
            return lut;
        }
        static void UpdateFeatureMap(UniversalRendererData renderer)
        {
            var serialized = new SerializedObject(renderer); var map = serialized.FindProperty("m_RendererFeatureMap");
            if (map == null) throw new InvalidOperationException("URP renderer feature map missing.");
            map.arraySize = renderer.rendererFeatures.Count;
            for (int i = 0; i < map.arraySize; i++)
            {
                long id = 0; if (renderer.rendererFeatures[i] != null) AssetDatabase.TryGetGUIDAndLocalFileIdentifier(renderer.rendererFeatures[i], out string _, out id);
                map.GetArrayElementAtIndex(i).longValue = id;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
