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

        private const string InternalFieldProperty = "_EnableInternalCracks";
        private const string InternalFieldKeyword = "_GEM_INTERNAL_CRACKS";
        private const string InternalDetailProperty = "_EnableInternalCracksDetail";
        private const string InternalDetailKeyword = "_GEM_INTERNAL_CRACKS_DETAIL";
        private const string MatCapProperty = "_EnableMatCap";
        private const string MatCapKeyword = "_GEM_MATCAP";
        private const string DynamicFibersProperty = "_EnableInclusions";
        private const string DynamicFibersKeyword = "_GEM_INCLUSIONS";
        private const string FacetNormalProperty = "_EnableFacetNormal";
        private const string FacetNormalKeyword = "_GEM_FACET_NORMAL";

        private static readonly ComponentDefinition InternalFieldComponent = new ComponentDefinition(
            "internal-field",
            "component.internalCracks",
            "description.internalCracks",
            InternalFieldProperty,
            InternalFieldKeyword,
            new ComponentControl("_CrackStrength", 1f, ComponentControlKind.Strength, 1f),
            new ComponentControl("_CrackEmissionStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_CrackStrength", "_CrackStrengthMask", "_CrackEmissionStrength", "_VolumeSpace", "_VolumeOffset",
                "_StepLength", "_FieldStepFade", "_VolumeNoiseScale", "_CrackMainTex", "_VolumeMainPower",
                "_VolumeMainMultiply", "_VolumeSecondaryStrength",
                "_CrackDetailTex", "_EnableInternalCracksDetail",
                "_FieldShapePower", "_InternalRayBend", "_UseSurfaceNoise",
                "_SurfaceNoise", "_SurfaceNoiseScale", "_SurfaceNoiseStrength", "_SurfaceNoiseParallax",
                "_GlowColor0", "_GlowColor1", "_GlowColor2", "_GlowThreshold1", "_GlowThreshold2",
                "_GlowVolumePower", "_GlowContrast", "_GlowThicknessWeight",
                "_GlowEdgeWeight", "_GlowFresnelWeight");

        private static readonly ComponentDefinition MatCapComponent = new ComponentDefinition(
            "matcap",
            "component.matcap",
            "description.matcap",
            MatCapProperty,
            MatCapKeyword,
            new ComponentControl("_MatCapStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_MatCapTex", "_MatCapColor", "_MatCapStrength", "_MatCapStrengthMask", "_MatCapFresnel", "_MatCapBlendMode");

        private static readonly ComponentDefinition DynamicFibersComponent = new ComponentDefinition(
            "dynamic-fibers",
            "component.inclusions",
            "description.inclusions",
            DynamicFibersProperty,
            DynamicFibersKeyword,
            new ComponentControl("_InclusionStrength", 1f, ComponentControlKind.Strength, 0.9f)).WithDefaults(
                "_InclusionStrength", "_InclusionStrengthMask", "_FiberBrightness", "_FiberFresnel", "_FiberFlowSpeed",
                "_FiberFlowStrength", "_FiberFlowPhase", "_FiberSpace", "_FiberOffset", "_FiberMode",
                "_FiberScale", "_FiberDepth", "_FiberSharpness", "_FiberMainColor",
                "_FiberSecondaryColor", "_FiberColorVariation");

        private static readonly ComponentDefinition FacetNormalComponent = new ComponentDefinition(
            "facet-normal",
            "component.facetNormal",
            "description.facetNormal",
            FacetNormalProperty,
            FacetNormalKeyword,
            new ComponentControl("_FacetNormalStrength", 0f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_FacetNormalStrength", "_FacetNormalStrengthMask", "_FacetNormalScale", "_FacetNormalDepth",
                "_FacetNormalEdgeSoftness", "_FacetNormalRandomness", "_FacetNormalSeed");

        private static readonly ComponentDefinition EnvironmentComponent = new ComponentDefinition(
            "environment",
            "component.environment",
            "description.environment",
            null,
            null,
            new ComponentControl("_EnvironmentStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_EnvironmentStrength");

        private static readonly ComponentDefinition DirectLightComponent = new ComponentDefinition(
            "direct-light",
            "component.directLight",
            "description.directLight",
            null,
            null,
            new ComponentControl("_DirectLightStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_DirectLightStrength", "_ShadowStrength", "_ShadowCastStrength", "_ShadowBorder",
                "_ShadowBlur", "_ShadowReceiveOffset", "_ShadowCasterOffset", "_ShadowRamp",
                "_ShadowRampStrength");

        private static readonly ComponentDefinition HighlightComponent = new ComponentDefinition(
            "highlight",
            "component.highlight",
            "description.highlight",
            null,
            null,
            new ComponentControl("_HighlightStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_HighlightSharpness", "_HighlightStrength", "_HighlightStrengthMask", "_HighlightColor");

        private static readonly ComponentDefinition ReflectionComponent = new ComponentDefinition(
            "reflection",
            "component.reflection",
            "description.reflection",
            null,
            null,
            new ComponentControl("_ReflectionStrength", 0.18f, ComponentControlKind.Strength, 0.35f)).WithDefaults(
                "_ReflectionStrength", "_ReflectionStrengthMask", "_ReflectionFresnel", "_ReflectionRoughness");

        private static readonly ComponentDefinition[] Components =
        {
            FacetNormalComponent,
            InternalFieldComponent,
            MatCapComponent,
            DynamicFibersComponent,
            EnvironmentComponent,
            DirectLightComponent,
            HighlightComponent,
            ReflectionComponent
        };

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            BeginInspector(materialEditor, properties);
            try
            {
                SynchronizeKeywords();
                BeginComponentPresetScope(Components);
                DrawInspectorHeader("header.composite");
                DrawPanel("panel.components", "status.composite", MaterialPanelAccent, delegate
                {

                DrawSection("surface", "section.surface", delegate
                {
                    DrawTexture("_MainTex", "_BaseColor");
                    DrawTexture("_OpacityMaskTex", "_Cutoff");
                    DrawTexture("_NormalMap", "_NormalStrength");
                    DrawTexture("_EdgeMaskTex");
                    DrawTexture("_ThicknessMaskTex");
                    DrawTexture("_ParallaxHeightTex", "_ParallaxStrength");
                });

                DrawSection("surface-preprocess", "section.surfacePreprocess", delegate
                {
                    DrawProperties(
                        "_SphericalNormalBlend", "_FresnelPower",
                        "_ColorProcessStrength", "_OuterTint", "_InnerTint", "_ThicknessTintStrength",
                        "_EdgeTint", "_EdgeTintStrength", "_FresnelTintStrength", "_FresnelTintPower");
                });

                DrawComponentSection(FacetNormalComponent, delegate
                {
                    DrawTexture("_FacetNormalStrengthMask", "_FacetNormalStrength");
                    DrawProperties(
                        "_FacetNormalScale", "_FacetNormalDepth",
                        "_FacetNormalEdgeSoftness", "_FacetNormalRandomness", "_FacetNormalSeed");
                });

                DrawComponentSection(
                    InternalFieldComponent,
                    delegate
                    {
                        DrawSection("internal-appearance", "section.internalAppearance", delegate
                        {
                            DrawProperties("_CrackStrength", "_CrackEmissionStrength");
                            DrawProperties(
                                "_GlowColor0", "_GlowColor1", "_GlowColor2",
                                "_GlowThreshold1", "_GlowThreshold2");
                        });

                        DrawSection("internal-structure", "section.internalStructure", delegate
                        {
                            DrawTexture("_CrackMainTex", null, false);
                            DrawProperties(
                                "_VolumeNoiseScale", "_VolumeMainPower", "_VolumeMainMultiply", "_StepLength");
                        });

                        DrawKeywordSection(
                            "internal-detail",
                            "section.internalDetail",
                            InternalDetailProperty,
                            InternalDetailKeyword,
                            delegate
                            {
                                DrawTexture("_CrackDetailTex", null, false);
                                DrawProperty("_VolumeSecondaryStrength");
                            });

                        DrawSection("internal-path", "section.internalPath", delegate
                        {
                            DrawProperty("_VolumeSpace");
                            DrawVector3("_VolumeOffset");
                            DrawProperty("_InternalRayBend");
                        });

                        DrawResettableSection("internal-advanced", "section.advanced", new[]
                        {
                            "_CrackStrengthMask", "_FieldShapePower", "_FieldStepFade", "_GlowVolumePower",
                            "_GlowContrast", "_GlowThicknessWeight", "_GlowEdgeWeight", "_GlowFresnelWeight",
                            "_UseSurfaceNoise", "_SurfaceNoise", "_SurfaceNoiseScale",
                            "_SurfaceNoiseStrength", "_SurfaceNoiseParallax"
                        }, delegate
                        {
                            DrawTexture("_CrackStrengthMask", null, false);
                            DrawProperties("_FieldShapePower", "_FieldStepFade", "_GlowVolumePower", "_GlowContrast");
                            DrawProperties("_GlowThicknessWeight", "_GlowEdgeWeight", "_GlowFresnelWeight");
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
                        }, false);
                    });

                DrawComponentSection(
                    MatCapComponent,
                    delegate
                    {
                        DrawTexture("_MatCapTex", "_MatCapColor");
                        DrawTexture("_MatCapStrengthMask", "_MatCapStrength");
                        DrawProperties("_MatCapFresnel", "_MatCapBlendMode");
                    });

                DrawComponentSection(
                    DynamicFibersComponent,
                    delegate
                    {
                        DrawSection("fiber-output", "section.fiberOutput", delegate
                        {
                            DrawTexture("_InclusionStrengthMask", "_InclusionStrength");
                            DrawProperties("_FiberBrightness", "_FiberFresnel");
                        });

                        DrawSection("fiber-flow", "section.fiberFlow", delegate
                        {
                            DrawProperties("_FiberFlowSpeed", "_FiberFlowStrength", "_FiberFlowPhase");
                        });

                        DrawSection("fiber-sampling", "section.fiberSampling", delegate
                        {
                            DrawProperty("_FiberSpace");
                            DrawVector3("_FiberOffset");
                        });

                        DrawSection("fiber-shape", "section.fiberShape", delegate
                        {
                            DrawProperties("_FiberMode", "_FiberScale", "_FiberDepth", "_FiberSharpness");
                        });

                        DrawSection("fiber-color", "section.fiberColor", delegate
                        {
                            DrawProperties("_FiberMainColor", "_FiberSecondaryColor", "_FiberColorVariation");
                        });
                    });

                });

                DrawPanel("panel.lightingReflection", "status.birp", LightingPanelAccent, delegate
                {
                DrawComponentSection(EnvironmentComponent, delegate
                {
                    DrawProperty("_EnvironmentStrength");
                });

                DrawComponentSection(DirectLightComponent, delegate
                {
                    DrawProperties(
                        "_DirectLightStrength", "_ShadowStrength", "_ShadowCastStrength",
                        "_ShadowBorder", "_ShadowBlur", "_ShadowReceiveOffset", "_ShadowCasterOffset");
                    DrawTexture("_ShadowRamp", "_ShadowRampStrength", false);
                });

                DrawComponentSection(HighlightComponent, delegate
                {
                    DrawTexture("_HighlightStrengthMask", "_HighlightStrength");
                    DrawProperties("_HighlightSharpness", "_HighlightColor");
                });

                DrawComponentSection(ReflectionComponent, delegate
                {
                    DrawTexture("_ReflectionStrengthMask", "_ReflectionStrength");
                    DrawProperties("_ReflectionFresnel", "_ReflectionRoughness");
                });

                });

                DrawPanel("panel.rendering", "status.materialState", SettingsPanelAccent, delegate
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
            NormalizeInternalDetailState(material);
            SetKeywordFromProperty(material, InternalFieldProperty, InternalFieldKeyword);
            SetKeywordFromProperty(material, InternalDetailProperty, InternalDetailKeyword);
            SetKeywordFromProperty(material, MatCapProperty, MatCapKeyword);
            SetKeywordFromProperty(material, DynamicFibersProperty, DynamicFibersKeyword);
            SetKeywordFromProperty(material, FacetNormalProperty, FacetNormalKeyword);
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            ValidateMaterial(material);
        }

        private void SynchronizeKeywords()
        {
            foreach (Object target in MaterialEditor.targets)
            {
                NormalizeInternalDetailState(target as Material);
            }
            SynchronizeKeyword(InternalFieldProperty, InternalFieldKeyword);
            SynchronizeKeyword(InternalDetailProperty, InternalDetailKeyword);
            SynchronizeKeyword(MatCapProperty, MatCapKeyword);
            SynchronizeKeyword(DynamicFibersProperty, DynamicFibersKeyword);
            SynchronizeKeyword(FacetNormalProperty, FacetNormalKeyword);
        }

        private static void NormalizeInternalDetailState(Material material)
        {
            if (material == null
                || !material.HasProperty(InternalFieldProperty)
                || !material.HasProperty(InternalDetailProperty)
                || material.GetFloat(InternalFieldProperty) > 0.5f
                || material.GetFloat(InternalDetailProperty) <= 0.5f)
            {
                return;
            }

            material.SetFloat(InternalDetailProperty, 0f);
            SetKeyword(material, InternalDetailKeyword, false);
            EditorUtility.SetDirty(material);
        }

    }
}
