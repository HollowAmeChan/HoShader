#ifndef HO_ENVIRONMENT_URP_HO_SHADOW_INCLUDED
#define HO_ENVIRONMENT_URP_HO_SHADOW_INCLUDED

#if defined(_ENVIRONMENT_HO_SHADOWS) && defined(ADDITIONAL_LIGHT_CALCULATE_SHADOWS)
#define HO_SHADOW_CAST_CAPACITY_HIGH 1
#define HO_SHADOW_CAST_MIN_ATTENUATION 0.0
#include "HoShadowReceiver/HoShadowCastSampling.hlsl"
#undef HO_SHADOW_CAST_MIN_ATTENUATION
#undef HO_SHADOW_CAST_CAPACITY_HIGH
#endif

void EnvironmentResolveHoAdditionalShadow(uint loopIndex, InputData inputData, half4 shadowMask, inout Light light)
{
#if defined(_ENVIRONMENT_HO_SHADOWS) && defined(ADDITIONAL_LIGHT_CALCULATE_SHADOWS)
    if (_UseHoShadowCast <= 0.5 || light.distanceAttenuation <= 0.0)
        return;
    #if defined(_LIGHT_LAYERS)
    if (!IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer()))
        return;
    #endif

    #if USE_CLUSTER_LIGHT_LOOP
    int sourceIndex = (int)loopIndex;
    #else
    int sourceIndex = GetPerObjectLightIndex(loopIndex);
    #endif
    if (sourceIndex < 0)
        return;

    float realtimeVisibility;
    if (!HoShadowCastTryGetAdditionalLightAttenuation((uint)sourceIndex, inputData.positionWS, realtimeVisibility))
        return;

    half bakedVisibility = 1.0h;
    #ifdef CALCULATE_BAKED_SHADOWS
        #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
        half4 channels = _AdditionalLightsBuffer[sourceIndex].occlusionProbeChannels;
        #else
        half4 channels = _AdditionalLightsOcclusionProbes[sourceIndex];
        #endif
    bakedVisibility = BakedShadow(shadowMask, channels, GetAdditionalLightShadowParams(sourceIndex));
    #endif

    light.shadowAttenuation = MixRealtimeAndBakedShadows(realtimeVisibility, bakedVisibility,
        GetAdditionalLightShadowFade(inputData.positionWS));
#endif
}

#endif
