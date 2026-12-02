Shader "Ho/Skin/URP/Stylized"
{
    Properties
    {
        [Title(Skin_URP Skin)]
        [Main(SkinSurface, _, off, off)] _GUI_SkinSurface("Surface", Float) = 0
        [Sub(SkinSurface)] [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [Sub(SkinSurface)] [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [SubToggle(SkinSurface, _)] _AlphaClip("Alpha Clip", Float) = 0
        [SubEnum(SkinSurface, Base Map Alpha, 0, Coverage Map R, 1)] _AlphaSource("Alpha Source", Float) = 0
        [ShowIf(_AlphaSource, Equal, 1)] [Tex(SkinSurface)] [NoScaleOffset] _CoverageMap("Coverage Map (R)", 2D) = "white" {}
        [Sub(SkinSurface)] _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5

        [Main(SkinPbr, _, off, off)] _GUI_SkinPbr("PBR", Float) = 0
        [Tex(SkinPbr, _BumpScale)] [Normal] [NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        [Hidden] _BumpScale("Normal Strength", Range(0, 2)) = 1
        [Sub(SkinPbr)] _Smoothness("Smoothness Without Map", Range(0, 1)) = 0.42
        [Tooltip(Linear R times map multiplier own UV0 transform)]
        [Sub(SkinPbr)] _SmoothnessMap("Smoothness Map (R)", 2D) = "white" {}
        [Sub(SkinPbr)] _SmoothnessMapScale("Smoothness Map Multiplier", Range(0,1)) = 1

        [Sub(SkinPbr)] _SpecularStrength("Dielectric F0 Weight", Range(0, 2)) = 0.8
        [Main(SkinAo, _, off, off)] _GUI_SkinAo("AO", Float) = 0
        [SubEnum(SkinAo, Off,0,Baked,1,Realtime,2,Mixed,3)] _AOSource ("AO Source", Float) = 3
        [Advanced(Baked AO)] [Tex(SkinAo)] [NoScaleOffset] _OcclusionMap("Ambient Occlusion (R)", 2D) = "white" {}
        [Advanced(Baked AO)] [Sub(SkinAo)] _OcclusionStrength("AO Strength", Range(0, 1)) = 1
        [Advanced(Realtime AO)] [Sub(SkinAo)] _RealtimeAOStrength("Ho Realtime AO Strength", Range(0,1)) = 1
        [Advanced(Realtime AO)] [Tex(SkinAo)] [NoScaleOffset] _RealtimeAOMask("Ho Realtime AO Mask (R)", 2D) = "white" {}
        [Advanced(Realtime AO)] [Sub(SkinAo)] _RealtimeAOContrast("Ho Realtime AO Contrast", Range(0,4)) = 1
        [Advanced(Realtime AO)] [Sub(SkinAo)] _RealtimeAOLevel("Ho Realtime AO Level", Range(-1,1)) = 0

        [Main(SkinLighting, _, off, off)] _GUI_SkinLighting("Lighting", Float) = 0
        [Sub(SkinLighting)] _MainLightStrength("Main Light", Range(0, 2)) = 1
        [Sub(SkinLighting)] _ReceiveShadows("Receive Shadows", Range(0, 1)) = 1

        [Tooltip(Material environment lighting only renderer RTGI is controlled separately)] [Main(SkinEnvironment, _, off, on)] _UseEnvironmentLighting("Environment Lighting", Float) = 1
        [Advanced(Diffuse Lighting)] [Sub(SkinEnvironment)] _IndirectStrength("Indirect Lighting", Range(0, 2)) = 1
        [Advanced(Diffuse Lighting)] [Sub(SkinEnvironment)] _EnvironmentDiffuseStrength("Environment Diffuse", Range(0, 2)) = 1
        [Advanced(Reflection)] [Sub(SkinEnvironment)] _EnvironmentReflectionStrength("Environment Reflection", Range(0, 2)) = 1
        [Advanced(Custom Cubemap)] [SubEnum(SkinEnvironment, Scene,0,Fallback,1,Override,2)] _EnvironmentCubeMode ("Source", Float) = 0
        [Advanced(Custom Cubemap)] [Tex(SkinEnvironment, _EnvironmentCubeColor)] [NoScaleOffset] _EnvironmentCube ("Cubemap", Cube) = "black" {}
        [Hidden] [HDR] _EnvironmentCubeColor ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _HasEnvironmentCube ("Custom Cubemap Assigned", Float) = 0

        [Main(SkinShadow, _, off, on)] _UseShadow ("Shadow", Int) = 0
        // Keep the serialized property ID so existing Face SDF settings map to Lighting Model 1.
        [Tooltip(Selects the main light grading source for Native and ThreeBand shadows)]
        [SubEnum(SkinShadow, Default,0,SDF,1)] _UseFaceSdf("Lighting Model", Float) = 0
        [SubEnum(SkinShadow, Native,0,ThreeBand,1)] _ShadowMode("Shadow Mode", Float) = 0
        [ShowIf(_UseFaceSdf, Equal, 1)] [Tex(SkinShadow)] [NoScaleOffset] _FaceSdfMap("Face SDF (RGB)", 2D) = "gray" {}
        [ShowIf(_UseFaceSdf, Equal, 1)] [Sub(SkinShadow)] _FaceGeometryBlend("Blend With Geometry", Range(0, 1)) = 0
        [Tooltip(Controls Ho screen shadows Main receives the main light Full also receives matched additional lights Standard URP uses native shadows)] [SubEnum(SkinShadow, Main,1,Full,2)] _HoRPShadowMode ("Cast Scope", Float) = 1
        [ShowIf(_ShadowMode, Less, 0.5)] [Tooltip(Linear RGBAHalf shadow response texture subasset RGB shade and A visibility)]
        [ShadowRamp(SkinShadow, RGBA, Centers, Skin)] [NoScaleOffset] _RampMap("Shadow Ramp (RGBA)", 2D) = "white" {}
        [ShowIf(_ShadowMode, Less, 0.5)] [Sub(SkinShadow)] _ShadowTint("Shadow Tint", Color) = (0.78, 0.67, 0.64, 1)
        [Tooltip(Realtime cast in the diffuse shadow response for the main light in Native and for each light in ThreeBand)]
        [SubToggle(SkinShadow, _)] _ReceiveCastShadows("Receive Cast Shadows", Float) = 1
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _ShadowStrength ("Strength", Range(0, 1)) = 1
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _ShadowAOInfluence ("AO Influence", Range(0, 1)) = 1
        [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] [NoScaleOffset] _ShadowStrengthMask ("Strength Mask (R)", 2D) = "white" {}
        [Tooltip(Linear R in Base Map UV white receives and black bypasses)] [Sub(SkinShadow)] [NoScaleOffset] _ShadowReceiveMask ("Receive Mask (R)", 2D) = "white" {}
        [Advanced(First Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _ShadowColor ("Color", Color) = (0.82,0.76,0.85,1.0)
        [Advanced(First Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] [NoScaleOffset] _ShadowColorTex ("Color Map", 2D) = "black" {}
        [Advanced(First Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _ShadowBorder ("Border", Range(0, 1)) = 0.5
        [Advanced(First Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _ShadowBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(First Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _ShadowNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(First Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _ShadowReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Second Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _Shadow2ndColor ("Color", Color) = (0.68,0.66,0.79,1)
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] [NoScaleOffset] _Shadow2ndColorTex ("Color Map", 2D) = "black" {}
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _Shadow2ndBorder ("Border", Range(0, 1)) = 0.15
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _Shadow2ndBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _Shadow2ndNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _Shadow2ndReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Third Band)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _Shadow3rdColor ("Color", Color) = (0,0,0,0)
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] [NoScaleOffset] _Shadow3rdColorTex ("Color Map", 2D) = "black" {}
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _Shadow3rdBorder ("Border", Range(0, 1)) = 0.25
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _Shadow3rdBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _Shadow3rdNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _Shadow3rdReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Transition)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _ShadowBorderColor ("Border Color", Color) = (1,0.1,0,1)
        [Advanced(Transition)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _ShadowBorderRange ("Border Range", Range(0, 1)) = 0.08
        [Advanced(Advanced)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _ShadowMainStrength ("Shadow Albedo Multiply", Range(0, 1)) = 0
        [Advanced(Advanced)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _ShadowEnvStrength ("Environment Influence on Shadow", Range(0, 1)) = 0
        [Advanced(Advanced)] [ShowIf(_ShadowMode, Greater, 0.5)] [Sub(SkinShadow)] _BackfaceForceShadow ("Force Backface Shadow", Range(0,1)) = 0

        [Tooltip(Direct highlights only dielectric F0 and environment reflection are independent)] [Main(SkinSpecular, _, off, on)] _UseSpecular("Specular", Float) = 1
        [Sub(SkinSpecular)] _DirectSpecularStrength("Strength", Range(0, 2)) = 1

        [Main(SkinEmission, _, off, on)] _UseEmission("Emission", Float) = 0
        [Sub(SkinEmission)] _EmissionMap("Map", 2D) = "white" {}
        [Sub(SkinEmission)] [HDR] _EmissionColor("Color", Color) = (0,0,0,1)
        [Sub(SkinEmission)] _EmissionMainStrength("Emission Albedo Influence", Range(0,1)) = 0

        [Main(SkinTension, _, off, on)] _HoTesionEnabled("Ho Tension", Float) = 0
        [Sub(SkinTension)] _HoTesionStrength("Tension Strength", Range(0, 2)) = 1
        [Advanced(Stretch)] [Sub(SkinTension)] _HoTesionStretchBaseColor("Base Color", 2D) = "white" {}
        [Advanced(Stretch)] [Sub(SkinTension)] _HoTesionStretchColor("Tint", Color) = (1, 1, 1, 1)
        [Advanced(Stretch)] [Tex(SkinTension, _HoTesionStretchNormalScale)] [Normal] [NoScaleOffset] _HoTesionStretchNormal("Normal", 2D) = "bump" {}
        [Advanced(Stretch)] [Hidden] [Sub(SkinTension)] _HoTesionStretchNormalScale("Stretch Normal Strength", Range(0, 2)) = 1
        [Advanced(Stretch)] [PackedVector(SkinTension, Stretch_Start, 0, 1, Stretch_Full, 0, 1)] _HoTesionStretchRange("Response Range", Vector) = (0.02, 0.2, 0, 0)
        [Advanced(Stretch)] [Sub(SkinTension)] _HoTesionStretchStrength("Weight", Range(0, 1)) = 1
        [Advanced(Compression)] [Sub(SkinTension)] _HoTesionCompressionBaseColor("Base Color", 2D) = "white" {}
        [Advanced(Compression)] [Sub(SkinTension)] _HoTesionCompressionColor("Tint", Color) = (1, 1, 1, 1)
        [Advanced(Compression)] [Tex(SkinTension, _HoTesionCompressionNormalScale)] [Normal] [NoScaleOffset] _HoTesionCompressionNormal("Normal", 2D) = "bump" {}
        [Advanced(Compression)] [Hidden] [Sub(SkinTension)] _HoTesionCompressionNormalScale("Compression Normal Strength", Range(0, 2)) = 1
        [Advanced(Compression)] [PackedVector(SkinTension, Compression_Start, 0, 1, Compression_Full, 0, 1)] _HoTesionCompressionRange("Response Range", Vector) = (0.02, 0.2, 0, 0)
        [Advanced(Compression)] [Sub(SkinTension)] _HoTesionCompressionStrength("Weight", Range(0, 1)) = 1

        [Main(SkinOutline, _, off, on)] _OutlineEnabled("Outline", Float) = 0
        [SubEnum(SkinOutline, Pixels,0,Millimeters,1,Local Millimeters,2)] _OutlineWidthMode("Width Unit", Float) = 0
        [ShowIf(_OutlineWidthMode, NotEqual, 1)] [OutlineWidth(SkinOutline, _OutlineWidthMode, 1)] _OutlineWidth("Width (px / local mm)", Range(0, 8)) = 1
        [ShowIf(_OutlineWidthMode, Equal, 1)] [Sub(SkinOutline)] _OutlineWidthMillimeters("Width (mm)", Range(0, 10)) = 1
        [Sub(SkinOutline)] _OutlineDepthBias("Depth Bias (mm)", Range(-10, 10)) = 0
        [Sub(SkinOutline)] _OutlineColor("Color", Color) = (0.12, 0.12, 0.15, 1)
        [Sub(SkinOutline)] _OutlineColorMap("Color Map (RGB)", 2D) = "white" {}
        [Sub(SkinOutline)] _OutlineBaseColorWeight("Base Color Influence", Range(0, 1)) = 0
        [Sub(SkinOutline)] _OutlineMask("Width and Depth (RG)", 2D) = "white" {}
        [Sub(SkinOutline)] _OutlineMaskStrength("Mask Influence", Range(0, 1)) = 0
        [SubEnum(SkinOutline, Mesh Normal,0,Smooth Normal UV2,1,Ho GeometryData,2)] _OutlineNormalSource("Normal Source", Float) = 0
        [Sub(SkinOutline)] _OutlineFixWidth("Object Width Distance Influence", Range(0,1)) = 1
        [SubEnum(SkinOutline, Mesh Normal,0,Vertex R Width,1,Vertex RGBA,2,Ho GeometryData,3)] _OutlineVertexR2Width("Object Outline Correction", Float) = 0
        [SubToggle(SkinOutline, _)] _OutlineDeleteMesh("Clip Zero Width Object Shell", Float) = 0
        [Tex(SkinOutline)] [NoScaleOffset] _OutlineWidthMask("Object Outline Width (R)", 2D) = "white" {}
        [Sub(SkinOutline)] _OutlineZBias("Depth Bias (local mm)", Float) = 0
        [Tex(SkinOutline)] [NoScaleOffset] _OutlineZBiasMask("Object Outline Bias (R)", 2D) = "white" {}

        [Main(SkinHointegration, _, off, off)] _GUI_SkinHointegration("Ho Integration", Float) = 0
        [SubIntRange(SkinHointegration)] _HoSSSProfileId("SSS Profile ID", Range(0, 255)) = 0
        [Sub(SkinHointegration)] _HoSurfaceThickness("SSS Thinness Weight", Range(0, 1)) = 0
        [Tex(SkinHointegration, _HoSSSThicknessScale)] [NoScaleOffset] _SSSThicknessMap("SSS Thinness (R)", 2D) = "white" {}
        [Hidden] _HoSSSThicknessScale("SSS Thinness Scale", Range(0, 4)) = 1
        [SubIntRange(SkinHointegration)] _HoSurfaceMaterialClassId("Material Class ID", Range(0, 255)) = 0
        [Tex(SkinHointegration)] [NoScaleOffset] _HoSemanticMask("Semantic Mask (R)", 2D) = "white" {}
        [Sub(SkinHointegration)] _HoSemanticWeight("Semantic Weight", Range(0, 1)) = 1

        [Main(SkinRendering, _, off, off)] _GUI_SkinRendering("Advanced Rendering", Float) = 0
        [Advanced(Surface Stencil)] [BitMask(SkinRendering)] _StencilRef("Ref", Float) = 0
        [Advanced(Surface Stencil)] [BitMask(SkinRendering)] _StencilReadMask("Read Mask", Float) = 255
        [Advanced(Surface Stencil)] [BitMask(SkinRendering)] _StencilWriteMask("Write Mask", Float) = 255
        [Advanced(Surface Stencil)] [SubEnum(SkinRendering, UnityEngine.Rendering.CompareFunction)] _StencilComp("Comp", Float) = 8
        [Advanced(Surface Stencil)] [SubEnum(SkinRendering, UnityEngine.Rendering.StencilOp)] _StencilPass("Pass", Float) = 0
        [Advanced(Surface Stencil)] [SubEnum(SkinRendering, UnityEngine.Rendering.StencilOp)] _StencilFail("Fail", Float) = 0
        [Advanced(Surface Stencil)] [SubEnum(SkinRendering, UnityEngine.Rendering.StencilOp)] _StencilZFail("Z Fail", Float) = 0
        [Advanced(Outline Stencil)] [BitMask(SkinRendering)] _OutlineStencilRef("Ref", Float) = 0
        [Advanced(Outline Stencil)] [BitMask(SkinRendering)] _OutlineStencilReadMask("Read Mask", Float) = 255
        [Advanced(Outline Stencil)] [BitMask(SkinRendering)] _OutlineStencilWriteMask("Write Mask", Float) = 255
        [Advanced(Outline Stencil)] [SubEnum(SkinRendering, UnityEngine.Rendering.CompareFunction)] _OutlineStencilComp("Comp", Float) = 8
        [Advanced(Outline Stencil)] [SubEnum(SkinRendering, UnityEngine.Rendering.StencilOp)] _OutlineStencilPass("Pass", Float) = 0
        [Advanced(Outline Stencil)] [SubEnum(SkinRendering, UnityEngine.Rendering.StencilOp)] _OutlineStencilFail("Fail", Float) = 0
        [Advanced(Outline Stencil)] [SubEnum(SkinRendering, UnityEngine.Rendering.StencilOp)] _OutlineStencilZFail("Z Fail", Float) = 0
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

            Stencil
            {
                Ref [_OutlineStencilRef]
                ReadMask [_OutlineStencilReadMask]
                WriteMask [_OutlineStencilWriteMask]
                Comp [_OutlineStencilComp]
                Pass [_OutlineStencilPass]
                Fail [_OutlineStencilFail]
                ZFail [_OutlineStencilZFail]
            }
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
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma target 4.5
            #pragma require mrt8
            #pragma vertex SkinVertex
            #pragma fragment SkinHoSurfaceFragment
            #pragma shader_feature_local _HO_GD_TENSION
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #define HOSHADER_SKIN_HO_SURFACE 1
            #define HOSHADER_SKIN_HO_UNIFIED 1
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

            Stencil
            {
                Ref [_OutlineStencilRef]
                ReadMask [_OutlineStencilReadMask]
                WriteMask [_OutlineStencilWriteMask]
                Comp [_OutlineStencilComp]
                Pass [_OutlineStencilPass]
                Fail [_OutlineStencilFail]
                ZFail [_OutlineStencilZFail]
            }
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma target 4.5
            #pragma vertex SkinForwardVertex
            #pragma fragment HoCharacterCaptureInputFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #define HOSHADER_SKIN_HO_CAPTURE 1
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
