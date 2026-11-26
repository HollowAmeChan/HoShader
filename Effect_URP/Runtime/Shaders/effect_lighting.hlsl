#ifndef HO_EFFECT_LIGHTING_INCLUDED
#define HO_EFFECT_LIGHTING_INCLUDED
#include "effect_layers.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// RGBA response contract: linear RGB shade, A lit/visibility mask. No band thresholds at runtime.
float EffectShadowCoordinate(EffectSurface s, float3 lightDir, float shadow)
{
    float2 uv = EffectUV(s,_LightingUV);
    float ao = lerp(1,EFFECT_SAMPLE_ST(_AOMap,uv).r,saturate(_AOStrength));
    float offset = (EFFECT_SAMPLE_ST(_ShadowBorderMask,uv).r-0.5)*_ShadowBorderMaskStrength;
    float halfLambert = saturate(dot(normalize(s.normalWS),lightDir)*0.5+0.5);
    return saturate(halfLambert*ao*lerp(1,shadow,saturate(_ReceiveShadow))-offset);
}
float4 EffectShadowResponse(float coordinate)
{
    coordinate = saturate(coordinate);
    if(_HasShadowResponseLUT < 0.5) return float4(lerp(0.5,1.0,coordinate).xxx,coordinate);
    float width = max(_ShadowResponseLUT_TexelSize.z,1.0);
    float2 uv = float2((0.5+coordinate*(width-1.0))/width,0.5);
    return _ShadowResponseLUT.SampleLevel(sampler_LinearClamp,uv,0);
}
float3 EffectShadowBlend(float3 baseColor, float3 shade)
{
    float3 blended = 0;
    if((int)round(_ShadowBlend) == 10)
    {
        // Standard soft light operates on bounded colour; restore the shared HDR peak afterwards.
        float peak = max(1,max(baseColor.r,max(baseColor.g,baseColor.b)));
        blended = float3(SoftLight(baseColor/peak,shade))*peak;
    }
    else blended = ApplyLayerBlend(baseColor,shade,_ShadowBlend);
    return blended;
}
float3 EffectToon(float3 baseColor, EffectSurface s, float3 lightDir, float shadow)
{
    float2 uv = EffectUV(s,_LightingUV);
    float strength = saturate(_ShadowStrength*EFFECT_SAMPLE_ST(_ShadowMask,uv).r);
    float3 result = baseColor;
    if(strength > 0)
    {
        float3 shade = EffectShadowResponse(EffectShadowCoordinate(s,lightDir,shadow)).rgb;
        float3 blended = EffectShadowBlend(baseColor,shade);
        result = lerp(baseColor,blended,strength);
    }
    return result*lerp(1,EFFECT_SAMPLE_ST(_AOMap,uv).r,saturate(_AODarken));
}

bool EffectMatchesLightLayer(Light light)
{
    #if defined(_LIGHT_LAYERS)
        return IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer());
    #else
        return true;
    #endif
}

Light EffectMainLight(EffectSurface s)
{
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
        float4 shadowCoord = s.screenPos;
    #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
        float4 shadowCoord = TransformWorldToShadowCoord(s.positionWS);
    #else
        float4 shadowCoord = 0;
    #endif
    Light light = GetMainLight(shadowCoord, s.positionWS, 1);
    if(!EffectMatchesLightLayer(light) || light.distanceAttenuation <= 0)
    {
        light.direction = 0;
        light.color = 0;
        light.shadowAttenuation = 1;
    }
    return light;
}

float3 EffectLightDirection(Light mainLight)
{
    // URP supplies a nonzero default direction for an absent main light.
    float3 direction = any(_MainLightColor.rgb > 0) ? float3(mainLight.direction) : 0;
    if(dot(direction,direction) < 0.00001) direction = unity_SHAr.xyz + unity_SHAg.xyz + unity_SHAb.xyz;
    if(dot(direction,direction) < 0.00001) direction = float3(0,1,0);
    return normalize(direction);
}

float3 EffectLightColor(EffectSurface s, float2 positionSS, Light mainLight, float3 vertexLight)
{
    #if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
        float3 ambient = SampleProbeVolumePixel(0, GetAbsolutePositionWS(s.positionWS), s.normalWS,
            GetWorldSpaceNormalizeViewDir(s.positionWS), positionSS);
    #else
        float3 ambient = SampleSHPixel(0, s.normalWS);
    #endif
    return clamp(ambient*_AmbientStrength + mainLight.color + vertexLight*_AdditionalLightStrength,_LightMin,_LightMax);
}

#if defined(_ADDITIONAL_LIGHTS) && !defined(EFFECT_OUTLINE)
float3 EffectLambertLight(Light light, float3 normalWS)
{
    if(!EffectMatchesLightLayer(light)) return 0;
    return light.color * (light.distanceAttenuation * light.shadowAttenuation * saturate(dot(normalWS, light.direction)));
}

float3 EffectAdditionalPixelLights(EffectSurface s, float2 normalizedScreenSpaceUV)
{
    // LIGHT_LOOP_BEGIN reads InputData in Forward+.
    InputData inputData = (InputData)0;
    inputData.positionWS = s.positionWS;
    inputData.normalizedScreenSpaceUV = normalizedScreenSpaceUV;
    float3 result = 0;
    #if USE_CLUSTER_LIGHT_LOOP
    UNITY_LOOP for(uint lightIndex = 0u; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        result += EffectLambertLight(GetAdditionalLight(lightIndex, s.positionWS, 1), s.normalWS);
    }
    #endif
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        result += EffectLambertLight(GetAdditionalLight(lightIndex, s.positionWS, 1), s.normalWS);
    LIGHT_LOOP_END
    return result;
}
#endif
#endif
