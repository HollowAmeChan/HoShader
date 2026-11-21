#ifndef HOSHADER_ZZZ_STANDARD_LIGHTING_INCLUDED
#define HOSHADER_ZZZ_STANDARD_LIGHTING_INCLUDED

// Installed 3.3.0 NapAvatarStandard, CharacterToonDeferred fragment Blob 3665.
// Pure local operations only. L, vertex controls and packed actor/global values
// are explicit inputs; these functions do not qualify their external producers.

float ZZZSelectStandardRegionScalar(uint region, float4 region0123, float region4)
{
    if (region == 0u) return region0123.x;
    if (region == 1u) return region0123.y;
    if (region == 2u) return region0123.z;
    if (region == 3u) return region0123.w;
    return region4;
}

float3 ZZZSelectStandardRegionColor(uint region, float3 region0, float3 region1,
    float3 region2, float3 region3, float3 region4)
{
    if (region == 0u) return region0;
    if (region == 1u) return region1;
    if (region == 2u) return region2;
    if (region == 3u) return region3;
    return region4;
}

float ZZZStandardCorrectedNdotL(float3 normalWS, float3 lightDirection, float vertexAlphaWeight)
{
    float ndotl = dot(normalWS, lightDirection);
    float adjustment = min(1.0, 3.0 * lightDirection.y);
    adjustment = -adjustment * 0.5 + normalWS.y;
    adjustment = saturate(1.5 + adjustment);
    float modified = (1.0 + ndotl) * adjustment - 1.0;
    return vertexAlphaWeight * (modified - ndotl) + ndotl;
}

float ZZZStandardDiffuseCoordinate(float decodedDiffuseBias, float correctedNdotL)
{
    return decodedDiffuseBias * 2.0 + correctedNdotL;
}

struct ZZZStandardDiffuseRampWeights
{
    float4 lower; // W0..W3, from the most shadowed side toward the front.
    float3 upper; // W4..W6.
};

ZZZStandardDiffuseRampWeights ZZZStandardDiffuseRamp(float coordinate, float albedoSmoothness)
{
    float smoothness = max(9.99999975e-06, albedoSmoothness);
    float inverseSmoothness = rcp(smoothness);
    // Keep the native MUL / MAD / ADD boundaries distinct. The separate ADD
    // matters near q=-1 when smoothness approaches the native 2/3 singularity.
    precise float3 numerator;
    precise float2 smoothnessOffsets = float2(1.5, 4.5) * smoothness;
    numerator.x = 3.0 * coordinate;
    numerator.yz = mad(coordinate.xx, 3.0, -smoothnessOffsets);
    numerator += float3(3.0, 1.0, -1.0);
    // The native expression has no guard at smoothness=2/3.
    precise float denominator = mad(-smoothness, 3.0, 2.0);
    float3 a = numerator / denominator;
    precise float3 offsets = coordinate.xxx + float3(0.333299994, -0.333299994, -0.333299994);
    float3 b = mad(offsets, inverseSmoothness, float3(0.5, 0.5, -0.5));
    ZZZStandardDiffuseRampWeights weights;
    weights.lower = saturate(float4(1.0 - a.x, min(1.0 - b.x, a.x),
        min(b.x, 1.0 - a.y), min(1.0 - b.y, a.y)));
    weights.upper = saturate(float3(min(1.0 - b.z, b.y), min(b.z, 1.0 - a.z), a.z));
    return weights;
}

float3 ZZZStandardFadeShadowColor(float3 regionColor, float cameraDistance,
    float packedParams0W, float fadeByZ)
{
    float distanceWeight = min(1.0, 0.437249988 * cameraDistance);
    float normalizedWeight = distanceWeight * packedParams0W - distanceWeight;
    float originalWeight = -distanceWeight * packedParams0W + distanceWeight;
    normalizedWeight = normalizedWeight + 1.0;
    originalWeight = originalWeight - 1.0;
    normalizedWeight = fadeByZ * normalizedWeight;
    originalWeight = fadeByZ * originalWeight + 1.0;
    float3 color = regionColor + 6.10351562e-05;
    float average = color.x + color.y;
    average = average + color.z;
    average = 0.333330005 * average;
    float3 normalizedColor = saturate(color / average);
    float3 result = color * originalWeight;
    return normalizedColor * normalizedWeight + result;
}

struct ZZZStandardSpecularResult
{
    float3 diffuseColor;
    float3 reflectance;
    float shapeMask;
    float response;
    float3 color;
};

ZZZStandardSpecularResult ZZZStandardSpecular(float3 albedo, float metallic,
    float specularMask, float smoothness, float glossiness, float3 normalWS,
    float3 viewDirection, float3 lightDirection, float diffuseCoordinate,
    float highlightShape, float shapeSoftness, float specularRange,
    float toonSpecular, float modelSize, float specularIntensity, float3 specularColor)
{
    ZZZStandardSpecularResult result;
    float diffuseScale = -metallic * 0.959999979 + 0.959999979;
    result.diffuseColor = albedo * diffuseScale;
    result.reflectance = metallic * (albedo - 0.0399999991) + 0.0399999991;
    float roughness = -smoothness * glossiness + 1.0;
    roughness = roughness * roughness;
    float normalization = roughness * 4.0 + 2.0;
    float squaredRoughness = roughness * roughness;

    float3 halfDirection = viewDirection + lightDirection;
    halfDirection *= rsqrt(dot(halfDirection, halfDirection));
    result.shapeMask = specularMask;
    if (highlightShape > 0.5)
    {
        float shape = saturate(diffuseCoordinate * 1.5 - 0.5);
        float ndoth = saturate(dot(normalWS, halfDirection));
        shape = shape * shape;
        shape = -shape * ndoth + 1.0;
        shape = specularMask - shape;
        result.shapeMask = saturate(shape / max(9.99999975e-06, shapeSoftness));
    }

    float nl = specularRange * dot(normalWS, lightDirection);
    nl = saturate(nl * 0.75 + 0.25);
    float nh = dot(normalWS, halfDirection) * specularRange;
    nh = saturate(nh * 0.75 + 0.25);
    float lh = dot(lightDirection, halfDirection) * specularRange;
    lh = saturate(lh * 0.75 + 0.25);
    nh = nh * nh;
    float denominator = nh * (squaredRoughness - 1.0) + 1.00001001;
    lh = lh * lh;
    denominator = denominator * denominator;
    lh = max(0.100000001, lh);
    denominator = denominator * lh;
    denominator = denominator * normalization;
    float response = squaredRoughness / denominator;
    response = saturate(-smoothness * glossiness + response);
    response = response * nl;
    response = response / max(9.99999975e-06, roughness);
    response = (modelSize * toonSpecular) * response;
    response = saturate(10.0 * response);
    response = 100.0 * response;
    float shapeResponse = min(1.0, 0.166663334 / lh);
    shapeResponse = shapeResponse * nl;
    shapeResponse = 100.0 * shapeResponse;
    // Exactly .5 skips mask shaping but takes this alternate response.
    result.response = highlightShape < 0.5 ? response : shapeResponse;
    float intensity = specularIntensity * result.shapeMask;
    result.color = intensity * specularColor;
    result.color = result.color * result.reflectance;
    result.color = result.response * result.color;
    return result;
}

#endif
