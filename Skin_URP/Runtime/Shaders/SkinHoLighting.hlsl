#ifndef HOSHADER_SKIN_HO_LIGHTING_INCLUDED
#define HOSHADER_SKIN_HO_LIGHTING_INCLUDED

#if defined(HO_URP_SCREEN_SHADOW_ABI) && HO_URP_SCREEN_SHADOW_ABI >= 1
#if defined(HOSHADER_SKIN_HO_CAPTURE) || defined(HOSHADER_EYE_HO_CAPTURE)
#define HO_SKIN_CAPTURE_SCREEN_RECEIVER
#elif defined(HO_EYE_FORWARD_SCREEN_RECEIVER) && defined(_SURFACE_TYPE_TRANSPARENT) \
    && (defined(_EYE_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE) || defined(_EYE_TRANSPARENT_SCREEN_SHADOW_SURFACE))
#define HO_SKIN_LAYERED_SCREEN_RECEIVER
#endif

#if !defined(_SURFACE_TYPE_TRANSPARENT) || defined(HO_SKIN_CAPTURE_SCREEN_RECEIVER) || defined(HO_SKIN_LAYERED_SCREEN_RECEIVER)
#define HO_SKIN_SCREEN_SHADOW_RECEIVER
#endif
#endif

#if defined(HO_SKIN_SCREEN_SHADOW_RECEIVER)
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowsScreenReceiver.hlsl"
#if defined(HO_SKIN_CAPTURE_SCREEN_RECEIVER)
#include "HoCharacterCaptureScreenShadow.hlsl"
#elif defined(HO_SKIN_LAYERED_SCREEN_RECEIVER)
#if defined(_EYE_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE)
#define HO_EARLY_TRANSPARENT_SHADOW_RECEIVER
#endif
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowsLayeredReceiver.hlsl"
#endif

half SkinHoScreenMainCast(float4 positionCS, float3 positionWS)
{
    if (_UseShadow < 0.5) return 1.0h;
    #if defined(HO_SKIN_CAPTURE_SCREEN_RECEIVER)
    HoShadowsMainSample source = HoShadowsLoadCaptureMain(positionCS);
    return HoShadowsMixCharacterMain(source, HoShadowsMixBakedMain(source, positionWS, unity_ProbesOcclusion));
    #elif defined(HO_SKIN_LAYERED_SCREEN_RECEIVER)
    HoShadowsMainSample source = HoShadowsLoadLayerMain(positionCS);
    return HoShadowsMixCharacterMain(source, HoShadowsMixBakedMain(source, positionWS, unity_ProbesOcclusion));
    #else
    return HoShadowsResolveOpaqueMain(positionCS, positionWS, unity_ProbesOcclusion, true, _HoRPShadowMode >= 1.5);
    #endif
}
#endif

int SkinHoAdditionalScreenLayer(float4 positionCS)
{
#if defined(HO_SKIN_SCREEN_SHADOW_RECEIVER)
    bool receiveAdditional = _UseShadow > 0.5 && _HoRPShadowMode >= 1.5;
    #if defined(HO_SKIN_CAPTURE_SCREEN_RECEIVER)
    return receiveAdditional && _HoShadowsCaptureAdditionalActive != 0 ? HoShadowsFindCaptureSurface(positionCS) : -1;
    #elif defined(HO_SKIN_LAYERED_SCREEN_RECEIVER)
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
#if defined(HO_SKIN_SCREEN_SHADOW_RECEIVER)
    #if defined(HO_SKIN_CAPTURE_SCREEN_RECEIVER)
    int sourceIndex = HoShadowsAdditionalShaderIndex(loopIndex);
    half realtime = HoShadowsLoadCaptureAdditional(sourceIndex, (uint2)positionCS.xy, screenLayer);
    return HoShadowsEvaluateAdditionalLight(sourceIndex, positionWS, shadowMask, realtime);
    #elif defined(HO_SKIN_LAYERED_SCREEN_RECEIVER)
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
