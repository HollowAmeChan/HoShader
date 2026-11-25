Shader "HoShader/Environment URP"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [HDR] [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Range(0, 2)) = 1
        [ToggleUI] _FlipNormal("Flip Backface Normals", Float) = 0

        [Enum(Separate,0,Packed,1)] _PBRInputMode("PBR Input", Float) = 0
        _PBRMap("PBR Map (Metallic, F0 Weight, AO, Smoothness)", 2D) = "white" {}
        _MetallicGlossMap("Metallic Map (R)", 2D) = "white" {}
        _Metallic("Metallic", Range(0, 1)) = 0
        _ReflectanceTex("Dielectric F0 Weight (R)", 2D) = "white" {}
        _Reflectance("Dielectric F0 (Linear)", Range(0, 1)) = 0.04
        _SmoothnessTex("Smoothness Map (R)", 2D) = "white" {}
        _Smoothness("Smoothness", Range(0, 1)) = 0.5
        _AOMap("Occlusion Map (RGB)", 2D) = "white" {}
        _AOStrength("Occlusion Strength", Range(0, 1)) = 1
        _EmissionMap("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 0)

        [ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1
        [ToggleUI] _CastShadows("Cast Shadows", Float) = 1
        [ToggleUI] _UseHoShadowCast("Receive Ho ShadowCast", Float) = 0
        [ToggleUI] _SpecularHighlights("Specular Highlights", Float) = 1
        [ToggleUI] _EnvironmentReflections("Environment Reflections", Float) = 1
        [ToggleUI] _ProbeReflections("Reflection Probes and Sky", Float) = 1
        _EnvironmentReflectionStrength("Reflection Strength", Range(0, 2)) = 1
        _EnvironmentDiffuseStrength("Indirect Diffuse Strength", Range(0, 4)) = 1
        _DiffuseLightLimit("Diffuse Light Limit (0 = Off)", Float) = 0
        _MainLightShadowStrength("Main Light Shadow Strength", Range(0, 1)) = 1
        _AdditionalLightIntensity("Additional Light Intensity", Range(0, 4)) = 1
        _AdditionalLightShadowStrength("Additional Light Shadow Strength", Range(0, 1)) = 1
        [ToggleUI] _UseRealtimeAO("Use Realtime AO", Float) = 1
        _RealtimeAOStrength("Realtime AO Strength", Range(0, 1)) = 1
        [ToggleUI] _RealtimeAODiffuse("Darken Accumulated Diffuse with Realtime AO", Float) = 0
        _RealtimeAOContrast("Realtime AO Contrast", Float) = 1
        _RealtimeAOLevel("Realtime AO Level", Range(-1, 1)) = 0
        _RealtimeAOTint("Realtime AO Tint", Color) = (0, 0, 0, 1)
        [ToggleUI] _UsePlanarReflection("Use Planar Reflection", Float) = 0
        _PlanarReflectionStrength("Planar Reflection Strength", Range(0, 2)) = 1
        _PlanarReflectionMinSmoothness("Planar Reflection Min Smoothness", Range(0, 1)) = 0
        [HDR] _PlanarReflectionTint("Planar Reflection Tint", Color) = (1, 1, 1, 1)
        _PlanarReflectionEdgeFade("Planar Reflection Edge Fade", Range(0, 32)) = 0
        _PlanarReflectionFadeStart("Planar Reflection Fade Start", Float) = 0
        _PlanarReflectionFadeEnd("Planar Reflection Fade End", Float) = 0
        [ToggleUI] _PlanarReflectionFlipY("Flip Planar Reflection Y", Float) = 0

        [ToggleUI] _UseBacklight("Backlight", Float) = 0
        [HDR] _BacklightColor("Backlight Color", Color) = (0.85, 0.8, 0.7, 1)
        _BacklightColorTex("Backlight Color Map", 2D) = "white" {}
        _BacklightMainStrength("Backlight Base Color Weight", Range(0, 1)) = 0
        _BacklightNormalStrength("Backlight Normal Map Weight", Range(0, 1)) = 1
        _BacklightBorder("Backlight Border", Range(0, 1)) = 0.35
        _BacklightBlur("Backlight Blur", Range(0, 1)) = 0.05
        _BacklightDirectivity("Backlight Directivity", Float) = 5
        _BacklightViewStrength("Backlight View Strength", Range(0, 1)) = 1
        [ToggleUI] _BacklightReceiveShadow("Backlight Receives Shadows", Float) = 1
        [ToggleUI] _BacklightBackfaceMask("Hide Backlight on Backfaces", Float) = 1

        [ToggleUI] _UseRim("Rim", Float) = 0
        [HDR] _RimColor("Rim Color", Color) = (0.66, 0.5, 0.48, 1)
        _RimColorTex("Rim Color and Mask", 2D) = "white" {}
        _RimStrength("Rim Strength", Float) = 1
        _RimWidth("Rim Width", Range(0, 1)) = 0.35
        _RimSoftness("Rim Softness", Range(0, 1)) = 0.65
        _RimMainStrength("Rim Base Color Weight", Range(0, 1)) = 0
        _RimNormalStrength("Rim Normal Map Weight", Range(0, 1)) = 1
        _RimDirStrength("Rim Main Light Direction Weight", Range(0, 1)) = 0
        _RimEnableLighting("Rim Main Light Color Weight", Range(0, 1)) = 1
        _RimShadowMask("Rim Main Light Shadow Weight", Range(0, 1)) = 0.5
        [ToggleUI] _RimBackfaceMask("Hide Rim on Backfaces", Float) = 1

        [ToggleUI] _OutlineEnabled("Outline", Float) = 0
        _OutlineWidth("Outline Width (Pixels)", Range(0, 16)) = 1
        [HDR] _OutlineColor("Outline Color", Color) = (0, 0, 0, 1)
        _OutlineWidthMask("Outline Width Mask (R)", 2D) = "white" {}
        [ToggleUI] _OutlineUseSmoothNormals("Use Smooth Normals (UV2)", Float) = 0

        [HideInInspector] _Surface("Surface", Float) = 0
        [HideInInspector] _Blend("Transparent Blend", Float) = 0
        [ToggleUI] _AlphaClip("Alpha Clipping", Float) = 0
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        _SubpassCutoff("Transparent Depth and Shadow Cutoff (-1 Inherits)", Range(-1, 1)) = -1
        [ToggleUI] _TransparentHoCoverage("Include in Ho Geometry Buffer", Float) = 0
        [ToggleUI] _AlphaToMask("Alpha to Coverage", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull Mode", Float) = 2
        [HideInInspector] _ZWrite("ZWrite", Float) = 1
        [HideInInspector] _SrcBlend("Source Blend", Float) = 1
        [HideInInspector] _DstBlend("Destination Blend", Float) = 0
        [HideInInspector] _SrcBlendAlpha("Source Alpha Blend", Float) = 1
        [HideInInspector] _DstBlendAlpha("Destination Alpha Blend", Float) = 0
        [HideInInspector] _QueueControl("Queue Control", Float) = 0
        _QueueOffset("Queue Offset", Range(-50, 50)) = 0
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
