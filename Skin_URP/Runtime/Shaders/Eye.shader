Shader "Ho/Skin/URP/Eye"
{
    Properties
    {
        [Title(Skin_URP Eye)]
        [Main(EyeSurface, _, off, off)] _GUI_EyeSurface("Surface", Float) = 0
        [SubEnum(EyeSurface, Opaque, 0, Cutout, 1, Transparent, 2)] _SurfaceMode("Surface Mode", Float) = 0
        [Sub(EyeSurface)] [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [Sub(EyeSurface)] [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        [Tex(EyeSurface)] [NoScaleOffset] _CoverageMap("Coverage Map (R)", 2D) = "white" {}
        [Sub(EyeSurface)] _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5
        [SubToggle(EyeSurface, _)] _AlphaToCoverage("Alpha to Coverage", Float) = 0
        [Sub(EyeSurface)] _TransparentAlphaFloor("Transparent Alpha Floor", Range(0,0.1)) = 0.001
        [SubToggle(EyeSurface, _)] _TransparentZWrite("Transparent Depth Write", Float) = 0

        [Main(EyePbr, _, off, off)] _GUI_EyePbr("PBR", Float) = 0
        [Tex(EyePbr, _BumpScale)] [Normal] [NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        [Hidden] _BumpScale("Normal Strength", Range(0,2)) = 1
        [Sub(EyePbr)] _Smoothness("Smoothness Without Map", Range(0,1)) = 0.65
        [Tooltip(Linear R times map multiplier own UV0 transform)]
        [Sub(EyePbr)] _SmoothnessMap("Smoothness Map (R)", 2D) = "white" {}
        [Sub(EyePbr)] _SmoothnessMapScale("Smoothness Map Multiplier", Range(0,1)) = 1

        [Main(EyeAo, _, off, off)] _GUI_EyeAo("AO", Float) = 0
        [SubEnum(EyeAo, AO Map R, 0, Base Map Alpha, 1)] _OcclusionSource("AO Source", Float) = 0
        [Tex(EyeAo)] [NoScaleOffset] _OcclusionMap("AO Map (R)", 2D) = "white" {}
        [Sub(EyeAo)] _OcclusionStrength("AO Strength", Range(0,1)) = 1
        [Tex(EyeAo)] [NoScaleOffset] _RealtimeAOMask("Ho Realtime AO Mask (R)", 2D) = "white" {}
        [Sub(EyeAo)] _RealtimeAOStrength("Ho Realtime AO Strength", Range(0,1)) = 1
        [Sub(EyeAo)] _RealtimeAOContrast("Ho Realtime AO Contrast", Range(0,4)) = 1
        [Sub(EyeAo)] _RealtimeAOLevel("Ho Realtime AO Level", Range(-1,1)) = 0

        [Main(EyeLighting, _, off, off)] _GUI_EyeLighting("Lighting", Float) = 0
        [Sub(EyeLighting)] _MainLightStrength("Main Light Strength", Range(0,2)) = 1
        [Sub(EyeLighting)] _ReceiveShadows("Shadow Influence", Range(0,1)) = 1

        [Main(EyeEnvironment, _, off, off)] _GUI_EyeEnvironment("Environment Lighting", Float) = 0
        [Sub(EyeEnvironment)] _EnvironmentDiffuse("Environment Diffuse", Range(0,2)) = 1
        [Sub(EyeEnvironment)] _EnvironmentReflection("Environment Reflection", Range(0,2)) = 1

        [Main(EyeShadow, _, off, off)] _GUI_EyeShadow("Shadow Response", Float) = 0
        [ShadowRamp(EyeShadow, RGBA, Centers, Skin)] [NoScaleOffset] _ShadowRamp("Shadow Ramp (RGBA)", 2D) = "white" {}
        [Sub(EyeShadow)] _ShadowTint("Shadow Tint", Color) = (0.70,0.70,0.75,1)
        [HideInInspector] _ShadowResponseMode ("Shadow Response Encoding", Float) = 0
        [ShowIf(_ShadowResponseMode, Greater, 0.5)] [Tooltip(Enables the imported or edited response weights without changing the native lighting settings)] [SubToggle(EyeShadow, _)] _ShadowResponseEnabled ("Response Enabled", Float) = 1
        [HideInInspector] _ShadowResponseNormal ("Imported Normal Weights", Vector) = (1,1,1,0)
        [HideInInspector] _ShadowResponseReceive ("Imported Shadow Reception", Vector) = (1,1,1,0)
        [HideInInspector] _ShadowResponseParams ("Imported Strength Main Environment Backface", Vector) = (1,0,0,0)
        [HideInInspector] _ShadowResponseMaskParams ("Imported Mask Type Border Blur AO", Vector) = (0,1,1,1)
        [HideInInspector] _ShadowResponseAOParams ("Imported AO Source Weight Level Contrast", Vector) = (3,1,0,1)
        [HideInInspector] _ShadowResponseColor1 ("Imported Shadow Color 1", Color) = (0.82,0.76,0.85,1)
        [HideInInspector] _ShadowResponseColor2 ("Imported Shadow Color 2", Color) = (0.68,0.66,0.79,0)
        [HideInInspector] _ShadowResponseColor3 ("Imported Shadow Color 3", Color) = (0.5,0.5,0.5,0)
        [HideInInspector] _ShadowResponseBorderColor ("Imported Shadow Border Color", Color) = (1,0.1,0,1)
        [HideInInspector] [NoScaleOffset] _ShadowResponseStrengthMask ("Imported Strength Mask", 2D) = "white" {}
        [HideInInspector] [NoScaleOffset] _ShadowResponseReceiveMask ("Imported Receive Mask", 2D) = "white" {}
        [HideInInspector] [NoScaleOffset] _ShadowResponseColorTex1 ("Imported Shadow Color Map 1", 2D) = "black" {}
        [HideInInspector] [NoScaleOffset] _ShadowResponseColorTex2 ("Imported Shadow Color Map 2", 2D) = "black" {}
        [HideInInspector] [NoScaleOffset] _ShadowResponseColorTex3 ("Imported Shadow Color Map 3", 2D) = "black" {}
        [HideInInspector] [NoScaleOffset] _ShadowResponseAOMap ("Imported AO Map", 2D) = "white" {}
        [HideInInspector] [NoScaleOffset] _ShadowResponseAOMask ("Imported AO Mask", 2D) = "white" {}

        [Main(EyeSpecular, _, off, off)] _GUI_EyeSpecular("Specular", Float) = 0
        [Sub(EyeSpecular)] _SpecularStrength("Direct Specular Strength", Range(0,2)) = 0.8

        [Main(EyeEmission, _, off, on)] _UseEmission("Emission", Float) = 0
        [Sub(EyeEmission)] _EmissionMap("Emission Map (RGBA)", 2D) = "white" {}
        [Sub(EyeEmission)] [HDR] _EmissionColor("Emission Color (RGB), Weight (A)", Color) = (0,0,0,1)
        [Sub(EyeEmission)] _EmissionMainStrength("Emission Albedo Influence", Range(0,1)) = 0

        [Main(EyeHointegration, _, off, off)] _GUI_EyeHointegration("Ho Integration", Float) = 0
        [SubToggle(EyeHointegration, _)] _UseHoCastShadows("Receive Ho ShadowCast", Float) = 0
        [Sub(EyeHointegration)] _HoCharacterCaptureOpacity("Ho Eye Capture Opacity", Range(0,1)) = 1

        [Main(EyeRendering, _, off, off)] _GUI_EyeRendering("Advanced Rendering", Float) = 0
        [SubToggle(EyeRendering, _)] _CastShadows("Cast Shadows", Float) = 1
        [SubIntRange(EyeRendering)] _StencilRef("Stencil Reference", Range(0,255)) = 0
        [SubIntRange(EyeRendering)] _StencilReadMask("Stencil Read Mask", Range(0,255)) = 255
        [SubIntRange(EyeRendering)] _StencilWriteMask("Stencil Write Mask", Range(0,255)) = 255
        [SubEnum(EyeRendering, UnityEngine.Rendering.CompareFunction)] _StencilComp("Stencil Comparison", Float) = 8
        [SubEnum(EyeRendering, UnityEngine.Rendering.StencilOp)] _StencilPass("Stencil Pass", Float) = 0
        [SubEnum(EyeRendering, UnityEngine.Rendering.StencilOp)] _StencilFail("Stencil Fail", Float) = 0
        [SubEnum(EyeRendering, UnityEngine.Rendering.StencilOp)] _StencilZFail("Stencil Depth Fail", Float) = 0
        [SubEnum(EyeRendering, UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [Sub(EyeRendering)] _QueueOffset("Queue Offset", Range(-50,50)) = 0

        [HideInInspector] _UseSmoothnessMap("Assigned Smoothness Map", Float) = 0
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
            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }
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
            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }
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
            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }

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
            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }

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
            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }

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
            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }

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
            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }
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
