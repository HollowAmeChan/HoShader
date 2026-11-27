#ifndef HO_SHADOWS_SCREEN_RECEIVER_INCLUDED
#define HO_SHADOWS_SCREEN_RECEIVER_INCLUDED

#include "HoRendererIdentity.hlsl"

TEXTURE2D_X(_HoShadowsMainVisibility);
TEXTURE2D_X_FLOAT(_HoShadowsSurfaceDepth);
TEXTURE2D_X(_HoShadowsCharacterVisibility);
int _HoShadowsMainActive;
int _HoShadowsCharacterActive;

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

HoShadowsMainSample HoShadowsLoadMain(float4 positionCS, bool receiveCharacter)
{
    HoShadowsMainSample result;
    result.realtime = 1.0h;
    result.characterCast = 1.0h;
    result.characterBlend = 0.0h;
    result.realtimeValid = false;

    bool hasMain = _HoShadowsMainActive != 0;
    bool hasCharacter = receiveCharacter && _HoShadowsCharacterActive != 0;
    if ((!hasMain && !hasCharacter) || any(positionCS.xy < 0.0) || any(positionCS.xy >= _ScaledScreenParams.xy))
        return result;

    uint2 pixel = (uint2)positionCS.xy;
    float deviceDepth = LOAD_TEXTURE2D_X(_HoShadowsSurfaceDepth, pixel).r;
    if (deviceDepth == UNITY_RAW_FAR_CLIP_VALUE)
        return result;

    float surfaceDepth = HoShadowsLinearEyeDepth(deviceDepth);
    float receiverDepth = HoShadowsLinearEyeDepth(positionCS.z);
    if (abs(surfaceDepth - receiverDepth) > max(0.0001, abs(surfaceDepth) * 0.00001))
        return result;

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

#endif
