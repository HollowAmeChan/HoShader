Shader "HoShader/Endfield/URP/Character"
{
    Properties
    {
        [ToggleUI] _NativeIllumination("Native CP Illumination (Requires Publisher)", Float) = 0
        _NativeAlphaPremultiply("Native Alpha Premultiply", Range(0,1)) = 0
        [HideInInspector] _BackFaceNormalFlip("Native Back Face Normal Flip", Float) = 0
        [Enum(Body,0,Cloth,1,Face,2,Hair,3,Eye,4,Overlay,5)] _MaterialType("Material Type", Float) = 1
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        [NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Range(0,2)) = 1
        [Enum(UnityNormal,0,RawRG,1)] _NormalEncoding("Normal Encoding", Float) = 1
        [NoScaleOffset] _PackedMap("Packed R Metal G Reflectivity B AO A Smoothness", 2D) = "white" {}
        [ToggleUI] _UsePackedMap("Use Packed Map", Float) = 0
        _Metallic("Metallic Scale", Range(0,1)) = 0
        _Reflectivity("Unpacked Specular Reflectivity", Range(0,1)) = 0.5
        _Roughness("Roughness Scale", Range(0,2)) = 0.6
        _OcclusionStrength("Occlusion", Range(0,1)) = 1
        [NoScaleOffset] _DiffRampMap("Diffuse Ramp", 2D) = "white" {}
        [ToggleUI] _UseDiffRamp("Use Diffuse Ramp", Float) = 0
        _RampRow("Ramp Row", Range(0,1)) = 0.5
        [NoScaleOffset] _SpecRampMap("Specular Ramp", 2D) = "white" {}
        [ToggleUI] _UseSpecRamp("Use Specular Ramp", Float) = 0
        _SpecRampStrength("Specular Ramp Tint", Range(0,1)) = 1
        [NoScaleOffset] _SkinShadowLUT("Skin Color LUT (32 slices)", 2D) = "gray" {}
        [ToggleUI] _SkinNative("Native Skin Material Math", Float) = 0
        _SDFRimColor("Skin Rim Albedo Color", Color) = (1,1,1,1)
        _SkinRimOffScale("Skin Rim Albedo Scale", Range(0,2)) = 0.7
        _FaceRimOffScale("Face Rim Albedo Scale", Range(0,2)) = 1
        [Toggle(_EMOTION_MAP)] _UseEmotionMap("Use Emotion Atlas Keyword", Float) = 0
        [NoScaleOffset] _EmotionMap("Emotion Atlas 2x2", 2D) = "black" {}
        _EmotionIndex("Emotion Atlas Index", Float) = 0
        _EmotionBlend("Emotion Atlas Blend", Range(0,1)) = 0
        [Toggle(_HIGHLIGHT_MAP)] _UseNativeHighlight("Use Native Highlight Keyword", Float) = 0
        _HighlightMapVector("Native Highlight UV Offset", Vector) = (0.03,0,0,0)
        [HideInInspector] _SkinNativeReferenceFrameEnabled("Skin Reference Frame Enabled", Float) = 0
        [HideInInspector] _SkinNativeReferenceFrameX("Skin Reference X WS", Vector) = (1,0,0,0)
        [HideInInspector] _SkinNativeReferenceFrameY("Skin Reference Y WS", Vector) = (0,1,0,0)
        [HideInInspector] _SkinNativeReferenceFrameZ("Skin Reference Z WS", Vector) = (0,0,1,0)
        [HideInInspector] _SkinNativeReferenceFrameOrigin("Skin Reference Origin WS", Vector) = (0,0,0,1)
        _SkinLutStrength("Skin Shadow LUT Weight", Range(0,1)) = 0
        [Enum(RGB,0,BRG,1)] _SkinLutLayout("Skin LUT Channel Layout", Float) = 1
        [ToggleUI] _SkinLutFlipY("Skin LUT Flip Y", Float) = 1
        _ShadowColor("Shadow Color", Color) = (0.66,0.60,0.66,1)
        _ShadowColorBrightness("Shadow Color Brightness", Range(0,1.5)) = 1
        _ShadowColorSaturation("Shadow Color Saturation", Range(0,2)) = 1
        _ShadowDiffuseScale("Shadow Diffuse Scale", Range(0,1.5)) = 0.7
        _DiffuseWrap("Camera Facing Diffuse Wrap", Range(0,1)) = 1
        _ShadowThreshold("Shadow Threshold", Range(0,1)) = 0.5
        _ShadowSoftness("Shadow Softness", Range(0.001,0.5)) = 0.12
        _ReceiveShadows("Receive Shadows", Range(0,1)) = 1
        _IndirectIntensity("Indirect Intensity", Range(0,3)) = 1
        _DirectIntensity("Direct Intensity", Range(0,3)) = 1
        [NoScaleOffset] _SDFLightmap("Face SDF", 2D) = "white" {}
        [NoScaleOffset] _SDFMask("Face SDF Mask", 2D) = "white" {}
        [NoScaleOffset] _FaceColorMask("Face Color Mask (CMM)", 2D) = "white" {}
        [NoScaleOffset] _FaceHighlightMap("Face Highlight Range", 2D) = "white" {}
        [NoScaleOffset] _FaceLipMap("Face Lip Highlight", 2D) = "black" {}
        _FaceHighlightRange("Face Highlight Range", Range(0.001,0.5)) = 0.0541
        _FaceHighlightStrength("Face Highlight Strength", Range(0,3)) = 0
        _FaceLipStrength("Face Lip Highlight Strength", Range(0,10)) = 0
        _FaceLipViewOffset("Face Lip View Offset", Range(0,0.25)) = 0.05
        _FaceLipLightFade("Face Lip Light Fade", Range(0,1)) = 0.2
        _FaceRimStrength("Face CMM Rim Strength", Range(0,3)) = 0
        _FaceRimWidth("Face CMM Rim Width", Range(0.05,2)) = 0.5
        _FaceShadowSoftness("Face SDF Softness", Range(0.001,0.3)) = 0.03
        _FaceShadowOffset("Face SDF Offset", Range(-0.5,0.5)) = 0
        _FaceGeometryBlend("Face CMM Green Geometry Blend", Range(0,1)) = 0
        [Enum(FrontBack,0,Average,1,GooAngle,2,NativeWrapped,3)] _FaceSDFChannelMode("Face SDF Channel Mode", Float) = 0
        _FaceSDFGooCenter("Face SDF Goo Center", Range(-0.5,0.5)) = 0.1
        _FaceSDFGooSharpness("Face SDF Goo Sharpness", Range(0.05,2)) = 0.5
        [Enum(Forward,0,Reverse,1)] _FaceSDFForwardSign("Face SDF Forward Sign", Float) = 0
        _SpecColor("Specular Color", Color) = (1,1,1,1)
        _SpecularStrength("Specular Strength", Range(0,5)) = 1
        _ClearCoatMask("Clear Coat Mask", Range(0,1)) = 0
        _ClearCoatSmoothness("Clear Coat Smoothness", Range(0,1)) = 0.8
        [NoScaleOffset] _ClearCoatMap("Clear Coat Mask Map", 2D) = "white" {}
        _ClothBroadStrength("Cloth Broad Lobe", Range(0,3)) = 0.35
        _ClothBroadRoughness("Cloth Broad Roughness", Range(0.05,1)) = 0.5
        _ClothAnisoStrength("Cloth Anisotropic Lobe", Range(0,3)) = 0.25
        _ClothAnisoRoughness("Cloth Anisotropic Roughness", Range(0.05,1)) = 0.45
        _ClothAnisoDirection("Cloth Anisotropic Direction", Range(-1,1)) = 0
        _ClothRsStrength("Cloth RS Strength", Range(0,2)) = 0.35
        [ToggleUI] _HairNative("Native Hair Material Math", Float) = 0
        [HideInInspector] _HairNativeReferenceFrameEnabled("Hair Reference Frame Enabled", Float) = 0
        [HideInInspector] _HairNativeReferenceFrameX("Hair Reference X WS", Vector) = (1,0,0,0)
        [HideInInspector] _HairNativeReferenceFrameY("Hair Reference Y WS", Vector) = (0,1,0,0)
        [HideInInspector] _HairNativeReferenceFrameZ("Hair Reference Z WS", Vector) = (0,0,1,0)
        _SpecBumpScale("Hair Specular Normal Scale", Range(0,2)) = 1
        [ToggleUI] _UseBumpMap("Hair Use Diffuse Normal", Float) = 1
        [ToggleUI] _UseSpecBumpMap("Hair Use Specular Normal", Float) = 1
        _AnisotropyDirX("Hair Native Anisotropy Axis X", Float) = 0
        _AnisotropyValue("Hair Native Primary Shift", Range(0,1)) = 0.45
        _AnisotropyValue2("Hair Native Secondary Shift", Range(0,1)) = 0.43
        _AnisotropyRange2("Hair Native Secondary Range", Range(0,1)) = 0.6
        _AnisotropyEdgeFade("Hair Native Edge Fade", Range(0,10)) = 3
        _AnisotropyIntensity("Hair Native Primary Intensity", Float) = 1
        [HDR] _AnisotropyColor2("Hair Native Secondary Color", Color) = (0.25,0.215,0.175,1)
        [Toggle(_STROKE_ON)] _StrokeOn("Hair Native Stroke", Float) = 0
        _StrokeScale("Hair Native Stroke Shift Scale", Float) = 0.03
        [Toggle(_SPECULAR_LINE)] _SpecularLine("Hair Native Specular Line", Float) = 0
        [ToggleUI] _UseLineMap("Hair Native Use Line Map", Float) = 1
        _LineAmount("Hair Native Line Amount", Float) = 300
        _LineValue("Hair Native Line Shift", Range(0,1)) = 0.475
        _LineRange("Hair Native Line Range", Range(0,1)) = 0.85
        _LineIntensity("Hair Native Line Intensity", Float) = 0.55
        _LineSaturation("Hair Native Line Saturation", Float) = 2.61
        _Anisotropy("Hair Anisotropy", Range(0,1)) = 0.8
        _AnisoShift("Hair Shift", Range(-1,1)) = 0.05
        _HairSecondShift("Hair Secondary Shift", Range(-1,1)) = -0.1
        _HairSecondRoughness("Hair Secondary Roughness", Range(0.05,1)) = 0.65
        _HairSecondStrength("Hair Secondary Strength", Range(0,3)) = 0.2
        _HairSecondColor("Hair Secondary Color", Color) = (0.55,0.60,0.70,1)
        [NoScaleOffset] _HairHighlightMap("Hair Highlight/Strand Mask", 2D) = "white" {}
        _HairHighlightStrength("Hair Highlight Strength", Range(0,3)) = 0.5
        _HairStrokeMap("Hair Stroke (Native R Shift)", 2D) = "gray" {}
        _HairStrokeScale("Hair Stroke Scale", Range(0,2)) = 1
        _HairAnisoDirection("Hair Anisotropy Direction", Range(-1,1)) = 0
        _HairAnisoIntensity("Hair Anisotropy Intensity", Range(0,3)) = 1
        [NoScaleOffset] _HairSpecularLUT("Hair Specular LUT", 2D) = "white" {}
        _HairSpecularLUTStrength("Hair Specular LUT Strength", Range(0,1)) = 0
        [NoScaleOffset] _HairRSMap("Hair RS (Kajiya LUT)", 2D) = "white" {}
        _HairRSStrength("Hair RS Strength", Range(0,2)) = 0
        _HairRSGain("Hair RS LUT Gain", Range(0,12)) = 7
        _HairKajiyaFlatten("Hair Cylinder Flatten", Range(0,1)) = 0.65
        _HairKajiyaPower("Hair Kajiya Sharpness", Range(0.1,8)) = 2
        _HairKajiyaViewPower("Hair Kajiya View Power", Range(0.1,8)) = 2
        [HDR] _HairBackColor("Hair Backlight Color", Color) = (0.2,0.24,0.32,1)
        _HairBackStrength("Hair Backlight Strength", Range(0,3)) = 0.2
        _HairSphereNormalStrength("Hair Sphere Normal", Range(0,1)) = 0
        _HairLineMap("Hair Specular Line", 2D) = "black" {}
        _HairLineAmount("Hair Line Amount", Range(1,500)) = 100
        _HairLineValue("Hair Line Value", Range(0,1)) = 0
        _HairLineRange("Hair Line Range", Range(-1,1)) = 0
        _HairLineIntensity("Hair Line Intensity", Range(0,3)) = 0
        _EyeParallax("Eye Parallax", Range(0,0.1)) = 0.015
        [ToggleUI] _EyeNative("Native Iris Geometry", Float) = 0
        [ToggleUI] _OverlayNative("Native Overlay (Requires Renderer Feature)", Float) = 0
        _UseGrayAsAlpha("Overlay Gray As Alpha", Float) = 0
        [ToggleUI] _OverlayDisableDrawUnderHair("Overlay Eye Variant (No Hair Metadata Test)", Float) = 0
        [ToggleUI] _EnablePreDepthPass("Overlay PreDepth Pass", Float) = 0
        [ToggleUI] _EnableSceneDepthClip("Overlay Scene Depth Clip", Float) = 0
        _SceneDepthClipThreshold("Overlay Scene Depth Clip Threshold", Float) = 0.12
        [ToggleUI] _EnableVFXColorAdjustment("Overlay VFX Color Adjustment", Float) = 0
        [HDR] _ColorAdjustmentColorBlend("Overlay Color Adjustment Blend", Color) = (1,1,1,0)
        _ShadowAngleRange("Overlay View-X Light Offset", Float) = 0
        [Enum(Character,4,Iris,20)] _OverlayStencilRef("Overlay Stencil Reference", Float) = 4
        [HDR] _EyeMatcapColor("Eye Matcap RGBA Blend", Color) = (0,0,0,1)
        [NoScaleOffset] _EyeMatcap("Eye Matcap", 2D) = "black" {}
        _EyeMatcapStrength("Eye Matcap Strength", Range(0,3)) = 0
        _EyeMatcapNormalScale("Eye Matcap Normal Scale", Range(0,1.5)) = 1
        [HDR] _EyeHighlightColor("Eye Highlight Color", Color) = (2,2,2,1)
        _EyeHighlightStrength("Eye Highlight Strength", Range(0,3)) = 0
        [HDR] _EyeScatteringColor("Eye Scattering Color", Color) = (1,1,1,1)
        _EyeScatteringStrength("Eye Scattering Strength", Range(0,3)) = 0
        [NoScaleOffset] _EmissionMap("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission Color", Color) = (0,0,0,1)
        _EmissionStrength("Emission Strength", Range(0,10)) = 1
        [HDR] _RimColor("Rim Color", Color) = (0.65,0.8,1,1)
        _RimPower("Rim Power", Range(1,12)) = 5
        _RimStrength("Geometric Rim Strength", Range(0,2)) = 0.08
        [NoScaleOffset] _MatcapMap("Material MatCap", 2D) = "black" {}
        [HDR] _MatcapColor("Material MatCap Color", Color) = (1,1,1,1)
        _MatcapStrength("Material MatCap Strength", Range(0,3)) = 0
        _Iridescence("Iridescence", Range(0,1)) = 0
        _IridescencePower("Iridescence Power", Range(0.1,8)) = 2
        [NoScaleOffset] _OutlineMask("Outline Mask", 2D) = "white" {}
        [HDR] _OutlineColor("Outline Color Multiplier", Color) = (1,1,1,1)
        _OutlineStrength("Outline Strength", Range(0,1)) = 0
        _OutlineWidth("Outline Width", Range(0,2)) = 0.5
        _OutlineOffsetZ("Outline Clip Z Offset", Range(-1,1)) = 0
        [ToggleUI] _OutlineAverageNormal("Use Smoothed Outline Normal", Float) = 1
        [ToggleUI] _OutlineMaskEnable("Use Outline Mask", Float) = 0
        _OutlineColorBrightness("Outline Color Brightness", Range(0,1)) = 0.5
        _OutlineColorSaturation("Outline Color Saturation", Range(0,2)) = 1.5
        _SkinSSSColor("Skin SSS Color", Color) = (1,0.82,0.78,1)
        _SkinSSSStrength("Skin SSS Strength", Range(0,2)) = 0
        _SkinSSSRange("Skin SSS Range", Range(0,2)) = 0.5
        _ExternalSelfShadow("External Self Shadow Weight", Range(0,1)) = 0
        _ExternalScreenRim("External Screen Rim Weight", Range(0,3)) = 0
        _ExternalHairShadow("External Hair Shadow Weight", Range(0,1)) = 0
        _ExternalGI("External GI Weight", Range(0,1)) = 0
        [ToggleUI] _AlphaClip("Alpha Clip", Float) = 0
        _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [Enum(Opaque,0,Transparent,1)] _Surface("Surface", Float) = 0
        [Enum(SurfacePreset,0,Explicit,1)] _RenderStateMode("Render State Mode", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("RGB Source Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("RGB Destination Blend", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _AlphaSrcBlend("Alpha Source Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _AlphaDstBlend("Alpha Destination Blend", Float) = 0
        [ToggleUI] _ZWrite("Depth Write", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth Test", Float) = 4
        // Keep the debug selector as an integer range: Unity 6's built-in Enum
        // drawer rejects this many labeled values before the custom GUI runs.
        [IntRange] _DebugMode("Debug", Range(0,19)) = 0
        [HideInInspector] _HeadForward("Head Forward WS", Vector) = (0,0,1,0)
        [HideInInspector] _HeadRight("Head Right WS", Vector) = (1,0,0,0)
        [HideInInspector] _HeadUp("Head Up WS", Vector) = (0,1,0,0)
        [HideInInspector] _HairSphereCenter("Hair Sphere Center WS", Vector) = (0,0,0,0)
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
            Blend [_SrcBlend] [_DstBlend], [_AlphaSrcBlend] [_AlphaDstBlend]
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            HLSLPROGRAM
            #pragma vertex EndfieldVertex
            #pragma fragment EndfieldFragment
            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _STROKE_ON
            #pragma shader_feature_local_fragment _SPECULAR_LINE
            #pragma shader_feature_local_fragment _EMOTION_MAP
            #pragma shader_feature_local_fragment _HIGHLIGHT_MAP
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
            Name "CharacterOutline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            ZTest Less
            HLSLPROGRAM
            #pragma vertex EndfieldOutlineVertex
            #pragma fragment EndfieldOutlineFragment
            #include "EndfieldOutline.hlsl"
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
            Name "EndfieldCharacterAtlasCaster"
            Tags { "LightMode"="EndfieldCharacterAtlasCaster" }
            Cull Off ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex EndfieldCharacterAtlasVertex
            #pragma fragment EndfieldDepthFragment
            #include "EndfieldCharacterAtlasCaster.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldCharacterReceiver"
            Tags { "LightMode"="EndfieldCharacterReceiver" }
            ZWrite On ZTest LEqual Blend Off
            Stencil { Ref 4 ReadMask 255 WriteMask 255 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex EndfieldVertex
            #pragma fragment EndfieldCharacterReceiverFragment
            #include "EndfieldCharacterReceiver.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldCharacterReceiverIris"
            Tags { "LightMode"="EndfieldCharacterReceiverIris" }
            ZWrite On ZTest LEqual Blend Off
            Stencil { Ref 20 ReadMask 255 WriteMask 255 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex EndfieldVertex
            #pragma fragment EndfieldCharacterReceiverFragment
            #include "EndfieldCharacterReceiver.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldCharacterHairTShadowResolve"
            Tags { "LightMode"="EndfieldCharacterHairTShadowResolve" }
            Cull [_Cull] ZWrite Off ZTest LEqual Blend Off ColorMask RG
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EndfieldVertex
            #pragma fragment EndfieldCharacterHairTShadowFragment
            #include "EndfieldCharacterHairTShadow.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldOverlayReceiverDepth"
            Tags { "LightMode"="EndfieldOverlayReceiverDepth" }
            ZWrite On ZTest LEqual Blend Off ColorMask 0
            Stencil { Ref 4 ReadMask 255 WriteMask 255 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex EndfieldVertex
            #pragma fragment EndfieldDepthFragment
            #include "EndfieldGeometry.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldOverlayReceiverIrisDepth"
            Tags { "LightMode"="EndfieldOverlayReceiverIrisDepth" }
            ZWrite On ZTest LEqual Blend Off ColorMask 0
            Stencil { Ref 20 ReadMask 255 WriteMask 255 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex EndfieldVertex
            #pragma fragment EndfieldDepthFragment
            #include "EndfieldGeometry.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldOverlayPreDepth"
            Tags { "LightMode"="EndfieldOverlayPreDepth" }
            Cull Back ZWrite On ZTest LEqual Blend Zero One, Zero One ColorMask 0
            Stencil { Ref [_OverlayStencilRef] ReadMask 20 WriteMask 0 Comp Equal Pass Keep Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma vertex EndfieldOverlayVertex
            #pragma fragment EndfieldOverlayPreDepthFragment
            #include "EndfieldOverlay.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldOverlay"
            Tags { "LightMode"="EndfieldOverlay" }
            Cull Back ZWrite Off ZTest LEqual Blend Zero SrcColor, One One
            Stencil { Ref [_OverlayStencilRef] ReadMask 20 WriteMask 0 Comp Equal Pass Keep Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma vertex EndfieldOverlayVertex
            #pragma fragment EndfieldOverlayFragment
            #include "EndfieldOverlay.hlsl"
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
        // Explicit late post-process coverage only. These custom LightModes
        // never participate in the normal opaque/transparent color sequence.
        Pass
        {
            Name "EndfieldTransparentPostDepth"
            Tags { "LightMode"="EndfieldTransparentPostDepth" }
            ZWrite On ZTest LEqual Blend Off ColorMask 0
            HLSLPROGRAM
            #pragma vertex EndfieldVertex
            #pragma fragment EndfieldTransparentPostDepthFragment
            #include "EndfieldTransparentDepth.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldTransparentPostDepthMin"
            Tags { "LightMode"="EndfieldTransparentPostDepthMin" }
            ZWrite Off ZTest Always Blend One One BlendOp Min ColorMask R
            HLSLPROGRAM
            #pragma vertex EndfieldVertex
            #pragma fragment EndfieldTransparentPostDepthColorFragment
            #include "EndfieldTransparentDepth.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldTransparentPostDepthMax"
            Tags { "LightMode"="EndfieldTransparentPostDepthMax" }
            ZWrite Off ZTest Always Blend One One BlendOp Max ColorMask R
            HLSLPROGRAM
            #pragma vertex EndfieldVertex
            #pragma fragment EndfieldTransparentPostDepthColorFragment
            #include "EndfieldTransparentDepth.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
    CustomEditor "HoShader.ZMDURP.Editor.EndfieldShaderGUI"
}
