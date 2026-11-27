#ifndef HOSHADER_SKIN_HO_LIGHTING_INCLUDED
#define HOSHADER_SKIN_HO_LIGHTING_INCLUDED

#if defined(HOSHADER_SKIN_HO_CAPTURE) || defined(HOSHADER_EYE_HO_CAPTURE)
#define HO_SKIN_CAPTURE_SCREEN_RECEIVER
#endif

#if defined(_HO_SHADOWS_SCREEN_PREVIEW) && (!defined(_SURFACE_TYPE_TRANSPARENT) || defined(HO_EYE_FORWARD_SCREEN_RECEIVER) || defined(HO_SKIN_CAPTURE_SCREEN_RECEIVER))
#define HO_SKIN_SCREEN_SHADOW_PREVIEW
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowsScreenReceiver.hlsl"
#if defined(HO_SKIN_CAPTURE_SCREEN_RECEIVER)
#include "HoCharacterCaptureScreenShadow.hlsl"
#elif defined(_SURFACE_TYPE_TRANSPARENT)
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowsLayeredReceiver.hlsl"
#endif

half SkinHoScreenMainCast(float4 positionCS, float3 positionWS)
{
    if (_UseShadow < 0.5) return 1.0h;
    #if defined(HO_SKIN_CAPTURE_SCREEN_RECEIVER)
    HoShadowsMainSample source = HoShadowsLoadCaptureMain(positionCS);
    return HoShadowsMixCharacterMain(source, HoShadowsMixBakedMain(source, positionWS, unity_ProbesOcclusion));
    #elif defined(_SURFACE_TYPE_TRANSPARENT)
    HoShadowsMainSample source = HoShadowsLoadLayerMain(positionCS);
    return HoShadowsMixCharacterMain(source, HoShadowsMixBakedMain(source, positionWS, unity_ProbesOcclusion));
    #else
    return HoShadowsResolveOpaqueMain(positionCS, positionWS, unity_ProbesOcclusion, true, _HoRPShadowMode >= 1.5);
    #endif
}
#else
// Ho publishes fixed array sizes and applies its per-camera tier before uploading the light count.
// The highest bound accepts every valid publication without adding global capacity variants.
// Main receives the published main sources. Full also resolves matched additional sources.
#define HO_SHADOW_CAST_CAPACITY_HIGH 1
// Raw visibility is shared by native and band shading; no hidden brightness floor.
#define HO_SHADOW_CAST_MIN_ATTENUATION 0.0
#define HO_SHADOW_CAST_MIN_RECEIVER_ATTENUATION 0.0
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowCastSampling.hlsl"
#undef HO_SHADOW_CAST_MIN_ATTENUATION
#undef HO_SHADOW_CAST_MIN_RECEIVER_ATTENUATION
#undef HO_SHADOW_CAST_CAPACITY_HIGH
#include "../../ShaderLibrary/Shadow/Receiver/HoCharacterShadowSampling.hlsl"

float SkinHoResolveShadowResponseMainShadow(float3 positionWS, float nativeVisibility)
{
    float sceneOrCharacter = HoCSResolveMainCast(positionWS, nativeVisibility);
    return sceneOrCharacter * HoShadowCastMainAttenuation(positionWS);
}

float SkinHoResolveMainShadow(float3 positionWS, float nativeVisibility)
{
    if (_UseShadow < 0.5) return 1.0;
    return SkinHoResolveShadowResponseMainShadow(positionWS, nativeVisibility);
}

#endif

// sourceLightIndex is the URP additional-light buffer index, not the classic per-object loop slot.
float SkinHoResolveAdditionalShadow(uint sourceLightIndex, float3 positionWS, float nativeVisibility)
{
    if (_UseShadow < 0.5) return 1.0;
#if !defined(HO_SKIN_SCREEN_SHADOW_PREVIEW)
    float hoVisibility;
    if (_HoRPShadowMode >= 1.5 && HoShadowCastTryGetAdditionalLightAttenuation(sourceLightIndex, positionWS, hoVisibility))
        return hoVisibility;
#endif
    return nativeVisibility;
}

int SkinHoAdditionalScreenLayer(float4 positionCS)
{
#if defined(HO_SKIN_SCREEN_SHADOW_PREVIEW)
    bool receiveAdditional = _UseShadow > 0.5 && _HoRPShadowMode >= 1.5;
    #if defined(HO_SKIN_CAPTURE_SCREEN_RECEIVER)
    return receiveAdditional && _HoShadowsCaptureAdditionalActive != 0 ? HoShadowsFindCaptureSurface(positionCS) : -1;
    #elif defined(_SURFACE_TYPE_TRANSPARENT)
    return receiveAdditional && HoShadowsHaveLayerAdditional() ? HoShadowsFindLayer(positionCS) : -1;
    #else
    return HoShadowsAcceptAdditionalSurface(positionCS, receiveAdditional) ? 0 : -1;
    #endif
#else
    return -1;
#endif
}

Light SkinHoGetAdditionalLight(uint loopIndex, float4 positionCS, float3 positionWS, half4 shadowMask, int screenLayer)
{
#if defined(HO_SKIN_SCREEN_SHADOW_PREVIEW)
    #if defined(HO_SKIN_CAPTURE_SCREEN_RECEIVER)
    int sourceIndex = HoShadowsAdditionalShaderIndex(loopIndex);
    half realtime = HoShadowsLoadCaptureAdditional(sourceIndex, (uint2)positionCS.xy, screenLayer);
    return HoShadowsEvaluateAdditionalLight(sourceIndex, positionWS, shadowMask, realtime);
    #elif defined(_SURFACE_TYPE_TRANSPARENT)
    int sourceIndex = HoShadowsAdditionalShaderIndex(loopIndex);
    half realtime = HoShadowsLoadLayerAdditional(sourceIndex, (uint2)positionCS.xy, screenLayer);
    return HoShadowsEvaluateAdditionalLight(sourceIndex, positionWS, shadowMask, realtime);
    #else
    return HoShadowsGetAdditionalLight(loopIndex, (uint2)positionCS.xy, positionWS, shadowMask, screenLayer >= 0);
    #endif
#else
    return GetAdditionalLight(loopIndex, positionWS, shadowMask);
#endif
}

#endif
