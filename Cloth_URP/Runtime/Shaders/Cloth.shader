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
        [Tooltip(Broadens sharp highlights from final normal variation to reduce distant or moving shimmer zero keeps the authored smoothness)] [Advanced(Specular Filtering)] [Sub(GPBR)] _GSAAStrength ("Specular Anti Aliasing", Range(0,1)) = 0
        [Main(GAO, _, off, off)] _GUI_ao ("AO", Float) = 1
        [SubEnum(GAO, Off,0,Baked,1,Realtime,2,Mixed,3)] _AOSource ("AO Source", Float) = 1
        [Advanced(Baked AO)] [Sub(GAO)] _AOMap ("Baked AO (RGB)", 2D) = "white" {}
        [Advanced(Baked AO)] [Sub(GAO)] _AOStrength ("Baked AO Strength", Range(0,1)) = 1
        [Advanced(Realtime AO)] [Hidden] [Sub(GAO)] _RealtimeAOStrength ("Realtime AO Strength", Range(0,1)) = 1
        [Advanced(Realtime AO)] [Tex(GAO, _RealtimeAOStrength)] [NoScaleOffset] _RealtimeAOMask ("Realtime AO Mask (R)", 2D) = "white" {}
        [Advanced(AO Darkening)] [SubToggle(GAO, _)] _UseAODarkening ("Enabled", Float) = 0
        [Advanced(AO Darkening)] [Sub(GAO)] _AODarkColor ("Color", Color) = (0.3,0.3,0.3,1)
        [Advanced(AO Darkening)] [Sub(GAO)] _AODarkStrength ("Strength", Range(0,1)) = 1
        [Main(GLighting, _, off, off)] _GUI_lighting ("Lighting", Float) = 1
        [Sub(GLighting)] _MainLightStrength ("Main Light", Range(0,4)) = 1
        [Sub(GLighting)] _AdditionalLightIntensity ("Additional Lights", Range(0,4)) = 1
        [SubToggle(GLighting, _)] _ReceiveShadows ("Receive Shadows", Float) = 1
        [Sub(GLighting)] _MainLightShadowStrength ("Main Shadow Strength", Range(0,1)) = 1
        [Sub(GLighting)] _AdditionalLightShadowStrength ("Additional Shadow Strength", Range(0,1)) = 1
        [Main(GEnvironment, _, off, on)] _UseEnvironmentLighting ("Environment Lighting", Float) = 1
        [Advanced(Diffuse Lighting)] [Sub(GEnvironment)] _EnvironmentDiffuseStrength ("Environment Diffuse Strength", Range(0,4)) = 1
        [Advanced(Reflection)] [SubToggle(GEnvironment, _)] _EnvironmentReflections ("Environment Reflections", Float) = 1
        [Advanced(Reflection)] [SubToggle(GEnvironment, _)] _ProbeReflections ("Probe and Sky Reflection", Float) = 1
        [Advanced(Reflection)] [Sub(GEnvironment)] _EnvironmentReflectionStrength ("Strength", Range(0,1)) = 1
        [Advanced(Custom Cubemap)] [SubEnum(GEnvironment, Scene,0,Fallback,1,Override,2)] _EnvironmentCubeMode ("Source", Float) = 0
        [Advanced(Custom Cubemap)] [Tex(GEnvironment, _EnvironmentCubeColor)] [NoScaleOffset] _EnvironmentCube ("Cubemap", Cube) = "black" {}
        [Hidden] [HDR] _EnvironmentCubeColor ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _HasEnvironmentCube ("Custom Cubemap Assigned", Float) = 0
        [Main(GShadow, _, off, on)] _UseShadow ("Shadow", Int) = 0
        [Tooltip(Main uses Ho shadows for the main light Full also resolves matched Ho shadows for additional lights native URP shadows remain independent)] [SubEnum(GShadow, Main,1,Full,2)] _HoRPShadowMode ("Cast Scope", Float) = 1
        [Sub(GShadow)] _ShadowStrength ("Strength", Range(0, 1)) = 1
        [Sub(GShadow)] _ShadowAOInfluence ("AO Influence", Range(0, 1)) = 1
        [Sub(GShadow)] [NoScaleOffset] _ShadowStrengthMask ("Strength Mask (R)", 2D) = "white" {}
        [Sub(GShadow)] [NoScaleOffset] _ShadowReceiveMask ("Receive Mask (R)", 2D) = "white" {}
        [Advanced(First Band)] [Sub(GShadow)] _ShadowColor ("Color", Color) = (0.82,0.76,0.85,1.0)
        [Advanced(First Band)] [Sub(GShadow)] [NoScaleOffset] _ShadowColorTex ("Color Map", 2D) = "black" {}
        [Advanced(First Band)] [Sub(GShadow)] _ShadowBorder ("Border", Range(0, 1)) = 0.5
        [Advanced(First Band)] [Sub(GShadow)] _ShadowBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(First Band)] [Sub(GShadow)] _ShadowNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(First Band)] [Sub(GShadow)] _ShadowReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Second Band)] [Sub(GShadow)] _Shadow2ndColor ("Color", Color) = (0.68,0.66,0.79,1)
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(GShadow)] [NoScaleOffset] _Shadow2ndColorTex ("Color Map", 2D) = "black" {}
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(GShadow)] _Shadow2ndBorder ("Border", Range(0, 1)) = 0.15
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(GShadow)] _Shadow2ndBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(GShadow)] _Shadow2ndNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(GShadow)] _Shadow2ndReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Third Band)] [Sub(GShadow)] _Shadow3rdColor ("Color", Color) = (0,0,0,0)
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(GShadow)] [NoScaleOffset] _Shadow3rdColorTex ("Color Map", 2D) = "black" {}
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(GShadow)] _Shadow3rdBorder ("Border", Range(0, 1)) = 0.25
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(GShadow)] _Shadow3rdBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(GShadow)] _Shadow3rdNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(GShadow)] _Shadow3rdReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Transition)] [Sub(GShadow)] _ShadowBorderColor ("Border Color", Color) = (1,0.1,0,1)
        [Advanced(Transition)] [Sub(GShadow)] _ShadowBorderRange ("Border Range", Range(0, 1)) = 0.08
        [Advanced(Advanced)] [Sub(GShadow)] _ShadowMainStrength ("Shadow Albedo Multiply", Range(0, 1)) = 0
        [Advanced(Advanced)] [Sub(GShadow)] _ShadowEnvStrength ("Environment Influence on Shadow", Range(0, 1)) = 0
        [Advanced(Advanced)] [Sub(GShadow)] _BackfaceForceShadow ("Force Backface Shadow", Range(0,1)) = 0
        [Main(GSpecular, _, off, on)] _UseSpecular ("Direct Specular", Float) = 1
        [Tooltip(Scales direct specular only environment reflection is independent)] [Sub(GSpecular)] _SpecularStrength ("Strength", Range(0,1)) = 1
        [SubToggle(GSpecular, _)] _ApplySpecular ("Base Specular", Float) = 1
        [Advanced(Silk)] [Tooltip(Requires a valid mesh tangent frame adds directional direct highlights alongside optional GGX)] [SubToggle(GSpecular, _)] _UseSilk ("Silk Specular", Float) = 0
        [Advanced(Silk)] [Sub(GSpecular)] _SilkStrength ("Strength", Range(0,1)) = 0.5
        [Advanced(Silk)] [Sub(GSpecular)] _SilkAnisotropy ("Anisotropy", Range(-0.95,0.95)) = 0.8
        [Advanced(Silk)] [Sub(GSpecular)] _SilkViewShift ("View Shift", Range(0,2)) = 1
        [Main(GMatCap, _, off, on)] _UseMatCap ("MatCap", Float) = 0
        [Tex(GMatCap, _MatCapColor)] [NoScaleOffset] _MatCapMap ("Map", 2D) = "gray" {}
        [Hidden] [Sub(GMatCap)] [HDR] _MatCapColor ("Color", Color) = (1,1,1,1)
        [Sub(GMatCap)] _MatCapStrength ("Strength", Range(0,2)) = 1
        [Sub(GMatCap)] _MatCapMask ("Mask (R)", 2D) = "white" {}
        [SubEnum(GMatCap, Add,0,Multiply,1)] _MatCapBlend ("Blend", Float) = 0
        [Main(GBacklight, _, off, on)] _UseBacklight ("Thin Cloth Backlight", Float) = 0
        [Sub(GBacklight)] [HDR] _BacklightColor ("Color", Color) = (1,1,1,1)
        [Sub(GBacklight)] _BacklightStrength ("Strength", Range(0,2)) = 1
        [Sub(GBacklight)] _BacklightWidth ("Width", Range(0,1)) = 0.5
        [Main(GRim, _, off, on)] _UseRim ("Rim", Float) = 0
        [Sub(GRim)] [HDR] _RimColor ("Color", Color) = (1,1,1,1)
        [Sub(GRim)] _RimStrength ("Strength", Range(0,2)) = 1
        [Sub(GRim)] _RimWidth ("Width", Range(0,1)) = 0.35
        [Sub(GRim)] _RimSoftness ("Softness", Range(0,1)) = 0.5
        [Sub(GRim)] _RimDirectionStrength ("Direction Influence", Range(0,1)) = 0
        [SubToggle(GRim, _)] _UseLightRim ("Ho Rim Reception", Float) = 0
        [Sub(GRim)] _LightRimStrength ("Ho Rim Strength", Range(0,2)) = 1
        [Main(GEmission, _, off, on)] _UseEmission ("Emission", Float) = 0
        [Sub(GEmission)] _EmissionMap ("Map", 2D) = "white" {}
        [Sub(GEmission)] [HDR] _EmissionColor ("Color", Color) = (0,0,0,1)
        [Main(GTension, _, off, on)] _HoTesionEnabled ("Tension", Float) = 0
        [Sub(GTension)] _HoTesionStrength ("Tension Strength", Range(0,2)) = 1
        [Advanced(Stretch)] [Sub(GTension)] _HoTesionStretchBaseColor ("Base Color", 2D) = "white" {}
        [Advanced(Stretch)] [Sub(GTension)] _HoTesionStretchColor ("Tint", Color) = (1,1,1,1)
        [Advanced(Stretch)] [Tex(GTension, _HoTesionStretchNormalScale)] [Normal] [NoScaleOffset] _HoTesionStretchNormal ("Normal", 2D) = "bump" {}
        [Advanced(Stretch)] [Hidden] [Sub(GTension)] _HoTesionStretchNormalScale ("Normal Strength", Range(0,2)) = 1
        [Advanced(Stretch)] [PackedVector(GTension, Stretch_Start, 0, 1, Stretch_Full, 0, 1)] _HoTesionStretchRange ("Response Range", Vector) = (0.02,0.2,0,0)
        [Advanced(Stretch)] [Sub(GTension)] _HoTesionStretchStrength ("Weight", Range(0,1)) = 1
        [Advanced(Compression)] [Sub(GTension)] _HoTesionCompressionBaseColor ("Base Color", 2D) = "white" {}
        [Advanced(Compression)] [Sub(GTension)] _HoTesionCompressionColor ("Tint", Color) = (1,1,1,1)
        [Advanced(Compression)] [Tex(GTension, _HoTesionCompressionNormalScale)] [Normal] [NoScaleOffset] _HoTesionCompressionNormal ("Normal", 2D) = "bump" {}
        [Advanced(Compression)] [Hidden] [Sub(GTension)] _HoTesionCompressionNormalScale ("Normal Strength", Range(0,2)) = 1
        [Advanced(Compression)] [PackedVector(GTension, Compression_Start, 0, 1, Compression_Full, 0, 1)] _HoTesionCompressionRange ("Response Range", Vector) = (0.02,0.2,0,0)
        [Advanced(Compression)] [Sub(GTension)] _HoTesionCompressionStrength ("Weight", Range(0,1)) = 1
        [Main(GOutline, _, off, on)] _OutlineEnabled ("Outline", Float) = 0
        [Sub(GOutline)] _OutlineColor ("Color", Color) = (0.12,0.12,0.15,1)
        [Sub(GOutline)] _OutlineColorMap ("Color Map (RGB)", 2D) = "white" {}
        [Sub(GOutline)] _OutlineCoverageMap ("Coverage Map (R)", 2D) = "white" {}
        [Sub(GOutline)] _OutlineCutoff ("Alpha Cutoff", Range(0,1)) = 0.001
        [SubEnum(GOutline, Pixels,0,Local Millimeters,1)] _OutlineWidthMode ("Width Space", Float) = 0
        [OutlineWidth(GOutline, _OutlineWidthMode, 1)] _OutlineWidth ("Width (px / local mm)", Float) = 1
        [Sub(GOutline)] _OutlineFixWidth ("Near Distance Compensation", Range(0,1)) = 0
        [Tex(GOutline)] [NoScaleOffset] _OutlineWidthMask ("Object Width Mask (R)", 2D) = "white" {}
        [SubEnum(GOutline, None,0,VertexRed,1,VertexRGBA,2,GeometryData,3)] _OutlineVertexR2Width ("Vertex Correction", Float) = 0
        [SubToggle(GOutline, _)] _OutlineDeleteMesh ("Discard Zero Width Outline", Float) = 0
        [Sub(GOutline)] _OutlineZBias ("Depth Bias (local mm)", Float) = 0
        [Tex(GOutline)] [NoScaleOffset] _OutlineZBiasMask ("Object Bias Mask (R)", 2D) = "white" {}
        [Sub(GOutline)] _OutlineDepthBias ("Depth Bias (mm)", Range(-10,10)) = 0
        [Sub(GOutline)] _OutlineBaseColorWeight ("Base Color Influence", Range(0,1)) = 0
        [Sub(GOutline)] _OutlineMask ("Width / Depth Mask (RG)", 2D) = "white" {}
        [Sub(GOutline)] _OutlineMaskStrength ("Mask Influence", Range(0,1)) = 0
        [SubToggle(GOutline, _)] _OutlineUseSmoothNormals ("Smooth Normals (UV2)", Float) = 0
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
        [Advanced(Surface Stencil)] [BitMask(GRendering)] _StencilRef ("Ref", Float) = 0
        [Advanced(Surface Stencil)] [BitMask(GRendering)] _StencilReadMask ("Read Mask", Float) = 255
        [Advanced(Surface Stencil)] [BitMask(GRendering)] _StencilWriteMask ("Write Mask", Float) = 255
        [Advanced(Surface Stencil)] [SubEnum(GRendering, UnityEngine.Rendering.CompareFunction)] _StencilComp ("Comp", Float) = 8
        [Advanced(Surface Stencil)] [SubEnum(GRendering, UnityEngine.Rendering.StencilOp)] _StencilPass ("Pass", Float) = 0
        [Advanced(Surface Stencil)] [SubEnum(GRendering, UnityEngine.Rendering.StencilOp)] _StencilFail ("Fail", Float) = 0
        [Advanced(Surface Stencil)] [SubEnum(GRendering, UnityEngine.Rendering.StencilOp)] _StencilZFail ("Z Fail", Float) = 0
        [Advanced(Outline Stencil)] [BitMask(GRendering)] _OutlineStencilRef ("Ref", Float) = 0
        [Advanced(Outline Stencil)] [BitMask(GRendering)] _OutlineStencilReadMask ("Read Mask", Float) = 255
        [Advanced(Outline Stencil)] [BitMask(GRendering)] _OutlineStencilWriteMask ("Write Mask", Float) = 255
        [Advanced(Outline Stencil)] [SubEnum(GRendering, UnityEngine.Rendering.CompareFunction)] _OutlineStencilComp ("Comp", Float) = 8
        [Advanced(Outline Stencil)] [SubEnum(GRendering, UnityEngine.Rendering.StencilOp)] _OutlineStencilPass ("Pass", Float) = 0
        [Advanced(Outline Stencil)] [SubEnum(GRendering, UnityEngine.Rendering.StencilOp)] _OutlineStencilFail ("Fail", Float) = 0
        [Advanced(Outline Stencil)] [SubEnum(GRendering, UnityEngine.Rendering.StencilOp)] _OutlineStencilZFail ("Z Fail", Float) = 0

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
            #pragma shader_feature_local_fragment _ _CLOTH_TRANSPARENT_SCREEN_SHADOW_SURFACE _CLOTH_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE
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
            #define HO_CLOTH_FORWARD_SCREEN_RECEIVER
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
            #define HO_CLOTH_OIT_SHADOW_RECEIVER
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
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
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
            // SurfaceBuffer owns a cleared depth attachment; select and write its nearest surface.
            ZWrite On
            ZTest LEqual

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
            // SurfaceBuffer owns a cleared depth attachment; select and write its nearest surface.
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma require mrt8
            #pragma vertex ClothVertex
            #pragma fragment ClothSurfaceBufferFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local _HO_GD_TENSION
            #pragma target 4.5 _HO_GD_TENSION
            #define CLOTH_HO_SURFACE 1
            #define CLOTH_HO_UNIFIED 1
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

        Pass
        {
            Name "HO_OIT_SHADOW_RECEIVER"
            Tags { "LightMode" = "HoOITShadowReceiver" }
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ClothVertex
            #pragma fragment ClothOITShadowReceiverFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local _HO_GD_TENSION
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "ClothOITShadowReceiver.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_TRANSPARENT_SHADOW_RECEIVER"
            Tags { "LightMode" = "HoTransparentShadowReceiver" }
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ClothVertex
            #pragma fragment ClothTransparentShadowReceiverFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local _HO_GD_TENSION
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _ _CLOTH_TRANSPARENT_SCREEN_SHADOW_SURFACE
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "ClothTransparentShadowReceiver.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_EARLY_TRANSPARENT_SHADOW_RECEIVER"
            Tags { "LightMode" = "HoEarlyTransparentShadowReceiver" }
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ClothVertex
            #pragma fragment ClothTransparentShadowReceiverFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local _HO_GD_TENSION
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _ _CLOTH_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE
            #define _SURFACE_TYPE_TRANSPARENT 1
            #define HO_EARLY_TRANSPARENT_SHADOW_RECEIVER
            #include "ClothTransparentShadowReceiver.hlsl"
            ENDHLSL
        }
    }
    CustomEditor "HoShader.ClothURP.Editor.ClothShaderGUI"
    FallBack Off
}
