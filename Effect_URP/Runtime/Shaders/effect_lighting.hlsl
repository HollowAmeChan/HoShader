#ifndef HO_EFFECT_LIGHTING_INCLUDED
#define HO_EFFECT_LIGHTING_INCLUDED
#include "effect_layers.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float EffectBand(float value, float border, float blur)
{
    float softness = max(blur*0.5, max(fwidth(value)*0.5,0.0001));
    return smoothstep(border-softness,border+softness,value);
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
    if(_UseShadow < 0.5) return baseColor;
    float2 uv = EffectUV(s,_LightingUV);
    float ao = lerp(1,EFFECT_SAMPLE_ST(_AOMap,uv).r,_AOStrength);
    float borderOffset = (EFFECT_SAMPLE_ST(_ShadowBorderMask,uv).r-0.5)*_ShadowBorderMaskStrength;
    float halfLambert = saturate(dot(normalize(s.normalWS),lightDir)*0.5+0.5);
    float first = EffectBand(halfLambert*ao*lerp(1,shadow,_ReceiveShadow),_ShadowBorder+borderOffset,_ShadowBlur);
    float second = EffectBand(halfLambert*ao*lerp(1,shadow,_Shadow2Receive),min(_Shadow2Border,_ShadowBorder)+borderOffset,_Shadow2Blur);
    float third = EffectBand(halfLambert*ao*lerp(1,shadow,_Shadow3Receive),min(_Shadow3Border,min(_Shadow2Border,_ShadowBorder))+borderOffset,_Shadow3Blur);
    float3 brightColor = _BrightColor.rgb*EFFECT_SAMPLE_ST(_BrightColorTex,uv).rgb;
    float3 firstColor = _ShadowColor.rgb*EFFECT_SAMPLE_ST(_ShadowColorTex,uv).rgb;
    float3 secondColor = _Shadow2Color.rgb*EFFECT_SAMPLE_ST(_Shadow2ColorTex,uv).rgb;
    // Each shadow colour's alpha controls its strength, as in lilToon's shadow slots.
    float3 shade = lerp(brightColor,firstColor,(1-first)*saturate(_ShadowColor.a));
    shade = lerp(shade,secondColor,(1-second)*saturate(_Shadow2Color.a));
    if(_Shadow3Color.a > 0)
    {
        float3 thirdColor = _Shadow3Color.rgb*EFFECT_SAMPLE_ST(_Shadow3ColorTex,uv).rgb;
        shade = lerp(shade,thirdColor,(1-third)*saturate(_Shadow3Color.a));
    }
    float strength = saturate(_UseShadow*_ShadowStrength*EFFECT_SAMPLE_ST(_ShadowMask,uv).r);
    float3 blended = EffectShadowBlend(baseColor,shade);
    float3 result = lerp(baseColor,blended,strength);
    float rawAO = EFFECT_SAMPLE_ST(_AOMap,uv).r;
    return result*lerp(1,rawAO,_AODarken*_UseShadow);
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
