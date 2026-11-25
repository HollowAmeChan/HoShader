Shader "HoShader/Eye URP"
{
    Properties
    {
        _SurfaceMode("Surface Mode", Float) = 0
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        [NoScaleOffset] _CoverageMap("Coverage Map (R)", 2D) = "white" {}
        _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5
        [ToggleUI] _AlphaToCoverage("Alpha to Coverage", Float) = 0
        _TransparentAlphaFloor("Transparent Alpha Floor", Range(0,0.1)) = 0.001
        [ToggleUI] _TransparentZWrite("Transparent Depth Write", Float) = 0
        [Normal] [NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Range(0,2)) = 1
        _Smoothness("Smoothness", Range(0,1)) = 0.65
        _OcclusionSource("AO Source", Float) = 0
        [NoScaleOffset] _OcclusionMap("AO Map (R)", 2D) = "white" {}
        _OcclusionStrength("AO Strength", Range(0,1)) = 1
        _MainLightStrength("Main Light Strength", Range(0,2)) = 1
        _ReceiveShadows("Shadow Influence", Range(0,1)) = 1
        _EnvironmentDiffuse("Environment Diffuse", Range(0,2)) = 1
        _EnvironmentReflection("Environment Reflection", Range(0,2)) = 1
        _ShadowTint("Shadow Tint", Color) = (0.70,0.70,0.75,1)
        _SpecularStrength("Direct Specular Strength", Range(0,2)) = 0.8
        [ToggleUI] _UseHoCastShadows("Ho Cast Shadows", Float) = 0
        _HoCharacterCaptureOpacity("Ho Eye Capture Opacity", Range(0,1)) = 1
        [ToggleUI] _CastShadows("Cast Shadows", Float) = 1
        _Cull("Cull", Float) = 2
        _QueueOffset("Queue Offset", Range(-50,50)) = 0
        [HideInInspector] _DstBlend("Destination Blend", Float) = 0
        [HideInInspector] _ZWrite("Depth Write", Float) = 1
        [HideInInspector] _AlphaToMask("Forward Alpha to Mask", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]
        ZWrite On

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One [_DstBlend]
            ZWrite [_ZWrite]
            AlphaToMask [_AlphaToMask]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex EyeForwardVertex
            #pragma fragment EyeForwardFragment
            #include_with_pragmas "EyeForwardVariants.hlsl"
            #include "EyeForward.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex EyeShadowVertex
            #pragma fragment EyeDepthFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "EyeDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex EyeDepthVertex
            #pragma fragment EyeDepthFragment
            #pragma multi_compile_instancing
            #include "EyeDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormalsOnly" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex EyeVertex
            #pragma fragment EyeDepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "EyeDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_GEOMETRY_BUFFER"
            Tags { "LightMode" = "HoGeometryBuffer" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EyeVertex
            #pragma fragment EyeHoGeometryFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #define HOSHADER_EYE_HO_GEOMETRY 1
            #include "EyeHoBuffers.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_OBJECT_BUFFER"
            Tags { "LightMode" = "HoObjectBuffer" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EyeDepthVertex
            #pragma fragment EyeHoObjectFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile _ _HO_OBJECT_BUFFER_MSAA
            #pragma multi_compile _ _HO_OBJECT_BUFFER_SELECTION
            #define HOSHADER_EYE_HO_OBJECT 1
            #include "EyeHoBuffers.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_SURFACE_BUFFER"
            Tags { "LightMode" = "HoSurfaceBuffer" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EyeVertex
            #pragma fragment EyeHoSurfaceFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #define HOSHADER_EYE_HO_SURFACE 1
            #include "EyeHoBuffers.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_CHARACTER_CAPTURE"
            Tags { "LightMode" = "HoCharacterCapture" }
            Blend One OneMinusSrcAlpha
            ZWrite On

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EyeForwardVertex
            #pragma fragment EyeHoCaptureFragment
            #include_with_pragmas "EyeForwardVariants.hlsl"
            #define HOSHADER_EYE_HO_CAPTURE 1
            #include "EyeHoBuffers.hlsl"
            ENDHLSL
        }
    }

    CustomEditor "HoShader.SkinStylizedURP.Editor.EyeShaderGUI"
    Fallback Off
}
