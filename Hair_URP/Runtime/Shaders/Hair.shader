Shader "Ho/Hair/URP/Hair"
{
    Properties
    {
        // Inspector layout is declared with unmodified LWGUI 1.x drawers.
        [Title(Hair_URP Hair)]
        [Main(GSurface, _, off, off)] _GUI_surface ("Surface", Float) = 1
        [SubEnum(GSurface, Opaque,0,Cutout,1,Transparent,2)] _SurfaceMode ("Surface Mode", Float) = 0
        [Sub(GSurface)] [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [Sub(GSurface)] [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [ShowIf(_SurfaceMode, Greater, 1.5)] [Sub(GSurface)] _Opacity ("Opacity", Range(0, 1)) = 1
        [ShowIf(_SurfaceMode, Greater, 0.5)] [Sub(GSurface)] _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [ShowIf(_SurfaceMode, Greater, 1.5)] [SubToggle(GSurface, _)] _TransparentShadows ("Cast Transparent Shadows", Float) = 0
        [ShowIf(_SurfaceMode, Greater, 1.5)] [SubToggle(GSurface, _)] _TransparentHoCoverage ("Write Ho Front Coverage", Float) = 0
        [Sub(GSurface)] _CardLineMap ("Hair Card Line Mask (R)", 2D) = "black" {}
        [Sub(GSurface)] _CardLineStrength ("Hair Card Line Strength", Range(0, 1)) = 0
        [Sub(GSurface)] _CardLineColor ("Hair Card Line Color", Color) = (0.13, 0.12, 0.15, 1)
        [Main(GPBR, _, off, off)] _GUI_surfaceInputs ("PBR", Float) = 1
        [Sub(GPBR)] [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        [Sub(GPBR)] _BumpScale ("Normal Strength", Range(0, 2)) = 1
        [SubEnum(GPBR, Independent,0,Packed,1)] _HairInputMode ("PBR Input", Float) = 0
        [ShowIf(_HairInputMode, Greater, 0.5)] [Tooltip(Linear RGBA direction RG highlight shift B secondary highlight mask A)] [Sub(GPBR)] _HairPackedMap ("Packed Hair Data (RGBA)", 2D) = "white" {}
        [ShowIf(_HairInputMode, Less, 0.5)] [Sub(GPBR)] _HairFlowMap ("Strand Direction (RG)", 2D) = "gray" {}
        [ShowIf(_HairInputMode, Less, 0.5)] [Sub(GPBR)] _HairShiftMap ("Highlight Shift (R)", 2D) = "gray" {}
        [ShowIf(_HairInputMode, Less, 0.5)] [Sub(GPBR)] _HairSecondaryMask ("Secondary Mask (R)", 2D) = "white" {}
        [SubEnum(GPBR, U,0,V,1)] _StrandAxis ("Strand Axis", Float) = 1
        [Sub(GPBR)] _HairFlowStrength ("Direction Map Influence", Range(0, 1)) = 1
        [Sub(GPBR)] _HairShiftStrength ("Shift Map Amount", Range(0, 1)) = 0.25
        [Main(GAO, _, off, off)] _GUI_ao ("AO", Float) = 1
        [SubEnum(GAO, Off,0,Baked,1,Realtime,2,Mixed,3)] _AOInput ("AO Source", Float) = 0
        [SubToggle(GAO, _)] _UseAODarkening ("AO Darkening", Float) = 1
        [Sub(GAO)] _AODarkStrength ("AO Darkening Strength", Range(0, 1)) = 1
        [Sub(GAO)] _AOMap ("Baked AO (R)", 2D) = "white" {}
        [Sub(GAO)] _AODarkColor ("AO Color", Color) = (0.4, 0.4, 0.4, 1)
        [Main(GLighting, _, off, off)] _GUI_lighting ("Lighting", Float) = 1
        [Sub(GLighting)] _MainLightStrength ("Main Light Strength", Range(0, 2)) = 1
        [Sub(GLighting)] _AdditionalLightStrength ("Additional Light Strength", Range(0, 2)) = 1
        [Sub(GLighting)] _ReceiveShadowStrength ("Shadow Reception", Range(0, 1)) = 1
        [Main(GEnvironment, _, off, on)] _UseEnvironmentLighting ("Environment Lighting", Float) = 1
        [Sub(GEnvironment)] _EnvironmentStrength ("Environment Strength", Range(0, 2)) = 1
        [Main(GShadow, _, off, on)] _UseShadow ("Shadow Response", Int) = 0
        [Sub(GShadow)] _ShadowStrength ("Shadow Strength", Range(0, 1)) = 1
        [Sub(GShadow)] _ShadowAOInfluence ("AO Shadow Influence", Range(0, 1)) = 1
        [Sub(GShadow)] [NoScaleOffset] _ShadowStrengthMask ("Shadow Strength Mask (R)", 2D) = "white" {}
        [Sub(GShadow)] [NoScaleOffset] _ShadowReceiveMask ("Shadow Receive Mask (R)", 2D) = "white" {}
        [Sub(GShadow)] _ShadowColor ("1 Color", Color) = (0.82,0.76,0.85,1.0)
        [Sub(GShadow)] [NoScaleOffset] _ShadowColorTex ("1 Color Map", 2D) = "black" {}
        [Sub(GShadow)] _ShadowBorder ("1 Border", Range(0, 1)) = 0.5
        [Sub(GShadow)] _ShadowBlur ("1 Blur", Range(0, 1)) = 0.1
        [Sub(GShadow)] _ShadowNormalStrength ("1 Normal Influence", Range(0, 1)) = 1.0
        [Sub(GShadow)] _ShadowReceive ("1 Shadow Reception", Range(0, 1)) = 0
        [Sub(GShadow)] _Shadow2ndColor ("2 Color", Color) = (0.68,0.66,0.79,1)
        [Sub(GShadow)] [NoScaleOffset] _Shadow2ndColorTex ("2 Color Map", 2D) = "black" {}
        [Sub(GShadow)] _Shadow2ndBorder ("2 Border", Range(0, 1)) = 0.15
        [Sub(GShadow)] _Shadow2ndBlur ("2 Blur", Range(0, 1)) = 0.1
        [Sub(GShadow)] _Shadow2ndNormalStrength ("2 Normal Influence", Range(0, 1)) = 1.0
        [Sub(GShadow)] _Shadow2ndReceive ("2 Shadow Reception", Range(0, 1)) = 0
        [Sub(GShadow)] _Shadow3rdColor ("3 Color", Color) = (0,0,0,0)
        [Sub(GShadow)] [NoScaleOffset] _Shadow3rdColorTex ("3 Color Map", 2D) = "black" {}
        [Sub(GShadow)] _Shadow3rdBorder ("3 Border", Range(0, 1)) = 0.25
        [Sub(GShadow)] _Shadow3rdBlur ("3 Blur", Range(0, 1)) = 0.1
        [Sub(GShadow)] _Shadow3rdNormalStrength ("3 Normal Influence", Range(0, 1)) = 1.0
        [Sub(GShadow)] _Shadow3rdReceive ("3 Shadow Reception", Range(0, 1)) = 0
        [Sub(GShadow)] _ShadowBorderColor ("Border Color", Color) = (1,0.1,0,1)
        [Sub(GShadow)] _ShadowBorderRange ("Border Range", Range(0, 1)) = 0.08
        [Sub(GShadow)] _ShadowMainStrength ("Shadow Albedo Multiply", Range(0, 1)) = 0
        [Sub(GShadow)] _ShadowEnvStrength ("Environment Influence on Shadow", Range(0, 1)) = 0
        [Sub(GShadow)] _BackfaceForceShadow ("Force Backface Shadow", Range(0,1)) = 0
        [Main(GSpecular, _, off, on)] _UseSpecular ("Specular", Float) = 1
        [Sub(GSpecular)] _PrimaryHighlightStrength ("Primary Strength", Range(0, 2)) = 0.24
        [Sub(GSpecular)] [HDR] _PrimaryHighlightColor ("Primary Color", Color) = (1, 1, 1, 1)
        [Sub(GSpecular)] _PrimaryHighlightWidth ("Primary Width", Range(0.02, 0.6)) = 0.17
        [Sub(GSpecular)] _PrimaryHighlightShift ("Primary Shift", Range(-1, 1)) = -0.14
        [Sub(GSpecular)] _SecondaryHighlightStrength ("Secondary Strength", Range(0, 2)) = 0.1
        [Sub(GSpecular)] [HDR] _SecondaryHighlightColor ("Secondary Color", Color) = (0.75, 0.85, 1, 1)
        [Sub(GSpecular)] _SecondaryHighlightWidth ("Secondary Width", Range(0.02, 0.6)) = 0.26
        [Sub(GSpecular)] _SecondaryHighlightShift ("Secondary Shift", Range(-1, 1)) = 0.18
        [Sub(GSpecular)] _SpecularNormalStrength ("Detail Normal Influence", Range(0, 1)) = 0.3
        [Main(GMatCap, _, off, on)] _UseMatCap ("MatCap", Float) = 1
        [Sub(GMatCap)] _MatCapStrength ("MatCap Strength", Range(0, 2)) = 0
        [Tex(GMatCap, _MatCapColor)] [NoScaleOffset] _MatCapMap ("MatCap", 2D) = "gray" {}
        [Hidden] [Sub(GMatCap)] [HDR] _MatCapColor ("MatCap Color", Color) = (1, 1, 1, 1)
        [Sub(GMatCap)] _MatCapMask ("MatCap Mask (R)", 2D) = "white" {}
        [SubEnum(GMatCap, Add,0,Multiply,1)] _MatCapBlend ("MatCap Blend", Float) = 0
        [Main(GRim, _, off, on)] _UseRim ("Rim", Float) = 1
        [Sub(GRim)] _RimStrength ("Rim Strength", Range(0, 2)) = 0
        [Sub(GRim)] [HDR] _RimColor ("Rim Color", Color) = (1, 1, 1, 1)
        [Sub(GRim)] _RimWidth ("Rim Width", Range(0.01, 1)) = 0.35
        [Sub(GRim)] _RimSoftness ("Rim Softness", Range(0, 1)) = 0.5
        [Sub(GRim)] _RimDirectionStrength ("Rim Light Direction Influence", Range(0, 1)) = 0
        [Main(GOutline, _, off, on)] _OutlineEnabled ("Outline", Float) = 1
        [SubEnum(GOutline, Pixels,0,Object,1)] _OutlineWidthMode ("Outline Width Space", Float) = 0
        [Tooltip(Pixels in screen mode each saved unit is one hundredth object units in object mode)] [Sub(GOutline)] _OutlineWidth ("Outline Width", Float) = 0
        [Sub(GOutline)] _OutlineColorMap ("Outline Color Map (RGB)", 2D) = "white" {}
        [Sub(GOutline)] _OutlineColor ("Outline Color", Color) = (0.13, 0.12, 0.15, 1)
        [Sub(GOutline)] _OutlineCoverageMap ("Outline Coverage Map (R)", 2D) = "white" {}
        [Sub(GOutline)] _OutlineCutoff ("Outline Alpha Cutoff", Range(0,1)) = 0.001
        [Sub(GOutline)] _OutlineBaseColorWeight ("Base Color Influence", Range(0, 1)) = 0
        [SubToggle(GOutline, _)] _OutlineUseSmoothNormals ("Outline Smooth Normals (UV2)", Float) = 0
        [SubEnum(GOutline, None,0,VertexRed,1,VertexRGBA,2,GeometryData,3)] _OutlineVertexR2Width ("Outline Vertex Correction", Float) = 0
        [SubToggle(GOutline, _)] _OutlineDeleteMesh ("Discard Zero Width Outline", Float) = 0
        [Sub(GOutline)] _OutlineFixWidth ("Outline Near Distance Compensation", Range(0,1)) = 0
        [Tex(GOutline)] [NoScaleOffset] _OutlineWidthMask ("Outline Object Width Mask (R)", 2D) = "white" {}
        [Sub(GOutline)] _OutlineZBias ("Outline Object View Bias", Float) = 0
        [Tex(GOutline)] [NoScaleOffset] _OutlineZBiasMask ("Outline Object Bias Mask (R)", 2D) = "white" {}
        [Sub(GOutline)] _OutlineDepthBias ("Outline Depth Bias (m)", Range(-0.05, 0.05)) = 0
        [Sub(GOutline)] _OutlineMaskStrength ("Outline Mask Influence", Range(0, 1)) = 0
        [Tex(GOutline)] [NoScaleOffset] _OutlineMask ("Outline Width / Depth Mask (RG)", 2D) = "white" {}
        [Main(GIntegration, _, off, off)] _GUI_hoIntegration ("Ho Integration", Float) = 1
        [Sub(GIntegration)] _HoSemanticWeight ("Semantic Weight", Range(0, 1)) = 1
        [Tex(GIntegration)] [NoScaleOffset] _HoSemanticMask ("Semantic Mask (R)", 2D) = "white" {}
        [SubToggle(GIntegration, _)] _UseLightRim ("Ho Rim Reception", Float) = 1
        [Sub(GIntegration)] _HoRimStrength ("Ho Rim Strength", Range(0, 2)) = 0
        [Main(GRendering, _, off, off)] _GUI_rendering ("Rendering", Float) = 1
        [SubEnum(GRendering, UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [ShowIf(_SurfaceMode, Greater, 1.5)] [SubToggle(GRendering, _)] _UseHoOIT ("Use Ho OIT", Float) = 0
        [SubIntRange(GRendering)] _StencilRef ("Surface Stencil Ref", Range(0,255)) = 0
        [SubIntRange(GRendering)] _StencilReadMask ("Surface Stencil Read Mask", Range(0,255)) = 255
        [SubIntRange(GRendering)] _StencilWriteMask ("Surface Stencil Write Mask", Range(0,255)) = 255
        [SubEnum(GRendering, UnityEngine.Rendering.CompareFunction)] _StencilComp ("Surface Stencil Comparison", Float) = 8
        [SubEnum(GRendering, UnityEngine.Rendering.StencilOp)] _StencilPass ("Surface Stencil Pass", Float) = 0
        [SubEnum(GRendering, UnityEngine.Rendering.StencilOp)] _StencilFail ("Surface Stencil Fail", Float) = 0
        [SubEnum(GRendering, UnityEngine.Rendering.StencilOp)] _StencilZFail ("Surface Stencil Depth Fail", Float) = 0
        [SubIntRange(GRendering)] _OutlineStencilRef ("Outline Stencil Ref", Range(0,255)) = 0
        [SubIntRange(GRendering)] _OutlineStencilReadMask ("Outline Stencil Read Mask", Range(0,255)) = 255
        [SubIntRange(GRendering)] _OutlineStencilWriteMask ("Outline Stencil Write Mask", Range(0,255)) = 255
        [SubEnum(GRendering, UnityEngine.Rendering.CompareFunction)] _OutlineStencilComp ("Outline Stencil Comparison", Float) = 8
        [SubEnum(GRendering, UnityEngine.Rendering.StencilOp)] _OutlineStencilPass ("Outline Stencil Pass", Float) = 0
        [SubEnum(GRendering, UnityEngine.Rendering.StencilOp)] _OutlineStencilFail ("Outline Stencil Fail", Float) = 0
        [SubEnum(GRendering, UnityEngine.Rendering.StencilOp)] _OutlineStencilZFail ("Outline Stencil Depth Fail", Float) = 0

        // Derived render state and legacy compatibility values remain hidden in both inspectors.
        [HideInInspector] _UseOutlineCoverageMap ("Outline Coverage Assigned", Float) = 0
        [HideInInspector] _AlphaClip ("Previous Alpha Clipping", Float) = 0
        [HideInInspector] _HoOITMaterialQueue ("Ho OIT Material Queue", Float) = 2000
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
        [HideInInspector] _DepthWrite ("Depth Write", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]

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
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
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
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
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
            ZWrite [_DepthWrite]
            Blend One OneMinusSrcAlpha
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma shader_feature_local_vertex _HO_GD_OUTLINE
            #pragma target 4.5 _HO_GD_OUTLINE
            #pragma vertex HairOutlineVertex
            #pragma fragment HairOutlineFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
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
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma shader_feature_local_vertex _HO_GD_OUTLINE
            #pragma target 4.5 _HO_GD_OUTLINE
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
