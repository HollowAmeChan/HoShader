using System.Collections.Generic;
using HoShader.Editor;
using UnityEditor;
using UnityEngine;

namespace HoShader.GemBIRP.Editor
{
    public sealed class GemTransparentShaderGUI : HoShaderGUI
    {
        private static readonly Color MaterialPanelAccent = new Color(0.24f, 0.54f, 0.88f);
        private static readonly Color OpticalPanelAccent = new Color(0.20f, 0.68f, 0.57f);
        private static readonly Color LightingPanelAccent = new Color(0.86f, 0.54f, 0.20f);
        private static readonly Color SettingsPanelAccent = new Color(0.55f, 0.58f, 0.62f);

        private const string InternalFieldProperty = "_EnableInternalCracks";
        private const string InternalFieldKeyword = "_GEM_INTERNAL_CRACKS";
        private const string InternalDetailProperty = "_EnableInternalCracksDetail";
        private const string InternalDetailKeyword = "_GEM_INTERNAL_CRACKS_DETAIL";
        private const string MatCapProperty = "_EnableMatCap";
        private const string MatCapKeyword = "_GEM_MATCAP";
        private const string FlakeProperty = "_EnableFlake";
        private const string FlakeKeyword = "_GEM_FLAKE";
        private const string DynamicFibersProperty = "_EnableInclusions";
        private const string DynamicFibersKeyword = "_GEM_INCLUSIONS";
        private const string FireProperty = "_EnableFireEmission";
        private const string FireKeyword = "_GEM_FIRE_EMISSION";
        private const string InternalFireProperty = "_EnableFireInternal";
        private const string InternalFireKeyword = "_GEM_FIRE_INTERNAL";
        private const string CausticsProperty = "_EnableCaustics";
        private const string CausticsKeyword = "_GEM_CAUSTICS";
        private const string RefractionProperty = "_EnableRefraction";
        private const string RefractionKeyword = "_GEM_REFRACTION";
        private const string RefractionDispersionProperty = "_EnableRefractionDispersion";
        private const string RefractionDispersionKeyword = "_GEM_REFRACTION_DISPERSION";
        private const string RefractionBlurProperty = "_EnableRefractionBlur";
        private const string RefractionBlurKeyword = "_GEM_REFRACTION_BLUR";
        private const string FacetNormalProperty = "_EnableFacetNormal";
        private const string FacetNormalKeyword = "_GEM_FACET_NORMAL";
        private const string OutlineProperty = "_EnableOutline";
        private const string OutlineKeyword = "_GEM_OUTLINE";
        private const string BackfacePassName = "BackfaceTransparent";
        private const string OutlinePassName = "Outline";
        private const string ShadowCasterPassName = "ShadowCaster";

        private static readonly ComponentDefinition InternalFieldComponent = new ComponentDefinition(
            "internal-field",
            "component.internalField",
            InternalFieldProperty,
            InternalFieldKeyword,
            new ComponentControl("_CrackStrength", 1f, ComponentControlKind.Strength, 1f),
            new ComponentControl("_CrackEmissionStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_CrackStrength", "_CrackStrengthMask", "_CrackEmissionStrength", "_VolumeSpace", "_VolumeOffset", "_VolumeStretch",
                "_StepLength", "_FieldStepFade", "_VolumeNoiseScale", "_CrackMainTex", "_VolumeMainPower",
                "_VolumeMainMultiply", "_VolumeSecondaryStrength",
                "_CrackDetailTex", "_EnableInternalCracksDetail",
                "_FieldShapePower", "_InternalRayBend", "_UseSurfaceNoise",
                "_SurfaceNoise", "_SurfaceNoiseScale", "_SurfaceNoiseStrength", "_SurfaceNoiseParallax",
                "_GlowColor0", "_GlowColor1", "_GlowColor2", "_GlowThreshold1", "_GlowThreshold2",
                "_GlowVolumePower", "_GlowContrast", "_GlowEdgeWeight", "_GlowFresnelWeight");

        private static readonly ComponentDefinition MatCapComponent = new ComponentDefinition(
            "matcap",
            "component.matcap",
            MatCapProperty,
            MatCapKeyword,
            new ComponentControl("_MatCapStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_MatCapTex", "_MatCapColor", "_MatCapStrength", "_MatCapStrengthMask", "_MatCapBlendMode");

        private static readonly ComponentDefinition FlakeComponent = new ComponentDefinition(
            "flake",
            "component.flake",
            FlakeProperty,
            FlakeKeyword,
            new ComponentControl("_FlakeStrength", 0f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_FlakeStrength", "_FlakeSizeFront", "_FlakeSizeBack", "_FlakeShear",
                "_FlakeBrighten", "_FlakeDarken", "_FlakeTwinkle", "_FlakeNormalBlend");

        private static readonly ComponentDefinition DynamicFibersComponent = new ComponentDefinition(
            "dynamic-fibers",
            "component.inclusions",
            DynamicFibersProperty,
            DynamicFibersKeyword,
            new ComponentControl("_InclusionStrength", 0.75f, ComponentControlKind.Strength, 0.9f)).WithDefaults(
                "_InclusionStrength", "_InclusionStrengthMask", "_FiberBrightness", "_FiberFresnel", "_FiberFlowSpeed",
                "_FiberFlowStrength", "_FiberFlowPhase", "_FiberSpace", "_FiberOffset", "_FiberMode",
                "_FiberScale", "_FiberDepth", "_FiberSharpness", "_FiberMainColor",
                "_FiberSecondaryColor", "_FiberColorVariation");

        private static readonly ComponentDefinition FireComponent = new ComponentDefinition(
            "fire",
            "component.fire",
            FireProperty,
            FireKeyword,
            new ComponentControl("_FireEmissionStrength", 0f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_FireEmissionStrength", "_FireStrengthMask", "_FireEmissionRamp", "_FireEmissionColor",
                "_FireSaturation", "_FireHueOffset",
                "_FireFacetStrength", "_FireFacetColorVariation", "_FireSharpness", "_FireThreshold",
                InternalFireProperty, "_FireInternalStrength", "_FireDispersion", "_FireBounces", "_FireFacetScale",
                "_FireEnvironmentStrength", "_FireInternalSceneStrength", "_FireInternalThreshold", "_FireInternalSoftness",
                "_FireHighlightStrength", "_FireLightStrength", "_FireHighlightSharpness",
                "_FireHighlightThreshold",
                "_FireSparkleStrength", "_FireSparkleAngularSize", "_FireSparkleScale",
                "_FireSparkleDensity", "_FireSparklePolygonInset", "_FireSparklePolygonSoftness",
                "_FireSparkleColorVariation", "_FireScintillation", "_FireSparkleSpeed");

        private static readonly ComponentDefinition CausticsComponent = new ComponentDefinition(
            "caustics",
            "component.caustics",
            CausticsProperty,
            CausticsKeyword,
            new ComponentControl("_CausticsStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_CausticsStrength", "_CausticsStrengthMask", "_CausticsRamp", "_CausticsColor",
                "_CausticsScale", "_CausticsSharpness", "_CausticsThreshold", "_CausticsFlowSpeed",
                "_CausticsLightInfluence");

        private static readonly ComponentDefinition RefractionComponent = new ComponentDefinition(
            "refraction",
            "component.refraction",
            RefractionProperty,
            RefractionKeyword,
            new ComponentControl("_EnableRefraction", 1f, ComponentControlKind.Toggle, 1f)).WithDefaults(
                "_EnableRefraction", "_BaseTintStrength", "_IOR", "_RefractionDistortion",
                "_RefractionFresnelPower", "_RefractionTint", "_RefractionContrast",
                RefractionDispersionProperty, "_ChromaticAberration",
                RefractionBlurProperty, "_RefractionBlur", "_RefractionBlurRadius");

        private static readonly ComponentDefinition FacetNormalComponent = new ComponentDefinition(
            "facet-normal",
            "component.facetNormal",
            FacetNormalProperty,
            FacetNormalKeyword,
            new ComponentControl("_FacetNormalStrength", 0f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_FacetNormalStrength", "_FacetNormalStrengthMask", "_FacetNormalScale", "_FacetNormalDepth",
                "_FacetNormalEdgeSoftness", "_FacetNormalRandomness", "_FacetNormalSeed");

        private static readonly ComponentDefinition DoubleSidedComponent = new ComponentDefinition(
            "double-sided",
            "component.doubleSided",
            null,
            null,
            new ComponentControl("_BackfaceStrength", 0.35f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_BackfaceStrength", "_BackfaceContrast", "_BackfacePreview");

        private static readonly ComponentDefinition OutlineComponent = new ComponentDefinition(
            "outline",
            "component.outline",
            OutlineProperty,
            OutlineKeyword,
            new ComponentControl("_OutlineWidth", 0.006f, ComponentControlKind.Strength, 0.012f)).WithDefaults(
                OutlineProperty, "_OutlineMaskTex", "_OutlineWidth", "_OutlineColor", "_OutlineAngleCorrection", "_OutlineVertexColorMode",
                "_OutlineMainColorMix", "_OutlineLightColorMix", "_OutlineLightStrength", "_OutlineShadowReceive");

        private static readonly ComponentDefinition BodyLightingComponent = new ComponentDefinition(
            "body-lighting",
            "component.bodyLighting",
            null,
            null,
            new ComponentControl("_BodyLightingStrength", 0.65f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_BodyLightingStrength", "_BodyAmbientStrength");

        private static readonly ComponentDefinition FillLightComponent = new ComponentDefinition(
            "fill-light-1",
            "component.fillLight1",
            null,
            null,
            new ComponentControl("_FillLightStrength", 0.12f, ComponentControlKind.Strength, 0.28f)).WithDefaults(
                "_FillLightStrength", "_FillLightColor", "_FillLightViewRotation",
                "_FillLightThreshold", "_FillLightSharpness");

        private static readonly ComponentDefinition FillLight2Component = new ComponentDefinition(
            "fill-light-2",
            "component.fillLight2",
            null,
            null,
            new ComponentControl("_FillLight2Strength", 0.12f, ComponentControlKind.Strength, 0.28f)).WithDefaults(
                "_FillLight2Strength", "_FillLight2Color", "_FillLight2ViewRotation",
                "_FillLight2Threshold", "_FillLight2Sharpness");

        private static readonly ComponentDefinition ReflectionComponent = new ComponentDefinition(
            "reflection",
            "component.reflection",
            null,
            null,
            new ComponentControl("_ReflectionStrength", 0.35f, ComponentControlKind.Strength, 0.5f)).WithDefaults(
                "_Smoothness", "_ReflectionStrength", "_ReflectionStrengthMask", "_ReflectionRoughness", "_ReflectionTint");

        private static readonly ComponentDefinition HighlightComponent = new ComponentDefinition(
            "highlight",
            "component.highlight",
            null,
            null,
            new ComponentControl("_HighlightStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_HighlightSharpness", "_HighlightStrength", "_HighlightStrengthMask", "_HighlightColor");

        private static readonly ComponentDefinition[] Components =
        {
            FacetNormalComponent,
            InternalFieldComponent,
            MatCapComponent,
            FlakeComponent,
            DynamicFibersComponent,
            CausticsComponent,
            FireComponent,
            RefractionComponent,
            DoubleSidedComponent,
            OutlineComponent,
            BodyLightingComponent,
            FillLightComponent,
            FillLight2Component,
            ReflectionComponent,
            HighlightComponent
        };

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            BeginInspector(materialEditor, properties);
            try
            {
                SynchronizeKeywords();
                BeginComponentPresetScope(Components);
                DrawInspectorHeader("header.transparent");

                DrawPanel("panel.surface", MaterialPanelAccent, delegate
                {
                    DrawSection("surface", "section.surface", delegate
                    {
                        DrawTexture("_MainTex", "_BaseColor");
                        DrawTexture("_OpacityMaskTex");
                        DrawTexture("_NormalMap", "_NormalStrength");
                        DrawProperty("_SphericalNormalBlend");
                    });

                    DrawComponentSection(FacetNormalComponent, delegate
                    {
                        DrawTexture("_FacetNormalStrengthMask", "_FacetNormalStrength");
                        DrawProperties(
                            "_FacetNormalScale", "_FacetNormalDepth",
                            "_FacetNormalEdgeSoftness", "_FacetNormalRandomness", "_FacetNormalSeed");
                    });

                });

                DrawPanel("panel.transparency", OpticalPanelAccent, delegate
                {

                    DrawComponentSection(RefractionComponent, delegate
                    {
                        DrawProperties(
                            "_IOR", "_RefractionDistortion",
                            "_BaseTintStrength", "_RefractionTint", "_RefractionContrast");
                        DrawRefractionFeatureControls();
                    });

                    DrawComponentSection(DoubleSidedComponent, delegate
                    {
                        DrawProperties("_BackfaceStrength", "_BackfaceContrast", "_BackfacePreview");
                    });
                });

                DrawPanel("panel.optics", OpticalPanelAccent, delegate
                {
                    DrawComponentSection(InternalFieldComponent, delegate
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
                                DrawIndexedPopup(
                                    "_VolumeSpace",
                                    new[] { T("enum.world"), T("enum.local"), T("enum.localOneToOne") },
                                    T("property.volumeSpace"));
                                DrawVector3("_VolumeOffset");
                                DrawVector3("_VolumeStretch");
                                DrawProperty("_InternalRayBend");
                            });

                            DrawResettableSection("internal-advanced", "section.advanced", new[]
                            {
                                "_CrackStrengthMask", "_FieldShapePower", "_FieldStepFade", "_GlowVolumePower",
                                "_GlowContrast",
                                "_UseSurfaceNoise", "_SurfaceNoise", "_SurfaceNoiseScale",
                                "_SurfaceNoiseStrength", "_SurfaceNoiseParallax"
                            }, delegate
                            {
                                DrawTexture("_CrackStrengthMask", null, false);
                                DrawProperties("_FieldShapePower", "_FieldStepFade", "_GlowVolumePower", "_GlowContrast");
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

                    DrawComponentSection(MatCapComponent, delegate
                        {
                            DrawTexture("_MatCapTex", "_MatCapColor");
                            DrawTexture("_MatCapStrengthMask", "_MatCapStrength");
                            DrawIndexedPopup(
                                "_MatCapBlendMode",
                                new[] { T("enum.add"), T("enum.multiply"), T("enum.screen") },
                                T("property.matcapBlendMode"));
                        });

                    DrawComponentSection(FlakeComponent, delegate
                    {
                        DrawProperties(
                            "_FlakeStrength", "_FlakeSizeFront", "_FlakeSizeBack", "_FlakeShear",
                            "_FlakeBrighten", "_FlakeDarken", "_FlakeTwinkle", "_FlakeNormalBlend");
                    });

                    DrawComponentSection(DynamicFibersComponent, delegate
                    {
                        DrawResettableSection(
                            "fiber-output",
                            "section.output",
                            new[]
                            {
                                "_InclusionStrengthMask", "_InclusionStrength",
                                "_FiberBrightness"
                            },
                            delegate
                            {
                                DrawTexture("_InclusionStrengthMask", "_InclusionStrength");
                                DrawProperty("_FiberBrightness");
                            });
                        DrawResettableSection(
                            "fiber-flow",
                            "section.fiberFlow",
                            new[] { "_FiberFlowSpeed", "_FiberFlowStrength", "_FiberFlowPhase" },
                            delegate
                            {
                                DrawProperties("_FiberFlowSpeed", "_FiberFlowStrength", "_FiberFlowPhase");
                            });
                        DrawResettableSection(
                            "fiber-sampling",
                            "section.fiberSampling",
                            new[] { "_FiberSpace", "_FiberOffset" },
                            delegate
                            {
                                DrawIndexedPopup(
                                    "_FiberSpace",
                                    new[] { T("enum.world"), T("enum.local"), T("enum.localOneToOne") },
                                    T("property.fiberSpace"));
                                DrawVector3("_FiberOffset");
                            });
                        DrawResettableSection(
                            "fiber-shape",
                            "section.fiberShape",
                            new[] { "_FiberMode", "_FiberScale", "_FiberDepth", "_FiberSharpness" },
                            delegate
                            {
                                DrawIndexedPopup(
                                    "_FiberMode",
                                    new[] { T("enum.marble"), T("enum.veins") },
                                    T("property.fiberMode"));
                                DrawProperties("_FiberScale", "_FiberDepth", "_FiberSharpness");
                            });
                        DrawResettableSection(
                            "fiber-color",
                            "section.fiberColor",
                            new[] { "_FiberMainColor", "_FiberSecondaryColor", "_FiberColorVariation" },
                            delegate
                            {
                                DrawProperties("_FiberMainColor", "_FiberSecondaryColor", "_FiberColorVariation");
                            });
                    });

                    DrawComponentSection(CausticsComponent, delegate
                        {
                            DrawResettableSection(
                                "caustics-output",
                                "section.output",
                                new[]
                                {
                                    "_CausticsStrengthMask", "_CausticsStrength", "_CausticsColor",
                                    "_CausticsLightInfluence", "_CausticsRamp"
                                },
                                delegate
                                {
                                    DrawTexture("_CausticsStrengthMask", "_CausticsStrength");
                                    DrawProperties("_CausticsColor", "_CausticsLightInfluence");
                                    DrawTexture("_CausticsRamp", null, false);
                                });
                            DrawResettableSection(
                                "caustics-shape",
                                "section.causticsShape",
                                new[]
                                {
                                    "_CausticsScale", "_CausticsSharpness", "_CausticsThreshold",
                                    "_CausticsFlowSpeed"
                                },
                                delegate
                                {
                                    DrawProperties(
                                        "_CausticsScale", "_CausticsSharpness", "_CausticsThreshold",
                                        "_CausticsFlowSpeed");
                                });
                        });

                    DrawComponentSection(FireComponent, delegate
                        {
                            DrawSection("fire-common", "section.fireCommon", delegate
                            {
                                DrawTexture("_FireStrengthMask", "_FireEmissionStrength");
                                DrawProperties("_FireEmissionColor", "_FireSaturation", "_FireHueOffset");
                                DrawTexture("_FireEmissionRamp", null, false);
                            }, true);

                            DrawSection("fire-facet", "section.fireFacet", delegate
                            {
                                DrawProperties(
                                    "_FireFacetStrength", "_FireFacetColorVariation", "_FireSharpness",
                                    "_FireThreshold");
                            });

                            DrawSection("fire-highlight", "section.fireHighlight", delegate
                            {
                                DrawProperties(
                                    "_FireHighlightStrength", "_FireLightStrength", "_FireHighlightSharpness",
                                        "_FireHighlightThreshold");
                            });

                            DrawKeywordSection(
                                "fire-internal",
                                "section.fireRefraction",
                                InternalFireProperty,
                                InternalFireKeyword,
                                delegate
                                {
                                    DrawProperties(
                                        "_FireInternalStrength", "_FireDispersion", "_FireBounces", "_FireFacetScale",
                                        "_FireEnvironmentStrength", "_FireInternalSceneStrength",
                                        "_FireInternalThreshold", "_FireInternalSoftness");
                                });

                    DrawSection("fire-sparkle", "section.fireSparkle", delegate
                    {
                        DrawProperties(
                            "_FireSparkleStrength", "_FireSparkleAngularSize",
                            "_FireSparkleScale", "_FireSparkleDensity",
                            "_FireSparklePolygonInset", "_FireSparklePolygonSoftness",
                            "_FireSparkleColorVariation",
                            "_FireScintillation", "_FireSparkleSpeed");
                    });
                });
                });

                DrawPanel("panel.lighting", LightingPanelAccent, delegate
                {
                    DrawComponentSection(BodyLightingComponent, delegate
                    {
                        DrawProperties("_BodyLightingStrength", "_BodyAmbientStrength");
                    });

                    DrawSection("shadows", "section.shadows", delegate
                    {
                        DrawProperties(
                            "_ShadowReceiveStrength", "_EnableShadowCaster", "_ShadowCasterCutoff");
                    }, true);

                    DrawComponentSection(FillLightComponent, delegate
                    {
                        DrawProperties("_FillLightStrength", "_FillLightColor");
                        DrawProperties(
                            "_FillLightViewRotation", "_FillLightThreshold", "_FillLightSharpness");
                    });

                    DrawComponentSection(FillLight2Component, delegate
                    {
                        DrawProperties("_FillLight2Strength", "_FillLight2Color");
                        DrawProperties(
                            "_FillLight2ViewRotation", "_FillLight2Threshold", "_FillLight2Sharpness");
                    });

                    DrawComponentSection(ReflectionComponent, delegate
                    {
                        DrawTexture("_ReflectionStrengthMask", "_ReflectionStrength");
                        DrawProperties(
                            "_Smoothness", "_ReflectionRoughness",
                            "_ReflectionTint");
                    });

                    DrawComponentSection(HighlightComponent, delegate
                    {
                        DrawTexture("_HighlightStrengthMask", "_HighlightStrength");
                        DrawProperties("_HighlightSharpness", "_HighlightColor");
                    });

                });

                DrawPanel("panel.rendering", SettingsPanelAccent, delegate
                {
                    DrawComponentSection(OutlineComponent, delegate
                    {
                        DrawTexture("_OutlineMaskTex", "_OutlineWidth");
                        DrawProperties(
                            "_OutlineColor", "_OutlineAngleCorrection", "_OutlineMainColorMix",
                            "_OutlineLightColorMix", "_OutlineLightStrength", "_OutlineShadowReceive");
                        DrawIndexedPopup(
                            "_OutlineVertexColorMode",
                            new[] { T("enum.none"), T("enum.vertexR"), T("enum.vertexRGBA") },
                            T("property.outlineVertexColorMode"));
                    });
                    DrawStandardMaterialSettings();
                });

                SynchronizeMaterialPassStates();
            }
            finally
            {
                EndInspector();
            }
        }

        public override void ValidateMaterial(Material material)
        {
            NormalizeInternalDetailState(material);
            EnsureBackfacePassEnabled(material);
            NormalizeShadowCasterPassState(material);
            SetKeywordFromProperty(material, InternalFieldProperty, InternalFieldKeyword);
            SetKeywordFromProperty(material, InternalDetailProperty, InternalDetailKeyword);
            SetKeywordFromProperty(material, MatCapProperty, MatCapKeyword);
            SetKeywordFromProperty(material, FlakeProperty, FlakeKeyword);
            SetKeywordFromProperty(material, DynamicFibersProperty, DynamicFibersKeyword);
            SetKeywordFromProperty(material, FireProperty, FireKeyword);
            SetKeywordFromProperty(material, InternalFireProperty, InternalFireKeyword);
            SetKeywordFromProperty(material, CausticsProperty, CausticsKeyword);
            SetKeywordFromProperty(material, RefractionProperty, RefractionKeyword);
            SetKeywordFromProperty(material, RefractionDispersionProperty, RefractionDispersionKeyword);
            SetKeywordFromProperty(material, RefractionBlurProperty, RefractionBlurKeyword);
            SetKeywordFromProperty(material, FacetNormalProperty, FacetNormalKeyword);
            SetKeywordFromProperty(material, OutlineProperty, OutlineKeyword);
            NormalizeOutlinePassState(material);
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
                EnsureBackfacePassEnabled(target as Material);
                NormalizeShadowCasterPassState(target as Material);
            }
            SynchronizeKeyword(InternalFieldProperty, InternalFieldKeyword);
            SynchronizeKeyword(InternalDetailProperty, InternalDetailKeyword);
            SynchronizeKeyword(MatCapProperty, MatCapKeyword);
            SynchronizeKeyword(FlakeProperty, FlakeKeyword);
            SynchronizeKeyword(DynamicFibersProperty, DynamicFibersKeyword);
            SynchronizeKeyword(FireProperty, FireKeyword);
            SynchronizeKeyword(InternalFireProperty, InternalFireKeyword);
            SynchronizeKeyword(CausticsProperty, CausticsKeyword);
            SynchronizeKeyword(RefractionProperty, RefractionKeyword);
            SynchronizeKeyword(RefractionDispersionProperty, RefractionDispersionKeyword);
            SynchronizeKeyword(RefractionBlurProperty, RefractionBlurKeyword);
            SynchronizeKeyword(FacetNormalProperty, FacetNormalKeyword);
            SynchronizeKeyword(OutlineProperty, OutlineKeyword);
        }

        private void SynchronizeMaterialPassStates()
        {
            foreach (Object target in MaterialEditor.targets)
            {
                Material material = target as Material;
                EnsureBackfacePassEnabled(material);
                NormalizeOutlinePassState(material);
                NormalizeShadowCasterPassState(material);
            }
        }

        private static void EnsureBackfacePassEnabled(Material material)
        {
            if (material == null || material.GetShaderPassEnabled(BackfacePassName))
            {
                return;
            }

            material.SetShaderPassEnabled(BackfacePassName, true);
            EditorUtility.SetDirty(material);
        }

        private static void NormalizeOutlinePassState(Material material)
        {
            if (material == null || !material.HasProperty(OutlineProperty))
            {
                return;
            }

            bool enabled = material.GetFloat(OutlineProperty) > 0.5f;
            if (material.GetShaderPassEnabled(OutlinePassName) == enabled)
            {
                return;
            }

            material.SetShaderPassEnabled(OutlinePassName, enabled);
            EditorUtility.SetDirty(material);
        }

        private static void NormalizeShadowCasterPassState(Material material)
        {
            if (material == null || !material.HasProperty("_EnableShadowCaster"))
            {
                return;
            }

            bool enabled = material.GetFloat("_EnableShadowCaster") > 0.5f;
            if (material.GetShaderPassEnabled(ShadowCasterPassName) == enabled)
            {
                return;
            }

            material.SetShaderPassEnabled(ShadowCasterPassName, enabled);
            EditorUtility.SetDirty(material);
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

        private void DrawRefractionFeatureControls()
        {
            bool ignoredMixed;
            DrawKeywordProperty(
                "property.dispersion",
                RefractionDispersionProperty,
                RefractionDispersionKeyword,
                "_ChromaticAberration",
                out ignoredMixed);

            bool blurMixed;
            bool blurEnabled = DrawKeywordProperty(
                "property.blur",
                RefractionBlurProperty,
                RefractionBlurKeyword,
                "_RefractionBlur",
                out blurMixed);
            using (new EditorGUI.DisabledScope(!blurMixed && !blurEnabled))
            {
                DrawProperty("_RefractionBlurRadius");
            }
        }

        private MaterialProperty DrawIndexedPopup(
            string propertyName,
            string[] labels,
            string undoLabel)
        {
            MaterialProperty property = GetProperty(propertyName);
            if (property == null || labels == null || labels.Length == 0)
            {
                return property;
            }

            int currentIndex = Mathf.Clamp(Mathf.RoundToInt(property.floatValue), 0, labels.Length - 1);
            EditorGUI.showMixedValue = property.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            int nextIndex = EditorGUILayout.Popup(GetPropertyDisplayName(property), currentIndex, labels);
            if (EditorGUI.EndChangeCheck())
            {
                MaterialEditor.RegisterPropertyChangeUndo(undoLabel);
                property.floatValue = nextIndex;
            }
            EditorGUI.showMixedValue = false;
            return property;
        }

    }
}
