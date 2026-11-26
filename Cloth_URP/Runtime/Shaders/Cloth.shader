Shader "Ho/Cloth/URP/Cloth"
{
    Properties
    {
        // Inspector layout is declared with unmodified LWGUI 1.x drawers.
        [Title(Cloth_URP Cloth)]
        [Main(GSurface, _, off, off)] _GUI_surface ("Surface", Float) = 1
        [SubEnum(GSurface, Opaque,0,Cutout,1,Transparent,2)] _SurfaceMode ("Surface Mode", Float) = 0
        [Sub(GSurface)] [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [Sub(GSurface)] [MainColor] [HDR] _BaseColor ("Base Color", Color) = (1,1,1,1)
        [PackedVector(GSurface, Hue, Neg1, 1, Saturation, 0, 2, Value, 0, 2, Gamma, 0.01, 3)] _ColorAdjustment ("Hue Saturation Value Gamma", Vector) = (0,1,1,1)
        [ShowIf(_SurfaceMode, Greater, 0.5)] [Sub(GSurface)] _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
        [SubEnum(GSurface, Off,0,Replace,1,Multiply,2,Add,3,Subtract,4)] _AlphaMaskMode ("Alpha Mask", Float) = 0
        [ShowIf(_AlphaMaskMode, Greater, 0.5)] [Sub(GSurface)] _AlphaMask ("Alpha Mask (R)", 2D) = "white" {}
        [ShowIf(_AlphaMaskMode, Greater, 0.5)] [Sub(GSurface)] _AlphaMaskScale ("Alpha Mask Scale", Range(0,2)) = 1
        [ShowIf(_AlphaMaskMode, Greater, 0.5)] [Sub(GSurface)] _AlphaMaskValue ("Alpha Mask Offset", Range(-1,1)) = 0
        [Main(GPBR, _, off, off)] _GUI_surfaceInputs ("PBR", Float) = 1
        [Sub(GPBR)] [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        [Sub(GPBR)] _BumpScale ("Normal Strength", Range(0,2)) = 1
        [SubToggle(GPBR, _)] _FlipNormal ("Flip Backface Normals", Float) = 1
        [SubEnum(GPBR, Independent,0,Packed,1)] _PBRInputMode ("PBR Input", Float) = 0
        [ShowIf(_PBRInputMode, Greater, 0.5)] [Tooltip(Linear data RGBA metallic dielectric F0 weight AO smoothness)] [Sub(GPBR)] _PBRMap ("Packed PBR (M F0 AO S)", 2D) = "white" {}
        [ShowIf(_PBRInputMode, Less, 0.5)] [Sub(GPBR)] _MetallicGlossMap ("Metallic Map (R)", 2D) = "white" {}
        [Sub(GPBR)] _Metallic ("Metallic Without Map", Range(0,1)) = 0
        [Tooltip(Multiplies the assigned metallic map the no map metallic value is independent)] [Sub(GPBR)] _MetallicMapScale ("Metallic Map Multiplier", Range(0,1)) = 1
        [ShowIf(_PBRInputMode, Less, 0.5)] [Sub(GPBR)] _ReflectanceTex ("Dielectric F0 Weight (R)", 2D) = "white" {}
        [Tooltip(Absolute linear dielectric reflectance at normal incidence multiplied by the R weight map Typical four percent)] [Sub(GPBR)] _Reflectance ("Dielectric F0 (Linear)", Range(0,1)) = 0.04
        [ShowIf(_PBRInputMode, Less, 0.5)] [Sub(GPBR)] _SmoothnessTex ("Smoothness Map (R)", 2D) = "white" {}
        [Sub(GPBR)] _Smoothness ("Smoothness Without Map", Range(0,1)) = 0.5
        [Tooltip(Multiplies the assigned smoothness map the no map smoothness value is independent)] [Sub(GPBR)] _SmoothnessMapScale ("Smoothness Map Multiplier", Range(0,1)) = 1
        [Sub(GPBR)] _GSAAStrength ("Normal Variance Filtering", Range(0,1)) = 0
        [Main(GAO, _, off, off)] _GUI_ao ("AO", Float) = 1
        [SubEnum(GAO, Off,0,Baked,1,Realtime,2,Mixed,3)] _AOSource ("AO Source", Float) = 1
        [Sub(GAO)] _AOMap ("Baked AO (RGB)", 2D) = "white" {}
        [Sub(GAO)] _AOStrength ("Baked AO Strength", Range(0,1)) = 1
        [Hidden] [Sub(GAO)] _RealtimeAOStrength ("Realtime AO Strength", Range(0,1)) = 1
        [Tex(GAO, _RealtimeAOStrength)] [NoScaleOffset] _RealtimeAOMask ("Realtime AO Mask (R)", 2D) = "white" {}
        [SubToggle(GAO, _)] _UseAODarkening ("AO Darkening", Float) = 0
        [Sub(GAO)] _AODarkColor ("AO Dark Color", Color) = (0.3,0.3,0.3,1)
        [Sub(GAO)] _AODarkStrength ("AO Darkening Strength", Range(0,1)) = 1
        [Main(GLighting, _, off, off)] _GUI_lighting ("Lighting", Float) = 1
        [Sub(GLighting)] _MainLightStrength ("Main Light Strength", Range(0,4)) = 1
        [Sub(GLighting)] _AdditionalLightIntensity ("Additional Light Strength", Range(0,4)) = 1
        [SubToggle(GLighting, _)] _ReceiveShadows ("Receive Shadows", Float) = 1
        [Sub(GLighting)] _MainLightShadowStrength ("Main Shadow Strength", Range(0,1)) = 1
        [Sub(GLighting)] _AdditionalLightShadowStrength ("Additional Shadow Strength", Range(0,1)) = 1
        [SubToggle(GLighting, _)] _UseHoShadowCast ("Ho Shadow Reception", Float) = 0
        [Main(GEnvironment, _, off, on)] _UseEnvironmentLighting ("Environment Lighting", Float) = 1
        [Sub(GEnvironment)] _EnvironmentDiffuseStrength ("Environment Diffuse Strength", Range(0,4)) = 1
        [SubToggle(GEnvironment, _)] _EnvironmentReflections ("Environment Reflections", Float) = 1
        [SubToggle(GEnvironment, _)] _ProbeReflections ("Probe and Sky Reflection", Float) = 1
        [Sub(GEnvironment)] _EnvironmentReflectionStrength ("Environment Reflection Strength", Range(0,1)) = 1
        [SubToggle(GEnvironment, _)] _UsePlanarReflection ("Planar Reflection", Float) = 0
        [Sub(GEnvironment)] _PlanarReflectionStrength ("Planar Reflection Strength", Range(0,1)) = 1
        [Sub(GEnvironment)] _PlanarReflectionMinSmoothness ("Planar Minimum Smoothness", Range(0,1)) = 0
        [Sub(GEnvironment)] _PlanarReflectionTint ("Planar Reflection Tint", Color) = (1,1,1,1)
        [Main(GShadow, _, off, off)] _GUI_shadow ("Shadow Response", Float) = 1
        [Tooltip(RGB is the shadow response sampled before Shadow Tint this family does not use the alpha channel)] [ShadowRamp(GShadow, RGB, Centers, Cloth)] [NoScaleOffset] _ShadowRamp ("Shadow Ramp (RGB)", 2D) = "white" {}
        [Sub(GShadow)] _ShadowTint ("Shadow Tint", Color) = (0.7,0.7,0.7,1)
        [Sub(GShadow)] _ShadowRampStrength ("Ramp Influence", Range(0,1)) = 1
        [HideInInspector] _ShadowResponseMode ("Shadow Response Encoding", Float) = 0
        [ShowIf(_ShadowResponseMode, Greater, 0.5)] [Tooltip(Enables imported or edited response weights without changing native lighting settings)] [SubToggle(GShadow, _)] _ShadowResponseEnabled ("Response Enabled", Float) = 1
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
        [Main(GSpecular, _, off, on)] _UseSpecular ("Direct Specular", Float) = 1
        [Tooltip(Scales direct specular only environment reflection is independent)] [Sub(GSpecular)] _SpecularStrength ("Direct Specular Strength", Range(0,1)) = 1
        [SubToggle(GSpecular, _)] _ApplySpecular ("Base Specular", Float) = 1
        [Tooltip(Requires a valid mesh tangent frame adds directional direct highlights alongside optional GGX)] [SubToggle(GSpecular, _)] _UseSilk ("Silk Specular", Float) = 0
        [Sub(GSpecular)] _SilkStrength ("Silk Strength", Range(0,1)) = 0.5
        [Sub(GSpecular)] _SilkAnisotropy ("Silk Anisotropy", Range(-0.95,0.95)) = 0.8
        [Sub(GSpecular)] _SilkViewShift ("Silk View Shift", Range(0,2)) = 1
        [Main(GMatCap, _, off, on)] _UseMatCap ("MatCap", Float) = 0
        [Tex(GMatCap, _MatCapColor)] [NoScaleOffset] _MatCapMap ("MatCap Map", 2D) = "gray" {}
        [Hidden] [Sub(GMatCap)] [HDR] _MatCapColor ("MatCap Color", Color) = (1,1,1,1)
        [Sub(GMatCap)] _MatCapStrength ("MatCap Strength", Range(0,2)) = 1
        [SubEnum(GMatCap, Add,0,Multiply,1)] _MatCapBlend ("MatCap Blend", Float) = 0
        [Main(GBacklight, _, off, on)] _UseBacklight ("Thin Cloth Backlight", Float) = 0
        [Sub(GBacklight)] [HDR] _BacklightColor ("Backlight Color", Color) = (1,1,1,1)
        [Sub(GBacklight)] _BacklightStrength ("Backlight Strength", Range(0,2)) = 1
        [Sub(GBacklight)] _BacklightWidth ("Backlight Width", Range(0,1)) = 0.5
        [Main(GRim, _, off, on)] _UseRim ("Rim", Float) = 0
        [Sub(GRim)] [HDR] _RimColor ("Rim Color", Color) = (1,1,1,1)
        [Sub(GRim)] _RimStrength ("Rim Strength", Range(0,2)) = 1
        [Sub(GRim)] _RimWidth ("Rim Width", Range(0,1)) = 0.35
        [Sub(GRim)] _RimSoftness ("Rim Softness", Range(0,1)) = 0.5
        [Sub(GRim)] _RimDirectionStrength ("Rim Direction Influence", Range(0,1)) = 0
        [SubToggle(GRim, _)] _UseLightRim ("Ho Rim Reception", Float) = 0
        [Sub(GRim)] _LightRimStrength ("Ho Rim Strength", Range(0,2)) = 1
        [Main(GEmission, _, off, on)] _UseEmission ("Emission", Float) = 0
        [Sub(GEmission)] _EmissionMap ("Emission Map", 2D) = "white" {}
        [Sub(GEmission)] [HDR] _EmissionColor ("Emission Color", Color) = (0,0,0,1)
        [Main(GTension, _, off, on)] _HoTesionEnabled ("Tension", Float) = 0
        [Sub(GTension)] _HoTesionStrength ("Tension Strength", Range(0,2)) = 1
        [Sub(GTension)] _HoTesionStretchBaseColor ("Stretch Base Color", 2D) = "white" {}
        [Sub(GTension)] _HoTesionStretchColor ("Stretch Tint", Color) = (1,1,1,1)
        [Tex(GTension, _HoTesionStretchNormalScale)] [Normal] [NoScaleOffset] _HoTesionStretchNormal ("Stretch Normal", 2D) = "bump" {}
        [Hidden] [Sub(GTension)] _HoTesionStretchNormalScale ("Stretch Normal Strength", Range(0,2)) = 1
        [PackedVector(GTension, Stretch_Start, 0, 1, Stretch_Full, 0, 1)] _HoTesionStretchRange ("Stretch Response Range", Vector) = (0.02,0.2,0,0)
        [Sub(GTension)] _HoTesionStretchStrength ("Stretch Weight", Range(0,1)) = 1
        [Sub(GTension)] _HoTesionCompressionBaseColor ("Compression Base Color", 2D) = "white" {}
        [Sub(GTension)] _HoTesionCompressionColor ("Compression Tint", Color) = (1,1,1,1)
        [Tex(GTension, _HoTesionCompressionNormalScale)] [Normal] [NoScaleOffset] _HoTesionCompressionNormal ("Compression Normal", 2D) = "bump" {}
        [Hidden] [Sub(GTension)] _HoTesionCompressionNormalScale ("Compression Normal Strength", Range(0,2)) = 1
        [PackedVector(GTension, Compression_Start, 0, 1, Compression_Full, 0, 1)] _HoTesionCompressionRange ("Compression Response Range", Vector) = (0.02,0.2,0,0)
        [Sub(GTension)] _HoTesionCompressionStrength ("Compression Weight", Range(0,1)) = 1
        [Main(GOutline, _, off, on)] _OutlineEnabled ("Outline", Float) = 0
        [Sub(GOutline)] _OutlineColor ("Outline Color", Color) = (0.12,0.12,0.15,1)
        [Sub(GOutline)] _OutlineColorMap ("Outline Color Map (RGB)", 2D) = "white" {}
        [Sub(GOutline)] _OutlineCoverageMap ("Outline Coverage Map (R)", 2D) = "white" {}
        [Sub(GOutline)] _OutlineCutoff ("Outline Alpha Cutoff", Range(0,1)) = 0.001
        [SubEnum(GOutline, Pixels,0,Object,1)] _OutlineWidthMode ("Outline Width Space", Float) = 0
        [Tooltip(Pixels in screen mode each saved unit is one hundredth object units in object mode)] [Sub(GOutline)] _OutlineWidth ("Outline Width", Float) = 1
        [Sub(GOutline)] _OutlineFixWidth ("Outline Near Distance Compensation", Range(0,1)) = 0
        [Tex(GOutline)] [NoScaleOffset] _OutlineWidthMask ("Outline Object Width Mask (R)", 2D) = "white" {}
        [SubEnum(GOutline, None,0,VertexRed,1,VertexRGBA,2,GeometryData,3)] _OutlineVertexR2Width ("Outline Vertex Correction", Float) = 0
        [SubToggle(GOutline, _)] _OutlineDeleteMesh ("Discard Zero Width Outline", Float) = 0
        [Sub(GOutline)] _OutlineZBias ("Outline Object View Bias", Float) = 0
        [Tex(GOutline)] [NoScaleOffset] _OutlineZBiasMask ("Outline Object Bias Mask (R)", 2D) = "white" {}
        [Sub(GOutline)] _OutlineDepthBias ("Outline Depth Bias (m)", Range(-0.05,0.05)) = 0
        [Sub(GOutline)] _OutlineBaseColorWeight ("Base Color Influence", Range(0,1)) = 0
        [Sub(GOutline)] _OutlineMask ("Outline Width / Depth Mask (RG)", 2D) = "white" {}
        [Sub(GOutline)] _OutlineMaskStrength ("Outline Mask Influence", Range(0,1)) = 0
        [SubToggle(GOutline, _)] _OutlineUseSmoothNormals ("Outline Smooth Normals (UV2)", Float) = 0
        [Main(GIntegration, _, off, off)] _GUI_hoIntegration ("Ho Integration", Float) = 1
        [Sub(GIntegration)] _HoSemanticWeight ("Semantic Weight", Range(0,1)) = 1
        [Sub(GIntegration)] _HoSemanticMask ("Semantic Mask (R)", 2D) = "white" {}
        [Main(GRendering, _, off, off)] _GUI_rendering ("Rendering", Float) = 1
        [SubToggle(GRendering, _)] _CastShadows ("Cast Shadows", Float) = 1
        [ShowIf(_SurfaceMode, Greater, 1.5)] [SubToggle(GRendering, _)] _TransparentHoCoverage ("Transparent Ho Front Coverage", Float) = 0
        [ShowIf(_SurfaceMode, Greater, 1.5)] [SubToggle(GRendering, _)] _UseHoOIT ("Ho OIT", Float) = 0
        [SubEnum(GRendering, UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Sub(GRendering)] _QueueOffset ("Render Queue Offset", Range(-50,50)) = 0
        [SubEnum(GRendering, Auto,0,Manual,1)] _QueueControl ("Render Queue Mode", Float) = 0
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
        [HideInInspector] _PBRMapFlags ("Assigned PBR Inputs", Vector) = (0,0,0,0)
        [HideInInspector] _HoTesionMaps ("Assigned Tension Maps", Vector) = (0,0,0,0)
        [HideInInspector] _UseOutlineCoverageMap ("Outline Coverage Assigned", Float) = 0
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
        [HideInInspector] _ZWrite ("Depth Write", Float) = 1
        [HideInInspector] _HoOITMaterialQueue ("Ho OIT Queue", Float) = 2000
        [HideInInspector] _ClothMaterialVersion ("Cloth Material Version", Float) = 0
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
