Shader "Ho/Environment/URP/Lit"
{
    Properties
    {
        [Title(Environment_URP Environment)]
        [Main(EnvironmentSurface, _, off, off)] _GUI_EnvironmentSurface("Surface", Float) = 0
        [Sub(EnvironmentSurface)] [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [Sub(EnvironmentSurface)] [HDR] [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [SubEnum(EnvironmentSurface, Opaque, 0, Transparent, 1)] _Surface("Surface Mode", Float) = 0
        [SubEnum(EnvironmentSurface, Alpha, 0, Premultiply, 1)] _Blend("Transparent Blend", Float) = 0
        [SubToggle(EnvironmentSurface, _)] _AlphaClip("Alpha Clipping", Float) = 0
        [Sub(EnvironmentSurface)] _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        [Sub(EnvironmentSurface)] _SubpassCutoff("Transparent Depth and Shadow Cutoff (-1 Inherits)", Range(-1, 1)) = -1
        [SubEnum(EnvironmentSurface, UnityEngine.Rendering.CullMode)] _Cull("Cull Mode", Float) = 2

        [Main(EnvironmentPbr, _, off, off)] _GUI_EnvironmentPbr("PBR", Float) = 0
        [Sub(EnvironmentPbr)] [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        [Sub(EnvironmentPbr)] _BumpScale("Normal Strength", Range(0, 2)) = 1
        [SubToggle(EnvironmentPbr, _)] _FlipNormal("Flip Backface Normals", Float) = 0
        [SubEnum(EnvironmentPbr, Separate,0,Packed,1)] _PBRInputMode("PBR Input", Float) = 0
        [Tooltip(Linear RGBA metallic dielectric F0 weight baked AO smoothness)]
        [Sub(EnvironmentPbr)] _PBRMap("PBR Map (Metallic, F0 Weight, AO, Smoothness)", 2D) = "white" {}
        [Sub(EnvironmentPbr)] _MetallicGlossMap("Metallic Map (R)", 2D) = "white" {}
        [Sub(EnvironmentPbr)] _Metallic("Metallic", Range(0, 1)) = 0
        [Sub(EnvironmentPbr)] _ReflectanceTex("Dielectric F0 Weight (R)", 2D) = "white" {}
        [Sub(EnvironmentPbr)] _Reflectance("Dielectric F0 (Linear)", Range(0, 1)) = 0.04
        [Sub(EnvironmentPbr)] _SmoothnessTex("Smoothness Map (R)", 2D) = "white" {}
        [Sub(EnvironmentPbr)] _Smoothness("Smoothness", Range(0, 1)) = 0.5

        [Main(EnvironmentAo, _, off, off)] _GUI_EnvironmentAo("AO", Float) = 0
        [Sub(EnvironmentAo)] _AOMap("Occlusion Map (RGB)", 2D) = "white" {}
        [Sub(EnvironmentAo)] _AOStrength("Occlusion Strength", Range(0, 1)) = 1
        [SubToggle(EnvironmentAo, _)] _UseRealtimeAO("Use Realtime AO", Float) = 1
        [Sub(EnvironmentAo)] _RealtimeAOStrength("Realtime AO Strength", Range(0, 1)) = 1
        [SubToggle(EnvironmentAo, _)] _RealtimeAODiffuse("Darken Accumulated Diffuse with Realtime AO", Float) = 0
        [Sub(EnvironmentAo)] _RealtimeAOContrast("Realtime AO Contrast", Float) = 1
        [Sub(EnvironmentAo)] _RealtimeAOLevel("Realtime AO Level", Range(-1, 1)) = 0
        [Sub(EnvironmentAo)] _RealtimeAOTint("Realtime AO Tint", Color) = (0, 0, 0, 1)

        [Main(EnvironmentLighting, _, off, off)] _GUI_EnvironmentLighting("Lighting", Float) = 0
        [Sub(EnvironmentLighting)] _DiffuseLightLimit("Diffuse Light Limit (0 = Off)", Float) = 0
        [Sub(EnvironmentLighting)] _AdditionalLightIntensity("Additional Light Intensity", Range(0, 4)) = 1

        [Tooltip(Material environment lighting only renderer RTGI is controlled separately)] [Main(EnvironmentEnvironment, _, off, on)] _UseEnvironmentLighting("Environment Lighting", Float) = 1
        [SubToggle(EnvironmentEnvironment, _)] _EnvironmentReflections("Environment Reflections", Float) = 1
        [SubToggle(EnvironmentEnvironment, _)] _ProbeReflections("Reflection Probes and Sky", Float) = 1
        [Sub(EnvironmentEnvironment)] _EnvironmentReflectionStrength("Reflection Strength", Range(0, 2)) = 1
        [Sub(EnvironmentEnvironment)] _EnvironmentDiffuseStrength("Indirect Diffuse Strength", Range(0, 4)) = 1
        [SubToggle(EnvironmentEnvironment, _)] _UsePlanarReflection("Use Planar Reflection", Float) = 0
        [Sub(EnvironmentEnvironment)] _PlanarReflectionStrength("Planar Reflection Strength", Range(0, 2)) = 1
        [Sub(EnvironmentEnvironment)] _PlanarReflectionMinSmoothness("Planar Reflection Min Smoothness", Range(0, 1)) = 0
        [Sub(EnvironmentEnvironment)] [HDR] _PlanarReflectionTint("Planar Reflection Tint", Color) = (1, 1, 1, 1)
        [Sub(EnvironmentEnvironment)] _PlanarReflectionEdgeFade("Planar Reflection Edge Fade", Range(0, 32)) = 0
        [Sub(EnvironmentEnvironment)] _PlanarReflectionFadeStart("Planar Reflection Fade Start", Float) = 0
        [Sub(EnvironmentEnvironment)] _PlanarReflectionFadeEnd("Planar Reflection Fade End", Float) = 0
        [SubToggle(EnvironmentEnvironment, _)] _PlanarReflectionFlipY("Flip Planar Reflection Y", Float) = 0

        [Main(EnvironmentShadow, _, off, off)] _GUI_EnvironmentShadow("Shadow Response", Float) = 0
        [SubToggle(EnvironmentShadow, _)] _UseShadow ("Shadow Response", Int) = 0
        [Sub(EnvironmentShadow)] _ShadowStrength ("Shadow Strength", Range(0, 1)) = 1
        [Sub(EnvironmentShadow)] _ShadowAOInfluence ("AO Shadow Influence", Range(0, 1)) = 1
        [Sub(EnvironmentShadow)] [NoScaleOffset] _ShadowStrengthMask ("Shadow Strength Mask (R)", 2D) = "white" {}
        [Sub(EnvironmentShadow)] [NoScaleOffset] _ShadowReceiveMask ("Shadow Receive Mask (R)", 2D) = "white" {}
        [Sub(EnvironmentShadow)] _ShadowColor ("1 Color", Color) = (0.82,0.76,0.85,1.0)
        [Sub(EnvironmentShadow)] [NoScaleOffset] _ShadowColorTex ("1 Color Map", 2D) = "black" {}
        [Sub(EnvironmentShadow)] _ShadowBorder ("1 Border", Range(0, 1)) = 0.5
        [Sub(EnvironmentShadow)] _ShadowBlur ("1 Blur", Range(0, 1)) = 0.1
        [Sub(EnvironmentShadow)] _ShadowNormalStrength ("1 Normal Influence", Range(0, 1)) = 1.0
        [Sub(EnvironmentShadow)] _ShadowReceive ("1 Shadow Reception", Range(0, 1)) = 0
        [Sub(EnvironmentShadow)] _Shadow2ndColor ("2 Color", Color) = (0.68,0.66,0.79,1)
        [Sub(EnvironmentShadow)] [NoScaleOffset] _Shadow2ndColorTex ("2 Color Map", 2D) = "black" {}
        [Sub(EnvironmentShadow)] _Shadow2ndBorder ("2 Border", Range(0, 1)) = 0.15
        [Sub(EnvironmentShadow)] _Shadow2ndBlur ("2 Blur", Range(0, 1)) = 0.1
        [Sub(EnvironmentShadow)] _Shadow2ndNormalStrength ("2 Normal Influence", Range(0, 1)) = 1.0
        [Sub(EnvironmentShadow)] _Shadow2ndReceive ("2 Shadow Reception", Range(0, 1)) = 0
        [Sub(EnvironmentShadow)] _Shadow3rdColor ("3 Color", Color) = (0,0,0,0)
        [Sub(EnvironmentShadow)] [NoScaleOffset] _Shadow3rdColorTex ("3 Color Map", 2D) = "black" {}
        [Sub(EnvironmentShadow)] _Shadow3rdBorder ("3 Border", Range(0, 1)) = 0.25
        [Sub(EnvironmentShadow)] _Shadow3rdBlur ("3 Blur", Range(0, 1)) = 0.1
        [Sub(EnvironmentShadow)] _Shadow3rdNormalStrength ("3 Normal Influence", Range(0, 1)) = 1.0
        [Sub(EnvironmentShadow)] _Shadow3rdReceive ("3 Shadow Reception", Range(0, 1)) = 0
        [Sub(EnvironmentShadow)] _ShadowBorderColor ("Border Color", Color) = (1,0.1,0,1)
        [Sub(EnvironmentShadow)] _ShadowBorderRange ("Border Range", Range(0, 1)) = 0.08
        [Sub(EnvironmentShadow)] _ShadowMainStrength ("Shadow Albedo Multiply", Range(0, 1)) = 0
        [Sub(EnvironmentShadow)] _ShadowEnvStrength ("Environment Influence on Shadow", Range(0, 1)) = 0
        [Sub(EnvironmentShadow)] _BackfaceForceShadow ("Force Backface Shadow", Range(0,1)) = 0
        [SubToggle(EnvironmentShadow, _)] _ReceiveShadows("Receive Shadows", Float) = 1
        [SubToggle(EnvironmentShadow, _)] _CastShadows("Cast Shadows", Float) = 1
        [Sub(EnvironmentShadow)] _MainLightShadowStrength("Main Light Shadow Strength", Range(0, 1)) = 1
        [Sub(EnvironmentShadow)] _AdditionalLightShadowStrength("Additional Light Shadow Strength", Range(0, 1)) = 1

        [Main(EnvironmentSpecular, _, off, off)] _GUI_EnvironmentSpecular("Specular", Float) = 0
        [SubToggle(EnvironmentSpecular, _)] _SpecularHighlights("Specular Highlights", Float) = 1

        [Main(EnvironmentBacklight, _, off, on)] _UseBacklight("Backlight", Float) = 0
        [Sub(EnvironmentBacklight)] [HDR] _BacklightColor("Backlight Color", Color) = (0.85, 0.8, 0.7, 1)
        [Sub(EnvironmentBacklight)] _BacklightColorTex("Backlight Color Map", 2D) = "white" {}
        [Sub(EnvironmentBacklight)] _BacklightMainStrength("Backlight Base Color Weight", Range(0, 1)) = 0
        [Sub(EnvironmentBacklight)] _BacklightNormalStrength("Backlight Normal Map Weight", Range(0, 1)) = 1
        [Sub(EnvironmentBacklight)] _BacklightBorder("Backlight Border", Range(0, 1)) = 0.35
        [Sub(EnvironmentBacklight)] _BacklightBlur("Backlight Blur", Range(0, 1)) = 0.05
        [Sub(EnvironmentBacklight)] _BacklightDirectivity("Backlight Directivity", Float) = 5
        [Sub(EnvironmentBacklight)] _BacklightViewStrength("Backlight View Strength", Range(0, 1)) = 1
        [SubToggle(EnvironmentBacklight, _)] _BacklightReceiveShadow("Backlight Receives Shadows", Float) = 1
        [SubToggle(EnvironmentBacklight, _)] _BacklightBackfaceMask("Hide Backlight on Backfaces", Float) = 1

        [Main(EnvironmentRim, _, off, on)] _UseRim("Rim", Float) = 0
        [Sub(EnvironmentRim)] [HDR] _RimColor("Rim Color", Color) = (0.66, 0.5, 0.48, 1)
        [Sub(EnvironmentRim)] _RimColorTex("Rim Color and Mask", 2D) = "white" {}
        [Sub(EnvironmentRim)] _RimStrength("Rim Strength", Float) = 1
        [Sub(EnvironmentRim)] _RimWidth("Rim Width", Range(0, 1)) = 0.35
        [Sub(EnvironmentRim)] _RimSoftness("Rim Softness", Range(0, 1)) = 0.65
        [Sub(EnvironmentRim)] _RimMainStrength("Rim Base Color Weight", Range(0, 1)) = 0
        [Sub(EnvironmentRim)] _RimNormalStrength("Rim Normal Map Weight", Range(0, 1)) = 1
        [Sub(EnvironmentRim)] _RimDirStrength("Rim Main Light Direction Weight", Range(0, 1)) = 0
        [Sub(EnvironmentRim)] _RimEnableLighting("Rim Main Light Color Weight", Range(0, 1)) = 1
        [Sub(EnvironmentRim)] _RimShadowMask("Rim Main Light Shadow Weight", Range(0, 1)) = 0.5
        [SubToggle(EnvironmentRim, _)] _RimBackfaceMask("Hide Rim on Backfaces", Float) = 1

        [Tooltip(Material emission in Forward Meta Ho Surface Buffer and secondary GI)] [Main(EnvironmentEmission, _, off, on)] _UseEmission("Emission", Float) = 1
        [Sub(EnvironmentEmission)] _EmissionMap("Emission Map", 2D) = "white" {}
        [Sub(EnvironmentEmission)] [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 0)

        [Main(EnvironmentOutline, _, off, on)] _OutlineEnabled("Outline", Float) = 0
        [Sub(EnvironmentOutline)] _OutlineWidth("Outline Width (Pixels)", Range(0, 16)) = 1
        [Sub(EnvironmentOutline)] [HDR] _OutlineColor("Outline Color", Color) = (0, 0, 0, 1)
        [Sub(EnvironmentOutline)] _OutlineWidthMask("Outline Width Mask (R)", 2D) = "white" {}
        [SubToggle(EnvironmentOutline, _)] _OutlineUseSmoothNormals("Use Smooth Normals (UV2)", Float) = 0

        [Main(EnvironmentHointegration, _, off, off)] _GUI_EnvironmentHointegration("Ho Integration", Float) = 0
        [SubToggle(EnvironmentHointegration, _)] _UseHoShadowCast("Receive Ho ShadowCast", Float) = 0
        [SubToggle(EnvironmentHointegration, _)] _TransparentHoCoverage("Include in Ho Geometry Buffer", Float) = 0

        [Main(EnvironmentRendering, _, off, off)] _GUI_EnvironmentRendering("Advanced Rendering", Float) = 0
        [SubToggle(EnvironmentRendering, _)] _AlphaToMask("Alpha to Coverage", Float) = 0
        [Sub(EnvironmentRendering)] _ZWrite("ZWrite", Float) = 1
        [SubEnum(EnvironmentRendering, Automatic, 0, Manual, 1)] _QueueControl("Queue Control", Float) = 0
        [Sub(EnvironmentRendering)] _QueueOffset("Queue Offset", Range(-50, 50)) = 0

        [HideInInspector] _SrcBlend("Source Blend", Float) = 1
        [HideInInspector] _DstBlend("Destination Blend", Float) = 0
        [HideInInspector] _SrcBlendAlpha("Source Alpha Blend", Float) = 1
        [HideInInspector] _DstBlendAlpha("Destination Alpha Blend", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "HoEnvironmentSurface" = "1" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            ZWrite [_ZWrite]
            Cull [_Cull]
            AlphaToMask [_AlphaToMask]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex EnvironmentForwardVertex
            #pragma fragment EnvironmentForwardFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _ALPHAPREMULTIPLY_ON
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _ENVIRONMENT_HO_SHADOWS
            #pragma shader_feature_local_fragment _ENVIRONMENT_BACKLIGHT
            #pragma shader_feature_local_fragment _ENVIRONMENT_RIM
            #pragma shader_feature_local_fragment _ENVIRONMENT_DIFFUSE_LIMIT
            #pragma shader_feature_local_fragment _ENVIRONMENT_DIFFUSE_AO
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "EnvironmentForward.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex EnvironmentOutlineVertex
            #pragma fragment EnvironmentOutlineFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "EnvironmentOutline.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include "EnvironmentInput.hlsl"
            #define Alpha EnvironmentSubpassAlpha
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull [_Cull]
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include "EnvironmentInput.hlsl"
            #define Alpha EnvironmentSubpassAlpha
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormalsOnly" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex EnvironmentDepthNormalsVertex
            #pragma fragment EnvironmentDepthNormalsFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "EnvironmentDepthNormals.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_GEOMETRY_BUFFER"
            Tags { "LightMode" = "HoGeometryBuffer" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EnvironmentDepthNormalsVertex
            #pragma fragment EnvironmentGeometryBufferFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #define HO_ENVIRONMENT_GEOMETRY_BUFFER 1
            #include "EnvironmentDepthNormals.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_OBJECT_BUFFER"
            Tags { "LightMode" = "HoObjectBuffer" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EnvironmentObjectBufferVertex
            #pragma fragment EnvironmentObjectBufferFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _HO_OBJECT_BUFFER_MSAA
            #pragma multi_compile_fragment _ _HO_OBJECT_BUFFER_SELECTION
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include "EnvironmentObjectBuffer.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "HO_SURFACE_BUFFER"
            Tags { "LightMode" = "HoSurfaceBuffer" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EnvironmentDepthNormalsVertex
            #pragma fragment EnvironmentSurfaceBufferFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _EMISSION
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include "EnvironmentSurfaceBuffer.hlsl"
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
            #pragma vertex EnvironmentOutlineVertex
            #pragma fragment EnvironmentOutlineBufferFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #define HO_ENVIRONMENT_OUTLINE_BUFFER 1
            #include "EnvironmentOutline.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex EnvironmentMetaVertex
            #pragma fragment EnvironmentMetaFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature EDITOR_VISUALIZATION
            #include "EnvironmentMeta.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            Cull [_Cull]
            ColorMask RG

            HLSLPROGRAM
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "EnvironmentInput.hlsl"
            #define Alpha EnvironmentSubpassAlpha
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ObjectMotionVectors.hlsl"
            ENDHLSL
        }
    }

    FallBack Off
    CustomEditor "HoShader.EnvironmentURP.Editor.EnvironmentShaderGUI"
}
