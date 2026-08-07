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
        private const string RefractionProperty = "_EnableRefraction";
        private const string RefractionKeyword = "_GEM_REFRACTION";
        private const string RefractionDispersionProperty = "_EnableRefractionDispersion";
        private const string RefractionDispersionKeyword = "_GEM_REFRACTION_DISPERSION";
        private const string RefractionBlurProperty = "_EnableRefractionBlur";
        private const string RefractionBlurKeyword = "_GEM_REFRACTION_BLUR";
        private const string FacetNormalProperty = "_EnableFacetNormal";
        private const string FacetNormalKeyword = "_GEM_FACET_NORMAL";
        private const string BackfacePassName = "BackfaceTransparent";
        private const string ShadowCasterPassName = "ShadowCaster";

        private static readonly Dictionary<string, string> ContextualPropertyLabels =
            new Dictionary<string, string>
            {
                { "_EdgeMaskOffset", "偏移" },
                { "_EdgeMaskPower", "指数" },
                { "_EdgeMaskContrast", "对比" },
                { "_ThicknessMaskOffset", "偏移" },
                { "_ThicknessMaskPower", "指数" },
                { "_ThicknessMaskContrast", "对比" },
                { "_ParallaxHeightTex", "视差高度" },
                { "_NormalMap", "贴图" },
                { "_SphericalNormalBlend", "球形混合" },
                { "_FacetNormalStrengthMask", "强度遮罩 (R)" },

                { "_RefractionDistortion", "屏幕偏移" },
                { "_RefractionFresnelPower", "菲涅尔范围" },
                { "_BaseTintStrength", "基础染色" },
                { "_RefractionTint", "折射染色" },
                { "_RefractionContrast", "折射对比" },
                { "_ChromaticAberration", "色散强度" },
                { "_RefractionBlur", "模糊强度" },
                { "_RefractionBlurRadius", "模糊半径 (像素)" },
                { "_BackfaceStrength", "强度" },
                { "_BackfaceContrast", "对比" },
                { "_BackfacePreview", "预览输入" },

                { "_CrackStrengthMask", "强度遮罩 (R)" },
                { "_CrackEmissionStrength", "自发光强度" },
                { "_CrackMainTex", "主噪声 (R)" },
                { "_VolumeNoiseScale", "结构密度" },
                { "_VolumeMainPower", "结构对比" },
                { "_VolumeMainMultiply", "结构强度" },
                { "_CrackDetailTex", "细节噪声 (R)" },
                { "_VolumeSecondaryStrength", "细节强度" },
                { "_VolumeSpace", "采样空间" },
                { "_VolumeOffset", "空间偏移 XYZ" },
                { "_StepLength", "结构深度" },
                { "_FieldStepFade", "深度衰减" },
                { "_FieldShapePower", "结构形状" },
                { "_InternalRayBend", "光路弯曲" },
                { "_UseSurfaceNoise", "启用噪声" },
                { "_SurfaceNoise", "噪声" },
                { "_SurfaceNoiseScale", "缩放" },
                { "_SurfaceNoiseStrength", "强度" },
                { "_SurfaceNoiseParallax", "视差" },
                { "_GlowColor0", "暗部颜色" },
                { "_GlowColor1", "中间颜色" },
                { "_GlowColor2", "亮部颜色" },
                { "_GlowThreshold1", "中间起点" },
                { "_GlowThreshold2", "亮部起点" },
                { "_GlowVolumePower", "辉光形状" },
                { "_GlowContrast", "对比" },

                { "_MatCapTex", "贴图" },
                { "_MatCapColor", "颜色" },
                { "_MatCapStrengthMask", "强度遮罩 (R)" },
                { "_MatCapFresnel", "菲涅尔" },
                { "_MatCapBlendMode", "叠加模式" },

                { "_InclusionStrengthMask", "强度遮罩 (R)" },
                { "_FiberBrightness", "亮度" },
                { "_FiberFresnel", "边缘混合" },
                { "_FiberSpace", "空间" },
                { "_FiberOffset", "偏移 XYZ" },
                { "_FiberMode", "模式" },
                { "_FiberScale", "密度" },
                { "_FiberDepth", "深度" },
                { "_FiberSharpness", "锐度" },
                { "_FiberMainColor", "主色" },
                { "_FiberSecondaryColor", "变化色" },
                { "_FiberColorVariation", "颜色变化" },

                { "_CausticsStrengthMask", "强度遮罩 (R)" },
                { "_CausticsStrength", "强度" },
                { "_CausticsRamp", "渐变" },
                { "_CausticsColor", "颜色" },
                { "_CausticsScale", "密度" },
                { "_CausticsSharpness", "锐度" },
                { "_CausticsThreshold", "阈值" },
                { "_CausticsFlowSpeed", "流速" },

                { "_FireStrengthMask", "总强度遮罩 (R)" },
                { "_FireEmissionRamp", "颜色渐变" },
                { "_FireEmissionColor", "HDR 颜色" },
                { "_FireSaturation", "饱和度" },
                { "_FireHueOffset", "色相偏移" },
                { "_FireFacetStrength", "强度" },
                { "_FireSharpness", "锐度" },
                { "_FireThreshold", "显现阈值" },
                { "_FireFresnelWeight", "边缘权重" },
                { "_FireInternalStrength", "强度" },
                { "_FireDispersion", "色散" },
                { "_FireBounces", "折返次数" },
                { "_FireFacetScale", "法线频率" },
                { "_FireEnvironmentStrength", "环境强度" },
                { "_FireInternalSceneStrength", "屏幕透射" },
                { "_FireInternalThreshold", "亮度阈值" },
                { "_FireInternalSoftness", "过渡柔和度" },
                { "_FireHighlightStrength", "强度" },
                { "_FireHighlightSharpness", "锐度" },
                { "_FireHighlightThreshold", "显现阈值" },
                { "_FireHighlightFresnelWeight", "边缘权重" },
                { "_FireSparkleStrength", "强度" },
                { "_FireSparkleAngularSize", "显现范围" },
                { "_FireSparkleScale", "多边形尺度" },
                { "_FireSparkleDensity", "多边形密度" },
                { "_FireSparklePolygonInset", "多边形间隙" },
                { "_FireSparklePolygonSoftness", "边缘柔和度" },
                { "_FireSparkleColorVariation", "颜色变化" },
                { "_FireScintillation", "变化" },
                { "_FireSparkleSpeed", "速度" },

                { "_BodyLightingStrength", "明暗强度" },
                { "_ShadowReceiveStrength", "接收强度" },
                { "_EnableShadowCaster", "投射" },
                { "_ShadowCasterCutoff", "投射裁剪阈值" },
                { "_FillLightStrength", "强度" },
                { "_FillLightColor", "颜色" },
                { "_FillLightViewRotation", "视角旋转 (圈)" },
                { "_FillLightThreshold", "显现阈值" },
                { "_FillLightSharpness", "边界锐度" },
                { "_FillLight2Strength", "强度" },
                { "_FillLight2Color", "颜色" },
                { "_FillLight2ViewRotation", "视角旋转 (圈)" },
                { "_FillLight2Threshold", "显现阈值" },
                { "_FillLight2Sharpness", "边界锐度" },
                { "_ReflectionStrengthMask", "强度遮罩 (R)" },
                { "_ReflectionStrength", "强度" },
                { "_ReflectionFresnel", "菲涅尔" },
                { "_ReflectionRoughness", "粗糙度" },
                { "_ReflectionTint", "颜色" },
                { "_HighlightStrengthMask", "强度遮罩 (R)" },
                { "_HighlightStrength", "强度" },
                { "_HighlightSharpness", "锐度" },
                { "_HighlightColor", "颜色" }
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
                "_VolumeMainMultiply", "_VolumeSecondaryStrength",
                "_CrackDetailTex", "_EnableInternalCracksDetail",
                "_FieldShapePower", "_InternalRayBend", "_UseSurfaceNoise",
                "_SurfaceNoise", "_SurfaceNoiseScale", "_SurfaceNoiseStrength", "_SurfaceNoiseParallax",
                "_GlowColor0", "_GlowColor1", "_GlowColor2", "_GlowThreshold1", "_GlowThreshold2",
                "_GlowVolumePower", "_GlowContrast", "_GlowThicknessWeight",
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
            "从 GrabPass 背景采样并按法线偏移。标题开关控制折射代码是否编译；色散与模糊使用各自独立的同行编译开关。",
            RefractionProperty,
            RefractionKeyword,
            new ComponentControl("_EnableRefraction", 1f, ComponentControlKind.Toggle, 1f)).WithDefaults(
                "_EnableRefraction", "_BaseTintStrength", "_IOR", "_RefractionDistortion",
                "_RefractionFresnelPower", "_RefractionTint", "_RefractionContrast",
                RefractionDispersionProperty, "_ChromaticAberration",
                RefractionBlurProperty, "_RefractionBlur", "_RefractionBlurRadius");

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
            "始终先绘制完整正面并抓取结果，再用真实背面切面的有色材质响应执行柔光。背面复用正面的颜色、法线和全部已编译组分，不做加法增益，也不改变正面透明度。",
            null,
            null,
            new ComponentControl("_BackfaceStrength", 0.35f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_BackfaceStrength", "_BackfaceContrast", "_BackfacePreview");

        private static readonly ComponentDefinition BodyLightingComponent = new ComponentDefinition(
            "body-lighting",
            "主体光照",
            "用 BIRP 主光和环境底光建立正背面共用的主体明暗，并调制基础透射。高光与阴影保持独立，避免主体颜色始终只有均匀主色。",
            null,
            null,
            new ComponentControl("_BodyLightingStrength", 0.65f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_BodyLightingStrength", "_BodyAmbientStrength");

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
                        DrawProperties(
                            "_IOR", "_RefractionDistortion", "_RefractionFresnelPower",
                            "_BaseTintStrength", "_RefractionTint", "_RefractionContrast");
                        DrawRefractionFeatureControls();
                    });

                    DrawComponentSection(DoubleSidedComponent, delegate
                    {
                        DrawProperties("_BackfaceStrength", "_BackfaceContrast", "_BackfacePreview");
                    });
                });

                DrawPanel("宝石光学", "内部与特殊光学组分", OpticalPanelAccent, delegate
                {
                    DrawComponentSection(InternalFieldComponent, delegate
                        {
                            DrawSection("internal-appearance", "光隙外观", delegate
                            {
                                DrawProperties("_CrackStrength", "_CrackEmissionStrength");
                                DrawProperties(
                                    "_GlowColor0", "_GlowColor1", "_GlowColor2",
                                    "_GlowThreshold1", "_GlowThreshold2");
                            });

                            DrawSection("internal-structure", "光隙结构", delegate
                            {
                                DrawTexture("_CrackMainTex", null, false);
                                DrawProperties(
                                    "_VolumeNoiseScale", "_VolumeMainPower", "_VolumeMainMultiply", "_StepLength");
                            });

                            DrawKeywordSection(
                                "internal-detail",
                                "光隙细节",
                                InternalDetailProperty,
                                InternalDetailKeyword,
                                delegate
                                {
                                    DrawTexture("_CrackDetailTex", null, false);
                                    DrawProperty("_VolumeSecondaryStrength");
                                });

                            DrawSection("internal-path", "光路", delegate
                            {
                                DrawProperty("_VolumeSpace");
                                DrawVector3("_VolumeOffset");
                                DrawProperty("_InternalRayBend");
                            });

                            DrawResettableSection("internal-advanced", "高级", new[]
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
                            "输出",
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
                            "流动",
                            new[] { "_FiberFlowSpeed", "_FiberFlowStrength", "_FiberFlowPhase" },
                            delegate
                            {
                                DrawProperties("_FiberFlowSpeed", "_FiberFlowStrength", "_FiberFlowPhase");
                            });
                        DrawResettableSection(
                            "fiber-sampling",
                            "采样",
                            new[] { "_FiberSpace", "_FiberOffset" },
                            delegate
                            {
                                DrawProperty("_FiberSpace");
                                DrawVector3("_FiberOffset");
                            });
                        DrawResettableSection(
                            "fiber-shape",
                            "形态",
                            new[] { "_FiberMode", "_FiberScale", "_FiberDepth", "_FiberSharpness" },
                            delegate
                            {
                                DrawProperties("_FiberMode", "_FiberScale", "_FiberDepth", "_FiberSharpness");
                            });
                        DrawResettableSection(
                            "fiber-color",
                            "颜色",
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
                                "输出",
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
                                "形态与流动",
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
                            DrawSection("fire-common", "总控", delegate
                            {
                                DrawTexture("_FireStrengthMask", "_FireEmissionStrength");
                                DrawProperties("_FireEmissionColor", "_FireSaturation", "_FireHueOffset");
                                DrawTexture("_FireEmissionRamp", null, false);
                            }, true);

                            DrawSection("fire-facet", "切面", delegate
                            {
                                DrawProperties(
                                    "_FireFacetStrength", "_FireFacetColorVariation", "_FireSharpness",
                                    "_FireThreshold", "_FireFresnelWeight");
                            });

                            DrawSection("fire-highlight", "高光", delegate
                            {
                                DrawProperties(
                                    "_FireHighlightStrength", "_FireLightStrength", "_FireHighlightSharpness",
                                        "_FireHighlightThreshold", "_FireHighlightFresnelWeight");
                            });

                            DrawKeywordSection(
                                "fire-internal",
                                "折射",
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
                    DrawComponentSection(BodyLightingComponent, delegate
                    {
                        DrawProperties("_BodyLightingStrength", "_BodyAmbientStrength");
                    });

                    DrawSection("shadows", "阴影", delegate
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
            SetKeywordFromProperty(material, DynamicFibersProperty, DynamicFibersKeyword);
            SetKeywordFromProperty(material, FireProperty, FireKeyword);
            SetKeywordFromProperty(material, InternalFireProperty, InternalFireKeyword);
            SetKeyword(material, SpectralFireKeyword, false);
            SetKeywordFromProperty(material, CausticsProperty, CausticsKeyword);
            SetKeywordFromProperty(material, RefractionProperty, RefractionKeyword);
            SetKeywordFromProperty(material, RefractionDispersionProperty, RefractionDispersionKeyword);
            SetKeywordFromProperty(material, RefractionBlurProperty, RefractionBlurKeyword);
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
                EnsureBackfacePassEnabled(target as Material);
                NormalizeShadowCasterPassState(target as Material);
            }
            SynchronizeKeyword(InternalFieldProperty, InternalFieldKeyword);
            SynchronizeKeyword(InternalDetailProperty, InternalDetailKeyword);
            SynchronizeKeyword(MatCapProperty, MatCapKeyword);
            SynchronizeKeyword(DynamicFibersProperty, DynamicFibersKeyword);
            SynchronizeKeyword(FireProperty, FireKeyword);
            SynchronizeKeyword(InternalFireProperty, InternalFireKeyword);
            SynchronizeKeyword(CausticsProperty, CausticsKeyword);
            SynchronizeKeyword(RefractionProperty, RefractionKeyword);
            SynchronizeKeyword(RefractionDispersionProperty, RefractionDispersionKeyword);
            SynchronizeKeyword(RefractionBlurProperty, RefractionBlurKeyword);
            SynchronizeKeyword(FacetNormalProperty, FacetNormalKeyword);
        }

        private void SynchronizeMaterialPassStates()
        {
            foreach (Object target in MaterialEditor.targets)
            {
                Material material = target as Material;
                EnsureBackfacePassEnabled(material);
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
                "色散",
                RefractionDispersionProperty,
                RefractionDispersionKeyword,
                "_ChromaticAberration",
                out ignoredMixed);

            bool blurMixed;
            bool blurEnabled = DrawKeywordProperty(
                "模糊",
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

        protected override string GetPropertyDisplayName(MaterialProperty property)
        {
            if (property != null)
            {
                string label;
                if (ContextualPropertyLabels.TryGetValue(property.name, out label))
                {
                    return label;
                }
            }

            return base.GetPropertyDisplayName(property);
        }

    }
}
