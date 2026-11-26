Shader "Ho/Skin/URP/Stylized"
{
    Properties
    {
        [Title(Skin_URP Skin)]
        [Main(SkinSurface, _, off, off)] _GUI_SkinSurface("Surface", Float) = 0
        [Sub(SkinSurface)] [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [Sub(SkinSurface)] [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [SubToggle(SkinSurface, _)] _AlphaClip("Alpha Clip", Float) = 0
        [Tex(SkinSurface)] [NoScaleOffset] _CoverageMap("Coverage Map (R)", 2D) = "white" {}
        [Sub(SkinSurface)] _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5

        [Main(SkinPbr, _, off, off)] _GUI_SkinPbr("PBR", Float) = 0
        [Tex(SkinPbr, _BumpScale)] [Normal] [NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        [Hidden] _BumpScale("Normal Strength", Range(0, 2)) = 1
        [Sub(SkinPbr)] _Smoothness("Smoothness Without Map", Range(0, 1)) = 0.42
        [Tooltip(Linear R times map multiplier own UV0 transform)]
        [Sub(SkinPbr)] _SmoothnessMap("Smoothness Map (R)", 2D) = "white" {}
        [Sub(SkinPbr)] _SmoothnessMapScale("Smoothness Map Multiplier", Range(0,1)) = 1

        [Main(SkinAo, _, off, off)] _GUI_SkinAo("AO", Float) = 0
        [SubEnum(SkinAo, Texture R,0,Base Map Alpha,1)] _OcclusionSource("AO Source", Float) = 0
        [Tex(SkinAo)] [NoScaleOffset] _OcclusionMap("Ambient Occlusion (R)", 2D) = "white" {}
        [Sub(SkinAo)] _OcclusionStrength("AO Strength", Range(0, 1)) = 1
        [Sub(SkinAo)] _RealtimeAOStrength("Ho Realtime AO Strength", Range(0,1)) = 1
        [Tex(SkinAo)] [NoScaleOffset] _RealtimeAOMask("Ho Realtime AO Mask (R)", 2D) = "white" {}
        [Sub(SkinAo)] _RealtimeAOContrast("Ho Realtime AO Contrast", Range(0,4)) = 1
        [Sub(SkinAo)] _RealtimeAOLevel("Ho Realtime AO Level", Range(-1,1)) = 0

        [Main(SkinLighting, _, off, off)] _GUI_SkinLighting("Lighting", Float) = 0
        [Sub(SkinLighting)] _MainLightStrength("Main Light", Range(0, 2)) = 1
        [Sub(SkinLighting)] _ReceiveShadows("Receive Shadows", Range(0, 1)) = 1

        [Main(SkinEnvironment, _, off, off)] _GUI_SkinEnvironment("Environment Lighting", Float) = 0
        [Sub(SkinEnvironment)] _IndirectStrength("Indirect Lighting", Range(0, 2)) = 1
        [Sub(SkinEnvironment)] _EnvironmentDiffuseStrength("Environment Diffuse", Range(0, 2)) = 1
        [Sub(SkinEnvironment)] _EnvironmentReflectionStrength("Environment Reflection", Range(0, 2)) = 1

        [Main(SkinShadow, _, off, off)] _GUI_SkinShadow("Shadow Response", Float) = 0
        [Tooltip(Linear RGBAHalf shadow response texture subasset RGB shade and A visibility)]
        [ShadowRamp(SkinShadow, RGBA, Centers, Skin)] [NoScaleOffset] _RampMap("Shadow Ramp (RGBA)", 2D) = "white" {}
        [Sub(SkinShadow)] _ShadowTint("Shadow Tint", Color) = (0.78, 0.67, 0.64, 1)
        [Tooltip(Main light realtime shadows in the diffuse response including native and Ho Cast when available)]
        [SubToggle(SkinShadow, _)] _ReceiveCastShadows("Receive Cast Shadows", Float) = 1
        [Tooltip(Linear R in Base Map UV white receives and black bypasses)]
        [Tex(SkinShadow)] [NoScaleOffset] _ShadowResponseReceiveMask("Cast Shadow Mask (R)", 2D) = "white" {}
        [HideInInspector] _ShadowResponseMode ("Shadow Response Encoding", Float) = 0
        [ShowIf(_ShadowResponseMode, Greater, 0.5)] [Tooltip(Enables the imported or edited response weights without changing the native lighting settings)] [SubToggle(SkinShadow, _)] _ShadowResponseEnabled ("Response Enabled", Float) = 1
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
        [HideInInspector] [NoScaleOffset] _ShadowResponseColorTex1 ("Imported Shadow Color Map 1", 2D) = "black" {}
        [HideInInspector] [NoScaleOffset] _ShadowResponseColorTex2 ("Imported Shadow Color Map 2", 2D) = "black" {}
        [HideInInspector] [NoScaleOffset] _ShadowResponseColorTex3 ("Imported Shadow Color Map 3", 2D) = "black" {}
        [HideInInspector] [NoScaleOffset] _ShadowResponseAOMap ("Imported AO Map", 2D) = "white" {}
        [HideInInspector] [NoScaleOffset] _ShadowResponseAOMask ("Imported AO Mask", 2D) = "white" {}

        [Main(SkinSpecular, _, off, off)] _GUI_SkinSpecular("Specular", Float) = 0
        [Sub(SkinSpecular)] _SpecularStrength("Dielectric F0 Weight", Range(0, 2)) = 0.8
        [Sub(SkinSpecular)] _DirectSpecularStrength("Direct Specular Strength", Range(0, 2)) = 1

        [Main(SkinFamilyfacesdf, _, off, on)] _UseFaceSdf("Face SDF", Float) = 0
        [Tex(SkinFamilyfacesdf)] [NoScaleOffset] _FaceSdfMap("Face SDF (RGBA)", 2D) = "gray" {}
        [Sub(SkinFamilyfacesdf)] _FaceGeometryBlend("Blend With Geometry", Range(0, 1)) = 0

        [Main(SkinEmission, _, off, on)] _UseEmission("Emission", Float) = 0
        [Sub(SkinEmission)] _EmissionMap("Emission Map (RGBA)", 2D) = "white" {}
        [Sub(SkinEmission)] [HDR] _EmissionColor("Emission Color (RGB), Weight (A)", Color) = (0,0,0,1)
        [Sub(SkinEmission)] _EmissionMainStrength("Emission Albedo Influence", Range(0,1)) = 0

        [Main(SkinTension, _, off, on)] _HoTesionEnabled("Ho Tension", Float) = 0
        [Sub(SkinTension)] _HoTesionStrength("Tension Strength", Range(0, 2)) = 1
        [Sub(SkinTension)] _HoTesionStretchBaseColor("Stretch Base Color", 2D) = "white" {}
        [Sub(SkinTension)] _HoTesionStretchColor("Stretch Tint", Color) = (1, 1, 1, 1)
        [Tex(SkinTension, _HoTesionStretchNormalScale)] [Normal] [NoScaleOffset] _HoTesionStretchNormal("Stretch Normal", 2D) = "bump" {}
        [Hidden] _HoTesionStretchNormalScale("Stretch Normal Strength", Range(0, 2)) = 1
        [PackedVector(SkinTension, Stretch_Start, 0, 1, Stretch_Full, 0, 1)] _HoTesionStretchRange("Stretch Response Range", Vector) = (0.02, 0.2, 0, 0)
        [Sub(SkinTension)] _HoTesionStretchStrength("Stretch Weight", Range(0, 1)) = 1
        [Sub(SkinTension)] _HoTesionCompressionBaseColor("Compression Base Color", 2D) = "white" {}
        [Sub(SkinTension)] _HoTesionCompressionColor("Compression Tint", Color) = (1, 1, 1, 1)
        [Tex(SkinTension, _HoTesionCompressionNormalScale)] [Normal] [NoScaleOffset] _HoTesionCompressionNormal("Compression Normal", 2D) = "bump" {}
        [Hidden] _HoTesionCompressionNormalScale("Compression Normal Strength", Range(0, 2)) = 1
        [PackedVector(SkinTension, Compression_Start, 0, 1, Compression_Full, 0, 1)] _HoTesionCompressionRange("Compression Response Range", Vector) = (0.02, 0.2, 0, 0)
        [Sub(SkinTension)] _HoTesionCompressionStrength("Compression Weight", Range(0, 1)) = 1

        [Main(SkinOutline, _, off, on)] _OutlineEnabled("Outline", Float) = 0
        [SubEnum(SkinOutline, Pixels,0,Meters,1,Object Units x0.01,2)] _OutlineWidthMode("Outline Width Unit", Float) = 0
        [Sub(SkinOutline)] _OutlineWidth("Outline Width (px)", Range(0, 8)) = 1
        [Sub(SkinOutline)] _OutlineWidthMeters("Outline Width (m)", Range(0, 0.05)) = 0.001
        [Sub(SkinOutline)] _OutlineDepthBias("Outline Depth Bias (m)", Range(-0.05, 0.05)) = 0
        [Sub(SkinOutline)] _OutlineColor("Outline Color", Color) = (0.12, 0.12, 0.15, 1)
        [Sub(SkinOutline)] _OutlineColorMap("Outline Color Map (RGB)", 2D) = "white" {}
        [Sub(SkinOutline)] _OutlineBaseColorWeight("Outline Base Color Influence", Range(0, 1)) = 0
        [Sub(SkinOutline)] _OutlineMask("Outline Width and Depth (RG)", 2D) = "white" {}
        [Sub(SkinOutline)] _OutlineMaskStrength("Outline Mask Influence", Range(0, 1)) = 0
        [SubEnum(SkinOutline, Mesh Normal,0,Smooth Normal UV2,1,Ho GeometryData,2)] _OutlineNormalSource("Outline Normal Source", Float) = 0
        [Sub(SkinOutline)] _OutlineFixWidth("Object Width Distance Influence", Range(0,1)) = 1
        [SubEnum(SkinOutline, Mesh Normal,0,Vertex R Width,1,Vertex RGBA,2,Ho GeometryData,3)] _OutlineVertexR2Width("Object Outline Correction", Float) = 0
        [SubToggle(SkinOutline, _)] _OutlineDeleteMesh("Clip Zero Width Object Shell", Float) = 0
        [Tex(SkinOutline)] [NoScaleOffset] _OutlineWidthMask("Object Outline Width (R)", 2D) = "white" {}
        [Sub(SkinOutline)] _OutlineZBias("Object Outline View Bias", Float) = 0
        [Tex(SkinOutline)] [NoScaleOffset] _OutlineZBiasMask("Object Outline Bias (R)", 2D) = "white" {}

        [Main(SkinHointegration, _, off, off)] _GUI_SkinHointegration("Ho Integration", Float) = 0
        [SubToggle(SkinHointegration, _)] _UseHoCastShadows("Receive Ho ShadowCast", Float) = 0
        [SubIntRange(SkinHointegration)] _HoSSSProfileId("SSS Profile ID", Range(0, 255)) = 0
        [Sub(SkinHointegration)] _HoSurfaceThickness("SSS Thinness Weight", Range(0, 1)) = 0
        [Tex(SkinHointegration, _HoSSSThicknessScale)] [NoScaleOffset] _SSSThicknessMap("SSS Thinness (R)", 2D) = "white" {}
        [Hidden] _HoSSSThicknessScale("SSS Thinness Scale", Range(0, 4)) = 1
        [SubIntRange(SkinHointegration)] _HoSurfaceMaterialClassId("Material Class ID", Range(0, 255)) = 0
        [Tex(SkinHointegration)] [NoScaleOffset] _HoSemanticMask("Semantic Mask (R)", 2D) = "white" {}
        [Sub(SkinHointegration)] _HoSemanticWeight("Semantic Weight", Range(0, 1)) = 1

        [Main(SkinRendering, _, off, off)] _GUI_SkinRendering("Advanced Rendering", Float) = 0
        [SubIntRange(SkinRendering)] _StencilRef("Stencil Reference", Range(0,255)) = 0
        [SubIntRange(SkinRendering)] _StencilReadMask("Stencil Read Mask", Range(0,255)) = 255
        [SubIntRange(SkinRendering)] _StencilWriteMask("Stencil Write Mask", Range(0,255)) = 255
        [SubEnum(SkinRendering, UnityEngine.Rendering.CompareFunction)] _StencilComp("Stencil Comparison", Float) = 8
        [SubEnum(SkinRendering, UnityEngine.Rendering.StencilOp)] _StencilPass("Stencil Pass", Float) = 0
        [SubEnum(SkinRendering, UnityEngine.Rendering.StencilOp)] _StencilFail("Stencil Fail", Float) = 0
        [SubEnum(SkinRendering, UnityEngine.Rendering.StencilOp)] _StencilZFail("Stencil Depth Fail", Float) = 0
        [SubEnum(SkinRendering, UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2

        [HideInInspector] _UseRamp("Use Assigned Ramp", Float) = 0
        [HideInInspector] _UseSmoothnessMap("Assigned Smoothness Map", Float) = 0
        [HideInInspector] _HoTesionMaps("Assigned Tension Maps", Vector) = (0, 0, 0, 0)
        [HideInInspector] _HoSurfaceCurvature("Surface Curvature Hint", Float) = 0
        [HideInInspector] _HoSurfaceTransmittanceHint("Surface Transmittance Hint", Float) = 0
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
