Shader "Ho/Endfield/URP/Character"
{
    Properties
    {
        [ToggleUI] _NativeIllumination("Native CP Illumination (Requires Publisher)", Float) = 0
        [HideInInspector] _NativeHairRimSource("Audited Hair Forward Source Depth", Float) = 0
        [HideInInspector] _NativeRimTintSource("Audited Forward Rim Tint Operands", Float) = 0
        _NativeAlphaPremultiply("Native Alpha Premultiply", Range(0,1)) = 0
        [HideInInspector] _BackFaceNormalFlip("Native Back Face Normal Flip", Float) = 0
        [Enum(Body,0,Cloth,1,Face,2,Hair,3,Eye,4,Overlay,5)] _MaterialType("Material Type", Float) = 1
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        [NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1
        [Enum(UnityNormal,0,SourcePacked,1)] _NormalEncoding("Normal Encoding", Float) = 1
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
        _SpecRampIridescentMode("Specular Ramp Iridescent Mode", Float) = 0
        [NoScaleOffset] _SkinShadowLUT("Skin Color LUT (32 slices)", 2D) = "gray" {}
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
        _ShadowColorBrightness("Shadow Albedo Brightness", Range(0,1.5)) = 1
        _ShadowColorSaturation("Shadow Albedo Saturation", Range(0,2)) = 1
        _ReceiveShadows("Receive Shadows", Range(0,1)) = 1
        _IndirectIntensity("Indirect Intensity", Range(0,3)) = 1
        _DirectIntensity("Direct Intensity", Range(0,3)) = 1
        [NoScaleOffset] _SDFLightmap("Face SDF", 2D) = "white" {}
        [NoScaleOffset] _SDFMask("Face SDF Mask", 2D) = "white" {}
        [NoScaleOffset] _FaceLipMap("Face Highlight RGB", 2D) = "black" {}
        _FaceLipStrength("Face Highlight Strength", Range(0,10)) = 0
        _SpecularStrength("Specular Strength", Range(0,5)) = 1
        _ClothRsStrength("Cloth RS Strength", Range(0,2)) = 0.35
        [Toggle(_CLEARCOAT)] _ClearCoat("Clear Coat", Float) = 0
        [NoScaleOffset] _ClearCoatMask("Clear Coat Coverage (R)", 2D) = "white" {}
        _ClearCoatSmoothness("Clear Coat Smoothness", Range(0,1)) = 0.95
        _ClearCoatMetallic("Clear Coat Metallic", Range(0,1)) = 0
        [Enum(Geometric,0,Mapped,1)] _ClearCoatNormalMode("Clear Coat Normal", Float) = 0
        _ClearCoatColor("Clear Coat Color", Color) = (1,1,1,1)
        [Toggle(_SILK_STOCKINGS)] _SilkStockings("Silk Stockings", Float) = 0
        _SilkStockingsDryColor("Silk Dry Tint", Color) = (1,1,1,1)
        _SilkStockingsWetColor("Silk Wet Tint", Color) = (1,1,1,1)
        _SilkStockingsColor("Silk Color / Opacity", Color) = (0,0,0,1)
        _SilkStockingsMinAffect("Silk Minimum Color Affect", Range(0,0.49)) = 0.05
        _SilkStockingsMaxAffect("Silk Maximum Color Affect", Range(0.5,0.9)) = 0.9
        _SilkStockingsAnisoDirection("Silk Anisotropy Direction", Range(-1,1)) = 0
        _SilkStockingsSpecularInt("Silk Specular Intensity", Float) = 5
        _SilkStockingsSpecularFalloff("Silk Opacity Specular Falloff", Range(0,1)) = 0.8
        _SilkStockingsSpecularMinAtMinWetness("Silk Dry Specular Scale", Range(0,1)) = 0
        _SilkStockingsSpecularValue("Silk View Shift", Range(-2,2)) = 2
        [ToggleUI] _SilkStockingsAdvance("Silk Advanced Mask", Float) = 0
        [NoScaleOffset] _SilkStockingsMask("Silk R Intensity G Direction B Wet Smoothness A Wet Opacity", 2D) = "white" {}
        [Toggle(_CHARACTER_FUR)] _UseCharacterFur("Fur Shells", Float) = 0
        [NoScaleOffset] _FurDirMap("Fur Direction / Density / Length", 2D) = "white" {}
        _FurMap("Fur Noise", 2D) = "white" {}
        _FurDirMapEnable("Fur Direction Flow", Range(0,1)) = 0
        _FurLengthIntensity("Fur Length", Float) = 1
        _FurGravityStrength("Fur Gravity", Range(0,1)) = 0
        _FurFlowBaseStrength("Fur Flow", Float) = 0
        _FurCutoffStart("Fur Root Cutoff", Range(0,1)) = 0
        _FurCutoffEnd("Fur Tip Cutoff", Range(0,1)) = 0.5
        _FurSharpen("Fur Cutoff Sharpen", Range(0,1)) = 0
        _FurEdgeFade("Fur Edge Fade", Range(0,1)) = 0
        _FurAO("Fur Root AO", Range(0,1)) = 1
        _FurTTIntensity("Fur Diffuse Lift", Float) = 0
        _FurNoise("Fur Layer Noise", Float) = 0
        [ToggleUI] _FurColorEnable("Fur Layer Tint", Float) = 0
        _FurColor("Fur Layer Color", Color) = (1,1,1,1)
        [Toggle(_CHARACTER_FUR_DYE)] _FurDyeEnable("Fur Dye", Float) = 0
        _FurDyeMap("Fur Dye RGB", 2D) = "white" {}
        _FurDyeIntensity("Fur Dye Intensity", Float) = 1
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
        _HairStrokeMap("Hair Stroke (Native R Shift)", 2D) = "gray" {}
        _HairLineMap("Hair Specular Line", 2D) = "black" {}
        [ToggleUI] _HairDrawUnderBrow("Hair Selective Receiver Mask", Float) = 0
        [NoScaleOffset] _HairBrowMask("Hair Brow Receiver Mask R", 2D) = "white" {}
        _HairBrowMaskThreshold("Hair Brow Receiver Threshold", Range(0,1)) = 0.5
        _EyeParallax("Eye Parallax", Range(0,0.1)) = 0.015
        [ToggleUI] _EyeNative("Native Iris Geometry", Float) = 0
        [ToggleUI] _OverlayNative("Native Overlay (Requires Renderer Feature)", Float) = 0
        _UseGrayAsAlpha("Overlay Gray As Alpha", Float) = 0
        [ToggleUI] _OverlayDisableDrawUnderHair("Overlay Eye Variant (No Hair Metadata Test)", Float) = 0
        [ToggleUI] _EnablePreDepthPass("Overlay PreDepth Pass", Float) = 0
        [ToggleUI] _EnableSceneDepthClip("Overlay Scene Depth Clip", Float) = 0
        _SceneDepthClipThreshold("Overlay Scene Depth Clip Threshold", Float) = 0.12
        [ToggleUI] _EnableVFXColorAdjustment("VFX Color Adjustment", Float) = 0
        [HDR] _ColorAdjustmentColorBlend("Color Adjustment Blend", Color) = (1,1,1,0)
        _ColorAdjustmentBrightness("Color Adjustment Brightness", Float) = 1
        _ColorAdjustmentSaturation("Color Adjustment Saturation", Float) = 1
        _ColorAdjustmentContrast("Color Adjustment Contrast", Float) = 1
        _ColorAdjustmentRimWidth("Color Adjustment Rim Width", Float) = 0.5
        _ColorAdjustmentRimIntensity("Color Adjustment Rim Intensity", Float) = 0
        [HDR] _ColorAdjustmentRimColor("Color Adjustment Rim Color", Color) = (1,1,1,1)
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
        [Toggle(_CHARACTER_VFX_SPECIAL)] _EnableCharacterVFX("Cloth Effect", Float) = 0
        _VFXSpecialMainTex("Cloth Effect Main", 2D) = "white" {}
        _VFXSpecialBlendTex("Cloth Effect Blend", 2D) = "black" {}
        [HDR] _VFXColor("Cloth Effect Color", Color) = (1,1,1,1)
        [HDR] _VFXBlendTint("Cloth Effect Blend Tint", Color) = (1,1,1,1)
        [HDR] _VFXFresnelColor("Cloth Effect Fresnel Color", Color) = (1,1,1,1)
        _VFXColorAlpha("Cloth Effect Opacity", Float) = 1
        _VFXColorIntensity("Cloth Effect Intensity", Float) = 1
        _VFXSpecialBlendTexRForDisturb("Cloth Effect Disturbance", Float) = 0
        _SpecialDissolveScheduleOffset("Cloth Effect Dissolve Offset", Float) = 0.5
        [ToggleUI] _UseVFXMainTexAsAlpha("Cloth Effect Main Red as Alpha", Float) = 0
        _VFXFresnelBias("Cloth Effect Fresnel Bias", Float) = 0
        _VFXFresnelPower("Cloth Effect Fresnel Power", Float) = 1
        _VFXFresnelFlip("Cloth Effect Fresnel Flip", Float) = 0
        _VFXFresnelAffectOpacity("Cloth Effect Fresnel Opacity", Float) = 0
        [ToggleUI] _VFXFresnelUseNormalMap("Cloth Effect Mapped Normal", Float) = 0
        [Enum(UV0,0,UV1,1)] _VFXMainUVSet("Cloth Effect Main UV", Float) = 1
        [ToggleUI] _UseBlendUVSet("Cloth Effect Independent Blend UV", Float) = 0
        [Enum(UV0,0,UV1,1)] _VFXBlendUVSet("Cloth Effect Blend UV", Float) = 1
        [EndfieldPackedChannels(Main_U_Speed,Neg2,2,Main_V_Speed,Neg2,2,Blend_U_Speed,Neg2,2,Blend_V_Speed,Neg2,2)] _VFXSpecialParam("Cloth Effect Main XY / Blend ZW Velocity", Vector) = (0,0,0,0)
        [ToggleUI] _VFXAlphaAffectTotalMat("Cloth Effect Modulates Material Opacity", Float) = 0
        [NoScaleOffset] _OutlineMask("Outline Mask", 2D) = "white" {}
        [HideInInspector] _OutlineNative("Captured Native Outline", Float) = 0
        [HideInInspector] _PreZStencilRefOption("Source Eye Draw Over Hair", Float) = 36
        [HideInInspector] _NativePreGBNormalMode("Verified Native PreGB Normal Variant", Float) = 0
        [HideInInspector] _NativePreGBClipMode("Verified Native PreGB Clip Variant", Float) = 0
        [HideInInspector] _NativePreGBStencilRef("Source PreGB Stencil Ref", Float) = 36
        [HideInInspector] _NativePreGBStencilReadMask("Source PreGB Stencil Read Mask", Float) = 255
        [HideInInspector] _NativePreGBStencilWriteMask("Source PreGB Stencil Write Mask", Float) = 255
        [HideInInspector] _NativePreGBStencilComp("Source PreGB Stencil Compare", Float) = 8
        [HideInInspector] _OutlineTintEnable("Captured Outline Tint Replace", Float) = 0
        [HideInInspector][HDR] _OutlineTintColor("Captured Outline Tint", Color) = (0,0,0,0)
        [HDR] _OutlineColor("Outline Color Multiplier", Color) = (1,1,1,1)
        _OutlineStrength("Outline Strength", Range(0,1)) = 0
        _OutlineWidth("Outline Width", Range(0,2)) = 0.5
        _OutlineOffsetZ("Outline Clip Z Offset", Range(-1,1)) = 0
        [ToggleUI] _OutlineAverageNormal("Use Smoothed Outline Normal", Float) = 1
        [ToggleUI] _OutlineMaskEnable("Use Outline Mask", Float) = 0
        _OutlineColorBrightness("Outline Color Brightness", Range(0,1)) = 0.5
        _OutlineColorSaturation("Outline Color Saturation", Range(0,2)) = 1.5
        [HideInInspector] _LateHairOutlineNativeAlpha("Captured HairT Outline Alpha", Float) = 0
        [HideInInspector] _HairNativeDepthEquality("Captured Opaque Hair Receiver Equality", Float) = 0
        _ExternalSelfShadow("External Self Shadow Weight", Range(0,1)) = 0
        _ExternalScreenRim("External Screen Rim Weight", Range(0,3)) = 0
        _ExternalHairShadow("External Hair Shadow Weight", Range(0,1)) = 0
        _ExternalGI("External GI Weight", Range(0,1)) = 0
        [ToggleUI] _AlphaClip("Alpha Clip", Float) = 0
        [HideInInspector] _ForwardAlphaClip("Forward Alpha Clip Gate", Float) = 1
        _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5
        [HideInInspector] _AtlasCasterCutout("Atlas Caster Cutout", Float) = 0
        [HideInInspector] _AtlasCasterDitherAlpha("Atlas Caster Dither Alpha", Float) = 0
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
        [IntRange] _DebugMode("Debug", Range(0,22)) = 0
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
            #pragma shader_feature_local_fragment _SILK_STOCKINGS
            #pragma shader_feature_local _CHARACTER_FUR
            #pragma shader_feature_local_fragment _CHARACTER_FUR_DYE
            // Fur's original SM5 path and its Gather diagnostic need more than
            // ps_4_0. Do not raise the target of unrelated material variants.
            #pragma target 4.5 _CHARACTER_FUR
            #pragma shader_feature_local_fragment _CHARACTER_VFX_SPECIAL
            #pragma shader_feature_local_fragment _CLEARCOAT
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
            Name "EndfieldNativeRimDepthHull"
            Tags { "LightMode"="EndfieldNativeRimDepthHull" }
            Cull Front ZWrite On ZTest LEqual Blend Off ColorMask 0
            Stencil { Ref [_NativePreGBStencilRef] ReadMask [_NativePreGBStencilReadMask] WriteMask [_NativePreGBStencilWriteMask] Comp [_NativePreGBStencilComp] Pass Replace Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldRimDepthHullVertex
            #pragma fragment EndfieldRimDepthHullFragment
            #include "EndfieldNativeRimDepth.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldNativeRimDepthSphere"
            Tags { "LightMode"="EndfieldNativeRimDepthSphere" }
            Cull Off ZWrite On ZTest LEqual Blend Off ColorMask 0
            Stencil { Ref 0 ReadMask 255 WriteMask 255 Comp Always Pass Replace Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldRimDepthStageVertex
            #pragma fragment EndfieldRimDepthStageFragment
            #include "EndfieldNativeRimDepth.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldNativeRimDepthFloor"
            Tags { "LightMode"="EndfieldNativeRimDepthFloor" }
            Cull Back ZWrite On ZTest LEqual Blend Off ColorMask 0
            Stencil { Ref 5 ReadMask 255 WriteMask 255 Comp Always Pass Replace Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldRimDepthStageVertex
            #pragma fragment EndfieldRimDepthStageFragment
            #include "EndfieldNativeRimDepth.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldNativeRimDepthCopy"
            Tags { "LightMode"="EndfieldNativeRimDepthCopy" }
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldRimDepthCopyVertex
            #pragma fragment EndfieldRimDepthCopyFragment
            #include "EndfieldNativeRimDepth.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldNativeOutlineEntryWall"
            Tags { "LightMode"="EndfieldNativeOutlineEntryWall" }
            Cull Front ZWrite On ZTest LEqual Blend Off ColorMask 0
            Stencil { Ref 0 ReadMask 255 WriteMask 255 Comp Always Pass Keep Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldOutlineEntryWallVertex
            #pragma fragment EndfieldOutlineEntryDepthFragment
            #include "EndfieldNativeOutlineEntry.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldNativeOutlineEntryFloor"
            Tags { "LightMode"="EndfieldNativeOutlineEntryFloor" }
            Cull Back ZWrite On ZTest LEqual Blend Off ColorMask 0
            Stencil { Ref 0 ReadMask 255 WriteMask 32 Comp Always Pass Replace Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldOutlineEntryFloorVertex
            #pragma fragment EndfieldOutlineEntryDepthFragment
            #include "EndfieldNativeOutlineEntry.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldNativeOutlineEntryActor"
            Tags { "LightMode"="EndfieldNativeOutlineEntryActor" }
            Cull Front ZWrite On ZTest Less Blend Off ColorMask 0
            Stencil { Ref 36 ReadMask 255 WriteMask 255 Comp Always Pass Replace Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldOutlineEntryActorVertex
            #pragma fragment EndfieldOutlineEntryDepthFragment
            #include "EndfieldNativeOutlineEntry.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldNativeOpaqueOutline"
            Tags { "LightMode"="EndfieldNativeOpaqueOutline" }
            Cull Front Blend One Zero ZWrite On ZTest Less
            Stencil { Ref 16 ReadMask 16 WriteMask 255 Comp NotEqual Pass Keep Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldOutlineVertex
            #pragma fragment EndfieldOutlineFragment
            #define ENDFIELD_NATIVE_OPAQUE_OUTLINE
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
            #pragma fragment EndfieldCharacterAtlasFragment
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
            Stencil { Ref [_PreZStencilRefOption] ReadMask 255 WriteMask 255 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex EndfieldVertex
            #pragma fragment EndfieldCharacterReceiverFragment
            #include "EndfieldCharacterReceiver.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldNativePreGBNormal"
            Tags { "LightMode"="EndfieldNativePreGBNormal" }
            Cull [_Cull] ZWrite On ZTest LEqual Blend Off
            Stencil { Ref [_NativePreGBStencilRef] ReadMask [_NativePreGBStencilReadMask] WriteMask [_NativePreGBStencilWriteMask] Comp [_NativePreGBStencilComp] Pass Replace Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldNativePreGBVertex
            #pragma fragment EndfieldNativePreGBFragment
            #include "EndfieldNativePreGB.hlsl"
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
            #pragma fragment EndfieldReceiverDepthFragment
            #include "EndfieldCharacterReceiver.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldOverlayReceiverIrisDepth"
            Tags { "LightMode"="EndfieldOverlayReceiverIrisDepth" }
            ZWrite On ZTest LEqual Blend Off ColorMask 0
            Stencil { Ref [_PreZStencilRefOption] ReadMask 255 WriteMask 255 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex EndfieldVertex
            #pragma fragment EndfieldReceiverDepthFragment
            #include "EndfieldCharacterReceiver.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldLateHairOutline"
            Tags { "LightMode"="EndfieldLateHairOutline" }
            Cull Front
            Blend [_SrcBlend] [_DstBlend], [_AlphaSrcBlend] [_AlphaDstBlend]
            ZWrite [_ZWrite]
            ZTest Less
            Stencil { Ref 16 ReadMask 16 WriteMask 0 Comp NotEqual Pass Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex EndfieldOutlineVertex
            #pragma fragment EndfieldOutlineFragment
            #define ENDFIELD_LATE_HAIR_OUTLINE 1
            #include "EndfieldOutline.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "EndfieldOverlayDepthBridge"
            Tags { "LightMode"="EndfieldOverlayDepthBridge" }
            Cull Off ZWrite On ZTest Always Blend Off
            HLSLPROGRAM
            #pragma vertex BridgeVertex
            #pragma fragment BridgeFragment
            Texture2D<float> _EndfieldOverlayBridgeDepth;
            float4 BridgeVertex(uint vertex : SV_VertexID) : SV_Position
            {
                return GetFullScreenTriangleVertexPosition(vertex);
            }
            float4 BridgeFragment(float4 position : SV_Position, out float depth : SV_Depth) : SV_Target
            {
                depth = _EndfieldOverlayBridgeDepth.Load(int3(uint2(position.xy), 0));
                // The Viewer stage and selected character programs all write a non-veto metadata value.
                return 0;
            }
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
