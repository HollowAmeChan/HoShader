#ifndef HOSHADER_ENDFIELD_NATIVE_NORMAL_CORE_INCLUDED
#define HOSHADER_ENDFIELD_NATIVE_NORMAL_CORE_INCLUDED

// Original selected Body/Cloth tangent-normal decode. R*A is intentional for
// both families. Reconstruct Z before the independent material XY scale.
float3 EndfieldNativeNormalCoreTangent(float4 packedNormal, float xyScale)
{
    float2 xy = mad(float2(packedNormal.r * packedNormal.a, packedNormal.g), 2.0, -1.0);
    float z = max(sqrt(1.0 - min(dot(xy, xy), 1.0)), 1.0000000168623835e-16);
    return float3(xy * xyScale, z);
}

float3 EndfieldNativeNormalCoreCombine(float3 rawNormal, float4 rawTangent,
    float3 tangentNormal)
{
    // Inputs are interpolated vertex outputs, not independently normalized N/T.
    float3 bitangent = cross(rawNormal, rawTangent.xyz) * rawTangent.w;
    return mad(tangentNormal.z, rawNormal,
        mad(tangentNormal.x, rawTangent.xyz, tangentNormal.y * bitangent));
}

float3 EndfieldNativeNormalCoreMapped(float3 rawNormal, float4 rawTangent,
    float4 packedNormal, float xyScale, float sourceFrontBackFactor)
{
    float3 combined = EndfieldNativeNormalCoreCombine(rawNormal, rawTangent,
        EndfieldNativeNormalCoreTangent(packedNormal, xyScale));
    float inverseLength = rsqrt(max(dot(combined, combined), 1.1754943508222875e-38));
    return sourceFrontBackFactor * (inverseLength * combined);
}

// Selected Face has no _NORMALMAP consumer. Preserve its direct geometric
// normalization when the source importer represents that branch by scale zero.
float3 EndfieldNativeNormalCoreGeometric(float3 rawNormal, float sourceFrontBackFactor)
{
    return sourceFrontBackFactor * (rsqrt(dot(rawNormal, rawNormal)) * rawNormal);
}

#endif
