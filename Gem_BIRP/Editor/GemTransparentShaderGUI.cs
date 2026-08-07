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
        private const string DynamicFibersProperty = "_EnableInclusions";
        private const string DynamicFibersKeyword = "_GEM_INCLUSIONS";
        private const string FireProperty = "_EnableFireEmission";
        private const string FireKeyword = "_GEM_FIRE_EMISSION";
        private const string InternalFireProperty = "_EnableFireInternal";
        private const string InternalFireKeyword = "_GEM_FIRE_INTERNAL";
        private const string SpectralFireProperty = "_EnableSpectralFire";
        private const string SpectralFireKeyword = "_GEM_FIRE_SPECTRAL";
        private const string CausticsProperty = "_EnableCaustics";
        private const string CausticsKeyword = "_GEM_CAUSTICS";
        private const string RefractionDispersionProperty = "_EnableRefractionDispersion";
        private const string RefractionDispersionKeyword = "_GEM_REFRACTION_DISPERSION";
        private const string RefractionBlurProperty = "_EnableRefractionBlur";
        private const string RefractionBlurKeyword = "_GEM_REFRACTION_BLUR";
        private const string RefractionDebugProperty = "_EnableRefractionDebug";
        private const string RefractionDebugKeyword = "_GEM_REFRACTION_DEBUG";
        private const string FacetNormalProperty = "_EnableFacetNormal";
        private const string FacetNormalKeyword = "_GEM_FACET_NORMAL";
        private const string BackfacePassName = "BackfaceTransparent";

        private static readonly string[] DoubleSidedModeLabels =
        {
            "正面优先",
            "艺术双面"
        };

        private static readonly string[] DoubleSidedDebugLabels =
        {
            "正常",
            "仅正面",
            "仅背面",
            "正背面分色"
        };

        private static readonly string[] RefractionDebugModeLabels =
        {
            "屏幕采样可信度",
            "全反射接近度",
            "回退混合权重",
            "回退前屏幕折射",
            "环境代理颜色",
            "防黑最终透射"
        };

        private static readonly ComponentDefinition InternalFieldComponent = new ComponentDefinition(
            "internal-field",
            "内部光隙",
            "体积步进生成内部光隙和边缘发光。它是高成本组分，关闭编译后才会移除步进代码；预设禁用只会把输出强度归零。",
            InternalFieldProperty,
            InternalFieldKeyword,
            new ComponentControl("_CrackStrength", 1f, ComponentControlKind.Strength, 1f),
            new ComponentControl("_CrackEmissionStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_CrackStrength", "_CrackStrengthMask", "_CrackEmissionStrength", "_VolumeSpace", "_VolumeOffset",
                "_StepLength", "_FieldStepFade", "_VolumeNoiseScale", "_CrackMainTex", "_VolumeMainPower",
                "_VolumeMainMultiply", "_VolumeSecondaryPower", "_VolumeSecondaryMultiply",
                "_CrackDetailTex", "_EnableInternalCracksDetail", "_VolumeSecondaryIntersect",
                "_FieldMaskPower", "_InternalRayBend", "_UseSurfaceNoise",
                "_SurfaceNoise", "_SurfaceNoiseScale", "_SurfaceNoiseStrength", "_SurfaceNoiseParallax",
                "_GlowRamp", "_GlowTint", "_GlowContrast", "_GlowThicknessWeight",
                "_GlowEdgeWeight", "_GlowFresnelWeight");

        private static readonly ComponentDefinition MatCapComponent = new ComponentDefinition(
            "matcap",
            "MatCap",
            "使用 MatCap 纹理补充稳定的视角高光。只读取本组分纹理和强度，不参与折射或内部步进。",
            MatCapProperty,
            MatCapKeyword,
            new ComponentControl("_MatCapStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_MatCapTex", "_MatCapColor", "_MatCapStrength", "_MatCapStrengthMask", "_MatCapFresnel", "_MatCapBlendMode");

        private static readonly ComponentDefinition DynamicFibersComponent = new ComponentDefinition(
            "dynamic-fibers",
            "絮状杂质",
            "在宝石内部生成可流动的絮状杂质。编译开关关闭时移除体积采样，预设禁用仍保留已编译变体。",
            DynamicFibersProperty,
            DynamicFibersKeyword,
            new ComponentControl("_InclusionStrength", 0.75f, ComponentControlKind.Strength, 0.9f)).WithDefaults(
                "_InclusionStrength", "_InclusionStrengthMask", "_FiberBrightness", "_FiberFresnel", "_FiberFlowSpeed",
                "_FiberFlowStrength", "_FiberFlowPhase", "_FiberSpace", "_FiberOffset", "_FiberMode",
                "_FiberScale", "_FiberDepth", "_FiberSharpness", "_FiberMainColor",
                "_FiberSecondaryColor", "_FiberColorVariation");

        private static readonly ComponentDefinition FireComponent = new ComponentDefinition(
            "fire",
            "火彩",
            "公共颜色和总强度统一控制三层火彩。闪烁单独显示但仍复用火彩编译开关；只有折射火彩使用额外编译开关。",
            FireProperty,
            FireKeyword,
            new ComponentControl("_FireEmissionStrength", 0f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_FireEmissionStrength", "_FireStrengthMask", "_FireEmissionRamp", "_FireEmissionColor",
                "_FireSaturation", "_FireHueOffset",
                "_FireFacetStrength", "_FireFacetColorVariation", "_FireSharpness", "_FireThreshold", "_FireFresnelWeight",
                InternalFireProperty, "_FireInternalStrength", "_FireDispersion", "_FireBounces", "_FireFacetScale",
                "_FireEnvironmentStrength", "_FireInternalSceneStrength", "_FireInternalThreshold", "_FireInternalSoftness",
                "_FireHighlightStrength", "_FireLightStrength", "_FireHighlightSharpness",
                "_FireHighlightThreshold", "_FireHighlightFresnelWeight",
                "_FireSparkleStrength", "_FireSparkleAngularSize", "_FireSparkleScale",
                "_FireSparkleDensity", "_FireSparklePolygonInset", "_FireSparklePolygonSoftness",
                "_FireSparkleColorVariation", "_FireScintillation", "_FireSparkleSpeed");

        private static readonly ComponentDefinition CausticsComponent = new ComponentDefinition(
            "caustics",
            "内部焦散",
            "在对象空间生成低成本聚光纹理，并以自发光方式叠加。只读取厚度、视角和可选主光方向，不依赖光隙、杂质或火彩。",
            CausticsProperty,
            CausticsKeyword,
            new ComponentControl("_CausticsStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_CausticsStrength", "_CausticsStrengthMask", "_CausticsRamp", "_CausticsColor",
                "_CausticsScale", "_CausticsSharpness", "_CausticsThreshold", "_CausticsFlowSpeed",
                "_CausticsThicknessWeight", "_CausticsLightInfluence");

        private static readonly ComponentDefinition RefractionComponent = new ComponentDefinition(
            "refraction",
            "屏幕折射",
            "从 GrabPass 背景采样并按法线偏移。半透明程度（前景不透明度）控制前后 Pass 的 Alpha 混合；可见区域强度只控制区域是否参与。背面透射只控制背面采样来源，不是整体透明度。",
            null,
            null,
            new ComponentControl("_EnableRefraction", 1f, ComponentControlKind.Toggle, 1f)).WithDefaults(
                "_Opacity", "_OpticalBlend", "_BaseTintStrength", "_EnableRefraction", "_IOR", "_RefractionDistortion",
                "_RefractionFresnelPower", "_RefractionTint", "_RefractionContrast",
                "_RefractionFallbackStrength", "_RefractionFallbackSoftness", "_RefractionFallbackRoughness",
                "_RefractionFallbackTint", "_RefractionFallbackFloor", RefractionDebugProperty, "_RefractionDebugMode",
                "_ChromaticAberration", "_RefractionBlur", "_RefractionBlurRadius");

        private static readonly ComponentDefinition FacetNormalComponent = new ComponentDefinition(
            "facet-normal",
            "次级法线",
            "在对象空间生成逐面程序化法线，增加切面细节；不改变几何、视差或透明度。",
            FacetNormalProperty,
            FacetNormalKeyword,
            new ComponentControl("_FacetNormalStrength", 0f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_FacetNormalStrength", "_FacetNormalStrengthMask", "_FacetNormalScale", "_FacetNormalDepth",
                "_FacetNormalEdgeSoftness", "_FacetNormalRandomness", "_FacetNormalSeed");

        private static readonly ComponentDefinition DoubleSidedComponent = new ComponentDefinition(
            "double-sided",
            "双面",
            "先绘制艺术化背面，再绘制主折射正面。背面可复用已编译的 MatCap、火彩、反射和高光，但只通过独立倍率承担结构补偿，不复制完整正面。艺术双面会增加一次几何绘制。",
            null,
            null,
            new ComponentControl("_DoubleSidedMode", 0f, ComponentControlKind.Toggle, 1f)).WithDefaults(
                "_DoubleSidedMode", "_BackfaceColor", "_BackfaceStrength", "_BackfaceTransmission",
                "_BackfaceRoughness", "_BackfaceReflectionStrength", "_BackfaceMatCapStrength",
                "_BackfaceHighlightStrength", "_BackfaceFireStrength", "_BackfaceFillStrength",
                "_BackfaceFill2Strength",
                "_FrontBackSeparation", "_DoubleSidedDebug");

        private static readonly ComponentDefinition FillLightComponent = new ComponentDefinition(
            "fill-light-1",
            "补光1",
            "以 BIRP 主光与球谐天光的反方向为基准，绕摄像机 Z 轴旋转生成暗侧补光。视角旋转覆盖完整一圈，显现阈值和边界锐度只控制形状。",
            null,
            null,
            new ComponentControl("_FillLightStrength", 0.12f, ComponentControlKind.Strength, 0.28f)).WithDefaults(
                "_FillLightStrength", "_FillLightColor", "_FillLightViewRotation",
                "_FillLightThreshold", "_FillLightSharpness");

        private static readonly ComponentDefinition FillLight2Component = new ComponentDefinition(
            "fill-light-2",
            "补光2",
            "使用与补光1相同的补光模型，但拥有独立的强度、颜色、视角旋转、阈值和锐度参数。默认视角旋转与补光1不同。",
            null,
            null,
            new ComponentControl("_FillLight2Strength", 0.12f, ComponentControlKind.Strength, 0.28f)).WithDefaults(
                "_FillLight2Strength", "_FillLight2Color", "_FillLight2ViewRotation",
                "_FillLight2Threshold", "_FillLight2Sharpness");

        private static readonly ComponentDefinition ReflectionComponent = new ComponentDefinition(
            "reflection",
            "反射",
            "使用环境反射近似补充轮廓亮度。反射退化为简单环境采样，不依赖 SSAO。",
            null,
            null,
            new ComponentControl("_ReflectionStrength", 0.35f, ComponentControlKind.Strength, 0.5f)).WithDefaults(
                "_Smoothness", "_ReflectionStrength", "_ReflectionStrengthMask", "_ReflectionFresnel", "_ReflectionRoughness", "_ReflectionTint");

        private static readonly ComponentDefinition HighlightComponent = new ComponentDefinition(
            "highlight",
            "高光",
            "根据主光和菲涅尔生成表面高光，是低成本的基础亮度组分。",
            null,
            null,
            new ComponentControl("_HighlightStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_HighlightSharpness", "_HighlightStrength", "_HighlightStrengthMask", "_HighlightColor");

        private static readonly ComponentDefinition[] Components =
        {
            FacetNormalComponent,
            InternalFieldComponent,
            MatCapComponent,
            DynamicFibersComponent,
            CausticsComponent,
            FireComponent,
            RefractionComponent,
            DoubleSidedComponent,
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

                DrawPanel("表面", "Crystal Gem Transparent", MaterialPanelAccent, delegate
                {
                    DrawSection("surface", "表面", delegate
                    {
                        DrawTexture("_MainTex", "_BaseColor");
                        DrawTexture("_OpacityMaskTex");
                        DrawTexture("_EdgeMaskTex", "_EdgeMaskStrength");
                        DrawCurveSection(
                            "edge-mask", "边缘曲线调节", "_EdgeMaskOffset", "_EdgeMaskPower", "_EdgeMaskContrast");
                        DrawTexture("_ThicknessMaskTex", "_ThicknessMaskStrength");
                        DrawCurveSection(
                            "thickness-mask", "厚度曲线调节", "_ThicknessMaskOffset", "_ThicknessMaskPower", "_ThicknessMaskContrast");
                        DrawTexture("_ParallaxHeightTex", "_ParallaxStrength");
                    });

                    DrawSection("surface-normals", "法线", delegate
                    {
                        DrawTexture("_NormalMap", "_NormalStrength");
                        DrawProperties("_SphericalNormalBlend", "_FresnelPower");
                    });

                    DrawComponentSection(FacetNormalComponent, delegate
                    {
                        DrawTexture("_FacetNormalStrengthMask", "_FacetNormalStrength");
                        DrawProperties(
                            "_FacetNormalScale", "_FacetNormalDepth",
                            "_FacetNormalEdgeSoftness", "_FacetNormalRandomness", "_FacetNormalSeed");
                    });

                });

                DrawPanel("透明", "屏幕空间与双面", OpticalPanelAccent, delegate
                {

                    DrawComponentSection(RefractionComponent, delegate
                    {
                        DrawResettableSection(
                            "refraction-optical",
                            "屏幕折射光学",
                            new[]
                            {
                                "_EnableRefraction", "_OpticalBlend", "_Opacity", "_IOR",
                                "_RefractionDistortion", "_RefractionFresnelPower"
                            },
                            delegate
                            {
                                DrawProperties(
                                    "_EnableRefraction", "_OpticalBlend", "_Opacity", "_IOR",
                                    "_RefractionDistortion", "_RefractionFresnelPower");
                            });
                        DrawResettableSection(
                            "refraction-tint",
                            "屏幕折射着色",
                            new[] { "_BaseTintStrength", "_RefractionTint", "_RefractionContrast" },
                            delegate
                            {
                                DrawProperties("_BaseTintStrength", "_RefractionTint", "_RefractionContrast");
                            });
                        DrawSection("refraction-fallback", "环境支撑与回退", delegate
                        {
                            DrawProperties(
                                "_RefractionFallbackStrength", "_RefractionFallbackSoftness",
                                "_RefractionFallbackRoughness", "_RefractionFallbackTint", "_RefractionFallbackFloor");
                        });
                        DrawRefractionFeatureSections();
                    });

                    DrawComponentSection(DoubleSidedComponent, delegate
                    {
                        MaterialProperty mode = DrawIndexedPopup(
                            "_DoubleSidedMode",
                            DoubleSidedModeLabels,
                            "切换双面模式");
                        MaterialProperty debug = GetProperty("_DoubleSidedDebug");
                        bool inactive = mode != null
                            && !mode.hasMixedValue
                            && mode.floatValue < 0.5f;
                        bool structureDebug = debug != null
                            && !debug.hasMixedValue
                            && Mathf.RoundToInt(debug.floatValue) == 3;
                        using (new EditorGUI.DisabledScope(inactive || structureDebug))
                        {
                            DrawSection("backface-base", "背面主体", delegate
                            {
                                DrawProperties(
                                    "_BackfaceColor", "_BackfaceStrength", "_BackfaceTransmission",
                                    "_BackfaceRoughness", "_FrontBackSeparation");
                            }, true);
                            DrawSection("backface-components", "背面组分补偿", delegate
                            {
                                DrawProperties(
                                    "_BackfaceReflectionStrength", "_BackfaceMatCapStrength",
                                    "_BackfaceHighlightStrength", "_BackfaceFireStrength",
                                    "_BackfaceFillStrength", "_BackfaceFill2Strength");
                            }, true);
                        }
                        using (new EditorGUI.DisabledScope(inactive))
                        {
                            DrawIndexedPopup(
                                "_DoubleSidedDebug",
                                DoubleSidedDebugLabels,
                                "切换正背面诊断");
                        }
                    });
                });

                DrawPanel("宝石光学", "内部与特殊光学组分", OpticalPanelAccent, delegate
                {
                    DrawComponentSection(InternalFieldComponent, delegate
                        {
                            DrawSection("internal-output", "光隙输出", delegate
                            {
                                DrawTexture("_CrackStrengthMask", "_CrackStrength");
                                DrawProperties("_CrackEmissionStrength", "_FieldMaskPower");
                            });

                            DrawSection("volume-sampling", "体积采样", delegate
                            {
                                DrawProperty("_VolumeSpace");
                                DrawVector3("_VolumeOffset");
                                DrawProperties("_VolumeNoiseScale", "_StepLength", "_FieldStepFade");
                            });

                            DrawSection("crack-main", "主光隙", delegate
                            {
                                DrawTexture("_CrackMainTex", null, false);
                                DrawProperties("_VolumeMainPower", "_VolumeMainMultiply");
                            });

                            DrawKeywordSection(
                                "crack-detail",
                                "次级光隙",
                                InternalDetailProperty,
                                InternalDetailKeyword,
                                delegate
                                {
                                    DrawTexture("_CrackDetailTex", null, false);
                                    DrawProperties(
                                        "_VolumeSecondaryPower", "_VolumeSecondaryMultiply", "_VolumeSecondaryIntersect");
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

                    DrawComponentSection(MatCapComponent, delegate
                        {
                            DrawTexture("_MatCapTex", "_MatCapColor");
                            DrawTexture("_MatCapStrengthMask", "_MatCapStrength");
                            DrawProperties("_MatCapFresnel", "_MatCapBlendMode");
                        });

                    DrawComponentSection(DynamicFibersComponent, delegate
                    {
                        DrawResettableSection(
                            "fiber-output",
                            "絮状输出",
                            new[]
                            {
                                "_InclusionStrengthMask", "_InclusionStrength",
                                "_FiberBrightness", "_FiberFresnel"
                            },
                            delegate
                            {
                                DrawTexture("_InclusionStrengthMask", "_InclusionStrength");
                                DrawProperties("_FiberBrightness", "_FiberFresnel");
                            });
                        DrawResettableSection(
                            "fiber-flow",
                            "絮状流动",
                            new[] { "_FiberFlowSpeed", "_FiberFlowStrength", "_FiberFlowPhase" },
                            delegate
                            {
                                DrawProperties("_FiberFlowSpeed", "_FiberFlowStrength", "_FiberFlowPhase");
                            });
                        DrawResettableSection(
                            "fiber-sampling",
                            "絮状采样",
                            new[] { "_FiberSpace", "_FiberOffset" },
                            delegate
                            {
                                DrawProperty("_FiberSpace");
                                DrawVector3("_FiberOffset");
                            });
                        DrawResettableSection(
                            "fiber-shape",
                            "絮状形态",
                            new[] { "_FiberMode", "_FiberScale", "_FiberDepth", "_FiberSharpness" },
                            delegate
                            {
                                DrawProperties("_FiberMode", "_FiberScale", "_FiberDepth", "_FiberSharpness");
                            });
                        DrawResettableSection(
                            "fiber-color",
                            "絮状颜色",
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
                                "内部焦散输出",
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
                                "内部焦散形态与流动",
                                new[]
                                {
                                    "_CausticsScale", "_CausticsSharpness", "_CausticsThreshold",
                                    "_CausticsThicknessWeight", "_CausticsFlowSpeed"
                                },
                                delegate
                                {
                                    DrawProperties(
                                        "_CausticsScale", "_CausticsSharpness", "_CausticsThreshold",
                                        "_CausticsThicknessWeight", "_CausticsFlowSpeed");
                                });
                        });

                    DrawComponentSection(FireComponent, delegate
                        {
                            DrawSection("fire-common", "火彩总控", delegate
                            {
                                DrawTexture("_FireStrengthMask", "_FireEmissionStrength");
                                DrawProperties("_FireEmissionColor", "_FireSaturation", "_FireHueOffset");
                                DrawTexture("_FireEmissionRamp", null, false);
                            }, true);

                            DrawSection("fire-facet", "切面火彩", delegate
                            {
                                DrawProperties(
                                    "_FireFacetStrength", "_FireFacetColorVariation", "_FireSharpness",
                                    "_FireThreshold", "_FireFresnelWeight");
                            });

                            DrawSection("fire-highlight", "高光火彩", delegate
                            {
                                DrawProperties(
                                    "_FireHighlightStrength", "_FireLightStrength", "_FireHighlightSharpness",
                                        "_FireHighlightThreshold", "_FireHighlightFresnelWeight");
                            });

                            DrawKeywordSection(
                                "fire-internal",
                                "折射火彩",
                                InternalFireProperty,
                                InternalFireKeyword,
                                delegate
                                {
                                    DrawProperties(
                                        "_FireInternalStrength", "_FireDispersion", "_FireBounces", "_FireFacetScale",
                                        "_FireEnvironmentStrength", "_FireInternalSceneStrength",
                                        "_FireInternalThreshold", "_FireInternalSoftness");
                                });

                    DrawSection("fire-sparkle", "闪烁", delegate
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

                DrawPanel("光照", "BIRP 光照层", LightingPanelAccent, delegate
                {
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
                            "_Smoothness", "_ReflectionFresnel", "_ReflectionRoughness",
                            "_ReflectionTint");
                    });

                    DrawComponentSection(HighlightComponent, delegate
                    {
                        DrawTexture("_HighlightStrengthMask", "_HighlightStrength");
                        DrawProperties("_HighlightSharpness", "_HighlightColor");
                    });

                });

                DrawPanel("渲染设置", "材质状态", SettingsPanelAccent, delegate
                {
                    DrawProperty("_Cull");
                    DrawStandardMaterialSettings();
                });

                SynchronizeDoubleSidedPassState();
            }
            finally
            {
                EndInspector();
            }
        }

        public override void ValidateMaterial(Material material)
        {
            NormalizeInternalDetailState(material);
            NormalizeRefractionFeatureState(material);
            NormalizeDoubleSidedPassState(material);
            SetKeywordFromProperty(material, InternalFieldProperty, InternalFieldKeyword);
            SetKeywordFromProperty(material, InternalDetailProperty, InternalDetailKeyword);
            SetKeywordFromProperty(material, MatCapProperty, MatCapKeyword);
            SetKeywordFromProperty(material, DynamicFibersProperty, DynamicFibersKeyword);
            SetKeywordFromProperty(material, FireProperty, FireKeyword);
            SetKeywordFromProperty(material, InternalFireProperty, InternalFireKeyword);
            SetKeyword(material, SpectralFireKeyword, false);
            SetKeywordFromProperty(material, CausticsProperty, CausticsKeyword);
            SetKeywordFromProperty(material, RefractionDispersionProperty, RefractionDispersionKeyword);
            SetKeywordFromProperty(material, RefractionBlurProperty, RefractionBlurKeyword);
            SetKeywordFromProperty(material, RefractionDebugProperty, RefractionDebugKeyword);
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
                NormalizeRefractionFeatureState(target as Material);
                NormalizeDoubleSidedPassState(target as Material);
            }
            SynchronizeKeyword(InternalFieldProperty, InternalFieldKeyword);
            SynchronizeKeyword(InternalDetailProperty, InternalDetailKeyword);
            SynchronizeKeyword(MatCapProperty, MatCapKeyword);
            SynchronizeKeyword(DynamicFibersProperty, DynamicFibersKeyword);
            SynchronizeKeyword(FireProperty, FireKeyword);
            SynchronizeKeyword(InternalFireProperty, InternalFireKeyword);
            SynchronizeKeyword(CausticsProperty, CausticsKeyword);
            SynchronizeKeyword(RefractionDispersionProperty, RefractionDispersionKeyword);
            SynchronizeKeyword(RefractionBlurProperty, RefractionBlurKeyword);
            SynchronizeKeyword(RefractionDebugProperty, RefractionDebugKeyword);
            SynchronizeKeyword(FacetNormalProperty, FacetNormalKeyword);
        }

        private void SynchronizeDoubleSidedPassState()
        {
            foreach (Object target in MaterialEditor.targets)
            {
                NormalizeDoubleSidedPassState(target as Material);
            }
        }

        private static void NormalizeDoubleSidedPassState(Material material)
        {
            if (material == null || !material.HasProperty("_DoubleSidedMode"))
            {
                return;
            }

            bool enabled = material.GetFloat("_DoubleSidedMode") > 0.5f;
            if (material.GetShaderPassEnabled(BackfacePassName) == enabled)
            {
                return;
            }

            material.SetShaderPassEnabled(BackfacePassName, enabled);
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

        private void DrawRefractionFeatureSections()
        {
            EditorGUI.BeginChangeCheck();
            bool dispersionEnabled = DrawKeywordSection(
                "refraction-dispersion",
                "折射色散",
                RefractionDispersionProperty,
                RefractionDispersionKeyword,
                delegate { DrawProperty("_ChromaticAberration"); });
            bool dispersionChanged = EditorGUI.EndChangeCheck();
            if (dispersionChanged && dispersionEnabled)
            {
                DisableRefractionFeature(RefractionBlurProperty, RefractionBlurKeyword, "关闭折射模糊");
            }

            EditorGUI.BeginChangeCheck();
            bool blurEnabled = DrawKeywordSection(
                "refraction-blur",
                "低成本折射模糊",
                RefractionBlurProperty,
                RefractionBlurKeyword,
                delegate { DrawProperties("_RefractionBlur", "_RefractionBlurRadius"); });
            bool blurChanged = EditorGUI.EndChangeCheck();
            if (blurChanged && blurEnabled)
            {
                DisableRefractionFeature(RefractionDispersionProperty, RefractionDispersionKeyword, "关闭折射色散");
            }

            DrawKeywordSection(
                "refraction-debug",
                "折射诊断视图",
                RefractionDebugProperty,
                RefractionDebugKeyword,
                DrawRefractionDebugMode);
        }

        private void DrawRefractionDebugMode()
        {
            MaterialProperty property = GetProperty("_RefractionDebugMode");
            if (property == null)
            {
                return;
            }

            int currentIndex = Mathf.Clamp(
                Mathf.RoundToInt(property.floatValue) - 1,
                0,
                RefractionDebugModeLabels.Length - 1);
            EditorGUI.showMixedValue = property.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            int nextIndex = EditorGUILayout.Popup(property.displayName, currentIndex, RefractionDebugModeLabels);
            if (EditorGUI.EndChangeCheck())
            {
                MaterialEditor.RegisterPropertyChangeUndo("切换折射诊断视图");
                property.floatValue = nextIndex + 1;
            }
            EditorGUI.showMixedValue = false;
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
            int nextIndex = EditorGUILayout.Popup(property.displayName, currentIndex, labels);
            if (EditorGUI.EndChangeCheck())
            {
                MaterialEditor.RegisterPropertyChangeUndo(undoLabel);
                property.floatValue = nextIndex;
            }
            EditorGUI.showMixedValue = false;
            return property;
        }

        private void DisableRefractionFeature(string propertyName, string keyword, string undoLabel)
        {
            MaterialProperty property = GetProperty(propertyName);
            if (property == null || (!property.hasMixedValue && property.floatValue <= 0.5f))
            {
                return;
            }

            MaterialEditor.RegisterPropertyChangeUndo(undoLabel);
            property.floatValue = 0f;
            SynchronizeKeyword(propertyName, keyword);
        }

        private static void NormalizeRefractionFeatureState(Material material)
        {
            if (material == null
                || !material.HasProperty(RefractionDispersionProperty)
                || !material.HasProperty(RefractionBlurProperty)
                || material.GetFloat(RefractionDispersionProperty) <= 0.5f
                || material.GetFloat(RefractionBlurProperty) <= 0.5f)
            {
                return;
            }

            material.SetFloat(RefractionBlurProperty, 0f);
            SetKeyword(material, RefractionBlurKeyword, false);
            EditorUtility.SetDirty(material);
        }

    }
}
