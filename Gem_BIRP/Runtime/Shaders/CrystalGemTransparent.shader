Shader "HoShader/Gem/BIRP/Crystal Gem Transparent"
{
    Properties
    {
        _BaseColor ("基础颜色", Color) = (0.18,0.45,0.95,1)
        _MainTex ("主贴图", 2D) = "white" {}
        _OpacityMaskTex ("可见性遮罩 (R)", 2D) = "white" {}
        _NormalMap ("法线贴图", 2D) = "bump" {}
        _EdgeMaskTex ("边缘遮罩 (R)", 2D) = "white" {}
        _EdgeMaskStrength ("边缘遮罩强度", Range(0.0, 4.0)) = 1.0
        _EdgeMaskPower ("边缘遮罩指数", Range(0.05, 4.0)) = 1.0
        _EdgeMaskContrast ("边缘遮罩对比", Range(0.0, 4.0)) = 1.0
        _EdgeMaskOffset ("边缘遮罩偏移", Range(-1.0, 1.0)) = 0.0
        _ThicknessMaskTex ("厚度遮罩 (R)", 2D) = "white" {}
        _ThicknessMaskStrength ("厚度遮罩强度", Range(0.0, 4.0)) = 1.0
        _ThicknessMaskPower ("厚度遮罩指数", Range(0.05, 4.0)) = 1.0
        _ThicknessMaskContrast ("厚度遮罩对比", Range(0.0, 4.0)) = 1.0
        _ThicknessMaskOffset ("厚度遮罩偏移", Range(-1.0, 1.0)) = 0.0
        _ParallaxHeightTex ("表面视差高度 (R)", 2D) = "gray" {}
        _ParallaxStrength ("表面视差强度", Range(0.0, 4.0)) = 1.0
        _NormalStrength ("法线强度", Range(0.0, 4.0)) = 1.0
        _SphericalNormalBlend ("球形法线混合", Range(0.0, 1.0)) = 0.5
        _FacetNormalStrength ("逐面次级法线强度", Range(0.0, 1.0)) = 0.0
        _FacetNormalStrengthMask ("逐面次级法线遮罩 (R)", 2D) = "white" {}
        _FacetNormalScale ("逐面次级法线密度", Range(1.0, 64.0)) = 12.0
        _FacetNormalDepth ("逐面次级法线深度", Range(0.0, 1.0)) = 0.22
        _FacetNormalEdgeSoftness ("逐面边界柔和度", Range(0.05, 1.0)) = 0.35
        _FacetNormalRandomness ("逐面方向随机度", Range(0.0, 1.0)) = 0.75
        _FacetNormalSeed ("逐面随机种子", Range(0.0, 100.0)) = 17.0
        _FresnelPower ("整体菲涅尔范围", Range(0.05, 8.0)) = 1.0
        _Opacity ("可见区域强度", Range(0.0, 1.0)) = 1.0
        _OpticalBlend ("半透明程度（前景不透明度）", Range(0.0, 1.0)) = 0.72
        _BaseTintStrength ("基础颜色染色", Range(0.0, 1.0)) = 0.25
        [Toggle] _EnableRefraction ("启用屏幕折射", Float) = 1
        _IOR ("折射率", Range(1.001, 2.5)) = 1.45
        _RefractionDistortion ("折射偏移", Range(-0.25, 0.25)) = 0.04
        _RefractionFresnelPower ("折射菲涅尔", Range(0.05, 8.0)) = 1.0
        [HDR] _RefractionTint ("折射染色", Color) = (1,1,1,1)
        _RefractionContrast ("折射对比", Range(0.25, 4.0)) = 1.2
        _RefractionFallbackStrength ("失败回退混合强度", Range(0.0, 1.0)) = 0.75
        _RefractionFallbackSoftness ("失败回退过渡柔和度", Range(0.0, 1.0)) = 0.45
        _RefractionFallbackRoughness ("环境回退粗糙度", Range(0.0, 1.0)) = 0.15
        [HDR] _RefractionFallbackTint ("环境回退染色", Color) = (1,1,1,1)
        _RefractionFallbackFloor ("失败区域最低亮度", Range(0.0, 0.25)) = 0.03
        _ChromaticAberration ("色散", Range(-0.08, 0.25)) = 0.0
        _RefractionBlur ("折射模糊强度", Range(0.0, 1.0)) = 0.35
        _RefractionBlurRadius ("折射模糊半径 (像素)", Range(0.0, 4.0)) = 1.25
        _CausticsStrength ("内部焦散强度", Range(0.0, 8.0)) = 1.0
        _CausticsStrengthMask ("内部焦散强度遮罩 (R)", 2D) = "white" {}
        [NoScaleOffset] _CausticsRamp ("内部焦散渐变", 2D) = "white" {}
        [HDR] _CausticsColor ("内部焦散颜色", Color) = (0.55,0.85,1.0,1)
        _CausticsScale ("内部焦散密度", Range(0.25, 32.0)) = 6.0
        _CausticsSharpness ("内部焦散锐度", Range(0.0, 1.0)) = 0.65
        _CausticsThreshold ("内部焦散阈值", Range(0.0, 0.98)) = 0.62
        _CausticsFlowSpeed ("内部焦散流速", Range(-2.0, 2.0)) = 0.0
        _CausticsThicknessWeight ("厚度影响", Range(0.0, 1.0)) = 0.7
        _CausticsLightInfluence ("主光方向影响", Range(0.0, 1.0)) = 0.0
        [HideInInspector] _DoubleSidedMode ("双面模式", Float) = 0
        [HDR] _BackfaceColor ("背面颜色", Color) = (1,1,1,1)
        _BackfaceStrength ("背面强度", Range(0.0, 1.0)) = 0.35
        _BackfaceTransmission ("背面透射", Range(0.0, 1.0)) = 0.15
        _BackfaceRoughness ("背面粗糙度", Range(0.0, 1.0)) = 0.65
        _BackfaceReflectionStrength ("背面反射补偿", Range(0.0, 1.0)) = 0.28
        _BackfaceMatCapStrength ("背面 MatCap 补偿", Range(0.0, 1.0)) = 0.22
        _BackfaceHighlightStrength ("背面高光补偿", Range(0.0, 1.0)) = 0.28
        _BackfaceFireStrength ("背面火彩补偿", Range(0.0, 1.0)) = 0.24
        _BackfaceFillStrength ("背面补光倍率", Range(0.0, 1.0)) = 0.55
        _FrontBackSeparation ("正背面分离", Range(0.0, 1.0)) = 0.45
        [HideInInspector] _DoubleSidedDebug ("正背面诊断", Float) = 0

        _FillLightStrength ("稳定补光强度", Range(0.0, 1.0)) = 0.12
        [HDR] _FillLightColor ("稳定补光颜色", Color) = (1,1,1,1)
        _FillLightViewRotation ("稳定补光视角偏转", Range(0.0, 1.0)) = 0.55
        _FillLightThreshold ("稳定补光显现阈值", Range(0.0, 1.0)) = 0.5
        _FillLightSharpness ("稳定补光边界锐度", Range(0.0, 1.0)) = 0.6
        _FireEmissionStrength ("火彩总强度", Range(0.0, 32.0)) = 0.0
        _FireStrengthMask ("火彩总强度遮罩 (R)", 2D) = "white" {}
        [NoScaleOffset] _FireEmissionRamp ("火彩颜色渐变", 2D) = "white" {}
        [HDR] _FireEmissionColor ("火彩 HDR 颜色", Color) = (1,1,1,1)
        _FireSaturation ("火彩饱和度", Range(0.0, 4.0)) = 2.0
        _FireHueOffset ("火彩色相偏移", Range(0.0, 1.0)) = 0.0

        _FireFacetStrength ("切面火彩强度", Range(0.0, 8.0)) = 1.0
        _FireFacetColorVariation ("逐面颜色混合", Range(0.0, 1.0)) = 1.0
        _FireSharpness ("切面火彩锐度", Range(0.0, 1.0)) = 0.72
        _FireThreshold ("切面显现阈值", Range(0.0, 4.0)) = 0.8
        _FireFresnelWeight ("切面边缘权重", Range(0.0, 2.0)) = 0.75

        _FireInternalStrength ("内部折射火彩强度", Range(0.0, 8.0)) = 1.0
        _FireDispersion ("火彩色散", Range(0.0, 0.25)) = 0.04
        _FireBounces ("内部折返次数", Range(1.0, 4.0)) = 3.0
        _FireFacetScale ("折返法线频率", Range(1.0, 64.0)) = 20.0
        _FireEnvironmentStrength ("环境火彩", Range(0.0, 8.0)) = 1.0
        _FireInternalSceneStrength ("屏幕透射火彩", Range(0.0, 2.0)) = 0.35
        _FireInternalThreshold ("内部亮度阈值", Range(0.0, 4.0)) = 0.35
        _FireInternalSoftness ("内部过渡柔和度", Range(0.0, 1.0)) = 0.65

        _FireHighlightStrength ("高光火彩强度", Range(0.0, 8.0)) = 0.0
        _FireLightStrength ("灯光响应", Range(0.0, 8.0)) = 1.5
        _FireHighlightSharpness ("高光火彩锐度", Range(0.0, 1.0)) = 0.78
        _FireHighlightThreshold ("高光显现阈值", Range(0.0, 1.0)) = 0.12
        _FireHighlightFresnelWeight ("高光边缘权重", Range(0.0, 2.0)) = 0.5

        _FireSparkleStrength ("微型闪烁强度", Range(0.0, 8.0)) = 0.0
        _FireSparkleAngularSize ("闪烁显现范围", Range(0.0, 1.0)) = 0.55
        _FireSparkleScale ("多边形尺度", Range(2.0, 256.0)) = 42.0
        _FireSparkleDensity ("多边形密度", Range(0.0, 1.0)) = 0.18
        _FireSparklePolygonInset ("多边形间隙", Range(0.0, 0.2)) = 0.035
        _FireSparklePolygonSoftness ("多边形边缘柔和度", Range(0.0, 0.08)) = 0.006
        _FireSparkleColorVariation ("闪烁颜色变化", Range(0.0, 1.0)) = 1.0
        _FireScintillation ("闪烁变化", Range(0.0, 1.0)) = 0.5
        _FireSparkleSpeed ("闪烁速度", Range(0.0, 4.0)) = 0.65
        _CrackStrength ("内部裂痕强度", Range(0.0, 4.0)) = 1.0
        _CrackStrengthMask ("内部裂痕强度遮罩 (R)", 2D) = "white" {}
        _CrackEmissionStrength ("裂痕自发光", Range(0.0, 8.0)) = 1.0

        [Enum(World, 0, Local, 1, LocalOneToOne, 2)] _VolumeSpace ("体积空间", Int) = 1
        _VolumeOffset ("体积偏移 XYZ", Vector) = (0,0,0,0)
        _StepLength ("步进长度", Range(0.0, 4.0)) = 1.0
        _FieldStepFade ("步进衰减", Range(0.0, 2.0)) = 1.0
        _VolumeNoiseScale ("噪声缩放", Range(0.001, 4.0)) = 0.25
        [NoScaleOffset] _CrackMainTex ("主裂痕噪声 (R)", 2D) = "gray" {}
        _VolumeMainPower ("主裂痕指数", Range(0.05, 4.0)) = 0.8
        _VolumeMainMultiply ("主裂痕强度", Range(0.0, 16.0)) = 2.25
        [NoScaleOffset] _CrackDetailTex ("次级裂痕噪声 (R)", 2D) = "gray" {}
        _VolumeSecondaryPower ("次级裂痕指数", Range(0.05, 4.0)) = 0.5
        _VolumeSecondaryMultiply ("次级裂痕强度", Range(0.0, 8.0)) = 0.125
        _VolumeSecondaryIntersect ("次级裂痕混合", Range(0.0, 4.0)) = 1.0
        _FieldMaskPower ("场遮罩指数", Range(0.05, 4.0)) = 1.25

        _InternalRayBend ("内部光路弯曲", Range(0.05, 8.0)) = 1.0
        [Toggle] _UseSurfaceNoise ("启用表面噪声", Int) = 1
        _SurfaceNoise ("表面噪声", 2D) = "white" {}
        _SurfaceNoiseScale ("表面噪声缩放", Range(0.001, 8.0)) = 1.0
        _SurfaceNoiseStrength ("表面噪声强度", Range(0.0, 1.0)) = 1.0
        _SurfaceNoiseParallax ("表面噪声视差", Range(0.0, 32.0)) = 5.0
        [NoScaleOffset] _GlowRamp ("辉光渐变", 2D) = "white" {}
        [HDR] _GlowTint ("辉光染色", Color) = (1,1,1,1)
        _GlowContrast ("辉光对比", Range(0.25, 4.0)) = 1.0
        _GlowThicknessWeight ("厚度权重", Range(0.0, 1.0)) = 1.0
        _GlowEdgeWeight ("边缘权重", Range(0.0, 2.0)) = 0.25
        _GlowFresnelWeight ("菲涅尔权重", Range(0.0, 1.0)) = 0.0

        _MatCapTex ("MatCap", 2D) = "black" {}
        [HDR] _MatCapColor ("MatCap 颜色", Color) = (1,1,1,1)
        _MatCapStrength ("MatCap 强度", Range(0.0, 4.0)) = 1.0
        _MatCapStrengthMask ("MatCap 强度遮罩 (R)", 2D) = "white" {}
        _MatCapFresnel ("MatCap 菲涅尔", Range(0.0, 1.0)) = 0.35
        [Enum(Add, 0, Multiply, 1, Screen, 2)] _MatCapBlendMode ("MatCap 叠加模式", Int) = 0
        _InclusionStrength ("絮状杂质强度", Range(0.0, 1.0)) = 0.75
        _InclusionStrengthMask ("絮状杂质强度遮罩 (R)", 2D) = "white" {}
        _FiberBrightness ("絮状亮度", Range(0.0, 4.0)) = 1.25
        _FiberFresnel ("絮状边缘混合", Range(0.0, 1.0)) = 0.25

        _FiberFlowSpeed ("流动速度", Range(0.0, 4.0)) = 0.0
        _FiberFlowStrength ("流动强度", Range(0.0, 1.0)) = 0.0
        _FiberFlowPhase ("流动相位", Range(0.0, 6.283)) = 0.0

        [Enum(World, 0, Local, 1, LocalOneToOne, 2)] _FiberSpace ("絮状采样空间", Int) = 1
        _FiberOffset ("絮状采样偏移 XYZ", Vector) = (0,0,0,0)

        [Enum(Fractal, 0, Marble, 1, Veins, 2)] _FiberMode ("动态絮状模式", Int) = 0
        _FiberScale ("絮状密度", Range(0.5, 6.0)) = 2.25
        _FiberDepth ("絮状深度", Range(0.0, 16.0)) = 12.0
        _FiberSharpness ("絮状锐度", Range(0.25, 8.0)) = 1.15

        [HDR] _FiberMainColor ("絮状主色", Color) = (1,0.72,0.18,1)
        [HDR] _FiberSecondaryColor ("絮状变化色", Color) = (1,0.16,0.02,1)
        _FiberColorVariation ("絮状颜色变化", Range(0.0, 1.0)) = 0.65

        _Smoothness ("平滑度", Range(0.0, 1.0)) = 0.9
        _ReflectionStrength ("反射强度", Range(0.0, 1.0)) = 0.35
        _ReflectionStrengthMask ("反射强度遮罩 (R)", 2D) = "white" {}
        _ReflectionFresnel ("反射菲涅尔", Range(0.05, 4.0)) = 1.0
        _ReflectionRoughness ("反射粗糙度", Range(0.0, 1.0)) = 0.08
        [HDR] _ReflectionTint ("反射染色", Color) = (1,1,1,1)
        _HighlightSharpness ("高光锐度", Range(0.0, 1.0)) = 1.0
        _HighlightStrength ("高光强度", Range(0.0, 8.0)) = 1.0
        _HighlightStrengthMask ("高光强度遮罩 (R)", 2D) = "white" {}
        [HDR] _HighlightColor ("高光颜色", Color) = (1,1,1,1)
        [Enum(Off, 0, Front, 1, Back, 2)] _Cull ("剔除模式", Int) = 2

        [HideInInspector] _EnableInternalCracks ("编译内部裂痕", Float) = 0
        [HideInInspector] _EnableInternalCracksDetail ("编译次级裂痕", Float) = 0
        [HideInInspector] _EnableMatCap ("编译 MatCap", Float) = 0
        [HideInInspector] _EnableInclusions ("编译絮状杂质", Float) = 0
        [HideInInspector] _EnableFireEmission ("编译外部火彩", Float) = 0
        [HideInInspector] _EnableFireInternal ("编译内部折射火彩", Float) = 0
        [HideInInspector] _EnableSpectralFire ("编译高成本光谱折返", Float) = 0
        [HideInInspector] _EnableCaustics ("编译内部焦散", Float) = 0
        [HideInInspector] _EnableRefractionDispersion ("编译折射色散", Float) = 0
        [HideInInspector] _EnableRefractionBlur ("编译折射模糊", Float) = 0
        [HideInInspector] _EnableRefractionDebug ("编译折射调试", Float) = 0
        [HideInInspector] _EnableFacetNormal ("编译逐面次级法线", Float) = 0
        [HideInInspector] _RefractionDebugMode ("折射调试视图", Float) = 3
        [HideInInspector] _UseDoubleSidedPass ("旧双 Pass 正反面", Float) = 0
        [HideInInspector] _BackfaceWeight ("旧背面贡献", Float) = 0.5
        [HideInInspector] _FillLightViewStrength ("旧补光视线影响", Float) = 1.0
        [HideInInspector] _FillLightDirectivity ("旧补光集中度", Float) = 3.0
        [HideInInspector] _FillLightWrap ("旧补光包裹", Float) = 0.5
        [HideInInspector] _FillLightEdgeWeight ("旧补光边缘权重", Float) = 0.25
        [HideInInspector] _FireSparkleSize ("旧闪烁尺寸", Float) = 0.45
        [HideInInspector] _FireSparkleSharpness ("旧闪烁斑块锐度", Float) = 0.65
        [HideInInspector] _FireSparkleEdgeThreshold ("旧闪烁边缘起点", Float) = 0.55
        [HideInInspector] _FireSparkleEdgeSoftness ("旧闪烁边缘柔和度", Float) = 0.12
        [HideInInspector] _RefractionStrength ("旧折射强度", Float) = 0.04
        [HideInInspector] _ThicknessParallaxStrength ("旧厚度视差强度", Float) = 1.0
        [HideInInspector] _GemContractVersion ("材质契约版本", Float) = 0
        [HideInInspector] _EnableInternalField ("旧内部场编译开关", Float) = 0
        [HideInInspector] _EnableDynamicFibers ("旧动态絮状编译开关", Float) = 0
        [HideInInspector] _FieldStrength ("旧内部场强度", Float) = 1.0
        [HideInInspector] _GlowStrength ("旧辉光强度", Float) = 1.0
        [HideInInspector] _FiberStrength ("旧动态絮状强度", Float) = 0.75
        [HideInInspector] _EnableFire ("旧火彩编译开关", Float) = 0
        [HideInInspector] _FireStrength ("旧火彩强度", Float) = 0.0
        [HideInInspector] _FireTint ("旧火彩染色", Color) = (1,1,1,1)
        [HideInInspector] _VolumeNoise ("旧体积噪声", 2D) = "gray" {}
    }

    CGINCLUDE
    #pragma target 4.5
    #pragma multi_compile_instancing
    #pragma instancing_options renderinglayer

    #include "UnityCG.cginc"
    #include "Lighting.cginc"
    #include "AutoLight.cginc"
    #include "UnityStandardUtils.cginc"

    UNITY_DECLARE_TEX2D(_CrackMainTex);
    UNITY_DECLARE_TEX2D_NOSAMPLER(_CrackDetailTex);
    sampler2D _MainTex;
    UNITY_DECLARE_TEX2D(_OpacityMaskTex);
    sampler2D _GlowRamp;
    UNITY_DECLARE_TEX2D_NOSAMPLER(_FireStrengthMask);
    sampler2D _FireEmissionRamp;
    UNITY_DECLARE_TEX2D_NOSAMPLER(_CausticsStrengthMask);
    sampler2D _CausticsRamp;
    UNITY_DECLARE_TEX2D_NOSAMPLER(_CrackStrengthMask);
    sampler2D _NormalMap;
    UNITY_DECLARE_TEX2D_NOSAMPLER(_EdgeMaskTex);
    UNITY_DECLARE_TEX2D_NOSAMPLER(_ThicknessMaskTex);
    UNITY_DECLARE_TEX2D_NOSAMPLER(_ParallaxHeightTex);
    UNITY_DECLARE_TEX2D_NOSAMPLER(_FacetNormalStrengthMask);
    sampler2D _SurfaceNoise;
    UNITY_DECLARE_TEX2D_NOSAMPLER(_InclusionStrengthMask);
    sampler2D _MatCapTex;
    UNITY_DECLARE_TEX2D_NOSAMPLER(_MatCapStrengthMask);
    UNITY_DECLARE_TEX2D_NOSAMPLER(_ReflectionStrengthMask);
    UNITY_DECLARE_TEX2D_NOSAMPLER(_HighlightStrengthMask);
    sampler2D _GemBackgroundTexture;
    float4 _GemBackgroundTexture_TexelSize;

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor;
        float4 _MainTex_ST;
        float4 _OpacityMaskTex_ST;
        float4 _NormalMap_ST;
        float4 _EdgeMaskTex_ST;
        float4 _ThicknessMaskTex_ST;
        float4 _ParallaxHeightTex_ST;
        float _EdgeMaskStrength;
        float _EdgeMaskPower;
        float _EdgeMaskContrast;
        float _EdgeMaskOffset;
        float _ThicknessMaskStrength;
        float _ThicknessMaskPower;
        float _ThicknessMaskContrast;
        float _ThicknessMaskOffset;
        float _ParallaxStrength;
        float _NormalStrength;
        float _SphericalNormalBlend;
        float4 _FacetNormalStrengthMask_ST;
        float _FacetNormalStrength;
        float _FacetNormalScale;
        float _FacetNormalDepth;
        float _FacetNormalEdgeSoftness;
        float _FacetNormalRandomness;
        float _FacetNormalSeed;
        float _FresnelPower;

        float _Opacity;
        float _OpticalBlend;
        float _BaseTintStrength;
        float _EnableRefraction;
        float _IOR;
        float _RefractionDistortion;
        float _RefractionFresnelPower;
        float4 _RefractionTint;
        float _RefractionContrast;
        float _RefractionFallbackStrength;
        float _RefractionFallbackSoftness;
        float _RefractionFallbackRoughness;
        float4 _RefractionFallbackTint;
        float _RefractionFallbackFloor;
        float _RefractionDebugMode;
        float _ChromaticAberration;
        float _RefractionBlur;
        float _RefractionBlurRadius;

        float _CausticsStrength;
        float4 _CausticsStrengthMask_ST;
        float4 _CausticsColor;
        float _CausticsScale;
        float _CausticsSharpness;
        float _CausticsThreshold;
        float _CausticsFlowSpeed;
        float _CausticsThicknessWeight;
        float _CausticsLightInfluence;

        float _FireEmissionStrength;
        float4 _FireStrengthMask_ST;
        float4 _FireEmissionColor;
        float _FireSaturation;
        float _FireHueOffset;

        float _FireFacetStrength;
        float _FireFacetColorVariation;
        float _FireSharpness;
        float _FireThreshold;
        float _FireFresnelWeight;

        float _FireInternalStrength;
        float _FireDispersion;
        float _FireBounces;
        float _FireFacetScale;
        float _FireEnvironmentStrength;
        float _FireInternalSceneStrength;
        float _FireInternalThreshold;
        float _FireInternalSoftness;

        float _FireHighlightStrength;
        float _FireLightStrength;
        float _FireHighlightSharpness;
        float _FireHighlightThreshold;
        float _FireHighlightFresnelWeight;

        float _FireSparkleStrength;
        float _FireSparkleDensity;
        float _FireSparkleAngularSize;
        float _FireSparkleScale;
        float _FireSparklePolygonInset;
        float _FireSparklePolygonSoftness;
        float _FireSparkleColorVariation;
        float _FireScintillation;
        float _FireSparkleSpeed;

        float _CrackStrength;
        float4 _CrackStrengthMask_ST;
        float _CrackEmissionStrength;
        float _StepLength;
        float _VolumeNoiseScale;
        float _VolumeMainPower;
        float _VolumeMainMultiply;
        float _VolumeSecondaryPower;
        float _VolumeSecondaryMultiply;
        float _VolumeSecondaryIntersect;
        float _FieldMaskPower;
        float _FieldStepFade;
        float _InternalRayBend;
        uint _UseSurfaceNoise;
        float4 _SurfaceNoise_ST;
        float _SurfaceNoiseScale;
        float _SurfaceNoiseStrength;
        float _SurfaceNoiseParallax;
        float4 _GlowTint;
        float _GlowContrast;
        float _GlowThicknessWeight;
        float _GlowEdgeWeight;
        float _GlowFresnelWeight;
        float _VolumeSpace;
        float4 _VolumeOffset;

        float4 _MatCapTex_ST;
        float4 _MatCapColor;
        float _MatCapStrength;
        float4 _MatCapStrengthMask_ST;
        float _MatCapFresnel;
        float _MatCapBlendMode;

        float _InclusionStrength;
        float4 _InclusionStrengthMask_ST;
        float _FiberMode;
        float _FiberFlowSpeed;
        float _FiberFlowStrength;
        float _FiberFlowPhase;
        float _FiberSpace;
        float4 _FiberOffset;
        float _FiberScale;
        float _FiberDepth;
        float _FiberBrightness;
        float _FiberSharpness;
        float _FiberFresnel;
        float4 _FiberMainColor;
        float4 _FiberSecondaryColor;
        float _FiberColorVariation;

        float _Smoothness;
        float _ReflectionStrength;
        float4 _ReflectionStrengthMask_ST;
        float _ReflectionFresnel;
        float _ReflectionRoughness;
        float4 _ReflectionTint;
        float _HighlightSharpness;
        float _HighlightStrength;
        float4 _HighlightStrengthMask_ST;
        float4 _HighlightColor;
        float _DoubleSidedMode;
        float4 _BackfaceColor;
        float _BackfaceStrength;
        float _BackfaceTransmission;
        float _BackfaceRoughness;
        float _BackfaceReflectionStrength;
        float _BackfaceMatCapStrength;
        float _BackfaceHighlightStrength;
        float _BackfaceFireStrength;
        float _BackfaceFillStrength;
        float _FrontBackSeparation;
        float _DoubleSidedDebug;
        float _FillLightStrength;
        float4 _FillLightColor;
        float _FillLightViewRotation;
        float _FillLightThreshold;
        float _FillLightSharpness;
        float _Cull;
    CBUFFER_END

    #include "crystal_gem_transparent_core.hlsl"
    ENDCG

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-100"
            "IgnoreProjector" = "True"
        }

        GrabPass { "_GemBackgroundTexture" }

        Pass
        {
            Name "BackfaceTransparent"
            Tags { "LightMode" = "ForwardBase" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Front

            CGPROGRAM
            #pragma vertex GemVert
            #pragma fragment GemFragBackface
            #pragma multi_compile_fwdbase
            #pragma shader_feature_local_fragment _GEM_INTERNAL_CRACKS
            #pragma shader_feature_local_fragment _GEM_INTERNAL_CRACKS_DETAIL
            #pragma shader_feature_local_fragment _GEM_MATCAP
            #pragma shader_feature_local_fragment _GEM_INCLUSIONS
            #pragma shader_feature_local_fragment _GEM_FIRE_EMISSION
            #pragma shader_feature_local_fragment _GEM_FIRE_INTERNAL
            #pragma shader_feature_local_fragment _GEM_CAUSTICS
            #pragma shader_feature_local_fragment _GEM_REFRACTION_DISPERSION
            #pragma shader_feature_local_fragment _GEM_REFRACTION_BLUR
            #pragma shader_feature_local_fragment _GEM_REFRACTION_DEBUG
            #pragma shader_feature_local_fragment _GEM_FACET_NORMAL
            ENDCG
        }

        Pass
        {
            Name "ForwardTransparent"
            Tags { "LightMode" = "ForwardBase" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            CGPROGRAM
            #pragma vertex GemVert
            #pragma fragment GemFragFrontface
            #pragma multi_compile_fwdbase
            #pragma shader_feature_local_fragment _GEM_INTERNAL_CRACKS
            #pragma shader_feature_local_fragment _GEM_INTERNAL_CRACKS_DETAIL
            #pragma shader_feature_local_fragment _GEM_MATCAP
            #pragma shader_feature_local_fragment _GEM_INCLUSIONS
            #pragma shader_feature_local_fragment _GEM_FIRE_EMISSION
            #pragma shader_feature_local_fragment _GEM_FIRE_INTERNAL
            #pragma shader_feature_local_fragment _GEM_CAUSTICS
            #pragma shader_feature_local_fragment _GEM_REFRACTION_DISPERSION
            #pragma shader_feature_local_fragment _GEM_REFRACTION_BLUR
            #pragma shader_feature_local_fragment _GEM_REFRACTION_DEBUG
            #pragma shader_feature_local_fragment _GEM_FACET_NORMAL
            ENDCG
        }
    }

    Fallback Off
    CustomEditor "HoShader.GemBIRP.Editor.GemTransparentShaderGUI"
}
