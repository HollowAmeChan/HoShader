#ifndef HOSHADER_SKIN_HO_LIGHTING_INCLUDED
#define HOSHADER_SKIN_HO_LIGHTING_INCLUDED

#if defined(_HO_SHADOWS_SCREEN_PREVIEW)
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowsScreenReceiver.hlsl"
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
#if !defined(_HO_SHADOWS_SCREEN_PREVIEW)
    float hoVisibility;
    if (_HoRPShadowMode >= 1.5 && HoShadowCastTryGetAdditionalLightAttenuation(sourceLightIndex, positionWS, hoVisibility))
        return hoVisibility;
#endif
    return nativeVisibility;
}

#endif
