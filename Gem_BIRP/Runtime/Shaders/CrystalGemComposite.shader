Shader "HoShader/Gem/BIRP/Crystal Gem Composite"
{
    Properties
    {
        [HideInInspector] _EnableInternalCracks ("编译内部裂痕", Float) = 0
        [HideInInspector] _EnableInternalCracksDetail ("编译次级裂痕", Float) = 0
        [HideInInspector] _EnableMatCap ("编译 MatCap", Float) = 0
        [HideInInspector] _EnableInclusions ("编译絮状杂质", Float) = 0

        _BaseColor ("基础颜色", Color) = (0.18,0.45,0.95,1)
        _MainTex ("主贴图", 2D) = "white" {}
        _OpacityMaskTex ("可见性遮罩 (R)", 2D) = "white" {}
        [HoSoftRange] _Cutoff ("Alpha 裁剪", Range(0.0, 1.0)) = 0.5
        _NormalMap ("法线贴图", 2D) = "bump" {}
        _EdgeMaskTex ("边缘遮罩 (R)", 2D) = "white" {}
        _ThicknessMaskTex ("厚度遮罩 (R)", 2D) = "white" {}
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

        [Space(8)] [HoSoftRange] _ColorProcessStrength ("颜色处理强度", Range(0.0, 1.0)) = 0.75
        [HDR] _OuterTint ("外层染色", Color) = (1,1,1,1)
        [HDR] _InnerTint ("内部染色", Color) = (0.5,0.5,0.5,1)
        [HoSoftRange] _ThicknessTintStrength ("厚度染色强度", Range(0.0, 1.0)) = 1.0
        [Space(4)] [HDR] _EdgeTint ("边缘染色", Color) = (1,1,1,1)
        [HoSoftRange] _EdgeTintStrength ("边缘染色强度", Range(0.0, 1.0)) = 0.25
        [HoSoftRange] _FresnelTintStrength ("菲涅尔染色强度", Range(0.0, 1.0)) = 0.5
        [HoSoftRange] _FresnelTintPower ("菲涅尔染色范围", Range(0.05, 8.0)) = 1.0
        [HoSoftRange] _CrackStrength ("光隙强度", Range(0.0, 4.0)) = 1.0
        _CrackStrengthMask ("强度遮罩 (R)", 2D) = "white" {}
        [HoSoftRange] _CrackEmissionStrength ("自发光强度", Range(0.0, 8.0)) = 1.0

        [Enum(World, 0, Local, 1, LocalOneToOne, 2)] _VolumeSpace ("采样空间", Int) = 1
        _VolumeOffset ("空间偏移 XYZ", Vector) = (0,0,0,0)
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
        [HoSoftRange] _InclusionStrength ("絮状杂质强度", Range(0.0, 1.0)) = 1.0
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

        [HoSoftRange] _EnvironmentStrength ("环境强度", Range(0.0, 4.0)) = 1.0
        [HoSoftRange] _DirectLightStrength ("直接光强度", Range(0.0, 4.0)) = 1.0
        [Space(8)]
        [HoSoftRange] _ShadowStrength ("阴影强度", Range(0.0, 1.0)) = 1.0
        [HoSoftRange] _ShadowCastStrength ("投影强度", Range(0.0, 1.0)) = 1.0
        [HoSoftRange] _ShadowBorder ("阴影边界", Range(0.0, 1.0)) = 0.5
        [HoSoftRange] _ShadowBlur ("阴影模糊", Range(0.0, 2.0)) = 1.0
        [HoSoftRange] _ShadowReceiveOffset ("接收阴影偏移", Range(-0.1, 0.1)) = 0.0
        [HoSoftRange] _ShadowCasterOffset ("投影深度偏移", Range(-0.1, 0.1)) = 0.0
        [NoScaleOffset] _ShadowRamp ("阴影 LUT 渐变", 2D) = "white" {}
        [HoSoftRange] _ShadowRampStrength ("阴影 LUT 强度", Range(0.0, 1.0)) = 0.0
        [HoSoftRange] _HighlightSharpness ("高光锐度", Range(0.0, 1.0)) = 1.0
        [HoSoftRange] _HighlightStrength ("高光强度", Range(0.0, 8.0)) = 1.0
        _HighlightStrengthMask ("高光强度遮罩 (R)", 2D) = "white" {}
        [HDR] _HighlightColor ("高光颜色", Color) = (1,1,1,1)
        [HoSoftRange] _ReflectionStrength ("反射强度", Range(0.0, 1.0)) = 0.18
        _ReflectionStrengthMask ("反射强度遮罩 (R)", 2D) = "white" {}
        [HoSoftRange] _ReflectionFresnel ("反射菲涅尔", Range(0.05, 4.0)) = 1.0
        [HoSoftRange] _ReflectionRoughness ("反射粗糙度", Range(0.0, 1.0)) = 0.08
        [Enum(Off, 0, Front, 1, Back, 2)] _Cull ("剔除模式", Int) = 2
    }

    CGINCLUDE
    #pragma target 4.5
    #pragma multi_compile_instancing
    
    #include "UnityCG.cginc"
    #include "Lighting.cginc"
    #include "AutoLight.cginc"
    #include "UnityStandardUtils.cginc"
    
    UNITY_DECLARE_TEX2D(_CrackMainTex);
    UNITY_DECLARE_TEX2D_NOSAMPLER(_CrackDetailTex);
    sampler2D _MainTex;
    UNITY_DECLARE_TEX2D(_OpacityMaskTex);
    UNITY_DECLARE_TEX2D_NOSAMPLER(_CrackStrengthMask);
    sampler2D _NormalMap;
    UNITY_DECLARE_TEX2D_NOSAMPLER(_EdgeMaskTex);
    UNITY_DECLARE_TEX2D_NOSAMPLER(_ThicknessMaskTex);
    UNITY_DECLARE_TEX2D_NOSAMPLER(_ParallaxHeightTex);
    UNITY_DECLARE_TEX2D_NOSAMPLER(_FacetNormalStrengthMask);
    sampler2D _SurfaceNoise;
    UNITY_DECLARE_TEX2D_NOSAMPLER(_InclusionStrengthMask);
    sampler2D _ShadowRamp;
    sampler2D _MatCapTex;
    UNITY_DECLARE_TEX2D_NOSAMPLER(_MatCapStrengthMask);
    UNITY_DECLARE_TEX2D_NOSAMPLER(_ReflectionStrengthMask);
    UNITY_DECLARE_TEX2D_NOSAMPLER(_HighlightStrengthMask);

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor;
        float4 _MainTex_ST;
        float4 _OpacityMaskTex_ST;
        float _Cutoff;
        float4 _NormalMap_ST;
        float4 _EdgeMaskTex_ST;
        float4 _ThicknessMaskTex_ST;
        float4 _ParallaxHeightTex_ST;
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
        float _ColorProcessStrength;
        float4 _OuterTint;
        float4 _InnerTint;
        float _ThicknessTintStrength;
        float4 _EdgeTint;
        float _EdgeTintStrength;
        float _FresnelTintStrength;
        float _FresnelTintPower;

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
        float _FresnelPower;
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

        float _EnvironmentStrength;
        float _DirectLightStrength;
        float _ShadowStrength;
        float _ShadowCastStrength;
        float _ShadowBorder;
        float _ShadowBlur;
        float _ShadowReceiveOffset;
        float _ShadowCasterOffset;
        float _ShadowRampStrength;
        float _HighlightSharpness;
        float _HighlightStrength;
        float4 _HighlightStrengthMask_ST;
        float4 _HighlightColor;
        float _ReflectionStrength;
        float4 _ReflectionStrengthMask_ST;
        float _ReflectionFresnel;
        float _ReflectionRoughness;
    CBUFFER_END

    #include "crystal_gem_composite_core.hlsl"
    ENDCG

    SubShader
    {
        Tags
        {
                        "RenderType" = "TransparentCutout"
            "Queue" = "Geometry+100"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "ForwardBase" }
            Blend Off
            ZWrite On
            Cull [_Cull]

            CGPROGRAM
            #pragma vertex GemVert
            #pragma fragment GemFragForward
            #pragma multi_compile_fwdbase
            #pragma shader_feature_local_fragment _GEM_INTERNAL_CRACKS
            #pragma shader_feature_local_fragment _GEM_INTERNAL_CRACKS_DETAIL
            #pragma shader_feature_local_fragment _GEM_MATCAP
            #pragma shader_feature_local_fragment _GEM_INCLUSIONS
            #pragma shader_feature_local_fragment _GEM_FACET_NORMAL
            ENDCG
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            CGPROGRAM
            #pragma vertex GemVertShadowCaster
            #pragma fragment GemFragDepth
            #pragma multi_compile_shadowcaster
            ENDCG
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull [_Cull]

            CGPROGRAM
            #pragma vertex GemVertDepth
            #pragma fragment GemFragDepth
            ENDCG
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            CGPROGRAM
            #pragma vertex GemVertDepth
            #pragma fragment GemFragDepthNormals
            ENDCG
        }
    }

    Fallback Off
    CustomEditor "HoShader.GemBIRP.Editor.GemCompositeShaderGUI"
}
