Shader "Ho/Skin/URP/Eye"
{
    Properties
    {
        [Title(Skin_URP Eye)]
        [Main(EyeSurface, _, off, off)] _GUI_EyeSurface("Surface", Float) = 0
        [SubEnum(EyeSurface, Opaque, 0, Cutout, 1, Transparent, 2)] _SurfaceMode("Surface Mode", Float) = 0
        [Sub(EyeSurface)] [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [Sub(EyeSurface)] [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        [SubEnum(EyeSurface, Base Map Alpha, 0, Coverage Map R, 1)] _AlphaSource("Alpha Source", Float) = 0
        [ShowIf(_AlphaSource, Equal, 1)] [Tex(EyeSurface)] [NoScaleOffset] _CoverageMap("Coverage Map (R)", 2D) = "white" {}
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
        [SubEnum(EyeAo, Off,0,Baked,1,Realtime,2,Mixed,3)] _AOSource ("AO Source", Float) = 3
        [Advanced(Baked AO)] [Tex(EyeAo)] [NoScaleOffset] _OcclusionMap("AO Map (R)", 2D) = "white" {}
        [Advanced(Baked AO)] [Sub(EyeAo)] _OcclusionStrength("AO Strength", Range(0,1)) = 1
        [Advanced(Realtime AO)] [Tex(EyeAo)] [NoScaleOffset] _RealtimeAOMask("Ho Realtime AO Mask (R)", 2D) = "white" {}
        [Advanced(Realtime AO)] [Sub(EyeAo)] _RealtimeAOStrength("Ho Realtime AO Strength", Range(0,1)) = 1
        [Advanced(Realtime AO)] [Sub(EyeAo)] _RealtimeAOContrast("Ho Realtime AO Contrast", Range(0,4)) = 1
        [Advanced(Realtime AO)] [Sub(EyeAo)] _RealtimeAOLevel("Ho Realtime AO Level", Range(-1,1)) = 0

        [Main(EyeLighting, _, off, off)] _GUI_EyeLighting("Lighting", Float) = 0
        [Sub(EyeLighting)] _MainLightStrength("Main Light", Range(0,2)) = 1
        [Sub(EyeLighting)] _ReceiveShadows("Shadow Influence", Range(0,1)) = 1

        [Tooltip(Material environment lighting only renderer RTGI is controlled separately)] [Main(EyeEnvironment, _, off, on)] _UseEnvironmentLighting("Environment Lighting", Float) = 1
        [Advanced(Diffuse Lighting)] [Sub(EyeEnvironment)] _EnvironmentDiffuse("Environment Diffuse", Range(0,2)) = 1
        [Advanced(Reflection)] [Sub(EyeEnvironment)] _EnvironmentReflection("Environment Reflection", Range(0,2)) = 1
        [Advanced(Custom Cubemap)] [SubEnum(EyeEnvironment, Scene,0,Fallback,1,Override,2)] _EnvironmentCubeMode ("Source", Float) = 0
        [Advanced(Custom Cubemap)] [Tex(EyeEnvironment, _EnvironmentCubeColor)] [NoScaleOffset] _EnvironmentCube ("Cubemap", Cube) = "black" {}
        [Hidden] [HDR] _EnvironmentCubeColor ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _HasEnvironmentCube ("Custom Cubemap Assigned", Float) = 0

        [Main(EyeShadow, _, off, on)] _UseShadow ("Shadow", Int) = 0
        [Tooltip(Controls Ho screen shadows Main receives the main light Full also receives matched additional lights Standard URP uses native shadows)] [SubEnum(EyeShadow, Main,1,Full,2)] _HoRPShadowMode ("Cast Scope", Float) = 1
        [SubEnum(EyeShadow, Native,0,ThreeBand,1)] _ShadowMode("Shadow Mode", Float) = 0
        [ShowIf(_ShadowMode, Less, 0.5)] [Sub(EyeShadow)] _ShadowTint("Shadow Tint", Color) = (0.70,0.70,0.75,1)
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _ShadowStrength ("Strength", Range(0, 1)) = 1
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _ShadowAOInfluence ("AO Influence", Range(0, 1)) = 1
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] [NoScaleOffset] _ShadowStrengthMask ("Strength Mask (R)", 2D) = "white" {}
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] [NoScaleOffset] _ShadowReceiveMask ("Receive Mask (R)", 2D) = "white" {}
        [Advanced(First Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _ShadowColor ("Color", Color) = (0.82,0.76,0.85,1.0)
        [Advanced(First Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] [NoScaleOffset] _ShadowColorTex ("Color Map", 2D) = "black" {}
        [Advanced(First Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _ShadowBorder ("Border", Range(0, 1)) = 0.5
        [Advanced(First Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _ShadowBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(First Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _ShadowNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(First Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _ShadowReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Second Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _Shadow2ndColor ("Color", Color) = (0.68,0.66,0.79,1)
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] [NoScaleOffset] _Shadow2ndColorTex ("Color Map", 2D) = "black" {}
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _Shadow2ndBorder ("Border", Range(0, 1)) = 0.15
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _Shadow2ndBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _Shadow2ndNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _Shadow2ndReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Third Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _Shadow3rdColor ("Color", Color) = (0,0,0,0)
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] [NoScaleOffset] _Shadow3rdColorTex ("Color Map", 2D) = "black" {}
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _Shadow3rdBorder ("Border", Range(0, 1)) = 0.25
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _Shadow3rdBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _Shadow3rdNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _Shadow3rdReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Transition)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _ShadowBorderColor ("Border Color", Color) = (1,0.1,0,1)
        [Advanced(Transition)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _ShadowBorderRange ("Border Range", Range(0, 1)) = 0.08
        [Advanced(Advanced)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _ShadowMainStrength ("Shadow Albedo Multiply", Range(0, 1)) = 0
        [Advanced(Advanced)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _ShadowEnvStrength ("Environment Influence on Shadow", Range(0, 1)) = 0
        [Advanced(Advanced)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(EyeShadow)] _BackfaceForceShadow ("Force Backface Shadow", Range(0,1)) = 0

        [Tooltip(Direct highlights only dielectric F0 and environment reflection are independent)] [Main(EyeSpecular, _, off, on)] _UseSpecular("Specular", Float) = 1
        [Sub(EyeSpecular)] _SpecularStrength("Strength", Range(0,2)) = 0.8

        [Main(EyeEmission, _, off, on)] _UseEmission("Emission", Float) = 0
        [Sub(EyeEmission)] _EmissionMap("Map", 2D) = "white" {}
        [Sub(EyeEmission)] [HDR] _EmissionColor("Color", Color) = (0,0,0,1)
        [Sub(EyeEmission)] _EmissionMainStrength("Emission Albedo Influence", Range(0,1)) = 0

        [Main(EyeHointegration, _, off, off)] _GUI_EyeHointegration("Ho Integration", Float) = 0
        [Sub(EyeHointegration)] _HoCharacterCaptureOpacity("Ho Eye Capture Opacity", Range(0,1)) = 1

        [Main(EyeRendering, _, off, off)] _GUI_EyeRendering("Advanced Rendering", Float) = 0
        [SubToggle(EyeRendering, _)] _CastShadows("Cast Shadows", Float) = 1
        [Advanced(Surface Stencil)] [BitMask(EyeRendering)] _StencilRef("Ref", Float) = 0
        [Advanced(Surface Stencil)] [BitMask(EyeRendering)] _StencilReadMask("Read Mask", Float) = 255
        [Advanced(Surface Stencil)] [BitMask(EyeRendering)] _StencilWriteMask("Write Mask", Float) = 255
        [Advanced(Surface Stencil)] [SubEnum(EyeRendering, UnityEngine.Rendering.CompareFunction)] _StencilComp("Comp", Float) = 8
        [Advanced(Surface Stencil)] [SubEnum(EyeRendering, UnityEngine.Rendering.StencilOp)] _StencilPass("Pass", Float) = 0
        [Advanced(Surface Stencil)] [SubEnum(EyeRendering, UnityEngine.Rendering.StencilOp)] _StencilFail("Fail", Float) = 0
        [Advanced(Surface Stencil)] [SubEnum(EyeRendering, UnityEngine.Rendering.StencilOp)] _StencilZFail("Z Fail", Float) = 0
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
            #pragma shader_feature_local_fragment _ _EYE_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE _EYE_TRANSPARENT_SCREEN_SHADOW_SURFACE
            #define HO_EYE_FORWARD_SCREEN_RECEIVER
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
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ZWrite On
            ColorMask RG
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
            #pragma vertex SkinMotionVertex
            #pragma fragment SkinMotionFragment
            #pragma multi_compile_instancing
            #define HOSHADER_EYE_MOTION 1
            #include "SkinMotion.hlsl"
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
            Name "HoGeometryCoverage"
            Tags { "LightMode" = "HoGeometryCoverage" }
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
            Name "HoGeometrySurfaceUnified"
            Tags { "LightMode" = "HoGeometrySurfaceUnified" }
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
            #pragma require mrt8
            #pragma vertex EyeVertex
            #pragma fragment EyeHoSurfaceFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #define HOSHADER_EYE_HO_SURFACE 1
            #define HOSHADER_EYE_HO_UNIFIED 1
            #include "EyeHoBuffers.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_CHARACTER_CAPTURE_INPUT"
            Tags { "LightMode" = "HoCharacterCaptureInput" }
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
            Blend Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EyeForwardVertex
            #pragma fragment HoCharacterCaptureInputFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #define HOSHADER_EYE_HO_CAPTURE 1
            #include "HoCharacterCaptureInput.hlsl"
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

        Pass
        {
            Name "HO_EYE_SHADOW_RECEIVER"
            Tags { "LightMode" = "HoEyeShadowReceiver" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            Blend Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EyeDepthVertex
            #pragma fragment EyeScreenShadowReceiverFragment
            #pragma shader_feature_local_fragment _ _EYE_TRANSPARENT_SCREEN_SHADOW_SURFACE
            #pragma multi_compile_instancing
            #include "EyeScreenShadowReceiver.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_EYE_EARLY_SHADOW_RECEIVER"
            Tags { "LightMode" = "HoEarlyTransparentShadowReceiver" }
            ZWrite On
            ZTest LEqual
            Blend Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EyeDepthVertex
            #pragma fragment EyeScreenShadowReceiverFragment
            #pragma shader_feature_local_fragment _ _EYE_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE
            #pragma multi_compile_instancing
            #define HO_EARLY_TRANSPARENT_SHADOW_RECEIVER
            #include "EyeScreenShadowReceiver.hlsl"
            ENDHLSL
        }
    }

    CustomEditor "HoShader.SkinStylizedURP.Editor.EyeShaderGUI"
    Fallback Off
}
