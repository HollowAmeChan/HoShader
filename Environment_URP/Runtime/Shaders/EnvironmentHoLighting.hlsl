#ifndef HO_ENVIRONMENT_URP_HO_LIGHTING_INCLUDED
#define HO_ENVIRONMENT_URP_HO_LIGHTING_INCLUDED

TEXTURE2D_X(_HoAOTexture);
float _HoAOAvailable;

TEXTURE2D(_LILPBRPlanarReflectionTexture);
float4 _LILPBRPlanarReflectionParams;

half EnvironmentPlanarSmoothnessWeight(half smoothness, half minimumSmoothness)
{
    if (minimumSmoothness >= 1.0)
        return step(1.0, smoothness);

    return saturate((smoothness - minimumSmoothness) / (1.0 - minimumSmoothness));
}

half3 EnvironmentSamplePlanarRadiance(InputData inputData, EnvironmentSurface surface, BRDFData brdf)
{
    UNITY_BRANCH
    if (_UsePlanarReflection <= 0.5 || _PlanarReflectionStrength <= 0.0 || _LILPBRPlanarReflectionParams.x <= 0.5)
        return 0.0h;

    half smoothnessWeight = EnvironmentPlanarSmoothnessWeight(surface.material.smoothness, saturate(_PlanarReflectionMinSmoothness));
    if (smoothnessWeight <= 0.0h)
        return 0.0h;

    float2 uv = inputData.normalizedScreenSpaceUV;
    if (_PlanarReflectionFlipY > 0.5)
        uv.y = 1.0 - uv.y;
    if (any(uv < 0.0) || any(uv > 1.0))
        return 0.0h;

    float2 distanceToEdge = min(uv, 1.0 - uv);
    half edgeWeight = _PlanarReflectionEdgeFade > 0.0
        ? saturate(min(distanceToEdge.x, distanceToEdge.y) * _PlanarReflectionEdgeFade)
        : 1.0h;
    half distanceWeight = 1.0h;
    if (_PlanarReflectionFadeEnd > _PlanarReflectionFadeStart)
    {
        float viewDistance = distance(_WorldSpaceCameraPos, inputData.positionWS);
        distanceWeight = 1.0 - smoothstep(_PlanarReflectionFadeStart, _PlanarReflectionFadeEnd, viewDistance);
    }

    half weight = saturate(_PlanarReflectionStrength * _PlanarReflectionTint.a * smoothnessWeight * edgeWeight * distanceWeight);
    float mip = brdf.perceptualRoughness * max(_LILPBRPlanarReflectionParams.w, 0.0);
    half3 radiance = SAMPLE_TEXTURE2D_LOD(_LILPBRPlanarReflectionTexture, sampler_LinearClamp, uv, mip).rgb;
    return radiance * _PlanarReflectionTint.rgb * weight;
}

void EnvironmentAdjustHoIndirect(InputData inputData, EnvironmentSurface surface, BRDFData brdf,
    inout half3 specularRadiance, inout half3 occlusion)
{
#if !defined(_ENVIRONMENT_DIFFUSE_AO)
    UNITY_BRANCH
    if (_UseRealtimeAO > 0.5 && _HoAOAvailable > 0.5 && _RealtimeAOStrength > 0.0)
    {
        float2 uv = UnityStereoTransformScreenSpaceTex(inputData.normalizedScreenSpaceUV);
        half visibility = SAMPLE_TEXTURE2D_X(_HoAOTexture, sampler_LinearClamp, uv).r;
        occlusion = min(occlusion, lerp(1.0h, visibility, saturate(_RealtimeAOStrength)));
    }
#endif

    specularRadiance += EnvironmentSamplePlanarRadiance(inputData, surface, brdf);
}

#if defined(_ENVIRONMENT_DIFFUSE_AO)
half3 EnvironmentDiffuseAODarkening(InputData inputData)
{
    UNITY_BRANCH
    if (_UseRealtimeAO <= 0.5h || _RealtimeAOStrength <= 0.0h || _HoAOAvailable <= 0.5)
        return 1.0h;

    float2 uv = UnityStereoTransformScreenSpaceTex(inputData.normalizedScreenSpaceUV);
    float visibility = SAMPLE_TEXTURE2D_X(_HoAOTexture, sampler_LinearClamp, uv).r;
    float contrast = _RealtimeAOContrast > 0.0 ? _RealtimeAOContrast : 1.0;
    visibility = saturate((visibility - 0.5) * contrast + 0.5 - _RealtimeAOLevel);
    return lerp(1.0h, _RealtimeAOTint.rgb, (1.0 - visibility) * saturate(_RealtimeAOStrength));
}
#endif

#endif
