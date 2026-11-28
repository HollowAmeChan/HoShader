#ifndef HO_ENVIRONMENT_URP_LEGACY_PLANAR_INCLUDED
#define HO_ENVIRONMENT_URP_LEGACY_PLANAR_INCLUDED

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

#endif
