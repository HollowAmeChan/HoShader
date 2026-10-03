using UnityEditor;
using UnityEngine;

namespace HoShader.SkinURP.Editor
{
    /// <summary>
    /// `HoShader/Skin/URP/Skin` 的材质面板入口。
    ///
    /// 这里只声明分组与属性顺序，绘制细节全部由 <see cref="HoShaderSkinGUI"/> 提供。
    /// 固定皮肤模型：表面 → 阴影曲线 → 二维响应；可选 Rim/RimShade 独立编译。
    /// </summary>
    public sealed class SkinUrpShaderGUI : HoShaderSkinGUI
    {
        private static readonly Color SurfaceAccent = new Color(0.24f, 0.54f, 0.88f);
        private static readonly Color LightingAccent = new Color(0.93f, 0.69f, 0.24f);
        private bool showRimAdvanced;
        private bool showRimShadeAdvanced;
        private bool showSpecularAdvanced;
        private bool showShadowResources;
        private bool showShadowAdvanced;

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
                    DrawProperty("_OcclusionStrength");
                });

                DrawSection("alpha", "section.alpha", delegate
                {
                    DrawProperty("_AlphaClip");
                    DrawProperty("_Cutoff");
                });
            });

            DrawPanel("panel.specular", SurfaceAccent, delegate
            {
                DrawTexture("_SmoothnessMap", "_Smoothness");
                DrawTexture("_OilMap", "_OilWeight");
                DrawProperty("_OilSharpness");
                showSpecularAdvanced = EditorGUILayout.Foldout(showSpecularAdvanced, T("section.advanced"), true);
                if (showSpecularAdvanced)
                {
                    DrawProperty("_SpecularStrength");
                    DrawProperty("_SpecularAA");
                }
            });

            DrawPanel("panel.shadow", LightingAccent, delegate
            {
                SkinShadowCurveEditor.DrawInMaterial(materialEditor);
                DrawPalettePreset();
                DrawProperty("_SkinResponseWeight");
                DrawTexture("_OcclusionMap", "_AOToShadowStrength");
                DrawProperty("_ReceiveShadows");
                using (new EditorGUILayout.HorizontalScope())
                {
                    showShadowAdvanced = EditorGUILayout.Foldout(showShadowAdvanced, T("section.advanced"), true);
                    if (GUILayout.Button(T("shadow.resources"), EditorStyles.miniButton, GUILayout.Width(52))) showShadowResources = !showShadowResources;
                }
                if (showShadowAdvanced)
                {
                    DrawProperty("_DiffuseNormalStrength");
                    DrawProperty("_SSAOToShadowStrength");
                }
                if (showShadowResources)
                {
                    var texture = GetProperty("_ShadowCurveLUT");
                    using (new EditorGUI.DisabledScope(true))
                        EditorGUILayout.ObjectField(T("property.shadowCurveLUT"), texture.textureValue, typeof(Texture), false);
                    DrawTexture("_SkinResponseLUT");
                }
            });

            DrawPanel("panel.edge", LightingAccent, delegate
            {
                DrawComponentSection("rim", "component.rim", "_EnableRim", "_SKIN_RIM", delegate
                {
                    DrawTexture("_RimMask", "_RimIntensity");
                    DrawProperty("_RimColor");
                    DrawProperty("_RimBorder");
                    DrawProperty("_RimBlur");
                    showRimAdvanced = EditorGUILayout.Foldout(showRimAdvanced, T("section.advanced"), true);
                    if (showRimAdvanced)
                    {
                        DrawProperties("_RimPower", "_RimNormalStrength", "_RimLighting", "_RimDirectionStrength", "_RimDirectionRange", "_RimShadowInfluence", "_RimAlbedoMix");
                        DrawProperties("_RimBackColor", "_RimBackIntensity", "_RimBackBorder", "_RimBackBlur", "_RimBackRange", "_RimThicknessInfluence");
                    }
                });
                DrawComponentSection("rimshade", "component.rimshade", "_EnableRimShade", "_SKIN_RIMSHADE", delegate
                {
                    DrawTexture("_RimShadeMask", "_RimShadeIntensity");
                    DrawProperty("_RimShadeColor");
                    DrawProperty("_RimShadeBorder");
                    DrawProperty("_RimShadeBlur");
                    showRimShadeAdvanced = EditorGUILayout.Foldout(showRimShadeAdvanced, T("section.advanced"), true);
                    if (showRimShadeAdvanced) DrawProperties("_RimShadePower", "_RimShadeNormalStrength", "_RimShadeThicknessInfluence");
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

        private void DrawPalettePreset()
        {
            MaterialProperty property = GetProperty("_SkinResponseLUT");
            MaterialProperty custom = GetProperty("_ShadowPaletteCustom");
            int presetCount = SkinLutAssets.PaletteNames.Length;
            int selected = presetCount;
            string current = AssetDatabase.GetAssetPath(property.textureValue);
            for (int i = 0; i < SkinLutAssets.PaletteNames.Length; i++)
                if (custom.floatValue < 0.5f && current == SkinLutAssets.PalettePath(i)) selected = i;
            var labels = new string[presetCount + 1];
            for (int i = 0; i < presetCount; i++)
                labels[i] = T("shadow." + SkinLutAssets.PaletteNames[i].ToLowerInvariant());
            labels[presetCount] = T("shadow.custom");
            EditorGUI.showMixedValue = property.hasMixedValue || custom.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            int next = EditorGUILayout.Popup(T("shadow.palette"), selected, labels);
            if (EditorGUI.EndChangeCheck())
            {
                if (next < presetCount)
                {
                    MaterialEditor.RegisterPropertyChangeUndo("Change Shadow Palette");
                    custom.floatValue = 0;
                    property.textureValue = AssetDatabase.LoadAssetAtPath<Texture2D>(SkinLutAssets.PalettePath(next));
                }
                else
                {
                    MaterialEditor.RegisterPropertyChangeUndo("Use Custom Shadow Palette");
                    custom.floatValue = 1;
                    property.textureValue = null;
                    showShadowResources = true;
                }
            }
            EditorGUI.showMixedValue = false;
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
