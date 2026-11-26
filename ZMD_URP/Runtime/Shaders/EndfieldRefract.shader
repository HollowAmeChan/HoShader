Shader "Ho/Endfield/URP/Refract"
{
    Properties
    {
        [Header(Refraction)]
        _RefractTex("Refraction Texture (Source White Default)", 2D) = "white" {}
        _Intensity("Refraction Intensity", Float) = 1
        _TintColorAlpha("Refraction Alpha Strength", Float) = 1
        _Bi_Refract("Signed Refraction", Float) = 0
        _RefractIsNormal("Normal Encoding Mix", Float) = 1
        _RefractDir("Refraction Direction XY", Vector) = (1,1,0,0)
        [EndfieldPackedChannels(U_Speed,Neg2,2,V_Speed,Neg2,2,Particle_U,Neg2,2,Particle_V,Neg2,2)] _RefractUVSpeed("UV Speed XY / Particle Phase ZW", Vector) = (0,0,0,0)
        _RefractTexUVRotate("Refraction UV Rotation", Float) = 0
        _DisableParticleInstanceColor("Ignore Source Instance Alpha Subtraction", Float) = 0
        [Header(Dissolve Variant)]
        _DissolveTex("Dissolve Texture", 2D) = "white" {}
        _DissolveUVSpeed("Dissolve UV Speed XY", Vector) = (0,0,0,0)
        _DissolveUVRotate("Dissolve UV Rotation", Float) = 0
        _DissolveScheduleOffset("Dissolve Schedule Offset", Float) = 0
        _DissolveEdgeSharp("Dissolve Edge Sharpness", Float) = 1
        _DissolveAffectBlend("Dissolve Coverage Mix", Float) = 0
        [Header(Blend RGB Variant)]
        _BlendTex("Blend Texture", 2D) = "white" {}
        [EndfieldPackedChannels(U_Speed,Neg2,2,V_Speed,Neg2,2,Particle_U,Neg2,2,Particle_V,Neg2,2)] _BlendTexUVSpeed("Blend UV Speed XY / Particle Phase ZW", Vector) = (0,0,0,0)
        _BlendTexUVRotate("Blend UV Rotation", Float) = 0
        _BlendTexUseRefract("Blend UV Refraction Mix", Float) = 0
        _UseMainTexAsMask("Main Refraction Mask Mix", Float) = 0
        _UseBlendTexAsAlpha("Blend Red As Alpha Mix", Float) = 1
        _BlendColor("Source Blend Color (Linear Upload)", Vector) = (1,1,1,1)
        _GOffset("Green Displacement", Float) = -1
        _RBIntensity("RGB Split Mix", Float) = 1
        _RBOffset("RGB Displacement XY", Vector) = (0,0,0,0)
        _RBMainColorMask("Source Main Color Mask (Linear Upload)", Vector) = (1,0,0,1)
        _RBOffset1ColorMask("Source Offset 1 Mask (Linear Upload)", Vector) = (0,1,0,1)
        _RBOffset2ColorMask("Source Offset 2 Mask (Linear Upload)", Vector) = (0,0,1,1)
        [Header(Camera Fade)]
        _UseNearCameraFade("Camera Fade", Float) = 0
        _NearCameraFadeDistanceStart("Fade Start 1", Float) = 0.001
        _NearCameraFadeDistanceEnd("Fade End 1", Float) = 10
        _NearCameraFadeDistanceStart2("Fade Start 2", Float) = 120
        _NearCameraFadeDistanceEnd2("Fade End 2", Float) = 100
        [HideInInspector] _EffectContractValid("Verified Exact Input Contract", Float) = 0
        [HideInInspector] _EffectNativeProgram("Audited Native PS Program", Float) = 0
        [HideInInspector] _EffectTime("Explicit Refract Viewer Seconds", Float) = 0
        [HideInInspector] _EffectGlobalMipBias("Source Global Mip Bias", Float) = 0
        [HideInInspector] _EffectLodFade("Source Object LOD Fade", Vector) = (1000,0,0,0)
        [HideInInspector] _EffectInstanceAlphaSubtract("Source Instance Row13 Alpha Subtraction", Float) = 0
        [HideInInspector] _EffectDisableAnimateVert("Source Disable Animate Vertex", Float) = 0
        [HideInInspector] _RenderTransparentAfterDOF("Source Transparent After DoF", Float) = 0
        [HideInInspector] _RenderTransparentAfterDistortion("Source Transparent After Distortion", Float) = 0
        [HideInInspector] _SurfaceType("Deferred Native MV Surface Type", Float) = 1
        [HideInInspector] _EnableTransparentMV("Deferred Native MV Enable", Float) = 0
        [HideInInspector] _SrcBlend("Source RGB Blend", Float) = 5
        [HideInInspector] _DstBlend("Destination RGB Blend", Float) = 10
        [HideInInspector] _CullMode("Source Cull", Float) = 0
        [HideInInspector] _ZTest("Source Depth Test", Float) = 4
        [HideInInspector] _ZWrite("Source Depth Write", Float) = 0
        [HideInInspector] _StencilRef("Source Stencil Reference", Float) = 0
        [HideInInspector] _StencilReadMask("Source Stencil Read Mask", Float) = 255
        [HideInInspector] _StencilComp("Source Stencil Comparison", Float) = 8
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+700" }
        Pass
        {
            Name "RefractBeforeDepthOfField"
            Tags { "LightMode"="EndfieldRefractBeforeDOF" }
            Cull [_CullMode] ZTest [_ZTest] ZWrite [_ZWrite]
            // Source RT0 preserves destination alpha. Serialized alpha blend
            // floats are not consumed by the original Refraction pass.
            Blend [_SrcBlend] [_DstBlend], Zero One
            Stencil { Ref [_StencilRef] ReadMask [_StencilReadMask] Comp [_StencilComp] Pass Keep Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldRefractVertex
            #pragma fragment EndfieldRefractFragment
            #pragma shader_feature_local _ _ENDFIELD_REFRACT_DISSOLVE
            #pragma shader_feature_local _ _ENDFIELD_REFRACT_BLEND_RGB
            #pragma multi_compile_instancing
            #define ENDFIELD_REFRACT_BEFORE_DOF_PASS 1
            #include "EndfieldRefractCore.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "RefractAfterDepthOfField"
            Tags { "LightMode"="EndfieldRefractAfterDOF" }
            Cull [_CullMode] ZTest [_ZTest] ZWrite [_ZWrite]
            Blend [_SrcBlend] [_DstBlend], Zero One
            Stencil { Ref [_StencilRef] ReadMask [_StencilReadMask] Comp [_StencilComp] Pass Keep Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldRefractVertex
            #pragma fragment EndfieldRefractFragment
            #pragma shader_feature_local _ _ENDFIELD_REFRACT_DISSOLVE
            #pragma shader_feature_local _ _ENDFIELD_REFRACT_BLEND_RGB
            #pragma multi_compile_instancing
            #define ENDFIELD_REFRACT_AFTER_DOF_PASS 1
            #include "EndfieldRefractCore.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
