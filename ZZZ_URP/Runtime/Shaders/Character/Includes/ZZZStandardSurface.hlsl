#ifndef HOSHADER_ZZZ_STANDARD_SURFACE_INCLUDED
#define HOSHADER_ZZZ_STANDARD_SURFACE_INCLUDED

// Installed 3.3.0 NapAvatarStandard / CharacterToonDeferred: local surface inputs.
// Register/name provenance and capture-version limits are in StandardSurfaceInputs.md.
// These functions deliberately contain no lighting, shadow or deferred resolve model.
struct ZZZStandardUVs
{
    float2 diffuse;
    float2 data;
};

ZZZStandardUVs ZZZSelectStandardUVs(float2 uv0, float2 uv3, bool frontFace,
    float useBackfaceUV3, float useEncodedDiffuseUV3)
{
    bool backfaceAlternate = !frontFace && useBackfaceUV3 > 0.5;
    bool diffuseAlternate = backfaceAlternate || (uv3.x > 1.0 && useEncodedDiffuseUV3 > 0.5);
    ZZZStandardUVs result;
    result.diffuse = diffuseAlternate ? uv3 : uv0;
    result.data = backfaceAlternate ? uv3 : uv0;
    return result;
}

float3 ZZZDecodeStandardNormalTS(float3 lightSample, float bumpScale, bool frontFace)
{
    float2 normalXY = saturate(lightSample.rg) * 2.0 - 1.00399995;
    normalXY *= bumpScale;
    float normalZ = sqrt(1.0 - min(1.0, dot(normalXY, normalXY)));
    return float3(normalXY, frontFace ? normalZ : -normalZ);
}

float3 ZZZStandardNormalToWorld(float3 normalTS, float3 interpolatedNormal,
    float3 interpolatedTangent, float3 interpolatedBitangent)
{
    float3 value = interpolatedBitangent * normalTS.y;
    value = normalTS.x * interpolatedTangent + value;
    value = normalTS.z * interpolatedNormal + value;
    return value * rsqrt(dot(value, value));
}

struct ZZZStandardPackedData
{
    float materialID;
    uint region;
    float metallic;
    float specularMask;
    float transparency;
    float smoothness;
    float emissionMask;
};

ZZZStandardPackedData ZZZDecodeStandardPackedData(float3 materialSample, float3 auxiliarySample,
    float metallicScale)
{
    float3 materialData = saturate(materialSample);
    float3 auxiliaryData = saturate(auxiliarySample);
    ZZZStandardPackedData result;
    result.materialID = materialData.r;
    result.region = (uint)max(0.0, 4.0 - floor(5.0 * materialData.r));
    result.metallic = metallicScale * materialData.g;
    result.specularMask = materialData.b;
    result.transparency = auxiliaryData.r;
    result.smoothness = auxiliaryData.g;
    result.emissionMask = auxiliaryData.b;
    return result;
}

float ZZZStandardDiffuseBias(float3 lightSample)
{
    return saturate(lightSample.b) * 2.0 - 1.0;
}

#endif
