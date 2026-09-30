using UnityEditor;
using UnityEngine;

namespace HoShader.SkinURP.Editor
{
    /// <summary>
    /// `HoShader/Skin/URP/Skin` 的材质面板入口。
    ///
    /// 这里只声明分组与属性顺序，绘制细节全部由 <see cref="HoShaderSkinGUI"/> 提供。
    /// 固定皮肤模型：表面 → 阴影曲线 → 二维响应；可选 Rim 仅为旧骨架兼容。
    /// </summary>
    public sealed class SkinUrpShaderGUI : HoShaderSkinGUI
    {
        private static readonly Color SurfaceAccent = new Color(0.24f, 0.54f, 0.88f);
        private static readonly Color LightingAccent = new Color(0.93f, 0.69f, 0.24f);
        private static readonly Color RenderingAccent = new Color(0.55f, 0.60f, 0.66f);

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            foreach (Object target in materialEditor.targets) SkinMaterialUtility.ValidateMaterial(target as Material);
            BeginInspector(materialEditor, properties);

            DrawInspectorHeader("header.skin");

            DrawPanel("panel.surface", SurfaceAccent, delegate
            {
                DrawSection("base", "section.base", delegate
                {
                    DrawTexture("_BaseMap");
                    DrawProperty("_BaseColor");
                }, true);

                DrawSection("normal", "section.normal", delegate
                {
                    DrawTexture("_NormalMap");
                    DrawProperty("_NormalScale");
                });

                DrawSection("occlusion", "section.occlusion", delegate
                {
                    DrawTexture("_OcclusionMap");
                    DrawProperty("_OcclusionStrength");
                    DrawProperty("_AOToShadowStrength");
                    DrawProperty("_SSAOToShadowStrength");
                });

                DrawSection("smoothness", "section.smoothness", delegate
                {
                    DrawProperty("_Smoothness");
                });

                DrawSection("alpha", "section.alpha", delegate
                {
                    DrawProperty("_AlphaClip");
                    DrawProperty("_Cutoff");
                });
            });

            DrawPanel("panel.lighting", LightingAccent, delegate
            {
                DrawSection("curve", "section.curve", delegate
                {
                    DrawProperty("_ReceiveShadows");
                    DrawProperty("_DiffuseNormalStrength");
                    DrawTexture("_ShadowCurveLUT");
                    SkinShadowCurveEditor.DrawInMaterial(materialEditor, GetProperty("_ShadowCurveLUT"));
                }, true);

                DrawSection("response", "section.response", delegate
                {
                    DrawTexture("_SkinResponseLUT");
                    DrawProperty("_SkinResponseWeight");
                    EditorGUILayout.HelpBox(T("response.help"), MessageType.Info);
                }, true);

                DrawComponentSection("rim", "component.rim", "_EnableRim", "_SKIN_RIM", delegate
                {
                    DrawProperty("_RimColor");
                    DrawProperty("_RimPower");
                    DrawProperty("_RimIntensity");
                });
            });

            DrawPanel("panel.rendering", RenderingAccent, delegate
            {
                DrawProperty("_SkinDebugMode");
                DrawStandardMaterialSettings();
            });

            foreach (Object target in materialEditor.targets) SkinMaterialUtility.ValidateMaterial(target as Material);
            EndInspector();
        }

        public override void ValidateMaterial(Material material)
        {
            SkinMaterialUtility.ValidateMaterial(material);
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            ValidateMaterial(material);
        }
    }
}
