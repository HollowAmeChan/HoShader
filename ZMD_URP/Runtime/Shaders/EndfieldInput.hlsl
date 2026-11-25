#ifndef HOSHADER_ENDFIELD_INPUT_INCLUDED
#define HOSHADER_ENDFIELD_INPUT_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
#include "EndfieldNativeSampling.hlsl"
TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
TEXTURE2D(_PackedMap); SAMPLER(sampler_PackedMap);
TEXTURE2D(_DiffRampMap); SAMPLER(sampler_DiffRampMap);
TEXTURE2D(_SpecRampMap); SAMPLER(sampler_SpecRampMap);
TEXTURE2D(_SkinShadowLUT);
TEXTURE2D(_EmotionMap);
TEXTURE2D(_SDFLightmap); SAMPLER(sampler_SDFLightmap);
TEXTURE2D(_SDFMask); SAMPLER(sampler_SDFMask);
TEXTURE2D(_FaceLipMap);
TEXTURE2D(_HairStrokeMap);
TEXTURE2D(_HairLineMap);
TEXTURE2D(_EyeMatcap);
TEXTURE2D(_EmissionMap);
TEXTURE2D(_OutlineMask); SAMPLER(sampler_OutlineMask);
TEXTURE2D(_SilkStockingsMask);
TEXTURE2D(_ClearCoatMask);
TEXTURE2D(_VFXSpecialMainTex);
TEXTURE2D(_VFXSpecialBlendTex);
TEXTURE2D(_HairBrowMask);
TEXTURE2D(_FurDirMap);
TEXTURE2D(_FurMap);
TEXTURE2D(_FurDyeMap);
// Reuse the authored clamp sampler for optional lookup maps so the complete
// character variant stays within D3D11's 16 sampler-register limit.
#define sampler_HairStrokeMap sampler_SpecRampMap
#define sampler_HairLineMap sampler_SpecRampMap
#define sampler_EyeMatcap sampler_SpecRampMap
// Original material emission shares the repeating surface sampler, not a LUT.
#define sampler_EmissionMap sampler_BaseMap
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    float4 _FurMap_ST;
    float4 _FurDyeMap_ST;
    float _FurDirMapEnable, _FurLengthIntensity, _FurGravityStrength, _FurFlowBaseStrength;
    float _FurCutoffStart, _FurCutoffEnd, _FurEdgeFade, _FurAO, _FurTTIntensity;
    float _FurSharpen, _FurColorEnable;
    float _FurDyeIntensity, _FurNoise;
    float _HairNativeDepthEquality;
    float4 _FurColor;
    float4 _HairLineMap_ST;
    float4 _HairStrokeMap_ST;
    float4 _VFXSpecialMainTex_ST, _VFXSpecialBlendTex_ST;
    float4 _VFXColor, _VFXBlendTint, _VFXFresnelColor;
    float _EnableCharacterVFX, _VFXColorAlpha, _VFXColorIntensity, _SpecialDissolveScheduleOffset;
    float _VFXSpecialBlendTexRForDisturb, _UseVFXMainTexAsAlpha, _VFXFresnelBias, _VFXFresnelPower;
    float _VFXFresnelFlip, _VFXFresnelAffectOpacity, _VFXFresnelUseNormalMap;
    float _VFXMainUVSet, _UseBlendUVSet, _VFXBlendUVSet, _VFXAlphaAffectTotalMat;
    float4 _VFXSpecialParam;
    half4 _BaseColor, _EmissionColor;
    float4 _HeadForward, _HeadRight, _HeadUp;
    half _MaterialType, _BumpScale, _NormalEncoding, _UsePackedMap;
    half _NativeIllumination, _NativeAlphaPremultiply;
    float _NativeHairRimSource;
    float _NativeRimTintSource;
    half _Metallic, _Reflectivity, _Roughness, _OcclusionStrength, _UseDiffRamp, _RampRow, _UseSpecRamp;
    half _ReceiveShadows, _IndirectIntensity, _DirectIntensity;
    half _ShadowColorBrightness, _ShadowColorSaturation;
    half _SpecularStrength;
    half _FaceLipStrength;
    // Native exponents use trunc; retain source float precision at boundaries.
    float _SpecBumpScale, _UseBumpMap, _UseSpecBumpMap;
    float _HairNativeReferenceFrameEnabled;
    float _HairDrawUnderBrow, _HairBrowMaskThreshold;
    float4 _HairNativeReferenceFrameX, _HairNativeReferenceFrameY, _HairNativeReferenceFrameZ;
    float _AnisotropyDirX, _AnisotropyValue, _AnisotropyValue2, _AnisotropyRange2, _AnisotropyEdgeFade, _AnisotropyIntensity;
    float4 _AnisotropyColor2;
    float _StrokeScale, _StrokeOn, _SpecularLine, _LineAmount, _LineValue, _LineRange, _LineIntensity, _LineSaturation, _UseLineMap;
    half _EyeParallax, _EyeMatcapStrength, _EyeMatcapNormalScale, _EyeHighlightStrength, _EyeScatteringStrength, _EmissionStrength;
    half4 _EyeHighlightColor, _EyeScatteringColor;
    half4 _EyeMatcapColor;
    half _EyeNative;
    float _OverlayNative, _UseGrayAsAlpha, _OverlayDisableDrawUnderHair;
    float _EnableSceneDepthClip, _SceneDepthClipThreshold, _EnableVFXColorAdjustment, _ShadowAngleRange;
    float4 _ColorAdjustmentColorBlend;
    float _ColorAdjustmentBrightness, _ColorAdjustmentSaturation, _ColorAdjustmentContrast;
    float _ColorAdjustmentRimWidth, _ColorAdjustmentRimIntensity;
    float4 _ColorAdjustmentRimColor;
    half _SpecRampStrength;
    float _SpecRampIridescentMode;
    half _ClothRsStrength;
    float4 _ClearCoatColor;
    float _ClearCoat, _ClearCoatSmoothness, _ClearCoatMetallic, _ClearCoatNormalMode;
    float _SilkStockings;
    float4 _SilkStockingsDryColor, _SilkStockingsWetColor, _SilkStockingsColor;
    float _SilkStockingsMinAffect, _SilkStockingsMaxAffect, _SilkStockingsAnisoDirection;
    float _SilkStockingsSpecularInt, _SilkStockingsSpecularFalloff;
    float _SilkStockingsSpecularMinAtMinWetness, _SilkStockingsSpecularValue, _SilkStockingsAdvance;
    half _SkinLutStrength;
    float _SkinRimOffScale, _FaceRimOffScale, _EmotionIndex, _EmotionBlend;
    float _UseEmotionMap, _UseNativeHighlight, _SkinNativeReferenceFrameEnabled, _BackFaceNormalFlip;
    float4 _SDFRimColor, _HighlightMapVector;
    float4 _SkinNativeReferenceFrameX, _SkinNativeReferenceFrameY, _SkinNativeReferenceFrameZ;
    float4 _SkinNativeReferenceFrameOrigin;
    float4 _OutlineColor, _OutlineTintColor;
    float _OutlineStrength, _OutlineWidth, _OutlineOffsetZ, _OutlineAverageNormal, _OutlineMaskEnable;
    float _OutlineColorBrightness, _OutlineColorSaturation, _OutlineNative, _OutlineTintEnable;
    float _LateHairOutlineNativeAlpha;
    float _NativePreGBNormalMode, _NativePreGBClipMode;
    half _ExternalSelfShadow, _ExternalScreenRim, _ExternalHairShadow, _ExternalGI;
    half _AlphaClip, _Cutoff, _Cull, _Surface, _SrcBlend, _DstBlend, _ZWrite, _DebugMode;
    float _ForwardAlphaClip;
    float _AtlasCasterCutout, _AtlasCasterDitherAlpha;
CBUFFER_END
// Every supported Character family uses source surface sampling. Runtime
// publishers still control whether a native mip-bias override is available.
float EndfieldNativeSurfaceSamplingEnabled()
{
    return 1.0;
}
// Per-actor/per-camera MPB data; defaults disable the path. These are not
// material constants or unconditionally shared scene globals.
float4 _EndfieldIlluminationState; // enabled, native scene light, palette origin valid, URP extra-light adapter
float4 _EndfieldCharacterParams0, _EndfieldCharacterParams1, _EndfieldCharacterParams2, _EndfieldCharacterParams3;
float4 _EndfieldCharacterParams4, _EndfieldCharacterParams5, _EndfieldCharacterParams6, _EndfieldCharacterParams7;
float4 _EndfieldCharacterParams8, _EndfieldCharacterParams9, _EndfieldCharacterParams10, _EndfieldCharacterParams11;
float4 _EndfieldCharacterParams12, _EndfieldCharacterParams13, _EndfieldCharacterParams14, _EndfieldCharacterParams15, _EndfieldCharacterParams16;
float4 _EndfieldIlluminationPaletteOrigin;
float4 _EndfieldSceneDirectionalDirection, _EndfieldSceneDirectionalColor;
float4 _EndfieldSceneDirectionalCustomData1, _EndfieldSceneDirectionalCustomData2;
float4 _EndfieldSceneEnvironment0, _EndfieldSceneExposure, _EndfieldSceneAutoIVMain, _EndfieldSceneAutoIVSkin;
float _EndfieldSceneDirectionalShadowStrength;
// Explicit source DirectionalShadowParams2.w>=.99 branch only: x valid, y raw Z.
// No character-atlas data is fabricated; native resolved RG takes precedence.
float4 _EndfieldForcedSceneShadow;
float _EndfieldIlluminationScreenMaskValid;
TEXTURE2D_X(_EndfieldIlluminationScreenShadowMask);
// HairT Forward resolves scene/character atlases independently of opaque RG.
// R=scene after directional strength, pre-CP1.z; G=character after strength.
float _EndfieldHairTShadowInputsValid;
TEXTURE2D_X(_EndfieldHairTShadowInputs);
TEXTURECUBE(_EndfieldCharacterCubemap);
float _EndfieldCharacterCubemapValid;
// Decoded punctual transport, deliberately not aliased to the HG native buffer.
// 8 float4s per candidate; reserved zero fields are not shadow/cookie indices.
#define ENDFIELD_MAX_PUNCTUAL_LIGHTS 32
float4 _EndfieldPunctualState; // enabled, count, reserved, source shadow-dependent count
float4 _EndfieldPunctualRecords[ENDFIELD_MAX_PUNCTUAL_LIGHTS * 8];
float4 _EndfieldPunctualMetadata[ENDFIELD_MAX_PUNCTUAL_LIGHTS]; // requires shadow, stable visibility slice, numeric NPR enum, source identity index
float4 _EndfieldPunctualResources; // current-camera final visibility array valid, native depth valid, visibility slices, reserved
float4 _EndfieldPunctualDepthZBufferParams, _EndfieldPunctualScreenParams;
TEXTURE2D_ARRAY(_EndfieldPunctualShadowVisibility);
TEXTURE2D_X_FLOAT(_EndfieldPunctualCameraDepth);
// Explicit Hair01 source58 consumer; never aliases the URP depth adapter.
float _EndfieldNativeHairRimValid;
// Transient Forward cutpoint probe only; not a material authoring parameter.
float _EndfieldRimTintDebugStrength;
float _EndfieldNativeHairRimRadialEnabled;
float4 _EndfieldNativeHairRimScreen,_EndfieldNativeHairRimZBufferParams;
float4x4 _EndfieldNativeHairRimSourceToWorld,_EndfieldNativeHairRimWorldToSource;
TEXTURE2D_X_FLOAT(_EndfieldNativeHairRimDepth);
float _EndfieldSecondaryCharacterShadowValid;
TEXTURE2D_X(_EndfieldSecondaryCharacterShadow);
// Opt-in producer contract. Never alias Ho buffers without an adapter: their identity/layout differ.
// x=self shadow, y=screen rim, z=hair shadow, w=GI. Set a bit ONLY with valid current-camera textures.
float4 _EndfieldExternalFlags;
TEXTURE2D_X(_EndfieldSelfShadowTexture);
TEXTURE2D_X(_EndfieldScreenRimTexture);
TEXTURE2D_X(_EndfieldHairShadowTexture);
TEXTURE2D_X(_EndfieldGITexture);
struct EndfieldAttributes
{
    float4 positionOS : POSITION;
    half3 normalOS : NORMAL;
    half4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 uv1 : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct EndfieldVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    half3 normalWS : TEXCOORD1;
    half4 tangentWS : TEXCOORD2;
    float2 uv : TEXCOORD3;
    half fog : TEXCOORD4;
    float2 uv1 : TEXCOORD5;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};
#include "EndfieldNativeNormalCore.hlsl"
#include "EndfieldFurNormalOcclusion.hlsl"
float3 EndfieldNormalTS(float2 uv)
{
    half4 raw = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv);
    if (_NormalEncoding < 0.5h) return UnpackNormalScale(raw, _BumpScale);
    if ((_MaterialType < 0.5h || (_MaterialType > 1.5h && _MaterialType < 2.5h)))
    {
        if (_BumpScale == 0.0h) return float3(0,0,1);
        float2 nativeXY = float2(raw.r*raw.a,raw.g) * 2.0 - 1.0;
        float nativeZ = max(sqrt(saturate(1.0-dot(nativeXY,nativeXY))),1e-16);
        return float3(nativeXY*_BumpScale,nativeZ);
    }
    half2 xy = (raw.rg * 2.0h - 1.0h) * _BumpScale;
    return half3(xy, sqrt(saturate(1.0h - dot(xy, xy))));
}
half3 EndfieldNormalWSWithFurInputs(EndfieldVaryings input, float2 uv, float sourceFrontBackFactor,
    out float sourceFurNormalZBeforeScale)
{
    sourceFurNormalZBeforeScale=1.0;
    bool nativeSkin = (_MaterialType < 0.5
        || (_MaterialType > 1.5 && _MaterialType < 2.5));
    // Source-packed Cloth normals are a surface contract, independent of
    // whether this actor has a recovered native illumination profile.
    bool nativeCloth = _MaterialType > 0.5 && _MaterialType < 1.5;
    bool nativeFur = false;
    #if defined(_CHARACTER_FUR)
    nativeFur = true;
    // The selected Fur normal-map variant is independent of native light
    // installation. The no-map source has no implicit default-bump fetch.
    if (_UseBumpMap < 0.5)
        return EndfieldNativeNormalCoreGeometric(input.normalWS, sourceFrontBackFactor);
    #endif
    bool nativeBrow = _NativeIllumination > 0.5 && _MaterialType > 3.5
        && _MaterialType < 4.5 && _EyeNative < 0.5;
    // Selected Brow 346-350 has no normal-map consumer. Keep the source
    // facing multiplier after normalization, including fractional back flips.
    if (nativeBrow)
        return EndfieldNativeNormalCoreGeometric(input.normalWS, sourceFrontBackFactor);
    if (nativeSkin && _MaterialType > 1.5 && _BumpScale == 0.0)
        return EndfieldNativeNormalCoreGeometric(input.normalWS, sourceFrontBackFactor);
    if (_NormalEncoding > 0.5 && (nativeSkin || nativeCloth || nativeFur))
    {
        float4 packed = ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_BumpMap, sampler_LinearRepeat, uv);
        #if defined(_CHARACTER_FUR)
        // Reuse this one original t20 sample. AO takes pre-scale Z after its original 1e-16 decode floor.
        // The later WS-normal normalization floor is a separate operation.
        sourceFurNormalZBeforeScale=EndfieldFurNormalZBeforeScale(packed);
        #endif
        return EndfieldNativeNormalCoreMapped(input.normalWS, input.tangentWS,
            packed, _BumpScale, sourceFrontBackFactor);
    }
    half3 n = NormalizeNormalPerPixel(input.normalWS);
    half3 t = SafeNormalize(input.tangentWS.xyz);
    half3 b = cross(n, t) * input.tangentWS.w;
    return NormalizeNormalPerPixel(TransformTangentToWorld(EndfieldNormalTS(uv), half3x3(t,b,n)));
}
half3 EndfieldNormalWS(EndfieldVaryings input, float2 uv, float sourceFrontBackFactor = 1.0)
{
    float unusedFurZ;
    return EndfieldNormalWSWithFurInputs(input,uv,sourceFrontBackFactor,unusedFurZ);
}
void EndfieldClipOverlayFromSurface()
{
    // Overlay geometry contributes through the dedicated composition passes.
    // Old or unconfigured materials can still have their surface passes enabled.
    clip(4.5h - _MaterialType);
}
void EndfieldClip(float2 uv)
{
    EndfieldClipOverlayFromSurface();
    if (_AlphaClip > 0.5h) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a - _Cutoff);
}
#endif
