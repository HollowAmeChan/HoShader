using HoUrpExtension.CharacterSpecialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.Editor.CharacterSpecialization
{
    internal static class HoCharacterDropShadowEditorSection
    {

        /// <summary>只画参数行：标题、启用开关、折叠状态由 Volume 编辑器（效果浏览器）负责。</summary>
        public static void DrawEffects(SerializedProperty effects, HoCharacterEffectLayout layout)
        {
            int referenceHeight = ReferenceHeight();
            layout.Property(Find(effects, "hairShadowColor"), "投影颜色");
            layout.Property(Find(effects, "hairShadowOpacity"), "投影不透明度");
            var follow = Find(effects, "hairShadowFollowHeadSize");
            layout.Property(follow, "跟随头部大小");
            bool relative = follow?.boolValue == true;
            if (relative)
                layout.Property(Find(effects, "hairShadowReferenceViewHeight"), "基准画高（世界单位）");
            string unit = relative ? "（基准画高 %）" : "（画高 %）";
            layout.HeightPercent(Find(effects, "hairShadowDistancePixels"), "投影距离" + unit, referenceHeight);
            if (!relative)
            {
                layout.Property(Find(effects, "hairShadowDistancePerspectiveStrength"), "投影距离透视衰减");
                layout.Property(Find(effects, "hairShadowDistanceReferenceDepth"), "投影距离参考深度");
                layout.Property(Find(effects, "hairShadowDistanceMinScale"), "投影距离最小倍率");
            }
            layout.Property(Find(effects, "hairShadowAngleDegrees"), "投影角度");
            layout.Property(Find(effects, "hairShadowMainLightInfluence"), "场景主光方向影响度");
            layout.HeightPercent(Find(effects, "hairShadowSoftnessPixels"), "柔化" + unit, referenceHeight);
            layout.HeightPercent(Find(effects, "hairShadowSpreadPixels"), "扩散" + unit, referenceHeight);
            layout.Property(Find(effects, "hairShadowBlendMode"), "混合模式");
        }

        private static int ReferenceHeight()
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
            {
                var renderers = pipeline.rendererDataList;
                int index = 0;
                if (renderers.Length > 1)
                {
                    using var serialized = new SerializedObject(pipeline);
                    index = serialized.FindProperty("m_DefaultRendererIndex")?.intValue ?? 0;
                }
                if (index >= 0 && index < renderers.Length && renderers[index] != null)
                    foreach (var feature in renderers[index].rendererFeatures)
                        if (feature is HoCharacterSpecializationRendererFeature character && character.Settings != null)
                            return Mathf.Max(1, character.Settings.pixelReferenceHeight);
            }
            return 1080;
        }

        private static SerializedProperty Find(SerializedProperty settingsProperty, string relativeName)
        {
            return settingsProperty?.FindPropertyRelative(relativeName);
        }

    }
}
