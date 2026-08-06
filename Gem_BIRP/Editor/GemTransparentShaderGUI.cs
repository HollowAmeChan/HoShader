using HoShader.Editor;
using UnityEditor;
using UnityEngine;

namespace HoShader.GemBIRP.Editor
{
    public sealed class GemTransparentShaderGUI : HoShaderGUI
    {
        private static readonly Color MaterialPanelAccent = new Color(0.24f, 0.54f, 0.88f);
        private static readonly Color OpticalPanelAccent = new Color(0.20f, 0.68f, 0.57f);
        private static readonly Color SettingsPanelAccent = new Color(0.55f, 0.58f, 0.62f);

        private const string InternalFieldProperty = "_EnableInternalField";
        private const string InternalFieldKeyword = "_GEM_INTERNAL_FIELD";
        private const string MatCapProperty = "_EnableMatCap";
        private const string MatCapKeyword = "_GEM_MATCAP";
        private const string DynamicFibersProperty = "_EnableDynamicFibers";
        private const string DynamicFibersKeyword = "_GEM_DYNAMIC_FIBERS";
        private const string FireProperty = "_EnableFire";
        private const string FireKeyword = "_GEM_FIRE";

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            BeginInspector(materialEditor, properties);
            try
            {
                SynchronizeKeywords();

                DrawPanel("表面与透明", "Crystal Gem Transparent", MaterialPanelAccent, delegate
                {
                    DrawSection("surface", "表面", delegate
                    {
                        DrawTexture("_MainTex", "_BaseColor");
                        DrawTexture("_MaskTex");
                        DrawTexture("_NormalMap");
                        DrawProperties(
                            "_EdgeMaskStrength", "_EdgeMaskPower", "_EdgeMaskContrast", "_EdgeMaskOffset",
                            "_ThicknessMaskStrength", "_ThicknessMaskPower", "_ThicknessMaskContrast",
                            "_ThicknessMaskOffset", "_ThicknessParallaxStrength");
                    });

                    DrawSection("surface-normals", "表面法线", delegate
                    {
                        DrawProperties("_NormalStrength", "_SphericalNormalBlend", "_FresnelPower");
                    });

                    DrawSection("visibility-refraction", "可见性与折射", delegate
                    {
                        DrawProperties(
                            "_Opacity", "_OpticalBlend", "_BaseTintStrength", "_IOR", "_RefractionStrength",
                            "_RefractionFresnelPower", "_RefractionTint", "_RefractionContrast", "_ChromaticAberration");
                    });
                });

                DrawPanel("内部组分", "按需编译", OpticalPanelAccent, delegate
                {
                    DrawKeywordSection(
                        "internal-field", "内部场与发光", InternalFieldProperty, InternalFieldKeyword, delegate
                        {
                            DrawProperties(
                                "_FieldStrength", "_GlowStrength", "_VolumeSpace", "_VolumeOffset", "_VolumeNoise",
                                "_StepLength", "_FieldStepFade", "_VolumeNoiseScale", "_VolumeMainPower",
                                "_VolumeMainMultiply", "_VolumeSecondaryPower", "_VolumeSecondaryMultiply",
                                "_VolumeSecondaryIntersect", "_FieldMaskPower", "_InternalRayBend", "_UseSurfaceNoise",
                                "_SurfaceNoise", "_SurfaceNoiseScale", "_SurfaceNoiseStrength", "_SurfaceNoiseParallax",
                                "_GlowRamp", "_GlowTint", "_GlowContrast", "_GlowThicknessWeight",
                                "_GlowEdgeWeight", "_GlowFresnelWeight");
                        });

                    DrawKeywordSection(
                        "matcap", "MatCap", MatCapProperty, MatCapKeyword, delegate
                        {
                            DrawTexture("_MatCapTex", "_MatCapColor");
                            DrawProperties("_MatCapStrength", "_MatCapFresnel", "_MatCapBlendMode");
                        });

                    DrawKeywordSection(
                        "dynamic-fibers", "动态絮状", DynamicFibersProperty, DynamicFibersKeyword, delegate
                        {
                            DrawProperties(
                                "_FiberStrength", "_FiberBrightness", "_FiberFresnel", "_FiberFlowSpeed",
                                "_FiberFlowStrength", "_FiberFlowPhase", "_FiberSpace", "_FiberOffset", "_FiberMode",
                                "_FiberScale", "_FiberDepth", "_FiberSharpness", "_FiberMainColor",
                                "_FiberSecondaryColor", "_FiberColorVariation");
                        });

                    DrawKeywordSection(
                        "fire", "火彩", FireProperty, FireKeyword, delegate
                        {
                            DrawProperties(
                                "_FireStrength", "_FireDispersion", "_FireBounces", "_FireSharpness", "_FireThreshold",
                                "_FireSaturation", "_FireFresnelWeight", "_FireScintillation", "_FireFacetScale",
                                "_FireLightStrength", "_FireEnvironmentStrength", "_FireTint");
                        });
                });

                DrawPanel("反射与高光", "BIRP 探针", SettingsPanelAccent, delegate
                {
                    DrawSection("reflection-highlight", "反射与高光", delegate
                    {
                        DrawProperties(
                            "_Smoothness", "_ReflectionStrength", "_ReflectionFresnel", "_ReflectionRoughness",
                            "_ReflectionTint", "_HighlightSharpness", "_HighlightStrength", "_HighlightColor");
                    });

                    DrawSection("double-sided", "双面透明", delegate
                    {
                        DrawProperties("_UseDoubleSidedPass", "_BackfaceWeight");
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
            SetKeywordFromProperty(material, FireProperty, FireKeyword);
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
            SynchronizeKeyword(FireProperty, FireKeyword);
        }
    }
}
