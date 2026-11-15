using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal.Editor
{
    /// <summary>
    /// Installs the actual URP stage effects in the character's single renderer.
    /// SSAO and Gaussian DoF are explicit URP adapters; the captured native
    /// shadow/VisibilitySH/DoF programs retain their separate evidence boundary.
    /// </summary>
    public static class EndfieldStageEffectsSetup
    {
        public static ScreenSpaceAmbientOcclusion Configure(UniversalRendererData rendererData,
            Camera camera, VolumeProfile profile, Transform subject)
        {
            if (rendererData == null) throw new ArgumentNullException(nameof(rendererData));
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            if (subject == null) throw new ArgumentNullException(nameof(subject));

            EnsureOpaqueCharacterDepth(subject);

            // A renderer created through CreateInstance has no post resources.
            // Volumes alone would then serialize correctly but never run DoF.
            if (rendererData.postProcessData == null)
                rendererData.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                    "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (rendererData.postProcessData == null)
                throw new InvalidOperationException("URP post-processing resources are missing.");

            var ssao = rendererData.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().FirstOrDefault();
            if (ssao == null)
            {
                ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "Endfield stage contact AO (URP)";
                if (AssetDatabase.Contains(rendererData)) AssetDatabase.AddObjectToAsset(ssao, rendererData);
                rendererData.rendererFeatures.Add(ssao);
            }
            // AfterOpaque applies to the composed HDR scene. The original
            // character illumination already contains ambient and intentionally
            // ignores URP's ordinary indirect-light AO multiplier.
            var settings = new SerializedObject(ssao);
            Set(settings, "AfterOpaque", p => p.boolValue = true);
            Set(settings, "Source", p => p.intValue = 0); // Official Depth source; no custom normal producer.
            Set(settings, "NormalSamples", p => p.intValue = 2);
            Set(settings, "AOMethod", p => p.intValue = 1); // Stable interleaved gradient; no external noise asset.
            Set(settings, "Downsample", p => p.boolValue = false);
            Set(settings, "Intensity", p => p.floatValue = 0.4f);
            Set(settings, "Radius", p => p.floatValue = 0.05f);
            Set(settings, "DirectLightingStrength", p => p.floatValue = 0f);
            Set(settings, "Samples", p => p.intValue = 0);
            Set(settings, "BlurQuality", p => p.intValue = 0);
            Set(settings, "Falloff", p => p.floatValue = 8f);
            settings.ApplyModifiedPropertiesWithoutUndo();
            ssao.SetActive(true);
            ssao.Create();
            EditorUtility.SetDirty(ssao);
            UpdateFeatureMap(rendererData);
            rendererData.SetDirty();
            EditorUtility.SetDirty(rendererData);

            if (!profile.TryGet<DepthOfField>(out var depthOfField))
            {
                depthOfField = profile.Add<DepthOfField>(true);
                if (AssetDatabase.Contains(profile)) AssetDatabase.AddObjectToAsset(depthOfField, profile);
            }
            depthOfField.active = true;
            depthOfField.mode.Override(DepthOfFieldMode.Gaussian);
            depthOfField.gaussianMaxRadius.Override(0.65f);
            depthOfField.highQualitySampling.Override(true);

            var volume = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None)
                .FirstOrDefault(v => v.gameObject.scene == camera.gameObject.scene && v.sharedProfile == profile);
            if (volume == null)
            {
                var go = new GameObject("Endfield stage effects (URP adapters)");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, camera.gameObject.scene);
                volume = go.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.sharedProfile = profile;
            }
            volume.enabled = true;
            volume.weight = 1f;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.requiresDepthTexture = true;
            data.volumeLayerMask |= 1 << volume.gameObject.layer;
            var focus = camera.GetComponent<EndfieldStageDepthOfField>();
            if (focus == null) focus = camera.gameObject.AddComponent<EndfieldStageDepthOfField>();
            focus.stageVolume = volume;
            focus.subject = subject;
            focus.enabled = true;
            focus.Apply();
            EditorUtility.SetDirty(depthOfField);
            EditorUtility.SetDirty(profile);
            EditorUtility.SetDirty(volume);
            EditorUtility.SetDirty(data);
            EditorUtility.SetDirty(focus);
            return ssao;
        }

        /// <summary>The native pass list is not an URP depth-prepass contract.
        /// Every visible opaque surface must contribute depth for DoF, AO and Hair rim.</summary>
        public static string[] EnsureOpaqueCharacterDepth(Transform subject)
        {
            var changed = subject.GetComponentsInChildren<Renderer>(true)
                .SelectMany(r => r.sharedMaterials).Where(m => m != null && m.shader != null
                    && m.shader.name == "HoShader/Endfield/URP/Character"
                    && m.HasProperty("_Surface") && m.GetFloat("_Surface") < .5f
                    && !m.GetShaderPassEnabled("DepthOnly")).Distinct().ToArray();
            foreach (var material in changed)
            {
                material.SetShaderPassEnabled("DepthOnly", true);
                EditorUtility.SetDirty(material);
            }
            return changed.Select(AssetDatabase.GetAssetPath).ToArray();
        }

        static void Set(SerializedObject settings, string name, Action<SerializedProperty> apply)
        {
            var property = settings.FindProperty("m_Settings." + name);
            if (property == null) throw new InvalidOperationException("URP 17 SSAO settings are missing: " + name);
            apply(property);
        }

        static void UpdateFeatureMap(UniversalRendererData rendererData)
        {
            // Keep Unity's serialized feature IDs valid across save/reopen and
            // Player builds; adding only to rendererFeatures is insufficient.
            var serialized = new SerializedObject(rendererData);
            var map = serialized.FindProperty("m_RendererFeatureMap");
            if (map == null) throw new InvalidOperationException("URP renderer feature map is unavailable.");
            map.arraySize = rendererData.rendererFeatures.Count;
            for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
            {
                long localId = 0;
                var feature = rendererData.rendererFeatures[i];
                if (feature != null) AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out localId);
                map.GetArrayElementAtIndex(i).longValue = localId;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
