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
                { "section.curve", new TextEntry("阴影分布 · 曲线", "Shadow Distribution · Curve") },
                { "section.response", new TextEntry("皮肤配色 · 二维响应", "Skin Color · 2D Response") },
                { "curve.label", new TextEntry("阴影重映射曲线", "Shadow Remap Curve") },
                { "curve.help", new TextEntry("255×1 线性灰度图；烘焙值单调递增，端点固定为 0 和 1。", "255×1 linear data texture; baked values are monotonic, with endpoints pinned to 0 and 1.") },
                { "curve.external", new TextEntry("当前使用外部纹理；创建 Skin Shadow Curve 资产即可使用内置曲线编辑器。", "External texture selected. Create a Skin Shadow Curve asset to use the curve editor.") },
                { "curve.copy", new TextEntry("创建独立可编辑曲线…", "Create Editable Curve Copy…") },
                { "curve.default", new TextEntry("包内默认曲线只读。创建独立副本后编辑，不影响其他材质。", "Package default is read-only. Create a copy to edit without affecting other materials.") },
                { "curve.shared", new TextEntry("编辑此曲线会影响所有引用它的材质；需要独立效果时先创建副本。", "Editing this shared curve affects every material using it. Create a copy for independent edits.") },
                { "curve.linear", new TextEntry("线性", "Linear") },
                { "curve.soft", new TextEntry("柔和", "Soft") },
                { "curve.steps", new TextEntry("三段近似", "Three Bands") },
                { "response.help", new TextEntry("横轴为曲线输出，纵轴为皮肤响应程度；这是明暗配色，非屏幕空间扩散。", "X: remapped grade. Y: skin response weight. Artistic shading; no screen-space diffusion.") },
                { "property.shadowCurveLUT", new TextEntry("阴影曲线 LUT", "Shadow Curve LUT") },
                { "property.skinResponseLUT", new TextEntry("皮肤响应 LUT", "Skin Response LUT") },
                { "property.receiveShadows", new TextEntry("接收阴影", "Receive Shadows") },
                { "property.aoToShadowStrength", new TextEntry("AO 推动阴影", "AO → Shadow Grade") },
                { "property.ssaoToShadowStrength", new TextEntry("SSAO 推动阴影", "SSAO → Shadow Grade") },
                { "property.skinResponseWeight", new TextEntry("皮肤响应程度", "Skin Response Weight") },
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
