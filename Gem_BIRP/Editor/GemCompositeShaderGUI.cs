using HoShader.Editor;
using UnityEditor;
using UnityEngine;

namespace HoShader.GemBIRP.Editor
{
    public sealed class GemCompositeShaderGUI : HoShaderGUI
    {
        private static readonly Color MaterialPanelAccent = new Color(0.24f, 0.54f, 0.88f);
        private static readonly Color LightingPanelAccent = new Color(0.20f, 0.68f, 0.57f);
        private static readonly Color SettingsPanelAccent = new Color(0.55f, 0.58f, 0.62f);

        private const string InternalFieldProperty = "_EnableInternalField";
        private const string InternalFieldKeyword = "_GEM_INTERNAL_FIELD";
        private const string MatCapProperty = "_EnableMatCap";
        private const string MatCapKeyword = "_GEM_MATCAP";
        private const string DynamicFibersProperty = "_EnableDynamicFibers";
        private const string DynamicFibersKeyword = "_GEM_DYNAMIC_FIBERS";

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            BeginInspector(materialEditor, properties);
            try
            {
                SynchronizeKeywords();
                DrawPanel("材质组分", "Crystal Gem Composite", MaterialPanelAccent, delegate
                {

                DrawSection("surface", "表面", delegate
                {
                    DrawTexture("_MainTex", "_BaseColor");
                    DrawProperty("_Cutoff");
                    DrawTexture("_MaskTex");
                    DrawTexture("_NormalMap");
                });

                DrawSection("surface-preprocess", "表面预处理", delegate
                {
                    DrawProperties(
                        "_NormalStrength", "_SphericalNormalBlend", "_FresnelPower",
                        "_ColorProcessStrength", "_OuterTint", "_InnerTint", "_ThicknessTintStrength",
                        "_EdgeTint", "_EdgeTintStrength", "_FresnelTintStrength", "_FresnelTintPower");
                });

                DrawKeywordSection(
                    "internal-field",
                    "内部场与发光",
                    InternalFieldProperty,
                    InternalFieldKeyword,
                    delegate
                    {
                        DrawSection("internal-output", "输出", delegate
                        {
                            DrawProperties("_FieldStrength", "_GlowStrength");
                        });

                        DrawSection("volume-sampling", "体积采样", delegate
                        {
                            DrawProperty("_VolumeSpace");
                            DrawVector3("_VolumeOffset");
                            DrawTexture("_VolumeNoise", null, false);
                            DrawProperties("_StepLength", "_FieldStepFade");
                        });

                        DrawSection("noise-shaping", "噪声塑形", delegate
                        {
                            DrawProperties(
                                "_VolumeNoiseScale", "_VolumeMainPower", "_VolumeMainMultiply",
                                "_VolumeSecondaryPower", "_VolumeSecondaryMultiply", "_VolumeSecondaryIntersect",
                                "_FieldMaskPower");
                        });

                        DrawSection("surface-noise", "折射与表面噪声", delegate
                        {
                            DrawProperty("_InternalRayBend");
                            MaterialProperty useSurfaceNoise = DrawProperty("_UseSurfaceNoise");
                            bool disabled = useSurfaceNoise != null
                                && !useSurfaceNoise.hasMixedValue
                                && useSurfaceNoise.floatValue < 0.5f;
                            using (new EditorGUI.DisabledScope(disabled))
                            {
                                DrawTexture("_SurfaceNoise");
                                DrawProperties(
                                    "_SurfaceNoiseScale", "_SurfaceNoiseStrength", "_SurfaceNoiseParallax");
                            }
                        });

                        DrawSection("glow-mask", "辉光遮罩", delegate
                        {
                            DrawTexture("_GlowRamp", "_GlowTint", false);
                            DrawProperties(
                                "_GlowContrast", "_GlowThicknessWeight", "_GlowEdgeWeight", "_GlowFresnelWeight");
                        });
                    });

                DrawKeywordSection(
                    "matcap",
                    "MatCap",
                    MatCapProperty,
                    MatCapKeyword,
                    delegate
                    {
                        DrawTexture("_MatCapTex", "_MatCapColor");
                        DrawProperties("_MatCapStrength", "_MatCapFresnel", "_MatCapBlendMode");
                    });

                DrawKeywordSection(
                    "dynamic-fibers",
                    "动态絮状",
                    DynamicFibersProperty,
                    DynamicFibersKeyword,
                    delegate
                    {
                        DrawSection("fiber-output", "絮状输出", delegate
                        {
                            DrawProperties("_FiberStrength", "_FiberBrightness", "_FiberFresnel");
                        });

                        DrawSection("fiber-flow", "絮状流动", delegate
                        {
                            DrawProperties("_FiberFlowSpeed", "_FiberFlowStrength", "_FiberFlowPhase");
                        });

                        DrawSection("fiber-sampling", "絮状采样", delegate
                        {
                            DrawProperty("_FiberSpace");
                            DrawVector3("_FiberOffset");
                        });

                        DrawSection("fiber-shape", "絮状形态", delegate
                        {
                            DrawProperties("_FiberMode", "_FiberScale", "_FiberDepth", "_FiberSharpness");
                        });

                        DrawSection("fiber-color", "絮状颜色", delegate
                        {
                            DrawProperties("_FiberMainColor", "_FiberSecondaryColor", "_FiberColorVariation");
                        });
                    });

                });

                DrawPanel("光照与反射", "Built-in RP", LightingPanelAccent, delegate
                {
                DrawSection("environment", "环境光", delegate
                {
                    DrawProperty("_EnvironmentStrength");
                });

                DrawSection("direct-light-shadow", "直接光与阴影", delegate
                {
                    DrawProperties(
                        "_DirectLightStrength", "_ShadowStrength", "_ShadowCastStrength",
                        "_ShadowBorder", "_ShadowBlur", "_ShadowReceiveOffset", "_ShadowCasterOffset");
                    DrawTexture("_ShadowRamp", "_ShadowRampStrength", false);
                });

                DrawSection("highlight", "高光", delegate
                {
                    DrawProperties("_HighlightSharpness", "_HighlightStrength", "_HighlightColor");
                });

                DrawSection("reflection", "反射", delegate
                {
                    DrawProperties("_ReflectionStrength", "_ReflectionFresnel", "_ReflectionRoughness");
                });

                });

                DrawPanel("渲染设置", "材质状态", SettingsPanelAccent, delegate
                {
                    DrawProperty("_Cull");
                    DrawStandardMaterialSettings();
                });
            }
            finally
            {
                EndInspector();
            }
        }

        public override void ValidateMaterial(Material material)
        {
            SetKeywordFromProperty(material, InternalFieldProperty, InternalFieldKeyword);
            SetKeywordFromProperty(material, MatCapProperty, MatCapKeyword);
            SetKeywordFromProperty(material, DynamicFibersProperty, DynamicFibersKeyword);
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            ValidateMaterial(material);
        }

        private void SynchronizeKeywords()
        {
            SynchronizeKeyword(InternalFieldProperty, InternalFieldKeyword);
            SynchronizeKeyword(MatCapProperty, MatCapKeyword);
            SynchronizeKeyword(DynamicFibersProperty, DynamicFibersKeyword);
        }
    }
}
