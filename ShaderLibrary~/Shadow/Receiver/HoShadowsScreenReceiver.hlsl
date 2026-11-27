#ifndef HO_SHADOWS_SCREEN_RECEIVER_INCLUDED
#define HO_SHADOWS_SCREEN_RECEIVER_INCLUDED

#include "HoRendererIdentity.hlsl"

TEXTURE2D_X(_HoShadowsMainVisibility);
TEXTURE2D_X_FLOAT(_HoShadowsSurfaceDepth);
TEXTURE2D_X(_HoShadowsCharacterVisibility);
TEXTURE2D_ARRAY(_HoShadowsAdditionalVisibility);
TEXTURE2D_ARRAY(_HoShadowsRayTracedVisibility);
int _HoShadowsMainActive;
int _HoShadowsCharacterActive;
int _HoShadowsAdditionalActive;
float4 _HoShadowsAdditionalSlots[64];
int _HoShadowsRayTracedActive;
int _HoShadowsRayTracedMainSlot;
float4 _HoShadowsRayTracedSlots[64];

struct HoShadowsMainSample
{
    half realtime;
    half characterCast;
    half characterBlend;
    bool realtimeValid;
};

float HoShadowsLinearEyeDepth(float deviceDepth)
{
    if (unity_OrthoParams.w > 0.5)
    {
#if UNITY_REVERSED_Z
        deviceDepth = 1.0 - deviceDepth;
#endif
        return lerp(_ProjectionParams.y, _ProjectionParams.z, deviceDepth);
    }

    return LinearEyeDepth(deviceDepth, _ZBufferParams);
}

bool HoShadowsMatchesOpaqueDepth(float4 positionCS)
{
    if (any(positionCS.xy < 0.0) || any(positionCS.xy >= _ScaledScreenParams.xy))
        return false;
    float deviceDepth = LOAD_TEXTURE2D_X(_HoShadowsSurfaceDepth, (uint2)positionCS.xy).r;
    if (deviceDepth == UNITY_RAW_FAR_CLIP_VALUE)
        return false;
    float surfaceDepth = HoShadowsLinearEyeDepth(deviceDepth);
    float receiverDepth = HoShadowsLinearEyeDepth(positionCS.z);
    return abs(surfaceDepth - receiverDepth) <= max(0.0001, abs(surfaceDepth) * 0.00001);
}

HoShadowsMainSample HoShadowsLoadMain(float4 positionCS, bool receiveCharacter)
{
    HoShadowsMainSample result;
    result.realtime = 1.0h;
    result.characterCast = 1.0h;
    result.characterBlend = 0.0h;
    result.realtimeValid = false;

    bool hasMain = _HoShadowsMainActive != 0;
    bool hasCharacter = receiveCharacter && _HoShadowsCharacterActive != 0;
    UNITY_BRANCH if ((!hasMain && !hasCharacter) || !HoShadowsMatchesOpaqueDepth(positionCS))
        return result;

    uint2 pixel = (uint2)positionCS.xy;
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    if (hasMain)
    {
        result.realtime = saturate(LOAD_TEXTURE2D_X(_HoShadowsMainVisibility, pixel).r);
        result.realtimeValid = true;
    }
#endif

    if (hasCharacter)
    {
        uint identity = HoRendererIdentity();
        uint group = HoRendererIdentityGroup(identity);
        if (group != 0u)
        {
            float4 character = LOAD_TEXTURE2D_X(_HoShadowsCharacterVisibility, pixel);
            float2 owner = float2(group, HoRendererIdentitySlot(identity));
            if (all(character.ba == owner))
            {
                result.characterCast = saturate(character.r);
                result.characterBlend = saturate(character.g);
            }
        }
    }

    return result;
}

Light HoShadowsMainLightWithoutShadow(float3 positionWS)
{
    Light light = GetMainLight();
#if defined(_LIGHT_COOKIES)
    light.color *= SampleMainLightCookie(positionWS);
#endif
    return light;
}

half HoShadowsMixBakedMain(HoShadowsMainSample source, float3 positionWS, half4 shadowMask)
{
    half baked = 1.0h;
#if defined(CALCULATE_BAKED_SHADOWS)
    baked = BakedShadow(shadowMask, _MainLightOcclusionProbes, GetMainLightShadowParams());
#endif
    half fade = source.realtimeValid ? GetMainLightShadowFade(positionWS) : 1.0h;
    return MixRealtimeAndBakedShadows(source.realtime, baked, fade);
}

half HoShadowsMixCharacterMain(HoShadowsMainSample source, half mixedMain)
{
    return lerp(mixedMain, source.characterCast, source.characterBlend);
}

bool HoShadowsTryRayTraced(int encodedSlot, uint2 pixel, out half cast)
{
    cast = 1.0h;
    uint identity = HoRendererIdentity();
    UNITY_BRANCH if (encodedSlot <= 0 || HoRendererIdentityGroup(identity) == 0u)
        return false;
    float4 candidate = LOAD_TEXTURE2D_ARRAY(_HoShadowsRayTracedVisibility, pixel, encodedSlot - 1);
    float2 owner = float2(HoRendererIdentityGroup(identity), HoRendererIdentitySlot(identity));
    if (candidate.g < 0.5 || any(candidate.ba != owner))
        return false;
    cast = saturate(candidate.r);
    return true;
}

half HoShadowsResolveOpaqueMain(float4 positionCS, float3 positionWS, half4 shadowMask,
    bool receiveCharacter, bool receiveRayTraced)
{
    UNITY_BRANCH if (receiveRayTraced && _HoShadowsRayTracedActive != 0 && _HoShadowsRayTracedMainSlot != 0
        && HoShadowsMatchesOpaqueDepth(positionCS))
    {
        half cast;
        if (HoShadowsTryRayTraced(_HoShadowsRayTracedMainSlot, (uint2)positionCS.xy, cast))
            return cast;
    }
    HoShadowsMainSample source = HoShadowsLoadMain(positionCS, receiveCharacter);
    return HoShadowsMixCharacterMain(source, HoShadowsMixBakedMain(source, positionWS, shadowMask));
}

bool HoShadowsAcceptAdditionalSurface(float4 positionCS, bool receiveAdditional)
{
    UNITY_BRANCH if (!receiveAdditional || _HoShadowsAdditionalActive == 0)
        return false;
    return HoShadowsMatchesOpaqueDepth(positionCS);
}

half HoShadowsLoadAdditional(int sourceIndex, uint2 pixel, bool receiveAdditional)
{
    UNITY_BRANCH if (!receiveAdditional || (uint)sourceIndex >= 256u)
        return 1.0h;
    UNITY_BRANCH if (_HoShadowsRayTracedActive != 0)
    {
        int raySlot = (int)_HoShadowsRayTracedSlots[sourceIndex >> 2][sourceIndex & 3];
        half cast;
        if (HoShadowsTryRayTraced(raySlot, pixel, cast))
            return cast;
    }
    int slot = (int)_HoShadowsAdditionalSlots[sourceIndex >> 2][sourceIndex & 3] - 1;
    UNITY_BRANCH if (slot < 0)
        return 1.0h;
    return saturate(LOAD_TEXTURE2D_ARRAY(_HoShadowsAdditionalVisibility, pixel, slot).r);
}

int HoShadowsAdditionalShaderIndex(uint loopIndex)
{
#if USE_CLUSTER_LIGHT_LOOP
    return (int)loopIndex;
#else
    return GetPerObjectLightIndex(loopIndex);
#endif
}

Light HoShadowsEvaluateAdditionalLight(int sourceIndex, float3 positionWS, half4 shadowMask, half realtime)
{
    Light light = GetAdditionalPerObjectLight(sourceIndex, positionWS);
    half baked = 1.0h;
#if defined(CALCULATE_BAKED_SHADOWS)
    #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
        half4 occlusionProbeChannels = _AdditionalLightsBuffer[sourceIndex].occlusionProbeChannels;
    #else
        half4 occlusionProbeChannels = _AdditionalLightsOcclusionProbes[sourceIndex];
    #endif
    half4 shadowParams = GetAdditionalLightShadowParams(sourceIndex);
    #if !defined(ADDITIONAL_LIGHT_CALCULATE_SHADOWS)
        shadowParams.x = 1.0h;
    #endif
    baked = BakedShadow(shadowMask, occlusionProbeChannels, shadowParams);
#endif
    half fade = 1.0h;
#if defined(ADDITIONAL_LIGHT_CALCULATE_SHADOWS)
    fade = GetAdditionalLightShadowFade(positionWS);
#endif
    light.shadowAttenuation = MixRealtimeAndBakedShadows(realtime, baked, fade);
#if defined(_LIGHT_COOKIES)
    light.color *= SampleAdditionalLightCookie(sourceIndex, positionWS);
#endif
    return light;
}

Light HoShadowsGetAdditionalLight(uint loopIndex, uint2 pixel, float3 positionWS,
    half4 shadowMask, bool receiveAdditional)
{
    int sourceIndex = HoShadowsAdditionalShaderIndex(loopIndex);
    half realtime = HoShadowsLoadAdditional(sourceIndex, pixel, receiveAdditional);
    return HoShadowsEvaluateAdditionalLight(sourceIndex, positionWS, shadowMask, realtime);
}

#endif
