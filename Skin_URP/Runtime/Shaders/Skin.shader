Shader "HoShader/Skin URP"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [ToggleUI] _AlphaClip("Alpha Clip", Float) = 0
        [NoScaleOffset] _CoverageMap("Coverage Map (R)", 2D) = "white" {}
        _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5
        [Normal] [NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Range(0, 2)) = 1
        [Enum(Texture R,0,Base Map Alpha,1)] _OcclusionSource("AO Source", Float) = 0
        [NoScaleOffset] _OcclusionMap("Ambient Occlusion (R)", 2D) = "white" {}
        _OcclusionStrength("AO Strength", Range(0, 1)) = 1
        _RealtimeAOStrength("Ho Realtime AO Strength", Range(0,1)) = 1
        [NoScaleOffset] _RealtimeAOMask("Ho Realtime AO Mask (R)", 2D) = "white" {}
        _RealtimeAOContrast("Ho Realtime AO Contrast", Range(0,4)) = 1
        _RealtimeAOLevel("Ho Realtime AO Level", Range(-1,1)) = 0
        [NoScaleOffset] _RampMap("Shadow Ramp (RGBA)", 2D) = "white" {}
        [HideInInspector] _UseRamp("Use Assigned Ramp", Float) = 0
        _ShadowTint("Shadow Tint", Color) = (0.78, 0.67, 0.64, 1)
        _MainLightStrength("Main Light", Range(0, 2)) = 1
        _IndirectStrength("Indirect Lighting", Range(0, 2)) = 1
        _EnvironmentDiffuseStrength("Environment Diffuse", Range(0, 2)) = 1
        _EnvironmentReflectionStrength("Environment Reflection", Range(0, 2)) = 1
        _ReceiveShadows("Receive Shadows", Range(0, 1)) = 1
        _Smoothness("Smoothness Without Map", Range(0, 1)) = 0.42
        _SmoothnessMap("Smoothness Map (R)", 2D) = "white" {}
        _SmoothnessMapScale("Smoothness Map Multiplier", Range(0,1)) = 1
        [HideInInspector] _UseSmoothnessMap("Assigned Smoothness Map", Float) = 0
        _SpecularStrength("Dielectric F0 Weight", Range(0, 2)) = 0.8
        _DirectSpecularStrength("Direct Specular Strength", Range(0, 2)) = 1
        [ToggleUI] _UseFaceSdf("Face SDF", Float) = 0
        [NoScaleOffset] _FaceSdfMap("Face SDF (RGBA)", 2D) = "gray" {}
        _FaceGeometryBlend("Blend With Geometry", Range(0, 1)) = 0
        [ToggleUI] _UseHoCastShadows("Ho Cast Shadows", Float) = 0

        [ToggleUI] _UseEmission("Emission", Float) = 0
        _EmissionMap("Emission Map (RGBA)", 2D) = "white" {}
        [HDR] _EmissionColor("Emission Color (RGB), Weight (A)", Color) = (0,0,0,1)
        _EmissionMainStrength("Emission Albedo Influence", Range(0,1)) = 0

        [ToggleUI] _HoTesionEnabled("Ho Tension", Float) = 0
        _HoTesionStrength("Tension Strength", Range(0, 2)) = 1
        [HideInInspector] _HoTesionMaps("Assigned Tension Maps", Vector) = (0, 0, 0, 0)
        _HoTesionStretchBaseColor("Stretch Base Color", 2D) = "white" {}
        _HoTesionStretchColor("Stretch Tint", Color) = (1, 1, 1, 1)
        [Normal] [NoScaleOffset] _HoTesionStretchNormal("Stretch Normal", 2D) = "bump" {}
        _HoTesionStretchNormalScale("Stretch Normal Strength", Range(0, 2)) = 1
        _HoTesionStretchRange("Stretch Response Range", Vector) = (0.02, 0.2, 0, 0)
        _HoTesionStretchStrength("Stretch Weight", Range(0, 1)) = 1
        _HoTesionCompressionBaseColor("Compression Base Color", 2D) = "white" {}
        _HoTesionCompressionColor("Compression Tint", Color) = (1, 1, 1, 1)
        [Normal] [NoScaleOffset] _HoTesionCompressionNormal("Compression Normal", 2D) = "bump" {}
        _HoTesionCompressionNormalScale("Compression Normal Strength", Range(0, 2)) = 1
        _HoTesionCompressionRange("Compression Response Range", Vector) = (0.02, 0.2, 0, 0)
        _HoTesionCompressionStrength("Compression Weight", Range(0, 1)) = 1

        [ToggleUI] _OutlineEnabled("Outline", Float) = 0
        [Enum(Pixels,0,Meters,1,Object Units x0.01,2)] _OutlineWidthMode("Outline Width Unit", Float) = 0
        _OutlineWidth("Outline Width (px)", Range(0, 8)) = 1
        _OutlineWidthMeters("Outline Width (m)", Range(0, 0.05)) = 0.001
        _OutlineDepthBias("Outline Depth Bias (m)", Range(-0.05, 0.05)) = 0
        _OutlineColor("Outline Color", Color) = (0.12, 0.12, 0.15, 1)
        _OutlineColorMap("Outline Color Map (RGB)", 2D) = "white" {}
        _OutlineBaseColorWeight("Outline Base Color Influence", Range(0, 1)) = 0
        _OutlineMask("Outline Width and Depth (RG)", 2D) = "white" {}
        _OutlineMaskStrength("Outline Mask Influence", Range(0, 1)) = 0
        [Enum(Mesh Normal,0,Smooth Normal UV2,1,Ho GeometryData,2)] _OutlineNormalSource("Outline Normal Source", Float) = 0
        _OutlineFixWidth("Object Width Distance Influence", Range(0,1)) = 1
        [Enum(Mesh Normal,0,Vertex R Width,1,Vertex RGBA,2,Ho GeometryData,3)] _OutlineVertexR2Width("Object Outline Correction", Float) = 0
        [ToggleUI] _OutlineDeleteMesh("Clip Zero Width Object Shell", Float) = 0
        [NoScaleOffset] _OutlineWidthMask("Object Outline Width (R)", 2D) = "white" {}
        _OutlineZBias("Object Outline View Bias", Float) = 0
        [NoScaleOffset] _OutlineZBiasMask("Object Outline Bias (R)", 2D) = "white" {}

        [IntRange] _HoSSSProfileId("SSS Profile ID", Range(0, 255)) = 0
        _HoSurfaceThickness("SSS Thinness Weight", Range(0, 1)) = 0
        [NoScaleOffset] _SSSThicknessMap("SSS Thinness (R)", 2D) = "white" {}
        _HoSSSThicknessScale("SSS Thinness Scale", Range(0, 4)) = 1
        [IntRange] _HoSurfaceMaterialClassId("Material Class ID", Range(0, 255)) = 0
        [HideInInspector] _HoSurfaceCurvature("Surface Curvature Hint", Float) = 0
        [HideInInspector] _HoSurfaceTransmittanceHint("Surface Transmittance Hint", Float) = 0
        [NoScaleOffset] _HoSemanticMask("Semantic Mask (R)", 2D) = "white" {}
        _HoSemanticWeight("Semantic Weight", Range(0, 1)) = 1
        [IntRange] _StencilRef("Stencil Reference", Range(0,255)) = 0
        [IntRange] _StencilReadMask("Stencil Read Mask", Range(0,255)) = 255
        [IntRange] _StencilWriteMask("Stencil Write Mask", Range(0,255)) = 255
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp("Stencil Comparison", Float) = 8
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass("Stencil Pass", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilFail("Stencil Fail", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilZFail("Stencil Depth Fail", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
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

            HLSLPROGRAM
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma target 3.5
            #pragma vertex SkinForwardVertex
            #pragma fragment SkinForwardFragment
            #include_with_pragmas "SkinForwardVariants.hlsl"
            #include "SkinForward.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma target 3.5
            #pragma target 4.5 _HO_GD_OUTLINE _HO_GD_TENSION
            #pragma vertex SkinOutlineVertex
            #pragma fragment SkinOutlineFragment
            #pragma shader_feature_local_vertex _HO_GD_OUTLINE
            #pragma shader_feature_local _HO_GD_TENSION
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include "SkinOutline.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma target 3.5
            #pragma vertex SkinShadowVertex
            #pragma fragment SkinDepthFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "SkinDepth.hlsl"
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma target 3.5
            #pragma vertex SkinDepthVertex
            #pragma fragment SkinDepthFragment
            #pragma multi_compile_instancing
            #include "SkinDepth.hlsl"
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma target 3.5
            #pragma target 4.5 _HO_GD_TENSION
            #pragma vertex SkinVertex
            #pragma fragment SkinDepthNormalsFragment
            #pragma shader_feature_local _HO_GD_TENSION
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "SkinDepth.hlsl"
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma target 4.5
            #pragma vertex SkinVertex
            #pragma fragment SkinHoGeometryFragment
            #pragma shader_feature_local _HO_GD_TENSION
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #define HOSHADER_SKIN_HO_GEOMETRY 1
            #include "SkinHoBuffers.hlsl"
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma target 4.5
            #pragma vertex SkinHoIdentityVertex
            #pragma fragment SkinHoObjectFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile _ _HO_OBJECT_BUFFER_MSAA
            #pragma multi_compile _ _HO_OBJECT_BUFFER_SELECTION
            #define HOSHADER_SKIN_HO_OBJECT 1
            #include "SkinHoBuffers.hlsl"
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma target 4.5
            #pragma vertex SkinVertex
            #pragma fragment SkinHoSurfaceFragment
            #pragma shader_feature_local _HO_GD_TENSION
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #define HOSHADER_SKIN_HO_SURFACE 1
            #include "SkinHoBuffers.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_SURFACE_SEMANTIC"
            Tags { "LightMode" = "HoSurfaceSemantic" }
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma target 4.5
            #pragma vertex SkinHoIdentityVertex
            #pragma fragment SkinHoSemanticFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #define HOSHADER_SKIN_HO_SEMANTIC 1
            #include "SkinHoBuffers.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_SURFACE_CORRELATED_V1"
            Tags { "LightMode" = "HoSurfaceCorrelatedV1" }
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex SkinHoIdentityVertex
            #pragma fragment SkinHoCorrelatedFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #define HOSHADER_SKIN_HO_CORRELATED 1
            #include "SkinHoBuffers.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_OUTLINE_NORMAL_DEPTH"
            Tags { "LightMode" = "HoGeometryBufferOutlineNormalDepth" }
            Cull Front

            HLSLPROGRAM
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma target 4.5
            #pragma vertex SkinOutlineVertex
            #pragma fragment SkinOutlineGeometryFragment
            #pragma shader_feature_local_vertex _HO_GD_OUTLINE
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include "SkinOutline.hlsl"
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

            HLSLPROGRAM
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma target 4.5
            #pragma vertex SkinForwardVertex
            #pragma fragment SkinHoCaptureFragment
            #include_with_pragmas "SkinForwardVariants.hlsl"
            #define HOSHADER_SKIN_HO_CAPTURE 1
            #include "SkinHoBuffers.hlsl"
            ENDHLSL
        }
    }

    CustomEditor "HoShader.SkinStylizedURP.Editor.SkinShaderGUI"
    Fallback Off
}
