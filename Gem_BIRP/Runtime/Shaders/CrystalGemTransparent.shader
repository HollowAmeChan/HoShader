Shader "HoShader/Gem/BIRP/Crystal Gem Transparent"
{
    Properties
    {
        _BaseColor ("基础颜色", Color) = (0.18,0.45,0.95,1)
        _MainTex ("主贴图", 2D) = "white" {}
        _OpacityMaskTex ("可见性遮罩 (R)", 2D) = "white" {}
        _NormalMap ("法线贴图", 2D) = "bump" {}
        _EdgeMaskTex ("边缘遮罩 (R)", 2D) = "white" {}
        [HoSoftRange] _EdgeMaskStrength ("边缘遮罩强度", Range(0.0, 4.0)) = 1.0
        [HoSoftRange] _EdgeMaskPower ("边缘遮罩指数", Range(0.05, 4.0)) = 1.0
        [HoSoftRange] _EdgeMaskContrast ("边缘遮罩对比", Range(0.0, 4.0)) = 1.0
        [HoSoftRange] _EdgeMaskOffset ("边缘遮罩偏移", Range(-1.0, 1.0)) = 0.0
        _ThicknessMaskTex ("厚度遮罩 (R)", 2D) = "white" {}
        [HoSoftRange] _ThicknessMaskStrength ("厚度遮罩强度", Range(0.0, 4.0)) = 1.0
        [HoSoftRange] _ThicknessMaskPower ("厚度遮罩指数", Range(0.05, 4.0)) = 1.0
        [HoSoftRange] _ThicknessMaskContrast ("厚度遮罩对比", Range(0.0, 4.0)) = 1.0
        [HoSoftRange] _ThicknessMaskOffset ("厚度遮罩偏移", Range(-1.0, 1.0)) = 0.0
        _ParallaxHeightTex ("表面视差高度 (R)", 2D) = "gray" {}
        [HoSoftRange] _ParallaxStrength ("表面视差强度", Range(0.0, 4.0)) = 1.0
        [HoSoftRange] _NormalStrength ("法线强度", Range(0.0, 4.0)) = 1.0
        [HoSoftRange] _SphericalNormalBlend ("球形法线混合", Range(0.0, 1.0)) = 0.5
        [HoSoftRange] _FacetNormalStrength ("强度", Range(0.0, 1.0)) = 0.0
        _FacetNormalStrengthMask ("强度遮罩 (R)", 2D) = "white" {}
        [HoSoftRange] _FacetNormalScale ("晶胞密度", Range(0.1, 8.0)) = 1.0
        [HoSoftRange] _FacetNormalDepth ("细节深度", Range(0.0, 1.0)) = 0.22
        [HoSoftRange] _FacetNormalEdgeSoftness ("边界柔和度", Range(0.05, 1.0)) = 0.35
        [HoSoftRange] _FacetNormalRandomness ("方向随机度", Range(0.0, 1.0)) = 0.75
        [HoSoftRange] _FacetNormalSeed ("随机种子", Range(0.0, 100.0)) = 17.0
        [HoSoftRange] _FresnelPower ("菲涅尔范围", Range(0.05, 8.0)) = 1.0
        [HoSoftRange] _BaseTintStrength ("基础颜色染色", Range(0.0, 1.0)) = 0.25
        [HideInInspector] _EnableRefraction ("编译屏幕折射", Float) = 1
        [HoSoftRange] _IOR ("折射率", Range(1.001, 2.5)) = 1.45
        [HoSoftRange] _RefractionDistortion ("折射偏移", Range(-0.25, 0.25)) = 0.04
        [HoSoftRange] _RefractionFresnelPower ("折射菲涅尔", Range(0.05, 8.0)) = 1.0
        [HDR] _RefractionTint ("折射染色", Color) = (1,1,1,1)
        [HoSoftRange] _RefractionContrast ("折射对比", Range(0.25, 4.0)) = 1.2
        [HoSoftRange] _ChromaticAberration ("色散", Range(-0.08, 0.25)) = 0.0
        [HoSoftRange] _RefractionBlur ("折射模糊强度", Range(0.0, 1.0)) = 0.35
        [HoSoftRange] _RefractionBlurRadius ("折射模糊半径 (像素)", Range(0.0, 4.0)) = 1.25
        [HoSoftRange] _CausticsStrength ("内部焦散强度", Range(0.0, 8.0)) = 1.0
        _CausticsStrengthMask ("内部焦散强度遮罩 (R)", 2D) = "white" {}
        [NoScaleOffset] _CausticsRamp ("内部焦散渐变", 2D) = "white" {}
        [HDR] _CausticsColor ("内部焦散颜色", Color) = (0.55,0.85,1.0,1)
        [HoSoftRange] _CausticsScale ("内部焦散密度", Range(0.35, 16.0)) = 3.5
        [HoSoftRange] _CausticsSharpness ("内部焦散锐度", Range(0.0, 1.0)) = 0.35
        [HoSoftRange] _CausticsThreshold ("内部焦散阈值", Range(0.0, 0.90)) = 0.38
        [HoSoftRange] _CausticsFlowSpeed ("内部焦散流速", Range(-2.0, 2.0)) = 0.0
        [HoSoftRange] _CausticsThicknessWeight ("厚度影响", Range(0.0, 1.0)) = 0.8
        [HoSoftRange] _CausticsLightInfluence ("主光方向影响", Range(0.0, 1.0)) = 0.25
        [HoSoftRange] _BackfaceStrength ("背面强度", Range(0.0, 1.0)) = 0.35
        [HoSoftRange] _BackfaceContrast ("背面对比", Range(0.25, 4.0)) = 1.5
        [Toggle] _BackfacePreview ("预览背面输入", Float) = 0

        _OutlineMaskTex ("描边厚度遮罩 (R)", 2D) = "white" {}
        [HoSoftRange] _OutlineWidth ("描边宽度", Range(0.0, 0.05)) = 0.006
        [HDR] _OutlineColor ("描边颜色与透明度", Color) = (0.1,0.1,0.1,0.75)
        [HoSoftRange] _OutlineAngleCorrection ("视角厚度修正", Range(0.0, 1.0)) = 0.5
        [Enum(None, 0, VertexR, 1, VertexRGBA, 2)] _OutlineVertexColorMode ("顶点色用途", Int) = 0
        [HoSoftRange] _OutlineMainColorMix ("主色影响", Range(0.0, 1.0)) = 0.25
        [HoSoftRange] _OutlineLightColorMix ("灯光颜色影响", Range(0.0, 1.0)) = 0.5
        [HoSoftRange] _OutlineLightStrength ("灯光明暗影响", Range(0.0, 1.0)) = 0.5
        [HoSoftRange] _OutlineShadowReceive ("阴影影响", Range(0.0, 1.0)) = 0.5
        [HideInInspector] _EnableOutline ("编译描边", Float) = 0

        [HoSoftRange] _BodyLightingStrength ("主体明暗强度", Range(0.0, 1.0)) = 0.65
        [HoSoftRange] _BodyAmbientStrength ("环境底光", Range(0.0, 1.0)) = 0.25
        [HoSoftRange] _ShadowReceiveStrength ("接收阴影强度", Range(0.0, 1.0)) = 1.0
        [Toggle] _EnableShadowCaster ("投射阴影", Float) = 1
        [HoSoftRange] _ShadowCasterCutoff ("投影裁剪阈值", Range(0.0, 1.0)) = 0.5

        [HoSoftRange] _FillLightStrength ("补光1强度", Range(0.0, 1.0)) = 0.12
        [HDR] _FillLightColor ("补光1颜色", Color) = (1,1,1,1)
        [HoSoftRange] _FillLightViewRotation ("补光1视角旋转（圈）", Range(0.0, 1.0)) = 0.55
        [HoSoftRange] _FillLightThreshold ("补光1显现阈值", Range(0.0, 1.0)) = 0.5
        [HoSoftRange] _FillLightSharpness ("补光1边界锐度", Range(0.0, 1.0)) = 0.6
        [HoSoftRange] _FillLight2Strength ("补光2强度", Range(0.0, 1.0)) = 0.12
        [HDR] _FillLight2Color ("补光2颜色", Color) = (1,1,1,1)
        [HoSoftRange] _FillLight2ViewRotation ("补光2视角旋转（圈）", Range(0.0, 1.0)) = 0.35
        [HoSoftRange] _FillLight2Threshold ("补光2显现阈值", Range(0.0, 1.0)) = 0.5
        [HoSoftRange] _FillLight2Sharpness ("补光2边界锐度", Range(0.0, 1.0)) = 0.6
        [HoSoftRange] _FireEmissionStrength ("火彩总强度", Range(0.0, 32.0)) = 0.0
        _FireStrengthMask ("火彩总强度遮罩 (R)", 2D) = "white" {}
        [NoScaleOffset] _FireEmissionRamp ("火彩颜色渐变", 2D) = "white" {}
        [HDR] _FireEmissionColor ("火彩 HDR 颜色", Color) = (1,1,1,1)
        [HoSoftRange] _FireSaturation ("火彩饱和度", Range(0.0, 4.0)) = 2.0
        [HoSoftRange] _FireHueOffset ("火彩色相偏移", Range(0.0, 1.0)) = 0.0

        [HoSoftRange] _FireFacetStrength ("切面火彩强度", Range(0.0, 8.0)) = 1.0
        [HoSoftRange] _FireFacetColorVariation ("逐面颜色混合", Range(0.0, 1.0)) = 1.0
        [HoSoftRange] _FireSharpness ("切面火彩锐度", Range(0.0, 1.0)) = 0.72
        [HoSoftRange] _FireThreshold ("切面显现阈值", Range(0.0, 4.0)) = 0.8
        [HoSoftRange] _FireFresnelWeight ("切面边缘权重", Range(0.0, 2.0)) = 0.75

        [HoSoftRange] _FireInternalStrength ("内部折射火彩强度", Range(0.0, 8.0)) = 1.0
        [HoSoftRange] _FireDispersion ("火彩色散", Range(0.0, 0.25)) = 0.04
        [HoSoftRange] _FireBounces ("内部折返次数", Range(1.0, 4.0)) = 3.0
        [HoSoftRange] _FireFacetScale ("折返法线频率", Range(1.0, 64.0)) = 20.0
        [HoSoftRange] _FireEnvironmentStrength ("环境火彩", Range(0.0, 8.0)) = 1.0
        [HoSoftRange] _FireInternalSceneStrength ("屏幕透射火彩", Range(0.0, 2.0)) = 0.35
        [HoSoftRange] _FireInternalThreshold ("内部亮度阈值", Range(0.0, 4.0)) = 0.35
        [HoSoftRange] _FireInternalSoftness ("内部过渡柔和度", Range(0.0, 1.0)) = 0.65

        [HoSoftRange] _FireHighlightStrength ("高光火彩强度", Range(0.0, 8.0)) = 0.0
        [HoSoftRange] _FireLightStrength ("灯光响应", Range(0.0, 8.0)) = 1.5
        [HoSoftRange] _FireHighlightSharpness ("高光火彩锐度", Range(0.0, 1.0)) = 0.78
        [HoSoftRange] _FireHighlightThreshold ("高光显现阈值", Range(0.0, 1.0)) = 0.12
        [HoSoftRange] _FireHighlightFresnelWeight ("高光边缘权重", Range(0.0, 2.0)) = 0.5

        [HoSoftRange] _FireSparkleStrength ("微型闪烁强度", Range(0.0, 8.0)) = 0.0
        [HoSoftRange] _FireSparkleAngularSize ("闪烁显现范围", Range(0.0, 1.0)) = 0.55
        [HoSoftRange] _FireSparkleScale ("多边形尺度", Range(2.0, 256.0)) = 42.0
        [HoSoftRange] _FireSparkleDensity ("多边形密度", Range(0.0, 1.0)) = 0.18
        [HoSoftRange] _FireSparklePolygonInset ("多边形间隙", Range(0.0, 0.2)) = 0.035
        [HoSoftRange] _FireSparklePolygonSoftness ("多边形边缘柔和度", Range(0.0, 0.08)) = 0.006
        [HoSoftRange] _FireSparkleColorVariation ("闪烁颜色变化", Range(0.0, 1.0)) = 1.0
        [HoSoftRange] _FireScintillation ("闪烁变化", Range(0.0, 1.0)) = 0.5
        [HoSoftRange] _FireSparkleSpeed ("闪烁速度", Range(0.0, 4.0)) = 0.65
        [HoSoftRange] _CrackStrength ("光隙强度", Range(0.0, 4.0)) = 1.0
        _CrackStrengthMask ("强度遮罩 (R)", 2D) = "white" {}
        [HoSoftRange] _CrackEmissionStrength ("自发光强度", Range(0.0, 8.0)) = 1.0

        [Enum(World, 0, Local, 1, LocalOneToOne, 2)] _VolumeSpace ("采样空间", Int) = 1
        _VolumeOffset ("空间偏移 XYZ", Vector) = (0,0,0,0)
        _VolumeStretch ("结构拉伸 XYZ", Vector) = (1,1,1,0)
        [HoSoftRange] _StepLength ("结构深度", Range(0.0, 4.0)) = 1.0
        [HoSoftRange] _FieldStepFade ("深度衰减", Range(0.0, 2.0)) = 1.0
        [HoSoftRange] _VolumeNoiseScale ("结构密度", Range(0.001, 4.0)) = 0.25
        [NoScaleOffset] _CrackMainTex ("主噪声 (R)", 2D) = "gray" {}
        [HoSoftRange] _VolumeMainPower ("结构对比", Range(0.05, 4.0)) = 0.8
        [HoSoftRange] _VolumeMainMultiply ("结构强度", Range(0.0, 16.0)) = 2.25
        [NoScaleOffset] _CrackDetailTex ("细节噪声 (R)", 2D) = "gray" {}
        [HoSoftRange] _VolumeSecondaryStrength ("细节强度", Range(0.0, 1.0)) = 0.35
        [HoSoftRange] _FieldShapePower ("结构形状", Range(0.05, 4.0)) = 1.25

        [HoSoftRange] _InternalRayBend ("内部光路弯曲", Range(0.05, 8.0)) = 1.0
        [Toggle] _UseSurfaceNoise ("启用表面噪声", Int) = 1
        _SurfaceNoise ("噪声", 2D) = "white" {}
        [HoSoftRange] _SurfaceNoiseScale ("表面噪声缩放", Range(0.001, 8.0)) = 1.0
        [HoSoftRange] _SurfaceNoiseStrength ("表面噪声强度", Range(0.0, 1.0)) = 1.0
        [HoSoftRange] _SurfaceNoiseParallax ("表面噪声视差", Range(0.0, 32.0)) = 5.0
        [HDR] _GlowColor0 ("暗部颜色", Color) = (4.38,1.93,0,1)
        [HDR] _GlowColor1 ("中间颜色", Color) = (3.73,3.86,3.86,1)
        [HDR] _GlowColor2 ("亮部颜色", Color) = (4.74,4.11,2.17,1)
        [HoSoftRange] _GlowThreshold1 ("中间起点", Range(0.0, 1.0)) = 0.5
        [HoSoftRange] _GlowThreshold2 ("亮部起点", Range(0.0, 1.0)) = 1.0
        [HoSoftRange] _GlowVolumePower ("辉光结构", Range(0.05, 4.0)) = 1.0
        [HoSoftRange] _GlowContrast ("辉光对比", Range(0.25, 4.0)) = 1.0
        [HoSoftRange] _GlowThicknessWeight ("厚度权重", Range(0.0, 1.0)) = 1.0
        [HoSoftRange] _GlowEdgeWeight ("边缘权重", Range(0.0, 2.0)) = 0.25
        [HoSoftRange] _GlowFresnelWeight ("菲涅尔权重", Range(0.0, 1.0)) = 0.0

        _MatCapTex ("MatCap", 2D) = "black" {}
        [HDR] _MatCapColor ("MatCap 颜色", Color) = (1,1,1,1)
        [HoSoftRange] _MatCapStrength ("MatCap 强度", Range(0.0, 4.0)) = 1.0
        _MatCapStrengthMask ("MatCap 强度遮罩 (R)", 2D) = "white" {}
        [HoSoftRange] _MatCapFresnel ("MatCap 菲涅尔", Range(0.0, 1.0)) = 0.35
        [Enum(Add, 0, Multiply, 1, Screen, 2)] _MatCapBlendMode ("MatCap 叠加模式", Int) = 0
        [HoSoftRange] _InclusionStrength ("絮状杂质强度", Range(0.0, 1.0)) = 0.75
        _InclusionStrengthMask ("絮状杂质强度遮罩 (R)", 2D) = "white" {}
        [HoSoftRange] _FiberBrightness ("絮状亮度", Range(0.0, 4.0)) = 1.25
        [HoSoftRange] _FiberFresnel ("絮状边缘混合", Range(0.0, 1.0)) = 0.25

        [HoSoftRange] _FiberFlowSpeed ("流动速度", Range(0.0, 4.0)) = 0.0
        [HoSoftRange] _FiberFlowStrength ("流动强度", Range(0.0, 1.0)) = 0.0
        [HoSoftRange] _FiberFlowPhase ("流动相位", Range(0.0, 6.283)) = 0.0

        [Enum(World, 0, Local, 1, LocalOneToOne, 2)] _FiberSpace ("絮状采样空间", Int) = 1
        _FiberOffset ("絮状采样偏移 XYZ", Vector) = (0,0,0,0)

        [Enum(Fractal, 0, Marble, 1, Veins, 2)] _FiberMode ("动态絮状模式", Int) = 0
        [HoSoftRange] _FiberScale ("絮状密度", Range(0.5, 6.0)) = 2.25
        [HoSoftRange] _FiberDepth ("絮状深度", Range(0.0, 16.0)) = 12.0
        [HoSoftRange] _FiberSharpness ("絮状锐度", Range(0.25, 8.0)) = 1.15

        [HDR] _FiberMainColor ("絮状主色", Color) = (1,0.72,0.18,1)
        [HDR] _FiberSecondaryColor ("絮状变化色", Color) = (1,0.16,0.02,1)
        [HoSoftRange] _FiberColorVariation ("絮状颜色变化", Range(0.0, 1.0)) = 0.65

        [HoSoftRange] _Smoothness ("平滑度", Range(0.0, 1.0)) = 0.9
        [HoSoftRange] _ReflectionStrength ("反射强度", Range(0.0, 1.0)) = 0.35
        _ReflectionStrengthMask ("反射强度遮罩 (R)", 2D) = "white" {}
        [HoSoftRange] _ReflectionFresnel ("反射菲涅尔", Range(0.05, 4.0)) = 1.0
        [HoSoftRange] _ReflectionRoughness ("反射粗糙度", Range(0.0, 1.0)) = 0.08
        [HDR] _ReflectionTint ("反射染色", Color) = (1,1,1,1)
        [HoSoftRange] _HighlightSharpness ("高光锐度", Range(0.0, 1.0)) = 1.0
        [HoSoftRange] _HighlightStrength ("高光强度", Range(0.0, 8.0)) = 1.0
        _HighlightStrengthMask ("高光强度遮罩 (R)", 2D) = "white" {}
        [HDR] _HighlightColor ("高光颜色", Color) = (1,1,1,1)
        [HideInInspector] _EnableInternalCracks ("编译内部光隙", Float) = 0
        [HideInInspector] _EnableInternalCracksDetail ("编译次级光隙", Float) = 0
        [HideInInspector] _EnableMatCap ("编译 MatCap", Float) = 0
        [HideInInspector] _EnableInclusions ("编译絮状杂质", Float) = 0
        [HideInInspector] _EnableFireEmission ("编译外部火彩", Float) = 0
        [HideInInspector] _EnableFireInternal ("编译内部折射火彩", Float) = 0
        [HideInInspector] _EnableSpectralFire ("编译高成本光谱折返", Float) = 0
        [HideInInspector] _EnableCaustics ("编译内部焦散", Float) = 0
        [HideInInspector] _EnableRefractionDispersion ("编译折射色散", Float) = 0
        [HideInInspector] _EnableRefractionBlur ("编译折射模糊", Float) = 0
        [HideInInspector] _EnableFacetNormal ("编译次级法线", Float) = 0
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
    UNITY_DECLARE_TEX2D(_OutlineMaskTex);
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
    sampler2D _GrabTexture;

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

        float _BaseTintStrength;
        float _IOR;
        float _RefractionDistortion;
        float _RefractionFresnelPower;
        float4 _RefractionTint;
        float _RefractionContrast;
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
        float _VolumeSecondaryStrength;
        float _FieldShapePower;
        float _FieldStepFade;
        float _InternalRayBend;
        uint _UseSurfaceNoise;
        float4 _SurfaceNoise_ST;
        float _SurfaceNoiseScale;
        float _SurfaceNoiseStrength;
        float _SurfaceNoiseParallax;
        float4 _GlowColor0;
        float4 _GlowColor1;
        float4 _GlowColor2;
        float _GlowThreshold1;
        float _GlowThreshold2;
        float _GlowVolumePower;
        float _GlowContrast;
        float _GlowThicknessWeight;
        float _GlowEdgeWeight;
        float _GlowFresnelWeight;
        float _VolumeSpace;
        float4 _VolumeOffset;
        float4 _VolumeStretch;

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
        float _BackfaceStrength;
        float _BackfaceContrast;
        float _BackfacePreview;
        float4 _OutlineMaskTex_ST;
        float _OutlineWidth;
        float4 _OutlineColor;
        float _OutlineAngleCorrection;
        float _OutlineVertexColorMode;
        float _OutlineMainColorMix;
        float _OutlineLightColorMix;
        float _OutlineLightStrength;
        float _OutlineShadowReceive;
        float _BodyLightingStrength;
        float _BodyAmbientStrength;
        float _ShadowReceiveStrength;
        float _EnableShadowCaster;
        float _ShadowCasterCutoff;
        float _FillLightStrength;
        float4 _FillLightColor;
        float _FillLightViewRotation;
        float _FillLightThreshold;
        float _FillLightSharpness;
        float _FillLight2Strength;
        float4 _FillLight2Color;
        float _FillLight2ViewRotation;
        float _FillLight2Threshold;
        float _FillLight2Sharpness;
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
            Name "ForwardTransparent"
            Tags { "LightMode" = "ForwardBase" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            // Mark pixels covered by the front surface so the expanded outline
            // pass can reject its interior while keeping transparent depth writes off.
            Stencil
            {
                Ref 1
                ReadMask 1
                WriteMask 1
                Comp Always
                Pass Replace
            }

            CGPROGRAM
            #pragma vertex GemVert
            #pragma fragment GemFragFrontfaceCore
            #pragma multi_compile_fwdbase
            #pragma shader_feature_local_fragment _GEM_INTERNAL_CRACKS
            #pragma shader_feature_local_fragment _GEM_INTERNAL_CRACKS_DETAIL
            #pragma shader_feature_local_fragment _GEM_MATCAP
            #pragma shader_feature_local_fragment _GEM_INCLUSIONS
            #pragma shader_feature_local_fragment _GEM_FIRE_EMISSION
            #pragma shader_feature_local_fragment _GEM_FIRE_INTERNAL
            #pragma shader_feature_local_fragment _GEM_CAUSTICS
            #pragma shader_feature_local_fragment _GEM_REFRACTION
            #pragma shader_feature_local_fragment _GEM_REFRACTION_DISPERSION
            #pragma shader_feature_local_fragment _GEM_REFRACTION_BLUR
            #pragma shader_feature_local_fragment _GEM_FACET_NORMAL
            ENDCG
        }

        GrabPass { }

        Pass
        {
            Name "BackfaceTransparent"
            Tags { "LightMode" = "ForwardBase" }
            Blend One Zero, Zero One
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
            #pragma shader_feature_local_fragment _GEM_REFRACTION
            #pragma shader_feature_local_fragment _GEM_REFRACTION_DISPERSION
            #pragma shader_feature_local_fragment _GEM_REFRACTION_BLUR
            #pragma shader_feature_local_fragment _GEM_FACET_NORMAL
            ENDCG
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "ForwardBase" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Front

            Stencil
            {
                Ref 1
                ReadMask 1
                WriteMask 1
                Comp NotEqual
                Pass Keep
            }

            CGPROGRAM
            #pragma vertex GemVertOutline
            #pragma fragment GemFragOutline
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _GEM_OUTLINE
            ENDCG
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            CGPROGRAM
            #pragma vertex GemVertShadowCaster
            #pragma fragment GemFragShadowCaster
            #pragma multi_compile_shadowcaster
            ENDCG
        }
    }

    Fallback Off
    CustomEditor "HoShader.GemBIRP.Editor.GemTransparentShaderGUI"
}
