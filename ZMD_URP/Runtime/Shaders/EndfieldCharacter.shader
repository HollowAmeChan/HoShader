Shader "HoShader/Endfield/URP/Character"
{
    Properties
    {
        [Enum(Body,0,Cloth,1,Face,2,Hair,3,Eye,4,Overlay,5)] _MaterialType("Material Type", Float) = 1
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        [NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Range(0,2)) = 1
        [Enum(UnityNormal,0,RawRG,1)] _NormalEncoding("Normal Encoding", Float) = 1
        [NoScaleOffset] _PackedMap("Packed R Metal G Reflectivity B AO A Smoothness", 2D) = "white" {}
        [ToggleUI] _UsePackedMap("Use Packed Map", Float) = 0
        _Metallic("Metallic Scale", Range(0,1)) = 0
        _Roughness("Roughness Scale", Range(0.05,2)) = 0.6
        _OcclusionStrength("Occlusion", Range(0,1)) = 1
        [NoScaleOffset] _DiffRampMap("Diffuse Ramp", 2D) = "white" {}
        [ToggleUI] _UseDiffRamp("Use Diffuse Ramp", Float) = 0
        _RampRow("Ramp Row", Range(0,1)) = 0.5
        [NoScaleOffset] _SpecRampMap("Specular Ramp", 2D) = "white" {}
        [ToggleUI] _UseSpecRamp("Use Specular Ramp", Float) = 0
        _SpecRampStrength("Specular Ramp Tint", Range(0,1)) = 1
        [NoScaleOffset] _SkinShadowLUT("Skin Color LUT (32 slices)", 2D) = "gray" {}
        _SkinLutStrength("Skin Shadow LUT Weight", Range(0,1)) = 0
        [Enum(RGB,0,BRG,1)] _SkinLutLayout("Skin LUT Channel Layout", Float) = 1
        [ToggleUI] _SkinLutFlipY("Skin LUT Flip Y", Float) = 1
        _ShadowColor("Shadow Color", Color) = (0.66,0.60,0.66,1)
        _ShadowThreshold("Shadow Threshold", Range(0,1)) = 0.5
        _ShadowSoftness("Shadow Softness", Range(0.001,0.5)) = 0.12
        _ReceiveShadows("Receive Shadows", Range(0,1)) = 1
        _IndirectIntensity("Indirect Intensity", Range(0,3)) = 1
        _DirectIntensity("Direct Intensity", Range(0,3)) = 1
        [NoScaleOffset] _SDFLightmap("Face SDF", 2D) = "white" {}
        [NoScaleOffset] _SDFMask("Face SDF Mask", 2D) = "white" {}
        _FaceShadowSoftness("Face SDF Softness", Range(0.001,0.3)) = 0.03
        _FaceShadowOffset("Face SDF Offset", Range(-0.5,0.5)) = 0
        _FaceGeometryBlend("Face CMM Green Geometry Blend", Range(0,1)) = 0
        _SpecColor("Specular Color", Color) = (1,1,1,1)
        _SpecularStrength("Specular Strength", Range(0,5)) = 1
        _Anisotropy("Hair Anisotropy", Range(0,1)) = 0.8
        _AnisoShift("Hair Shift", Range(-1,1)) = 0.05
        _HairSecondShift("Hair Secondary Shift", Range(-1,1)) = -0.1
        _HairSecondRoughness("Hair Secondary Roughness", Range(0.05,1)) = 0.65
        _HairSecondStrength("Hair Secondary Strength", Range(0,3)) = 0.2
        _HairSecondColor("Hair Secondary Color", Color) = (0.55,0.60,0.70,1)
        [NoScaleOffset] _HairHighlightMap("Hair Highlight/Strand Mask", 2D) = "white" {}
        _HairHighlightStrength("Hair Highlight Strength", Range(0,3)) = 0.5
        _EyeParallax("Eye Parallax", Range(0,0.1)) = 0.015
        [NoScaleOffset] _EyeMatcap("Eye Matcap", 2D) = "black" {}
        _EyeMatcapStrength("Eye Matcap Strength", Range(0,3)) = 0
        [NoScaleOffset] _EmissionMap("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission Color", Color) = (0,0,0,1)
        _EmissionStrength("Emission Strength", Range(0,10)) = 1
        [HDR] _RimColor("Rim Color", Color) = (0.65,0.8,1,1)
        _RimPower("Rim Power", Range(1,12)) = 5
        _RimStrength("Geometric Rim Strength", Range(0,2)) = 0.08
        _ExternalSelfShadow("External Self Shadow Weight", Range(0,1)) = 0
        _ExternalScreenRim("External Screen Rim Weight", Range(0,3)) = 0
        _ExternalHairShadow("External Hair Shadow Weight", Range(0,1)) = 0
        _ExternalGI("External GI Weight", Range(0,1)) = 0
        [ToggleUI] _AlphaClip("Alpha Clip", Float) = 0
        _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [Enum(Opaque,0,Transparent,1)] _Surface("Surface", Float) = 0
        [HideInInspector] _SrcBlend("Src Blend", Float) = 1
        [HideInInspector] _DstBlend("Dst Blend", Float) = 0
        [HideInInspector] _ZWrite("Z Write", Float) = 1
        [Enum(Final,0,Base,1,Normal,2,Packed,3,Diffuse,4,Specular,5,FaceSDF,6,AO,7,External,8)] _DebugMode("Debug", Float) = 0
        [HideInInspector] _HeadForward("Head Forward WS", Vector) = (0,0,1,0)
        [HideInInspector] _HeadRight("Head Right WS", Vector) = (1,0,0,0)
        [HideInInspector] _HeadUp("Head Up WS", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #pragma target 3.5
        #pragma multi_compile_instancing
        #include "EndfieldInput.hlsl"
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma vertex EndfieldVertex
            #pragma fragment EndfieldFragment
            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            #include "EndfieldLighting.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex EndfieldShadowVertex
            #pragma fragment EndfieldDepthFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "EndfieldGeometry.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex EndfieldVertex
            #pragma fragment EndfieldDepthFragment
            #include "EndfieldGeometry.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex EndfieldVertex
            #pragma fragment EndfieldNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "EndfieldGeometry.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
    CustomEditor "HoShader.ZMDURP.Editor.EndfieldShaderGUI"
}
