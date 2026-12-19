using System;
using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private void AddSceneLayerSpecificPresetMenuItems(GenericMenu menu, string propertyPath, HoPostEffect effect)
        {
            switch (effect)
            {
                case HoPostEffect.PostLighting:
                    AddPresetMenuItem(menu, propertyPath, effect, "暖色顶光", ApplySceneLayerWarmTopPostLightingPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "中心聚光", ApplySceneLayerCenterPostLightingPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "冷暖 MatCap", ApplySceneLayerMatcapPostLightingPreset);
                    break;
                case HoPostEffect.SkyTyndall:
                    AddPresetMenuItem(menu, propertyPath, effect, "图例默认", ApplySceneLayerReferenceSkyTyndallPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "柔和蓝噪", ApplySceneLayerSoftSkyTyndallPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "半调前景", ApplySceneLayerForegroundSkyTyndallPreset);
                    break;
                case HoPostEffect.EdgeLight:
                    AddPresetMenuItem(menu, propertyPath, effect, "柔和边缘光", ApplySceneLayerSoftEdgeLightPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "锐利轮廓光", ApplySceneLayerSharpEdgeLightPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "外扩高亮", ApplySceneLayerOuterEdgeLightPreset);
                    break;
                case HoPostEffect.Outline:
                    AddPresetMenuItem(menu, propertyPath, effect, "细轮廓", ApplySceneLayerThinOutlinePreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "粗轮廓", ApplySceneLayerThickOutlinePreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "柔和描边", ApplySceneLayerSoftOutlinePreset);
                    break;
                case HoPostEffect.DropShadow:
                    AddPresetMenuItem(menu, propertyPath, effect, "近距离柔影", ApplySceneLayerSoftDropShadowPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "硬投影", ApplySceneLayerHardDropShadowPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "长投影", ApplySceneLayerLongDropShadowPreset);
                    break;
                case HoPostEffect.DepthFog:
                    AddPresetMenuItem(menu, propertyPath, effect, "空气感/远景空气感", ApplySceneLayerDistantAirDepthFogPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "空气感/清晨薄雾", ApplySceneLayerMorningMistDepthFogPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "空气感/黄昏尘雾", ApplySceneLayerDuskHazeDepthFogPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "天气/雨雾", ApplySceneLayerRainFogDepthFogPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "天气/浓雾", ApplySceneLayerHeavyFogDepthFogPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "天气/雪雾", ApplySceneLayerSnowHazeDepthFogPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "高度/深谷高度雾", ApplySceneLayerValleyFogDepthFogPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "高度/云海", ApplySceneLayerCloudSeaDepthFogPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "高度/贴地薄雾", ApplySceneLayerGroundMistDepthFogPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "组合/贴地雾 + 远景霾", ApplySceneLayerHazeAndMistDepthFogPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "风格/夜景霓虹雾", ApplySceneLayerNightNeonFogDepthFogPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "风格/沙漠热霾", ApplySceneLayerDesertHeatHazeDepthFogPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "风格/天空染色", ApplySceneLayerSkyTintDepthFogPreset);
                    break;
                case HoPostEffect.BokehZoomBlur:
                    AddPresetMenuItem(menu, propertyPath, effect, "远景光斑拉伸", ApplySceneLayerFarBokehZoomPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "目标跟焦光斑", ApplySceneLayerTargetBokehZoomPreset);
                    break;
                case HoPostEffect.DepthOfField:
                    AddPresetMenuItem(menu, propertyPath, effect, "Gaussian 远景虚化", ApplySceneLayerGaussianDepthOfFieldPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "Bokeh 人像虚化", ApplySceneLayerBokehDepthOfFieldPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "目标跟焦强景深", ApplySceneLayerTargetDepthOfFieldPreset);
                    break;
            }
        }

        private static void ApplySceneLayerDefaultPreset(SerializedProperty element, HoPostEffect effect)
        {
            // A lighting/look preset must not change which surfaces receive it.
            ResetSceneDefaults(element, effect, resetMask: false);
        }

        private static void ApplySceneLayerSoftEdgeLightPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(1.0f, 0.88f, 0.62f, 1.0f));
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Add);
            SetVector4(element, "parameters0", new Vector4(0.35f, 1.2f, 0.25f, 0.65f));
            SetVector4(element, "parameters1", new Vector4(0.0f, 1.0f, 0.0f, 0.0f));
            SetVector4(element, "parameters2", new Vector4(1.0f, 0.35f, 0.35f, 0.55f));
        }

        private static void ApplySceneLayerSharpEdgeLightPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(0.72f, 0.9f, 1.0f, 1.0f));
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Add);
            SetVector4(element, "parameters0", new Vector4(0.55f, 3.5f, 0.55f, 1.0f));
            SetVector4(element, "parameters1", new Vector4(18.0f, 3.0f, 0.0f, 0.0f));
            SetVector4(element, "parameters2", new Vector4(1.15f, 0.9f, 0.6f, 1.0f));
        }

        private static void ApplySceneLayerOuterEdgeLightPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(1.0f, 0.78f, 0.42f, 1.0f));
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Screen);
            SetVector4(element, "parameters0", new Vector4(0.45f, 2.4f, 0.35f, 0.9f));
            SetVector4(element, "parameters1", new Vector4(-20.0f, 1.0f, 3.0f, 0.55f));
            SetVector4(element, "parameters2", new Vector4(0.75f, 1.0f, 0.5f, 0.85f));
        }

        private static void ApplySceneLayerThinOutlinePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetColor(element, "color", Color.black);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Normal);
            SetVector4(element, "parameters0", new Vector4(0.55f, 0.8f, 0.35f, 0.10f));
            SetVector4(element, "parameters1", new Vector4(0.04f, 0.75f, 0.28f, 0.85f));
        }

        private static void ApplySceneLayerThickOutlinePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetColor(element, "color", Color.black);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Normal);
            SetVector4(element, "parameters0", new Vector4(1.35f, 0.95f, 0.48f, 0.10f));
            SetVector4(element, "parameters1", new Vector4(0.06f, 0.85f, 0.42f, 0.95f));
        }

        private static void ApplySceneLayerSoftOutlinePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(0.04f, 0.06f, 0.1f, 1.0f));
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Normal);
            SetVector4(element, "parameters0", new Vector4(0.95f, 0.65f, 0.35f, 0.12f));
            SetVector4(element, "parameters1", new Vector4(0.18f, 0.70f, 0.34f, 0.65f));
        }

        private static void ApplySceneLayerSoftDropShadowPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(0.0f, 0.0f, 0.0f, 0.55f));
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Multiply);
            SetVector4(element, "parameters0", new Vector4(0.25f, -45.0f, 0.55f, 10.0f));
            SetVector4(element, "parameters1", new Vector4(2.0f, 0.0f, 0.0f, 1.0f));
        }

        private static void ApplySceneLayerHardDropShadowPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(0.0f, 0.0f, 0.0f, 0.78f));
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Multiply);
            SetVector4(element, "parameters0", new Vector4(0.18f, -35.0f, 0.8f, 1.0f));
            SetVector4(element, "parameters1", new Vector4(0.4f, 0.0f, 0.0f, 1.0f));
        }

        private static void ApplySceneLayerLongDropShadowPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(0.0f, 0.0f, 0.0f, 0.68f));
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Multiply);
            SetVector4(element, "parameters0", new Vector4(0.6f, -38.0f, 0.75f, 14.0f));
            SetVector4(element, "parameters1", new Vector4(2.5f, 0.0f, 0.0f, 1.0f));
        }

        private static void ApplySceneLayerFarBokehZoomPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters3", new Vector4(3.0f, 0.0f, 1.5f, 1.0f));
        }

        private static void ApplySceneLayerTargetBokehZoomPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(1.0f, 6.0f, 70.0f, 2.8f));
        }

        private static void ApplySceneLayerGaussianDepthOfFieldPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Normal);
            SetVector4(element, "parameters0", new Vector4(0.0f, 10.0f, 50.0f, 5.6f));
            SetVector4(element, "parameters1", new Vector4(8.0f, 28.0f, 20.0f, 1.0f));
            SetVector4(element, "parameters2", new Vector4(5.0f, 1.0f, 0.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(2.4f, 1.0f, 1.0f, 1.0f));
        }

        private static void ApplySceneLayerBokehDepthOfFieldPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Normal);
            SetVector4(element, "parameters0", new Vector4(1.0f, 6.0f, 70.0f, 2.8f));
            SetVector4(element, "parameters1", new Vector4(6.0f, 20.0f, 34.0f, 1.0f));
            SetVector4(element, "parameters2", new Vector4(6.0f, 0.85f, 0.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(4.0f, 1.45f, 1.2f, 0.9f));
        }

        private static void ApplySceneLayerTargetDepthOfFieldPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Normal);
            SetVector4(element, "parameters0", new Vector4(2.0f, 4.0f, 95.0f, 1.8f));
            SetVector4(element, "parameters1", new Vector4(4.0f, 18.0f, 56.0f, 1.0f));
            SetVector4(element, "parameters2", new Vector4(7.0f, 0.78f, 0.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(6.0f, 1.8f, 1.35f, 0.75f));
        }

        private static void ApplySceneLayerWarmTopPostLightingPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(1.0f, 0.82f, 0.55f, 1.0f));
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Screen);
            SetVector4(element, "parameters0", new Vector4(0.0f, 0.55f, 0.18f, 0.38f));
            SetVector4(element, "parameters1", new Vector4(90.0f, 1.15f, 0.06f, 0.55f));
            SetVector4(element, "parameters2", new Vector4(0.5f, 0.58f, 0.62f, 0.28f));
            SetVector4(element, "parameters3", new Vector4(1.0f, 0.84f, 0.62f, 1.0f));
            SetVector4(element, "parameters4", new Vector4(0.0f, 0.0f, 0.0f, 1.0f));
            SetVector4(element, "parameters5", new Vector4(0.35f, 0.28f, 0.0f, 0.45f));
        }

        private static void ApplySceneLayerCenterPostLightingPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(1.0f, 0.94f, 0.82f, 1.0f));
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Multiply);
            SetVector4(element, "parameters0", new Vector4(1.0f, 0.70f, 0.20f, 0.42f));
            SetVector4(element, "parameters1", new Vector4(0.0f, 0.85f, 0.0f, 0.50f));
            SetVector4(element, "parameters2", new Vector4(0.5f, 0.52f, 0.48f, 0.34f));
            SetVector4(element, "parameters3", new Vector4(1.0f, 0.94f, 0.82f, 1.0f));
            SetVector4(element, "parameters4", new Vector4(0.0f, 0.0f, 0.0f, 1.0f));
            SetVector4(element, "parameters5", new Vector4(0.35f, 0.32f, 0.0f, 0.45f));
        }

        private static void ApplySceneLayerMatcapPostLightingPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(0.72f, 0.86f, 1.0f, 1.0f));
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Screen);
            SetVector4(element, "parameters0", new Vector4(2.0f, 0.48f, 0.24f, 0.34f));
            SetVector4(element, "parameters1", new Vector4(135.0f, 0.9f, 0.0f, 0.72f));
            SetVector4(element, "parameters2", new Vector4(0.5f, 0.5f, 0.5f, 0.2f));
            SetVector4(element, "parameters3", new Vector4(0.72f, 0.86f, 1.0f, 1.0f));
            SetVector4(element, "parameters4", new Vector4(0.0f, 0.0f, 0.0f, 1.0f));
            SetVector4(element, "parameters5", new Vector4(0.45f, 0.24f, 1.0f, 1.25f));
        }

        private static void ApplySceneLayerReferenceSkyTyndallPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
        }

        private static void ApplySceneLayerSoftSkyTyndallPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(1.0f, 0.86f, 0.62f, 1.0f));
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Screen);
            SetVector4(element, "parameters0", new Vector4(0.82f, 6.0f, 1.8f, 1.0f));
            SetVector4(element, "parameters1", new Vector4(0.62f, 1.0f, 0.78f, 2.0f));
            SetVector4(element, "parameters2", new Vector4(0.55f, 0.25f, 0.85f, 0.75f));
            SetVector4(element, "parameters3", new Vector4(0.45f, 0.0f, 1.0f, 1.0f));
            SetVector4(element, "parameters4", new Vector4(0.0f, 1.0f, 90.0f, 0.0f));
            SetVector4(element, "parameters5", new Vector4(0.04f, 1.6f, 0.0f, 0.85f));
        }

        private static void ApplySceneLayerForegroundSkyTyndallPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplySceneLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(1.0f, 0.74f, 0.42f, 1.0f));
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Screen);
            SetVector4(element, "parameters0", new Vector4(0.95f, 7.0f, 1.2f, 1.15f));
            SetVector4(element, "parameters1", new Vector4(0.65f, 1.0f, 0.72f, 2.0f));
            SetVector4(element, "parameters2", new Vector4(0.65f, 0.55f, 1.1f, 0.65f));
            SetVector4(element, "parameters3", new Vector4(0.62f, 0.0f, 1.0f, 1.0f));
            SetVector4(element, "parameters4", new Vector4(0.0f, 1.0f, 90.0f, 1.0f));
            SetVector4(element, "parameters5", new Vector4(0.06f, 1.1f, 1.0f, 0.55f));
        }

    }
}
