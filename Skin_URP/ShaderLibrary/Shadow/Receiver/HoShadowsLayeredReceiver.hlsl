#ifndef HO_SHADOWS_LAYERED_RECEIVER_INCLUDED
#define HO_SHADOWS_LAYERED_RECEIVER_INCLUDED

#include "HoShadowsScreenReceiver.hlsl"

#if defined(HO_CLOTH_OIT_SHADOW_RECEIVER)
#define HO_LAYER_SHADOW(name) _HoShadowsOit##name
#elif defined(HO_EARLY_TRANSPARENT_SHADOW_RECEIVER)
#define HO_LAYER_SHADOW(name) _HoShadowsEarlyLayer##name
#else
#define HO_LAYER_SHADOW(name) _HoShadowsLayer##name
#endif

Texture2D<uint2> HO_LAYER_SHADOW(Surface0);
Texture2D<uint2> HO_LAYER_SHADOW(Surface1);
TEXTURE2D(HO_LAYER_SHADOW(Visibility0));
TEXTURE2D(HO_LAYER_SHADOW(Visibility1));
TEXTURE2D_ARRAY(HO_LAYER_SHADOW(AdditionalVisibility));
int HO_LAYER_SHADOW(Active);
int HO_LAYER_SHADOW(AdditionalActive);
float4 HO_LAYER_SHADOW(AdditionalSlots)[64];

bool HoShadowsMatchesLayer(uint2 surface, uint owner, float eyeDepth)
{
    uint storedOwner = surface.y & 65535u;
#if defined(HO_CLOTH_OIT_SHADOW_RECEIVER)
    // OIT keeps registered packets occupied even if their coverage rounds to zero.
    bool valid = storedOwner >= 256u;
#else
    // Coverage distinguishes an empty packet from a valid anonymous surface.
    bool valid = (surface.y >> 16u) != 0u;
#endif
    return valid && storedOwner == owner
        && abs(HoShadowsLinearEyeDepth(asfloat(surface.x)) - eyeDepth) <= max(0.001, abs(eyeDepth) * 0.00001);
}

int HoShadowsFindLayer(float4 positionCS)
{
    uint owner = HoRendererIdentity();
#if defined(HO_CLOTH_OIT_SHADOW_RECEIVER)
    if (owner < 256u)
        return -1;
#else
    owner = owner < 256u ? 0u : owner;
#endif
    UNITY_BRANCH if (HO_LAYER_SHADOW(Active) == 0
        || any(positionCS.xy < 0.0) || any(positionCS.xy >= _ScaledScreenParams.xy))
        return -1;

    uint2 pixel = (uint2)positionCS.xy;
    float eyeDepth = HoShadowsLinearEyeDepth(positionCS.z);
    bool first = HoShadowsMatchesLayer(LOAD_TEXTURE2D(HO_LAYER_SHADOW(Surface0), pixel), owner, eyeDepth);
    bool second = HoShadowsMatchesLayer(LOAD_TEXTURE2D(HO_LAYER_SHADOW(Surface1), pixel), owner, eyeDepth);
    return first == second ? -1 : first ? 0 : 1;
}

HoShadowsMainSample HoShadowsLoadLayerMain(float4 positionCS)
{
    HoShadowsMainSample result;
    result.realtime = 1.0h;
    result.characterCast = 1.0h;
    result.characterBlend = 0.0h;
    result.realtimeValid = false;
    int layer = HoShadowsFindLayer(positionCS);
    UNITY_BRANCH if (layer < 0)
        return result;

    uint2 pixel = (uint2)positionCS.xy;
    half4 source = layer == 0 ? LOAD_TEXTURE2D(HO_LAYER_SHADOW(Visibility0), pixel) : LOAD_TEXTURE2D(HO_LAYER_SHADOW(Visibility1), pixel);
    result.realtime = source.r;
    if (HoRendererIdentity() >= 256u)
    {
        result.characterCast = source.g;
        result.characterBlend = source.b;
    }
    result.realtimeValid = source.a > 0.5;
    return result;
}

half HoShadowsLoadLayerAdditional(int sourceIndex, uint2 pixel, int layer)
{
    UNITY_BRANCH if (layer < 0 || HO_LAYER_SHADOW(AdditionalActive) == 0 || (uint)sourceIndex >= 256u)
        return 1.0h;
    int slot = (int)HO_LAYER_SHADOW(AdditionalSlots)[sourceIndex >> 2][sourceIndex & 3] - 1;
    UNITY_BRANCH if (slot < 0)
        return 1.0h;
    return saturate(LOAD_TEXTURE2D_ARRAY(HO_LAYER_SHADOW(AdditionalVisibility), pixel, slot * 2 + layer).r);
}

bool HoShadowsHaveLayerAdditional()
{
    return HO_LAYER_SHADOW(AdditionalActive) != 0;
}

#undef HO_LAYER_SHADOW
#endif
