#ifndef HO_ENVIRONMENT_URP_HO_SHADOW_INCLUDED
#define HO_ENVIRONMENT_URP_HO_SHADOW_INCLUDED

#if defined(_HO_SHADOWS_SCREEN_PREVIEW) && !defined(_SURFACE_TYPE_TRANSPARENT)
#define HO_ENVIRONMENT_SCREEN_SHADOW_PREVIEW
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowsScreenReceiver.hlsl"
#else
// Raw main visibility is resolved once. Global reception gates the provider;
// each artistic band then applies its own receiver weight.
#define HO_SHADOW_CAST_CAPACITY_HIGH 1
#define HO_SHADOW_CAST_MIN_ATTENUATION 0.0
#define HO_SHADOW_CAST_MIN_RECEIVER_ATTENUATION 0.0
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowCastSampling.hlsl"
#include "../../ShaderLibrary/Shadow/Receiver/HoCharacterShadowSampling.hlsl"
#undef HO_SHADOW_CAST_MIN_ATTENUATION
#undef HO_SHADOW_CAST_MIN_RECEIVER_ATTENUATION
#undef HO_SHADOW_CAST_CAPACITY_HIGH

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
    float visibility = MixRealtimeAndBakedShadows(realtime,baked,fade);
    return saturate(HoCSResolveMainCast(data.positionWS,visibility)*HoShadowCastMainAttenuation(data.positionWS));
}

#endif

void EnvironmentResolveHoAdditionalShadow(uint loopIndex, InputData inputData, half4 shadowMask, inout Light light)
{
#if !defined(HO_ENVIRONMENT_SCREEN_SHADOW_PREVIEW)
    if (_UseShadow < 0.5 || _HoRPShadowMode < 1.5 || light.distanceAttenuation <= 0.0)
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

    // Match the old Main/Full contract: a matched Ho source replaces native
    // visibility without borrowing native shadow-map availability or fade.
    light.shadowAttenuation = realtimeVisibility;
#endif
}

#endif
