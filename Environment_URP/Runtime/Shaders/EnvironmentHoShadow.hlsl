#ifndef HO_ENVIRONMENT_URP_HO_SHADOW_INCLUDED
#define HO_ENVIRONMENT_URP_HO_SHADOW_INCLUDED

#if defined(HO_URP_SCREEN_SHADOW_ABI) && HO_URP_SCREEN_SHADOW_ABI == 1 && !defined(_SURFACE_TYPE_TRANSPARENT)
#define HO_ENVIRONMENT_SCREEN_SHADOW_RECEIVER
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowsScreenReceiver.hlsl"
#else
float EnvironmentShadowResponseVisibility(InputData data,half4 shadowMask)
{
    half4 parameters = GetMainLightShadowParams();
    float realtime = 1.0;
    float fade = 1.0;
    // Use the pipeline texture so the caller can apply global and per-band
    // reception in a defined order without multiplying visibility twice.
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    float4 shadowCoord = TransformWorldToShadowCoord(data.positionWS);
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
    realtime = SampleScreenSpaceShadowmap(shadowCoord);
    #else
    realtime = SampleShadowmap(TEXTURE2D_ARGS(_MainLightShadowmapTexture,sampler_LinearClampCompare),
        shadowCoord,GetMainLightShadowSamplingData(),parameters,false);
    #endif
    fade = GetMainLightShadowFade(data.positionWS);
#endif
    float baked = 1.0;
#if defined(CALCULATE_BAKED_SHADOWS)
    baked = BakedShadow(shadowMask,_MainLightOcclusionProbes,parameters);
#endif
    return saturate(MixRealtimeAndBakedShadows(realtime,baked,fade));
}

#endif
#endif
