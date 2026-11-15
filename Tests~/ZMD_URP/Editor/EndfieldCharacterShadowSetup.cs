using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMD.Tests
{
    /// <summary>Explicit local capture-to-current-scene setup, with no scene save.</summary>
    public static class EndfieldCharacterShadowSetup
    {
        [Serializable] sealed class PunctualAudit { public PunctualAtlas punctualAtlas; }
        [Serializable] sealed class PunctualAtlas { public int recordStride; public int[] extent; public PunctualView[] views; }
        [Serializable] sealed class PunctualView { public int shadowIndex; public string raw96Hex; }
        public static void Configure(Camera camera, Transform subject, UniversalRendererData rendererData)
        {
            if (camera == null || subject == null || rendererData == null) throw new ArgumentNullException("Assign current camera, actor and renderer.");
            var overview = UnityEngine.Object.FindFirstObjectByType<EndfieldSourceOverviewCamera>();
            if (overview == null) throw new InvalidOperationException("The recovered source-to-preview basis is missing.");
            string source = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../../ZMD_URP/Research/RawGResolveFixture_20261115/Prepared-v4/CapturedWindows/061736/ps-b3.bin"));
            if (!File.Exists(source)) throw new FileNotFoundException("Original captured role shadow contract missing.", source);
            var receiver = camera.GetComponent<EndfieldCharacterReceiver>();
            if (receiver == null) receiver = camera.gameObject.AddComponent<EndfieldCharacterReceiver>();
            receiver.subject = subject; receiver.roleIndex = 0; receiver.generateReceivers = true;
            Ensure<EndfieldCharacterReceiverRendererFeature>(rendererData, "Endfield current actor classified receivers");
            var component = camera.GetComponent<EndfieldCharacterShadow>();
            if (component == null) component = camera.gameObject.AddComponent<EndfieldCharacterShadow>();
            component.subject = subject;
            component.punctualPublisher = UnityEngine.Object.FindFirstObjectByType<EndfieldPunctualPublisher>();
            if (component.punctualPublisher == null) throw new InvalidOperationException("Original punctual publisher missing.");
            // This b3 fixture stores absolute game-world coordinates around
            // (-300, 300, -300). The exported actor and overview/light DTO use
            // the local actor frame. Keep this capture-specific origin explicit.
            Matrix4x4 capturedWorldToPreview = overview.sourceToPreview
                * Matrix4x4.Translate(new Vector3(300f, -300f, 300f));
            component.SetCapturedRoleContract(File.ReadAllBytes(source), capturedWorldToPreview,
                source + "; captured world anchor (-300,300,-300) to exported actor-local frame");
            string punctualSource = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../../ZMD_URP/Research/NativeDoFRealScenePreparation_20261115/forward-cookie-and-punctual-audit-v1.json"));
            var audit = JsonUtility.FromJson<PunctualAudit>(File.ReadAllText(punctualSource)).punctualAtlas;
            if (audit == null || audit.recordStride != 96 || audit.extent == null || !audit.extent.SequenceEqual(new[] { 6144, 4096 }))
                throw new InvalidDataException("Original punctual atlas contract changed.");
            foreach (var pair in new[] { (slice: 3, record: 944), (slice: 11, record: 945) })
            {
                string hex = audit.views.Single(v => v.shadowIndex == pair.record).raw96Hex;
                if (hex == null || hex.Length != 192) throw new InvalidDataException("Require the exact 96-byte source punctual record.");
                byte[] bytes = Enumerable.Range(0, 96).Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16)).ToArray();
                component.SetCapturedPunctualContract(pair.slice, bytes, punctualSource + "; source shadow record " + pair.record);
            }
            component.punctualExcludedCasters = subject.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.sharedMaterials.Any(m => m != null && m.name == "M_actor_endminf_cloth_02_ZMD")).ToArray();
            if (component.punctualExcludedCasters.Length != 1) throw new InvalidOperationException("Expected the single original cloth02 spot-caster exclusion.");
            component.enableRoleShadows = true; component.enablePunctualShadows = true;
            component.excludeConfiguredCastersForDiagnostics = false;
            component.diagnosticExcludedCasters = subject.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name.Contains("cloth_03")).ToArray();
            component.enabled = true;
            var feature = Ensure<EndfieldCharacterShadowRendererFeature>(rendererData, "Endfield current actor role and Rim cast occlusion");
            feature.settings.nativeResolveShader = Shader.Find("Hidden/HoShader/Endfield/NativeRoleShadowResolve");
            feature.settings.utilityShader = Shader.Find("Hidden/HoShader/Endfield/CharacterShadowUtility");
            if (feature.settings.nativeResolveShader == null || feature.settings.utilityShader == null)
                throw new InvalidOperationException("Character shadow shaders did not import.");
            feature.Create();
            foreach (var legacy in rendererData.rendererFeatures.OfType<EndfieldPunctualVisibilityRendererFeature>())
            {
                // Keep its current-camera depth request, but never let the old
                // all-white policy overwrite the new real caster visibility.
                legacy.settings.occlusion = EndfieldPunctualVisibilityRendererFeature.OcclusionMode.Disabled;
                legacy.settings.publishCameraDepth = true;
                EditorUtility.SetDirty(legacy);
            }
            EditorUtility.SetDirty(component); EditorUtility.SetDirty(receiver); EditorUtility.SetDirty(feature); EditorUtility.SetDirty(rendererData);
            rendererData.SetDirty();
        }
        static T Ensure<T>(UniversalRendererData renderer, string name) where T : ScriptableRendererFeature
        {
            var feature = renderer.rendererFeatures.OfType<T>().SingleOrDefault();
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<T>(); feature.name = name;
                AssetDatabase.AddObjectToAsset(feature, renderer); renderer.rendererFeatures.Add(feature);
            }
            feature.SetActive(true); feature.Create(); return feature;
        }
    }
}
