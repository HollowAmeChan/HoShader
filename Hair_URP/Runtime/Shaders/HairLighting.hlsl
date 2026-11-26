#ifndef HOSHADER_HAIR_LIGHTING_INCLUDED
#define HOSHADER_HAIR_LIGHTING_INCLUDED

#include "HairSurface.hlsl"
#include "HairPbr.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

TEXTURE2D(_ShadowRamp);
SAMPLER(sampler_ShadowRamp);
float4 _ShadowRamp_TexelSize;

half3 EvaluateHairDirectDiffuse(half normalDotLight, Light light)
{
    half coordinate = saturate(normalDotLight * 0.5h + 0.5h);
    half4 ramp = SAMPLE_TEXTURE2D_LOD(_ShadowRamp, sampler_ShadowRamp, float2(coordinate, 0.5), 0.0);
    half lightWeight = saturate(ramp.a * lerp(1.0h, light.shadowAttenuation, _ReceiveShadowStrength));
    half3 diffuse = lerp(ramp.rgb * _ShadowFloor, 1.0h, lightWeight);
    return diffuse * light.color * (light.distanceAttenuation * _MainLightStrength);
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

half3 EvaluateHairHighlights(HairSurfaceFrame surface, HairPbrData data, Light light, float3 viewDirection)
{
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
    half primaryWeight = primary * _PrimaryHighlightStrength;
    half secondaryWeight = secondary * _SecondaryHighlightStrength * data.secondaryWeight * (1.0h - saturate(primaryWeight));
    half3 highlights = primaryWeight * _PrimaryHighlightColor.rgb + secondaryWeight * _SecondaryHighlightColor.rgb;
    half visibility = saturate(dot(normal, light.direction)) * lerp(1.0h, light.shadowAttenuation, _ReceiveShadowStrength);
    return highlights * light.color * (visibility * light.distanceAttenuation * _MainLightStrength);
}

half3 EvaluateHairAdditionalLight(float3 normal, Light light)
{
    half diffuse = saturate(dot(normal, light.direction));
    half visibility = lerp(1.0h, light.shadowAttenuation, _ReceiveShadowStrength);
    return light.color * (diffuse * visibility * light.distanceAttenuation);
}

half3 EvaluateHairAdditionalLights(HairSurfaceVaryings surface, float3 normal)
{
    half3 result = 0;
#if defined(_ADDITIONAL_LIGHTS)
    [branch] if (_AdditionalLightStrength > 0.0h)
    {
        // The URP cluster iterator reads these fields by name.
        InputData inputData = (InputData)0;
        inputData.positionWS = surface.positionWS;
        inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(surface.positionCS);
        half4 noBakedShadow = 1.0h;
        #if USE_CLUSTER_LIGHT_LOOP
        UNITY_LOOP for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
        {
            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
            Light light = GetAdditionalLight(lightIndex, surface.positionWS, noBakedShadow);
            result += EvaluateHairAdditionalLight(normal, light);
        }
        #endif
        uint lightCount = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(lightCount)
            Light light = GetAdditionalLight(lightIndex, surface.positionWS, noBakedShadow);
            result += EvaluateHairAdditionalLight(normal, light);
        LIGHT_LOOP_END
    }
#elif defined(_ADDITIONAL_LIGHTS_VERTEX)
    result = surface.vertexLights;
#endif
    return result * _AdditionalLightStrength;
}

#endif
