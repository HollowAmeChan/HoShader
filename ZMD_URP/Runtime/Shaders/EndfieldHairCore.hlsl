#ifndef HOSHADER_ENDFIELD_HAIR_CORE_INCLUDED
#define HOSHADER_ENDFIELD_HAIR_CORE_INCLUDED

// Resource-free original Hair/HairT normal-map and main-half cutpoints.
// rawNormal and rawTangent are interpolated vertex outputs: do not normalize
// either independently before this source TBN construction.
float3 EndfieldHairCoreTangentNormal(float2 encodedXY, float xyScale)
{
    float2 xy = mad(encodedXY, 2.0, -1.0);
    float z = max(sqrt(1.0 - min(dot(xy, xy), 1.0)),
        1.0000000168623835e-16);
    return float3(xy * xyScale, z);
}

float3 EndfieldHairCoreCombineTbn(float3 rawNormal, float4 rawTangent,
    float3 tangentNormal)
{
    float3 bitangent = cross(rawNormal, rawTangent.xyz) * rawTangent.w;
    return mad(tangentNormal.z, rawNormal,
        mad(tangentNormal.x, rawTangent.xyz, bitangent * tangentNormal.y));
}

float3 EndfieldHairCoreDiffuseNormal(float3 rawNormal, float4 rawTangent,
    float2 encodedXY, float xyScale, float sourceFrontBackFactor)
{
    float3 combined = EndfieldHairCoreCombineTbn(rawNormal, rawTangent,
        EndfieldHairCoreTangentNormal(encodedXY, xyScale));
    float inverseLength = rsqrt(max(dot(combined, combined),
        1.1754943508222875e-38));
    return sourceFrontBackFactor * (inverseLength * combined);
}

float3 EndfieldHairCoreSpecularNormal(float3 rawNormal, float4 rawTangent,
    float2 encodedXY, float xyScale)
{
    float3 combined = EndfieldHairCoreCombineTbn(rawNormal, rawTangent,
        EndfieldHairCoreTangentNormal(encodedXY, xyScale));
    // The original specular normal is not front/back flipped and has no
    // additional safe-normalize clamp. Degenerate input is not repaired here.
    return rsqrt(dot(combined, combined)) * combined;
}

float3 EndfieldHairCoreMainHalf(float3 modifiedLight, float3 viewDirection)
{
    float inverseLightLength = rsqrt(dot(modifiedLight, modifiedLight));
    float3 sum = mad(modifiedLight, inverseLightLength, viewDirection);
    // Original Hair3657 / HairT4057 clamp squared sum length to exactly 2^-14.
    // Near opposite directions deliberately produce a half vector below unit
    // length. Ordinary normalize/safe-normalize changes the strand response.
    float inverseSumLength = rsqrt(max(dot(sum, sum), 6.103515625e-05));
    return sum * inverseSumLength;
}

#endif
