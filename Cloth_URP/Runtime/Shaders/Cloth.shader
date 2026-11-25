Shader "HoShader/Cloth URP"
{
    Properties
    {
        [Enum(Opaque,0,Cutout,1,Transparent,2)] _SurfaceMode ("Surface Mode", Float) = 0
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] [HDR] _BaseColor ("Base Color", Color) = (1,1,1,1)
         _ColorAdjustment ("Hue Saturation Value Gamma", Vector) = (0,1,1,1)
         _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
        [Enum(Off,0,Replace,1,Multiply,2,Add,3,Subtract,4)] _AlphaMaskMode ("Alpha Mask", Float) = 0
         _AlphaMask ("Alpha Mask (R)", 2D) = "white" {}
         _AlphaMaskScale ("Alpha Mask Scale", Range(0,2)) = 1
         _AlphaMaskValue ("Alpha Mask Offset", Range(-1,1)) = 0
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
         _BumpScale ("Normal Strength", Range(0,2)) = 1
        [ToggleUI] _FlipNormal ("Flip Backface Normals", Float) = 1
        [Enum(Independent,0,Packed,1)] _PBRInputMode ("PBR Input", Float) = 0
         _PBRMap ("Packed PBR (M F0 AO S)", 2D) = "white" {}
         _MetallicGlossMap ("Metallic Map (R)", 2D) = "white" {}
         _Metallic ("Metallic Without Map", Range(0,1)) = 0
         _MetallicMapScale ("Metallic Map Multiplier", Range(0,1)) = 1
         _ReflectanceTex ("Dielectric F0 Weight (R)", 2D) = "white" {}
         _Reflectance ("Dielectric F0 (Linear)", Range(0,1)) = 0.04
         _SmoothnessTex ("Smoothness Map (R)", 2D) = "white" {}
         _Smoothness ("Smoothness Without Map", Range(0,1)) = 0.5
         _SmoothnessMapScale ("Smoothness Map Multiplier", Range(0,1)) = 1
         _GSAAStrength ("Normal Variance Filtering", Range(0,1)) = 0
        [HideInInspector] _PBRMapFlags ("Assigned PBR Inputs", Vector) = (0,0,0,0)
        [Enum(Off,0,Baked,1,Realtime,2,Mixed,3)] _AOSource ("AO Source", Float) = 1
         _AOMap ("Baked AO (RGB)", 2D) = "white" {}
         _AOStrength ("Baked AO Strength", Range(0,1)) = 1
         _RealtimeAOStrength ("Realtime AO Strength", Range(0,1)) = 1
        [NoScaleOffset] _RealtimeAOMask ("Realtime AO Mask (R)", 2D) = "white" {}
        [ToggleUI] _UseAODarkening ("AO Darkening", Float) = 0
         _AODarkColor ("AO Dark Color", Color) = (0.3,0.3,0.3,1)
         _AODarkStrength ("AO Darkening Strength", Range(0,1)) = 1
         _MainLightStrength ("Main Light Strength", Range(0,4)) = 1
         _AdditionalLightIntensity ("Additional Light Strength", Range(0,4)) = 1
        [ToggleUI] _ReceiveShadows ("Receive Shadows", Float) = 1
         _MainLightShadowStrength ("Main Shadow Strength", Range(0,1)) = 1
         _AdditionalLightShadowStrength ("Additional Shadow Strength", Range(0,1)) = 1
        [ToggleUI] _UseHoShadowCast ("Ho Shadow Reception", Float) = 0
        [ToggleUI] _UseEnvironmentLighting ("Environment Lighting", Float) = 1
         _EnvironmentDiffuseStrength ("Environment Diffuse Strength", Range(0,4)) = 1
        [ToggleUI] _EnvironmentReflections ("Environment Reflections", Float) = 1
        [ToggleUI] _ProbeReflections ("Probe and Sky Reflection", Float) = 1
         _EnvironmentReflectionStrength ("Environment Reflection Strength", Range(0,1)) = 1
        [ToggleUI] _UsePlanarReflection ("Planar Reflection", Float) = 0
         _PlanarReflectionStrength ("Planar Reflection Strength", Range(0,1)) = 1
         _PlanarReflectionMinSmoothness ("Planar Minimum Smoothness", Range(0,1)) = 0
         _PlanarReflectionTint ("Planar Reflection Tint", Color) = (1,1,1,1)
        [NoScaleOffset] _ShadowRamp ("Shadow Ramp (RGB)", 2D) = "white" {}
         _ShadowTint ("Shadow Tint", Color) = (0.7,0.7,0.7,1)
         _ShadowRampStrength ("Ramp Influence", Range(0,1)) = 1
        [ToggleUI] _UseSpecular ("Direct Specular", Float) = 1
         _SpecularStrength ("Direct Specular Strength", Range(0,1)) = 1
        [ToggleUI] _ApplySpecular ("Base Specular", Float) = 1
        [ToggleUI] _UseSilk ("Silk Specular", Float) = 0
         _SilkStrength ("Silk Strength", Range(0,1)) = 0.5
         _SilkAnisotropy ("Silk Anisotropy", Range(-0.95,0.95)) = 0.8
         _SilkViewShift ("Silk View Shift", Range(0,2)) = 1
        [ToggleUI] _UseMatCap ("MatCap", Float) = 0
        [NoScaleOffset] _MatCapMap ("MatCap Map", 2D) = "gray" {}
        [HDR] _MatCapColor ("MatCap Color", Color) = (1,1,1,1)
         _MatCapStrength ("MatCap Strength", Range(0,2)) = 1
        [Enum(Add,0,Multiply,1)] _MatCapBlend ("MatCap Blend", Float) = 0
        [ToggleUI] _UseBacklight ("Thin Cloth Backlight", Float) = 0
        [HDR] _BacklightColor ("Backlight Color", Color) = (1,1,1,1)
         _BacklightStrength ("Backlight Strength", Range(0,2)) = 1
         _BacklightWidth ("Backlight Width", Range(0,1)) = 0.5
        [ToggleUI] _UseRim ("Rim", Float) = 0
        [HDR] _RimColor ("Rim Color", Color) = (1,1,1,1)
         _RimStrength ("Rim Strength", Range(0,2)) = 1
         _RimWidth ("Rim Width", Range(0,1)) = 0.35
         _RimSoftness ("Rim Softness", Range(0,1)) = 0.5
         _RimDirectionStrength ("Rim Direction Influence", Range(0,1)) = 0
        [ToggleUI] _UseLightRim ("Ho Rim Reception", Float) = 0
         _LightRimStrength ("Ho Rim Strength", Range(0,2)) = 1
        [ToggleUI] _UseEmission ("Emission", Float) = 0
         _EmissionMap ("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0,0,0,1)
        [ToggleUI] _HoTesionEnabled ("Tension", Float) = 0
         _HoTesionStrength ("Tension Strength", Range(0,2)) = 1
        [HideInInspector] _HoTesionMaps ("Assigned Tension Maps", Vector) = (0,0,0,0)
         _HoTesionStretchBaseColor ("Stretch Base Color", 2D) = "white" {}
         _HoTesionStretchColor ("Stretch Tint", Color) = (1,1,1,1)
        [Normal] [NoScaleOffset] _HoTesionStretchNormal ("Stretch Normal", 2D) = "bump" {}
         _HoTesionStretchNormalScale ("Stretch Normal Strength", Range(0,2)) = 1
         _HoTesionStretchRange ("Stretch Response Range", Vector) = (0.02,0.2,0,0)
         _HoTesionStretchStrength ("Stretch Weight", Range(0,1)) = 1
         _HoTesionCompressionBaseColor ("Compression Base Color", 2D) = "white" {}
         _HoTesionCompressionColor ("Compression Tint", Color) = (1,1,1,1)
        [Normal] [NoScaleOffset] _HoTesionCompressionNormal ("Compression Normal", 2D) = "bump" {}
         _HoTesionCompressionNormalScale ("Compression Normal Strength", Range(0,2)) = 1
         _HoTesionCompressionRange ("Compression Response Range", Vector) = (0.02,0.2,0,0)
         _HoTesionCompressionStrength ("Compression Weight", Range(0,1)) = 1
        [ToggleUI] _OutlineEnabled ("Outline", Float) = 0
         _OutlineColor ("Outline Color", Color) = (0.12,0.12,0.15,1)
         _OutlineColorMap ("Outline Color Map (RGB)", 2D) = "white" {}
         _OutlineCoverageMap ("Outline Coverage Map (R)", 2D) = "white" {}
         _OutlineCutoff ("Outline Alpha Cutoff", Range(0,1)) = 0.001
        [HideInInspector] _UseOutlineCoverageMap ("Outline Coverage Assigned", Float) = 0
        [Enum(Pixels,0,Object,1)] _OutlineWidthMode ("Outline Width Space", Float) = 0
         _OutlineWidth ("Outline Width", Float) = 1
         _OutlineFixWidth ("Outline Near Distance Compensation", Range(0,1)) = 0
        [NoScaleOffset] _OutlineWidthMask ("Outline Object Width Mask (R)", 2D) = "white" {}
        [Enum(None,0,VertexRed,1,VertexRGBA,2,GeometryData,3)] _OutlineVertexR2Width ("Outline Vertex Correction", Float) = 0
        [ToggleUI] _OutlineDeleteMesh ("Discard Zero Width Outline", Float) = 0
         _OutlineZBias ("Outline Object View Bias", Float) = 0
        [NoScaleOffset] _OutlineZBiasMask ("Outline Object Bias Mask (R)", 2D) = "white" {}
         _OutlineDepthBias ("Outline Depth Bias (m)", Range(-0.05,0.05)) = 0
         _OutlineBaseColorWeight ("Base Color Influence", Range(0,1)) = 0
         _OutlineMask ("Outline Width / Depth Mask (RG)", 2D) = "white" {}
         _OutlineMaskStrength ("Outline Mask Influence", Range(0,1)) = 0
        [ToggleUI] _OutlineUseSmoothNormals ("Outline Smooth Normals (UV2)", Float) = 0
         _HoSemanticWeight ("Semantic Weight", Range(0,1)) = 1
         _HoSemanticMask ("Semantic Mask (R)", 2D) = "white" {}
        [ToggleUI] _CastShadows ("Cast Shadows", Float) = 1
        [ToggleUI] _TransparentHoCoverage ("Transparent Ho Front Coverage", Float) = 0
        [ToggleUI] _UseHoOIT ("Ho OIT", Float) = 0
        [Enum(Off,0,Front,1,Back,2)] _Cull ("Cull", Float) = 2
         _QueueOffset ("Render Queue Offset", Range(-50,50)) = 0
        [Enum(Auto,0,Manual,1)] _QueueControl ("Render Queue Mode", Float) = 0
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
        [HideInInspector] _ZWrite ("Depth Write", Float) = 1
        [HideInInspector] _HoOITMaterialQueue ("Ho OIT Queue", Float) = 2000
        [HideInInspector] _ClothMaterialVersion ("Cloth Material Version", Float) = 0
        [IntRange] _StencilRef("Surface Stencil Ref", Range(0,255)) = 0
        [IntRange] _StencilReadMask("Surface Stencil Read Mask", Range(0,255)) = 255
        [IntRange] _StencilWriteMask("Surface Stencil Write Mask", Range(0,255)) = 255
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp("Surface Stencil Comparison", Float) = 8
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass("Surface Stencil Pass", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilFail("Surface Stencil Fail", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilZFail("Surface Stencil Depth Fail", Float) = 0
        [IntRange] _OutlineStencilRef("Outline Stencil Ref", Range(0,255)) = 0
        [IntRange] _OutlineStencilReadMask("Outline Stencil Read Mask", Range(0,255)) = 255
        [IntRange] _OutlineStencilWriteMask("Outline Stencil Write Mask", Range(0,255)) = 255
        [Enum(UnityEngine.Rendering.CompareFunction)] _OutlineStencilComp("Outline Stencil Comparison", Float) = 8
        [Enum(UnityEngine.Rendering.StencilOp)] _OutlineStencilPass("Outline Stencil Pass", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _OutlineStencilFail("Outline Stencil Fail", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _OutlineStencilZFail("Outline Stencil Depth Fail", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "HoMaterialFamily"="Cloth" }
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
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ClothVertex
            #pragma fragment ClothForwardFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local _HO_GD_TENSION
            #pragma target 4.5 _HO_GD_TENSION
            #pragma shader_feature_local _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _CLOTH_HO_SHADOWS
            #pragma multi_compile _ _HO_HAIR_RIM_AVAILABLE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "ClothForward.hlsl"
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
            #pragma vertex ClothVertex
            #pragma fragment ClothWeightedFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local _HO_GD_TENSION
            #pragma target 4.5 _HO_GD_TENSION
            #pragma shader_feature_local_fragment _CLOTH_HO_SHADOWS
            #pragma multi_compile _ _HO_HAIR_RIM_AVAILABLE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "ClothForward.hlsl"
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
            ZWrite [_ZWrite]
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma shader_feature_local_vertex _HO_GD_OUTLINE
            #pragma target 4.5 _HO_GD_OUTLINE
            #pragma vertex ClothOutlineVertex
            #pragma fragment ClothOutlineFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "ClothOutline.hlsl"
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
            #pragma vertex ClothShadowVertex
            #pragma fragment ClothShadowFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "ClothDepth.hlsl"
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
            #pragma vertex ClothDepthVertex
            #pragma fragment ClothDepthFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "ClothDepth.hlsl"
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
            #pragma vertex ClothVertex
            #pragma fragment ClothDepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local _HO_GD_TENSION
            #pragma target 4.5 _HO_GD_TENSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "ClothHoBuffers.hlsl"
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

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ClothVertex
            #pragma fragment ClothGeometryFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local _HO_GD_TENSION
            #pragma target 4.5 _HO_GD_TENSION
            #include "ClothHoBuffers.hlsl"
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

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ClothObjectVertex
            #pragma fragment ClothObjectFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_fragment _ _HO_OBJECT_BUFFER_MSAA
            #pragma multi_compile_fragment _ _HO_OBJECT_BUFFER_SELECTION
            #include "ClothObjectBuffer.hlsl"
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
            ZWrite Off
            ZTest Equal

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ClothVertex
            #pragma fragment ClothSurfaceBufferFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local _HO_GD_TENSION
            #pragma target 4.5 _HO_GD_TENSION
            #define CLOTH_HO_SURFACE 1
            #include "ClothHoBuffers.hlsl"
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

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ClothSemanticVertex
            #pragma fragment ClothSemanticFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "ClothSemantic.hlsl"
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

            HLSLPROGRAM
            #pragma target 5.0
            #pragma vertex ClothSemanticVertex
            #pragma fragment ClothCorrelatedSemanticFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma only_renderers d3d11
            #define HOSHADER_CLOTH_CORRELATED_SEMANTIC 1
            #include "ClothSemantic.hlsl"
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

            HLSLPROGRAM
            #pragma target 4.5
            #pragma shader_feature_local_vertex _HO_GD_OUTLINE
            #pragma target 4.5 _HO_GD_OUTLINE
            #pragma vertex ClothOutlineVertex
            #pragma fragment ClothOutlineGeometryBufferFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "ClothOutline.hlsl"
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
            ZWrite On
            ColorMask RG

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ClothMotionVertex
            #pragma fragment ClothMotionFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "ClothMotion.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ClothMetaVertex
            #pragma fragment ClothMetaFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local _HO_GD_TENSION
            #pragma target 4.5 _HO_GD_TENSION
            #include "ClothMeta.hlsl"
            ENDHLSL
        }
    }
    CustomEditor "HoShader.ClothURP.Editor.ClothShaderGUI"
    FallBack Off
}
