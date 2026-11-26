#ifndef HOSHADER_SKIN_HO_LIGHTING_INCLUDED
#define HOSHADER_SKIN_HO_LIGHTING_INCLUDED

// Ho publishes fixed array sizes and applies its per-camera tier before uploading the light count.
// The highest bound accepts every valid publication without adding global capacity variants.
// Imported response lanes may receive shadows independently while the native material toggle is off.
#define HO_SHADOW_CAST_CAPACITY_HIGH 1
#include "HoShadowReceiver/HoShadowCastSampling.hlsl"
#undef HO_SHADOW_CAST_CAPACITY_HIGH
#include "HoShadowReceiver/HoCharacterShadowSampling.hlsl"

float SkinHoResolveShadowResponseMainShadow(float3 positionWS, float nativeVisibility)
{
    float sceneOrCharacter = HoCSResolveMainCast(positionWS, nativeVisibility);
    return sceneOrCharacter * HoShadowCastMainAttenuation(positionWS);
}

float SkinHoResolveMainShadow(float3 positionWS, float nativeVisibility)
{
#if defined(_SKIN_HO_CAST_SHADOWS)
    return SkinHoResolveShadowResponseMainShadow(positionWS, nativeVisibility);
#else
    return nativeVisibility;
#endif
}

// sourceLightIndex is the URP additional-light buffer index, not the classic per-object loop slot.
float SkinHoResolveAdditionalShadow(uint sourceLightIndex, float3 positionWS, float nativeVisibility)
{
#if defined(_SKIN_HO_CAST_SHADOWS)
    float hoVisibility;
    if (HoShadowCastTryGetAdditionalLightAttenuation(sourceLightIndex, positionWS, hoVisibility))
        return hoVisibility;
#endif
    return nativeVisibility;
}

#endif
