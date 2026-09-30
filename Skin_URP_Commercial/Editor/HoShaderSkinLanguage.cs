using System.Collections.Generic;
using UnityEditor;

namespace HoShader.SkinURP.Editor
{
    /// <summary>
    /// HoShader Skin URP 的编辑器本地化词条表。
    /// 键是稳定的编辑器标识符，永远不用显示文本做查询键。
    ///
    /// 语言偏好沿用 HoShader 家族共用的编辑器首选项键，
    /// 因此在 Gem BIRP 面板里切换中/英后，本包面板会保持同一语言。
    /// </summary>
    internal static class HoShaderSkinLanguage
    {
        private const string LanguagePreferenceKey = "HoShader.GUI.Language.English";

        private struct TextEntry
        {
            public readonly string Chinese;
            public readonly string English;

            public TextEntry(string chinese, string english)
            {
                Chinese = chinese;
                English = english;
            }
        }

        private static readonly Dictionary<string, TextEntry> Texts =
            new Dictionary<string, TextEntry>
            {
                { "panel.specular", new TextEntry("高光与油脂", "Specular & Oil") },
                { "property.smoothnessMap", new TextEntry("皮肤光滑度", "Skin Smoothness") },
                { "property.oilMap", new TextEntry("油脂量", "Oil Amount") },
                { "property.oilWeight", new TextEntry("油脂量", "Oil Amount") },
                { "property.oilSharpness", new TextEntry("油脂锐度", "Oil Sharpness") },
                { "property.specularStrength", new TextEntry("高光强度", "Specular Strength") },
                { "property.specularAA", new TextEntry("高光抗锯齿", "Specular AA") },
                { "panel.shadow", new TextEntry("阴影", "Shadows") },
                { "shadow.resources", new TextEntry("资源", "Assets") },
                { "shadow.palette", new TextEntry("色表", "Palette") },
                { "shadow.natural", new TextEntry("自然", "Natural") },
                { "shadow.soft", new TextEntry("柔和", "Soft") },
                { "shadow.stylized", new TextEntry("风格化", "Stylized") },
                { "shadow.custom", new TextEntry("自定义", "Custom") },
                { "curve.label", new TextEntry("阴影曲线", "Shadow Curve") },
                { "property.shadowCurveLUT", new TextEntry("阴影曲线 LUT", "Shadow Curve LUT") },
                { "property.skinResponseLUT", new TextEntry("皮肤响应 LUT", "Skin Response LUT") },
                { "property.receiveShadows", new TextEntry("接收阴影", "Receive Shadows") },
                { "property.aoToShadowStrength", new TextEntry("AO 推动阴影", "AO → Shadow Grade") },
                { "property.ssaoToShadowStrength", new TextEntry("SSAO 推动阴影", "SSAO → Shadow Grade") },
                { "property.skinResponseWeight", new TextEntry("冷暖配色", "Cool ↔ Warm") },
                { "property.diffuseNormalStrength", new TextEntry("漫反射法线强度", "Diffuse Normal Strength") },
                { "property.skinDebugMode", new TextEntry("分项调试", "Debug View") },
                { "header.skin", new TextEntry("皮肤 · URP", "Skin · URP") },

                { "panel.surface", new TextEntry("表面", "Surface") },
                { "panel.lighting", new TextEntry("光照", "Lighting") },
                { "panel.rendering", new TextEntry("渲染设置", "Rendering Settings") },

                { "section.base", new TextEntry("基础", "Base") },
                { "section.normal", new TextEntry("法线", "Normal") },
                { "section.occlusion", new TextEntry("遮蔽", "Occlusion") },
                { "section.smoothness", new TextEntry("光滑度", "Smoothness") },
                { "section.alpha", new TextEntry("Alpha 裁剪", "Alpha Clip") },
                { "section.advanced", new TextEntry("高级", "Advanced") },

                { "component.rim", new TextEntry("旧版边缘光（默认关闭）", "Legacy Rim (off by default)") },

                { "tooltip.compileComponent", new TextEntry(
                    "编译此组分：关闭后对应代码会从 Shader 变体中移除",
                    "Compile this component: when off, its code is removed from the shader variants") },

                { "property.baseMap", new TextEntry("基础贴图", "Base Map") },
                { "property.baseColor", new TextEntry("基础颜色", "Base Color") },
                { "property.normalMap", new TextEntry("法线贴图", "Normal Map") },
                { "property.normalScale", new TextEntry("法线强度", "Normal Scale") },
                { "property.occlusionMap", new TextEntry("遮蔽贴图", "Occlusion Map") },
                { "property.occlusionStrength", new TextEntry("遮蔽强度", "Occlusion Strength") },
                { "property.smoothness", new TextEntry("光滑度", "Smoothness") },
                { "property.alphaClip", new TextEntry("启用 Alpha 裁剪", "Alpha Clip") },
                { "property.cutoff", new TextEntry("Alpha 裁剪阈值", "Alpha Cutoff") },
                { "property.enableRim", new TextEntry("启用边缘光", "Enable Rim") },
                { "property.rimColor", new TextEntry("边缘光颜色", "Rim Color") },
                { "property.rimPower", new TextEntry("边缘光范围", "Rim Power") },
                { "property.rimIntensity", new TextEntry("边缘光强度", "Rim Intensity") }
            };

        private static readonly Dictionary<string, string> PropertyKeys =
            new Dictionary<string, string>
            {
                { "_SmoothnessMap", "property.smoothnessMap" },
                { "_OilMap", "property.oilMap" },
                { "_OilWeight", "property.oilWeight" },
                { "_OilSharpness", "property.oilSharpness" },
                { "_SpecularStrength", "property.specularStrength" },
                { "_SpecularAA", "property.specularAA" },
                { "_ShadowCurveLUT", "property.shadowCurveLUT" },
                { "_SkinResponseLUT", "property.skinResponseLUT" },
                { "_ReceiveShadows", "property.receiveShadows" },
                { "_AOToShadowStrength", "property.aoToShadowStrength" },
                { "_SSAOToShadowStrength", "property.ssaoToShadowStrength" },
                { "_SkinResponseWeight", "property.skinResponseWeight" },
                { "_DiffuseNormalStrength", "property.diffuseNormalStrength" },
                { "_SkinDebugMode", "property.skinDebugMode" },
                { "_BaseMap", "property.baseMap" },
                { "_BaseColor", "property.baseColor" },
                { "_NormalMap", "property.normalMap" },
                { "_NormalScale", "property.normalScale" },
                { "_OcclusionMap", "property.occlusionMap" },
                { "_OcclusionStrength", "property.occlusionStrength" },
                { "_Smoothness", "property.smoothness" },
                { "_AlphaClip", "property.alphaClip" },
                { "_Cutoff", "property.cutoff" },
                { "_EnableRim", "property.enableRim" },
                { "_RimColor", "property.rimColor" },
                { "_RimPower", "property.rimPower" },
                { "_RimIntensity", "property.rimIntensity" }
            };

        public static bool IsEnglish
        {
            get { return EditorPrefs.GetBool(LanguagePreferenceKey, false); }
        }

        public static void SetEnglish(bool value)
        {
            EditorPrefs.SetBool(LanguagePreferenceKey, value);
        }

        public static string Get(string key)
        {
            TextEntry entry;
            if (!Texts.TryGetValue(key, out entry))
            {
                return key ?? string.Empty;
            }

            return IsEnglish ? entry.English : entry.Chinese;
        }

        public static string GetProperty(string propertyName, string fallback)
        {
            string key;
            return PropertyKeys.TryGetValue(propertyName, out key) ? Get(key) : fallback;
        }
    }
}
