Shader "HoShader/Endfield/URP/Effect"
{
    Properties
    {
        [MainTexture] _MainTex("Main Texture", 2D) = "white" {}
        _SampleTex0("Shared Effect Sample 0", 2D) = "white" {}
        _SampleTex1("Shared Effect Sample 1", 2D) = "white" {}
        _SampleTex2("Shared Effect Sample 2", 2D) = "white" {}
        _TintColor("Tint (Linear Source Value)", Vector) = (1,1,1,1)
        _TintColorIntensity("Tint Intensity", Float) = 1
        _TintColorAlpha("Tint Alpha", Float) = 1
        [ToggleUI] _UseMainTexAsAlpha("Main Red As Alpha", Float) = 1
        [ToggleUI] _UseSampleTex0AsAlpha("Sample 0 Red As Alpha", Float) = 1
        [ToggleUI] _DisableVertColor("Disable Vertex Color", Float) = 0
        [ToggleUI] _DisableParticleInstanceColor("Disable Instance Color Subtraction", Float) = 0
        _BlendMode("Source Blend Mode (0 Alpha / 1 Additive)", Float) = 0
        _InParticle("Source Particle UV Packing", Float) = 1
        _MainTexMipmapBias("Main Mipmap Bias", Float) = 0
        _SampleTex0MipmapBias("Sample 0 Mipmap Bias", Float) = 0
        _SampleTex1MipmapBias("Sample 1 Mipmap Bias", Float) = 0
        _SampleTex2MipmapBias("Sample 2 Mipmap Bias", Float) = 0
        _UseSampleTex1AsAlpha("Sample 1 Red As Alpha", Float) = 1
        _UseSampleTex2AsAlpha("Sample 2 Red As Alpha", Float) = 1
        _MainTexUVSpeed("Main UV Speed", Vector) = (0,0,0,0)
        _MainTexUVRotateMat("Main UV Rotation", Vector) = (1,0,0,1)
        _MainTexUVWeights("Main UV Weights", Vector) = (1,0,0,0)
        _SampleTex0UVSpeed("Sample 0 UV Speed", Vector) = (0,0,0,0)
        _SampleTex0UVRotateMat("Sample 0 UV Rotation", Vector) = (1,0,0,1)
        _SampleTex0UVWeights("Sample 0 UV Weights", Vector) = (1,0,0,0)
        _SampleTex1UVSpeed("Sample 1 UV Speed", Vector) = (0,0,0,0)
        _SampleTex1UVRotateMat("Sample 1 UV Rotation", Vector) = (1,0,0,1)
        _SampleTex1UVWeights("Sample 1 UV Weights", Vector) = (1,0,0,0)
        _SampleTex2UVSpeed("Sample 2 UV Speed", Vector) = (0,0,0,0)
        _SampleTex2UVRotateMat("Sample 2 UV Rotation", Vector) = (1,0,0,1)
        _SampleTex2UVWeights("Sample 2 UV Weights", Vector) = (1,0,0,0)
        _UseMask("Use Mask", Float) = 0
        _UseWeightTex("Use Weight", Float) = 0
        _WeightTexIntensity("Weight Intensity", Float) = 1
        _SampleTex0UseWeight0("Sample 0 Disturb Weight", Float) = 0
        _SampleTex0UseWeight2("Sample 0 Weight Weight", Float) = 0
        _SampleTex0UseWeight3("Sample 0 Mask Weight", Float) = 0
        _SampleTex0UseWeight4("Sample 0 Blend Weight", Float) = 0
        _SampleTex0UseWeight5("Sample 0 Dissolve Weight", Float) = 0
        _SampleTex1UseWeight1("Sample 1 Second Disturb (Withheld)", Float) = 0
        _SampleTex1UseWeight2("Sample 1 Weight", Float) = 0
        _SampleTex1UseWeight3("Sample 1 Mask Weight", Float) = 0
        _SampleTex1UseWeight4("Sample 1 Blend Weight", Float) = 0
        _SampleTex1UseWeight5("Sample 1 Dissolve Weight", Float) = 0
        _SampleTex2UseWeight2("Sample 2 Weight", Float) = 0
        _SampleTex2UseWeight3("Sample 2 Mask Weight", Float) = 0
        _SampleTex2UseWeight4("Sample 2 Blend Weight", Float) = 0
        _SampleTex2UseWeight5("Sample 2 Dissolve Weight", Float) = 0
        _SampleTex1UseDisturb("Sample 1 Disturb Weight", Float) = 0
        _SampleTex2UseDisturb("Sample 2 Disturb Weight", Float) = 0
        _BlendTint("Blend Tint (Linear Source Value)", Vector) = (1,1,1,1)
        _UseDisturb("Use Disturb", Float) = 0
        _UseParticleDisturb("Use Particle Disturb", Float) = 0
        _DisturbUseWeight("Disturb Weight Modulation", Float) = 0
        _UsePolarUV("Use Source Polar UV", Float) = 0
        [HideInInspector] _UseDisturb2("Second Disturb Withheld", Float) = 0
        [HideInInspector] _UseScreenUV("Screen UV Withheld", Float) = 0
        _Bi_Disturb("Bidirectional Disturb", Float) = 0
        _DisturbTex1Normal("Normal Disturb", Float) = 0
        _DisturbUIntensity1("Disturb U", Float) = 0
        _DisturbVIntensity1("Disturb V", Float) = 0
        _MainTexUseDisturb("Main Disturb Weight", Float) = 1
        _UseDissolve("Use Dissolve", Float) = 0
        _DissolveUseWeight("Dissolve Weight", Float) = 0
        _DissolveScheduleOffset("Dissolve Schedule", Float) = 0
        _DissolveEdgeSharp("Dissolve Edge Sharpness", Float) = 1
        _DissolveEmissiveEdge("Dissolve Emissive Edge", Float) = 0
        _DissolveEmissiveColor("Dissolve Emissive (Linear Source Value)", Vector) = (1,1,1,1)
        [HideInInspector] _TintColorSourceGamma("Animated Source Tint", Vector) = (1,1,1,1)
        [HideInInspector] _BlendTintSourceGamma("Animated Source Blend Tint", Vector) = (1,1,1,1)
        [HideInInspector] _DissolveEmissiveColorSourceGamma("Animated Source Dissolve Emissive", Vector) = (1,1,1,1)
        [HideInInspector] _TintColorUsesSourceCurve("Source Tint Curve", Float) = 0
        [HideInInspector] _BlendTintUsesSourceCurve("Source Blend Curve", Float) = 0
        [HideInInspector] _DissolveEmissiveColorUsesSourceCurve("Source Emissive Curve", Float) = 0
        _ExpThreshold("Highlight Threshold", Float) = 1
        _ExpIntensity("Highlight Intensity", Float) = 0
        _IgnorePostExposure("Source Exposure Compensation", Float) = 1
        _VertCameraOffset("Camera Offset", Float) = 0
        [HideInInspector] _DisturbTex1_ST("Source Disturb ST", Vector) = (1,1,0,0)
        [HideInInspector] _DisturbTex2_ST("Source Second Disturb ST", Vector) = (1,1,0,0)
        [HideInInspector] _WeightTex_ST("Source Weight ST", Vector) = (1,1,0,0)
        [HideInInspector] _MaskTex_ST("Source Mask ST", Vector) = (1,1,0,0)
        [HideInInspector] _BlendTex_ST("Source Blend ST", Vector) = (1,1,0,0)
        [HideInInspector] _DissolveTex_ST("Source Dissolve ST", Vector) = (1,1,0,0)
        [HideInInspector] _EffectContractValid("Verified Local Input Contract", Float) = 0
        [HideInInspector] _RenderTransparentAfterDOF("Source Transparent After DoF", Float) = 1
        [HideInInspector] _EffectTime("Explicit VFX Timeline Seconds", Float) = 0
        [HideInInspector] _EffectTimeControls("Source Object Time Controls", Vector) = (0,0,0,0)
        [HideInInspector] _EffectLodFade("Source Object LOD / Opacity", Vector) = (1000,0,0,0)
        [HideInInspector] _EffectInstanceColorSubtract("Source Instance Color Subtraction", Vector) = (0,0,0,0)
        [HideInInspector] _EffectExposure("Source Exposure Reciprocal", Float) = 1
        [HideInInspector] _EffectGlobalMipBias("Source Global Mip Bias", Float) = 0
        [HideInInspector] _EffectDisableAnimateVert("Source Disable Animate Vertex", Float) = 0
        [HideInInspector] _SrcBlend("Source Blend", Float) = 1
        [HideInInspector] _DstBlend("Destination Blend", Float) = 10
        [HideInInspector] _AlphaSrcBlend("Alpha Source Blend", Float) = 1
        [HideInInspector] _AlphaDstBlend("Alpha Destination Blend", Float) = 10
        [HideInInspector] _CullMode("Cull", Float) = 0
        [HideInInspector] _ZTest("Depth Test", Float) = 4
        [HideInInspector] _ZWrite("Depth Write", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+700" }
        Pass
        {
            Name "EffectAfterDepthOfField"
            // The source materials request RenderTransparentAfterDOF. A custom
            // renderer pass must draw this tag after native DoF, before display.
            // There is deliberately no ordinary URP forward fallback.
            Tags { "LightMode"="EndfieldEffectAfterDOF" }
            Cull [_CullMode] ZTest [_ZTest] ZWrite [_ZWrite]
            Blend [_SrcBlend] [_DstBlend], [_AlphaSrcBlend] [_AlphaDstBlend]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EndfieldEffectVertex
            #pragma fragment EndfieldEffectFragment
            #pragma shader_feature_local _ _ENDFIELD_EFFECT_SAMPLE0 _ENDFIELD_EFFECT_SAMPLE01 _ENDFIELD_EFFECT_SAMPLE012 _ENDFIELD_EFFECT_POLAR01
            #pragma multi_compile_instancing
            #define ENDFIELD_EFFECT_AFTER_DOF_PASS 1
            #include "EndfieldEffectCore.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EffectBeforeDepthOfField"
            // The original per-material stage flag selects this custom pass.
            // Ordinary URP transparency must not draw either effect stage.
            Tags { "LightMode"="EndfieldEffectBeforeDOF" }
            Cull [_CullMode] ZTest [_ZTest] ZWrite [_ZWrite]
            Blend [_SrcBlend] [_DstBlend], [_AlphaSrcBlend] [_AlphaDstBlend]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EndfieldEffectVertex
            #pragma fragment EndfieldEffectFragment
            #pragma shader_feature_local _ _ENDFIELD_EFFECT_SAMPLE0 _ENDFIELD_EFFECT_SAMPLE01 _ENDFIELD_EFFECT_SAMPLE012 _ENDFIELD_EFFECT_POLAR01
            #pragma multi_compile_instancing
            #define ENDFIELD_EFFECT_BEFORE_DOF_PASS 1
            #include "EndfieldEffectCore.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
