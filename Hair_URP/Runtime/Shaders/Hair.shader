Shader "HoShader/Hair URP"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Range(0, 2)) = 1
        [NoScaleOffset] _ShadowRamp("Shadow Ramp", 2D) = "white" {}
        _ShadowFloor("Shadow Intensity", Range(0, 1)) = 0.35
        _MainLightStrength("Main Light Strength", Range(0, 2)) = 1
        _AdditionalLightStrength("Additional Light Strength", Range(0, 2)) = 1
        _ReceiveShadowStrength("Shadow Reception", Range(0, 1)) = 1
        _EnvironmentStrength("Environment Strength", Range(0, 2)) = 1
        [Enum(Off,0,Baked,1,Realtime,2,Mixed,3)] _AOInput("AO Source", Float) = 0
        _AOMap("Baked AO (R)", 2D) = "white" {}
        _AODarkColor("AO Color", Color) = (0.4, 0.4, 0.4, 1)
        _AODarkStrength("AO Darkening", Range(0, 1)) = 1
        [NoScaleOffset] _MatCapMap("MatCap", 2D) = "gray" {}
        [HDR] _MatCapColor("MatCap Color", Color) = (1, 1, 1, 1)
        _MatCapStrength("MatCap Strength", Range(0, 2)) = 0
        [Enum(Add,0,Multiply,1)] _MatCapBlend("MatCap Blend", Float) = 0
        [HDR] _RimColor("Rim Color", Color) = (1, 1, 1, 1)
        _RimStrength("Rim Strength", Range(0, 2)) = 0
        _RimWidth("Rim Width", Range(0.01, 1)) = 0.35
        _RimSoftness("Rim Softness", Range(0, 1)) = 0.5
        _RimDirectionStrength("Rim Light Direction Influence", Range(0, 1)) = 0
        _HoRimStrength("Ho Rim Reception", Range(0, 2)) = 0
        [Enum(Independent,0,Packed,1)] _HairInputMode("PBR Input", Float) = 0
        _HairFlowMap("Strand Direction (RG)", 2D) = "gray" {}
        _HairShiftMap("Highlight Shift (R)", 2D) = "gray" {}
        _HairSecondaryMask("Secondary Mask (R)", 2D) = "white" {}
        _HairPackedMap("Packed Hair Data (RGBA)", 2D) = "white" {}
        _HairFlowStrength("Direction Map Influence", Range(0, 1)) = 1
        _HairShiftStrength("Shift Map Amount", Range(0, 1)) = 0.25
        [Enum(U,0,V,1)] _StrandAxis("Strand Axis", Float) = 1
        _SpecularNormalStrength("Detail Normal Influence", Range(0, 1)) = 0.3
        [HDR] _PrimaryHighlightColor("Primary Color", Color) = (1, 1, 1, 1)
        _PrimaryHighlightStrength("Primary Strength", Range(0, 2)) = 0.24
        _PrimaryHighlightWidth("Primary Width", Range(0.02, 0.6)) = 0.17
        _PrimaryHighlightShift("Primary Shift", Range(-1, 1)) = -0.14
        [HDR] _SecondaryHighlightColor("Secondary Color", Color) = (0.75, 0.85, 1, 1)
        _SecondaryHighlightStrength("Secondary Strength", Range(0, 2)) = 0.1
        _SecondaryHighlightWidth("Secondary Width", Range(0.02, 0.6)) = 0.26
        _SecondaryHighlightShift("Secondary Shift", Range(-1, 1)) = 0.18
        _HoSemanticWeight("Semantic Weight", Range(0, 1)) = 1
        [NoScaleOffset] _HoSemanticMask("Semantic Mask (R)", 2D) = "white" {}
        _OutlineColor("Outline Color", Color) = (0.13, 0.12, 0.15, 1)
        _OutlineWidth("Outline Width (px)", Range(0, 8)) = 0
        _OutlineDepthBias("Outline Depth Bias", Range(-0.05, 0.05)) = 0
        _OutlineBaseColorWeight("Outline Base Color Influence", Range(0, 1)) = 0
        [NoScaleOffset] _OutlineMask("Outline Width and Depth Mask (RG)", 2D) = "white" {}
        _OutlineMaskStrength("Outline Mask Influence", Range(0, 1)) = 0
        [ToggleUI] _OutlineUseSmoothNormals("Outline Smooth Normals (UV2)", Float) = 0
        [Enum(Opaque,0,Cutout,1,Transparent,2)] _SurfaceMode("Surface", Float) = 0
        [HideInInspector] _AlphaClip("Previous Alpha Clipping", Float) = 0
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        _Opacity("Opacity", Range(0, 1)) = 1
        [ToggleUI] _TransparentShadows("Cast Transparent Shadows", Float) = 0
        [ToggleUI] _TransparentHoCoverage("Write Ho Front Coverage", Float) = 0
        [ToggleUI] _UseHoOIT("Use Ho OIT", Float) = 0
        [HideInInspector] _HoOITMaterialQueue("Ho OIT Material Queue", Float) = 2000
        _CardLineMap("Hair Card Line Mask (R)", 2D) = "black" {}
        _CardLineColor("Hair Card Line Color", Color) = (0.13, 0.12, 0.15, 1)
        _CardLineStrength("Hair Card Line Strength", Range(0, 1)) = 0
        [HideInInspector] _SrcBlend("Source Blend", Float) = 1
        [HideInInspector] _DstBlend("Destination Blend", Float) = 0
        [HideInInspector] _DepthWrite("Depth Write", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            ZWrite [_DepthWrite]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex HairForwardVertex
            #pragma fragment HairForwardFragment
            #pragma shader_feature_local_fragment _ _ALPHATEST_ON _SURFACE_TYPE_TRANSPARENT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _HO_HAIR_RIM_AVAILABLE
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include "HairForward.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_OIT"
            Tags { "LightMode" = "HoOIT" }
            ZWrite Off
            ZTest LEqual
            Blend 0 One One
            Blend 1 Zero OneMinusSrcColor

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex HairForwardVertex
            #pragma fragment HairWeightedFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _HO_HAIR_RIM_AVAILABLE
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "HairForward.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex HairOutlineVertex
            #pragma fragment HairOutlineFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include "HairOutline.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex HairShadowVertex
            #pragma fragment HairShadowFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "HairShadowCaster.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex HairDepthVertex
            #pragma fragment HairDepthFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include "HairDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormalsOnly" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex HairSurfaceVertex
            #pragma fragment HairDepthNormalsFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing
            #include "HairDepthNormals.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_GEOMETRY_BUFFER"
            Tags { "LightMode" = "HoGeometryBuffer" }
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex HairSurfaceVertex
            #pragma fragment HairGeometryBufferFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include "HairGeometryBuffer.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_OBJECT_BUFFER"
            Tags { "LightMode" = "HoObjectBuffer" }
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex HairObjectBufferVertex
            #pragma fragment HairObjectBufferFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile _ _HO_OBJECT_BUFFER_MSAA
            #pragma multi_compile _ _HO_OBJECT_BUFFER_SELECTION
            #include "HairObjectBuffer.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_SURFACE_BUFFER"
            Tags { "LightMode" = "HoSurfaceBuffer" }
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex HairSurfaceVertex
            #pragma fragment HairSurfaceBufferFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include "HairSurfaceBuffer.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_SURFACE_SEMANTIC"
            Tags { "LightMode" = "HoSurfaceSemantic" }
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex HairSemanticVertex
            #pragma fragment HairSemanticFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include "HairSurfaceSemantic.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_SURFACE_CORRELATED_V1"
            Tags { "LightMode" = "HoSurfaceCorrelatedV1" }
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex HairSemanticVertex
            #pragma fragment HairCorrelatedSemanticFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #define HOSHADER_HAIR_CORRELATED_SEMANTIC 1
            #include "HairSurfaceSemantic.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_OUTLINE_NORMAL_DEPTH"
            Tags { "LightMode" = "HoGeometryBufferOutlineNormalDepth" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex HairOutlineVertex
            #pragma fragment HairOutlineGeometryBufferFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include "HairOutline.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ColorMask RG

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex HairMotionVertex
            #pragma fragment HairMotionFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include "HairMotion.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex UniversalVertexMeta
            #pragma fragment HairMetaFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature EDITOR_VISUALIZATION
            #include "HairMeta.hlsl"
            ENDHLSL
        }
    }

    CustomEditor "HoShader.HairURP.Editor.HairShaderGUI"
    Fallback Off
}
