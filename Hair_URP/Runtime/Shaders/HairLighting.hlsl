#ifndef HOSHADER_HAIR_LIGHTING_INCLUDED
#define HOSHADER_HAIR_LIGHTING_INCLUDED

#include "HairSurface.hlsl"
#include "HairPbr.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

#include "../../ShaderLibrary/Shadow/HoThreeBandShadow.hlsl"
#include "../../ShaderLibrary/Lighting/HoAdditionalLightResponse.hlsl"
#if defined(HO_URP_SCREEN_SHADOW_ABI) && HO_URP_SCREEN_SHADOW_ABI == 1 && defined(HO_HAIR_FORWARD_SCREEN_RECEIVER)
#if !defined(_SURFACE_TYPE_TRANSPARENT)
#define HO_HAIR_SCREEN_SHADOW_RECEIVER
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowsScreenReceiver.hlsl"
#elif defined(_HAIR_TRANSPARENT_SCREEN_SHADOW_SURFACE) || defined(_HAIR_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE)
#define HO_HAIR_SCREEN_SHADOW_RECEIVER
#define HO_HAIR_LAYERED_SCREEN_SHADOW
#if defined(_HAIR_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE)
#define HO_EARLY_TRANSPARENT_SHADOW_RECEIVER
#endif
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowsLayeredReceiver.hlsl"
#endif
#endif

half3 EvaluateHairDirectDiffuse(HairSurfaceFrame surface, Light light, half3 baseColor,
    float aoVisibility, float2 rawUV, float faceSign, half3 ambient)
{
#if defined(_LIGHT_LAYERS)
    if (!IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer())) return 0.0h;
#endif
    if (_UseShadow < 0.5)
    {
        return baseColor * light.color * light.distanceAttenuation;
    }
    float2 uv = TRANSFORM_TEX(rawUV,_BaseMap);
    return HoEvaluateThreeBandShadow(baseColor,
        HoThreeBandCoordinates(surface.meshNormalWS,surface.normalWS,light.direction),
        lerp(1.0h,light.shadowAttenuation,saturate(_ReceiveShadowStrength)),aoVisibility.xxx,light.color,ambient,faceSign,
        SAMPLE_TEXTURE2D(_ShadowStrengthMask,sampler_LinearRepeat,uv).r,
        SAMPLE_TEXTURE2D(_ShadowReceiveMask,sampler_BaseMap,uv).r,
        SAMPLE_TEXTURE2D(_ShadowColorTex,sampler_BaseMap,uv),
        SAMPLE_TEXTURE2D(_Shadow2ndColorTex,sampler_BaseMap,uv),
        SAMPLE_TEXTURE2D(_Shadow3rdColorTex,sampler_BaseMap,uv)) * light.distanceAttenuation;
}

float EvaluateHairLobe(float3 direction, float3 normal, float3 halfDirection, float shift, float width)
{
    float3 shifted = normalize(direction + normal * shift);
    float aligned = dot(shifted, halfDirection);
    // Width is the absolute strand/half-vector dot product at half intensity.
    width = clamp(width, 0.02, 0.6);
    float exponent = -1.0 / log2(1.0 - width * width);
    return pow(saturate(1.0 - aligned * aligned), exponent);
}

half3 EvaluateHairHighlights(HairSurfaceFrame surface, HairPbrData data, Light light, float3 viewDirection, half strength)
{
#if defined(_LIGHT_LAYERS)
    if (!IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer())) return 0.0h;
#endif
    float3 normal = SafeNormalize(lerp(surface.meshNormalWS, surface.normalWS, _SpecularNormalStrength));
    float3 strand = surface.tangentWS * data.direction.x + surface.bitangentWS * data.direction.y;
    strand -= normal * dot(strand, normal);
    float3 halfDirection = light.direction + viewDirection;
    if (dot(strand, strand) < 1e-8 || dot(halfDirection, halfDirection) < 1e-8)
        return 0.0h;

    strand = normalize(strand);
    halfDirection = normalize(halfDirection);
    half primary = EvaluateHairLobe(strand, normal, halfDirection, _PrimaryHighlightShift + data.shift, _PrimaryHighlightWidth);
    half secondary = EvaluateHairLobe(strand, normal, halfDirection, _SecondaryHighlightShift + data.shift, _SecondaryHighlightWidth);
    half primaryWeight = primary * _PrimaryHighlightStrength * data.primaryMask;
    half secondaryWeight = secondary * _SecondaryHighlightStrength * data.secondaryWeight * (1.0h - saturate(primaryWeight));
    half3 highlights = primaryWeight * _PrimaryHighlightColor.rgb + secondaryWeight * _SecondaryHighlightColor.rgb;
    half visibility = saturate(dot(normal, light.direction)) * lerp(1.0h, light.shadowAttenuation, _UseShadow > 0.5 ? _ReceiveShadowStrength : 0.0h);
    return highlights * light.color * (visibility * light.distanceAttenuation * strength);
}

Light ResolveHairAdditionalLight(uint lightIndex, HairSurfaceVaryings surface, half4 shadowMask, int screenLayer)
{
#if defined(HO_HAIR_LAYERED_SCREEN_SHADOW)
    int sourceIndex = HoShadowsAdditionalShaderIndex(lightIndex);
    half realtime = HoShadowsLoadLayerAdditional(sourceIndex, (uint2)surface.positionCS.xy, screenLayer);
    return HoShadowsEvaluateAdditionalLight(sourceIndex, surface.positionWS, shadowMask, realtime);
#elif defined(HO_HAIR_SCREEN_SHADOW_RECEIVER)
    return HoShadowsGetAdditionalLight(lightIndex, (uint2)surface.positionCS.xy, surface.positionWS, shadowMask, screenLayer >= 0);
#else
    return GetAdditionalLight(lightIndex, surface.positionWS, shadowMask);
#endif
}

half3 EvaluateHairAdditionalLights(HairSurfaceVaryings surface, HairSurfaceFrame frame, half3 baseColor,
    float aoVisibility, half3 ambient, float faceSign, HairPbrData pbr, float3 viewDirection, half specular)
{
    half3 result = 0;
    int screenLayer = -1;
#if defined(HO_HAIR_SCREEN_SHADOW_RECEIVER) && (defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX))
    bool receiveAdditional = _UseShadow > 0.5 && _ReceiveShadowStrength > 0.0h && _HoRPShadowMode >= 1.5h;
    #if defined(HO_HAIR_LAYERED_SCREEN_SHADOW)
    if (receiveAdditional && HoShadowsHaveLayerAdditional())
        screenLayer = HoShadowsFindLayer(surface.positionCS);
    #else
    screenLayer = HoShadowsAcceptAdditionalSurface(surface.positionCS, receiveAdditional) ? 0 : -1;
    #endif
#endif
#if defined(_ADDITIONAL_LIGHTS)
    [branch] if (_AdditionalLightStrength > 0.0h)
    {
        // The URP cluster iterator reads these fields by name.
        InputData inputData = (InputData)0;
        inputData.positionWS = surface.positionWS;
        inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(surface.positionCS);
        half4 shadowMask = unity_ProbesOcclusion;
        #if USE_CLUSTER_LIGHT_LOOP
        UNITY_LOOP for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
        {
            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
            Light light = ResolveHairAdditionalLight(lightIndex, surface, shadowMask, screenLayer);
            light.color = HoAdditionalLightColor(light.color, _AdditionalLightSaturation);
            result += EvaluateHairDirectDiffuse(frame,light,baseColor,aoVisibility,surface.uv,faceSign,ambient);
            UNITY_BRANCH if (specular > 0.0h)
                result += EvaluateHairHighlights(frame, pbr, light, viewDirection, specular);
        }
        #endif
        uint lightCount = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(lightCount)
            Light light = ResolveHairAdditionalLight(lightIndex, surface, shadowMask, screenLayer);
            light.color = HoAdditionalLightColor(light.color, _AdditionalLightSaturation);
            result += EvaluateHairDirectDiffuse(frame,light,baseColor,aoVisibility,surface.uv,faceSign,ambient);
            UNITY_BRANCH if (specular > 0.0h)
                result += EvaluateHairHighlights(frame, pbr, light, viewDirection, specular);
        LIGHT_LOOP_END
    }
#elif defined(_ADDITIONAL_LIGHTS_VERTEX)
    // Keep per-light evaluation in vertex-light mode: a vertex Lambert aggregate
    // cannot represent either neutral shadow-off diffuse or per-band normal maps.
    uint lightCount = GetAdditionalLightsCount();
    for (uint lightIndex=0; lightIndex<lightCount; ++lightIndex)
    {
        Light light = ResolveHairAdditionalLight(lightIndex,surface,unity_ProbesOcclusion,screenLayer);
        light.color = HoAdditionalLightColor(light.color, _AdditionalLightSaturation);
        result += EvaluateHairDirectDiffuse(frame,light,baseColor,aoVisibility,surface.uv,faceSign,ambient);
    }
#endif
    return HoLimitAdditionalLight(result * _AdditionalLightStrength, _AdditionalLightLimit);
}

#endif
