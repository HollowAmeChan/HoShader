#ifndef HO_EFFECT_LIGHTING_INCLUDED
#define HO_EFFECT_LIGHTING_INCLUDED
#include "effect_layers.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

#include "../../ShaderLibrary/Shadow/HoThreeBandShadow.hlsl"
#include "../../ShaderLibrary/Lighting/HoAdditionalLightResponse.hlsl"

#if defined(HO_URP_SCREEN_SHADOW_ABI) && HO_URP_SCREEN_SHADOW_ABI == 1 && !defined(EFFECT_OUTLINE) && defined(_EFFECT_SCREEN_SHADOW_SURFACE)
    #define HO_EFFECT_SCREEN_SHADOW_RECEIVER
    #include "../../ShaderLibrary/Shadow/Receiver/HoShadowsScreenReceiver.hlsl"
#endif

float EffectAOVisibility(EffectSurface s)
{
    return lerp(1.0, saturate(EFFECT_SAMPLE_ST(_AOMap,EffectUV(s,_LightingUV)).r), saturate(_AOStrength));
}
float3 EffectThreeBand(float3 albedo, EffectSurface s, float3 lightDir, float castVisibility,
    float3 lightColor, float faceSign)
{
    if (_UseShadow < 0.5) return albedo*lightColor;
    float2 uv = EffectUV(s,_LightingUV);
    float3 coordinates = HoThreeBandCoordinates(s.normalWS,s.normalWS,lightDir);
    float3 indirect = 0.0;
    // The public lighting composition remains outside this shadow module. Only the
    // explicit shadow environment control needs an independent ambient colour.
    if (_ShadowEnvStrength > 0.0) indirect = max(SampleSHPixel(0,s.normalWS),0.0) * _AmbientStrength;
    return HoEvaluateThreeBandShadow(albedo,coordinates,castVisibility,
        EffectAOVisibility(s).xxx,lightColor,indirect,faceSign,
        SAMPLE_TEXTURE2D(_ShadowStrengthMask,sampler_LinearRepeat,uv).r,SAMPLE_TEXTURE2D(_ShadowReceiveMask,sampler_LinearRepeat,uv).r,
        SAMPLE_TEXTURE2D(_ShadowColorTex,sampler_LinearRepeat,uv),SAMPLE_TEXTURE2D(_Shadow2ndColorTex,sampler_LinearRepeat,uv),SAMPLE_TEXTURE2D(_Shadow3rdColorTex,sampler_LinearRepeat,uv));
}
float3 EffectToon(float3 albedo, EffectSurface s, float3 lightDir, float castVisibility, float faceSign)
{
    float3 shaded = EffectThreeBand(albedo,s,lightDir,castVisibility,1.0,faceSign);
    return shaded * HoAODarkening(EffectAOVisibility(s).xxx,0.0,_AODarken,1.0);
}
// MatCap/Rim shadow masks consume the first-band visibility, not a removed LUT alpha.
float EffectFirstBandVisibility(EffectSurface s, float3 lightDir, float castVisibility, float faceSign)
{
    if (_UseShadow < 0.5) return 1.0;
    float2 uv = EffectUV(s,_LightingUV);
    float coordinate = HoThreeBandCoordinates(s.normalWS,s.normalWS,lightDir).x;
    coordinate *= lerp(1.0,saturate(castVisibility),_ShadowReceive * SAMPLE_TEXTURE2D(_ShadowReceiveMask,sampler_LinearRepeat,uv).r);
    coordinate *= lerp(1.0,EffectAOVisibility(s),_ShadowAOInfluence);
    float visibility = HoThreeBandToon(coordinate,_ShadowBorder,_ShadowBlur,0.0);
    visibility *= faceSign < 0.0 ? 1.0-_BackfaceForceShadow : 1.0;
    float strength = _ShadowStrength;
#if defined(UNITY_COLORSPACE_GAMMA) || defined(LIL_COLORSPACE_GAMMA)
    strength = strength * (strength * (strength * 0.305306011 + 0.682171111) + 0.012522878);
#endif
    return lerp(1.0,visibility,strength * SAMPLE_TEXTURE2D(_ShadowStrengthMask,sampler_LinearRepeat,uv).r);
}

bool EffectMatchesLightLayer(Light light)
{
    #if defined(_LIGHT_LAYERS)
        return IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer());
    #else
        return true;
    #endif
}

Light EffectMainLight(EffectSurface s, float4 positionCS)
{
#if defined(HO_EFFECT_SCREEN_SHADOW_RECEIVER)
    Light light = HoShadowsMainLightWithoutShadow(s.positionWS);
    if (_UseShadow > 0.5)
        light.shadowAttenuation = HoShadowsResolveOpaqueMain(positionCS, s.positionWS, 1, true, _HoRPShadowMode >= 1.5);
#else
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
        float4 shadowCoord = s.screenPos;
    #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
        float4 shadowCoord = TransformWorldToShadowCoord(s.positionWS);
    #else
        float4 shadowCoord = 0;
    #endif
    Light light = GetMainLight(shadowCoord, s.positionWS, 1);
#endif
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

float3 EffectLightColor(EffectSurface s, float2 positionSS, Light mainLight)
{
    #if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
        float3 ambient = SampleProbeVolumePixel(0, GetAbsolutePositionWS(s.positionWS), s.normalWS,
            GetWorldSpaceNormalizeViewDir(s.positionWS), positionSS);
    #else
        float3 ambient = SampleSHPixel(0, s.normalWS);
    #endif
    return clamp(ambient*_AmbientStrength + mainLight.color, _LightMin,_LightMax);
}

struct EffectAdditionalLighting
{
    float3 surface;
    float3 matcap;
    float3 matcapUnshadowed;
};

#if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
void EffectAccumulateAdditionalLight(Light light, EffectSurface s, float3 albedo, float faceSign,
    bool surfaceEnabled, bool matcapEnabled, inout EffectAdditionalLighting result)
{
    if(!EffectMatchesLightLayer(light)) return;
    light.color = HoAdditionalLightColor(light.color, _AdditionalLightSaturation);
    if (surfaceEnabled)
    {
        float3 shaded = albedo * light.color;
        if (_UseShadow > 0.5)
        {
            #if defined(EFFECT_OUTLINE)
                // Surface Shadow remains the shell's independent band control.
                if (_OutlineShadow > 0)
                    shaded = lerp(shaded,EffectThreeBand(albedo,s,light.direction,light.shadowAttenuation,light.color,faceSign),_OutlineShadow);
            #else
                shaded = EffectThreeBand(albedo,s,light.direction,light.shadowAttenuation,light.color,faceSign);
            #endif
        }
        result.surface += shaded * light.distanceAttenuation;
    }
    #if defined(_EFFECT_MATCAP) && !defined(EFFECT_OUTLINE)
        if (matcapEnabled)
        {
            float3 radiance = light.color * light.distanceAttenuation;
            float visibility = 1;
            if (_MatCapShadowMask > 0)
                visibility = lerp(1,EffectFirstBandVisibility(s,light.direction,light.shadowAttenuation,faceSign),_MatCapShadowMask);
            result.matcap += radiance * visibility;
            result.matcapUnshadowed += radiance;
        }
    #endif
}

Light EffectAdditionalLight(uint lightIndex, float4 positionCS, float3 positionWS, bool receiveScreenShadow)
{
#if defined(HO_EFFECT_SCREEN_SHADOW_RECEIVER)
    return HoShadowsGetAdditionalLight(lightIndex, (uint2)positionCS.xy, positionWS, 1, receiveScreenShadow);
#else
    return GetAdditionalLight(lightIndex, positionWS, 1);
#endif
}

EffectAdditionalLighting EffectAdditionalPixelLights(EffectSurface s, float4 positionCS, float3 albedo,
    float faceSign, bool surfaceEnabled, bool matcapEnabled)
{
    EffectAdditionalLighting result = (EffectAdditionalLighting)0;
    if (_AdditionalLightStrength <= 0 || (!surfaceEnabled && !matcapEnabled)) return result;
    // LIGHT_LOOP_BEGIN reads InputData in Forward+.
    InputData inputData = (InputData)0;
    inputData.positionWS = s.positionWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    bool receiveScreenShadow = false;
    #if defined(HO_EFFECT_SCREEN_SHADOW_RECEIVER)
        receiveScreenShadow = HoShadowsAcceptAdditionalSurface(positionCS, _UseShadow > 0.5 && _HoRPShadowMode >= 1.5);
    #endif
    #if USE_CLUSTER_LIGHT_LOOP
    UNITY_LOOP for(uint lightIndex = 0u; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        EffectAccumulateAdditionalLight(EffectAdditionalLight(lightIndex,positionCS,s.positionWS,receiveScreenShadow),
            s,albedo,faceSign,surfaceEnabled,matcapEnabled,result);
    }
    #endif
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        EffectAccumulateAdditionalLight(EffectAdditionalLight(lightIndex,positionCS,s.positionWS,receiveScreenShadow),
            s,albedo,faceSign,surfaceEnabled,matcapEnabled,result);
    LIGHT_LOOP_END
    return result;
}
#endif
#endif
