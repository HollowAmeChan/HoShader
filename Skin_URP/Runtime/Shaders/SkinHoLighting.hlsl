#ifndef HOSHADER_SKIN_HO_LIGHTING_INCLUDED
#define HOSHADER_SKIN_HO_LIGHTING_INCLUDED

// Ho publishes fixed array sizes and applies its per-camera tier before uploading the light count.
// The highest bound accepts every valid publication without adding global capacity variants.
// Three-band response may receive Ho shadows independently of the native path.
#define HO_SHADOW_CAST_CAPACITY_HIGH 1
// Native keeps its original occlusion floors. ThreeBand needs raw visibility
// so fully occluded lights can reach the independently received darker bands.
#define HO_SHADOW_CAST_MIN_ATTENUATION ((_ShadowMode > 0.5 && _UseShadow > 0.5) ? 0.0 : 0.35)
#define HO_SHADOW_CAST_MIN_RECEIVER_ATTENUATION ((_ShadowMode > 0.5 && _UseShadow > 0.5) ? 0.0 : 0.15)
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
