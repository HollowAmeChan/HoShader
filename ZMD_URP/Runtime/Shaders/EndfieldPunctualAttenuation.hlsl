#ifndef HOSHADER_ENDFIELD_PUNCTUAL_ATTENUATION_INCLUDED
#define HOSHADER_ENDFIELD_PUNCTUAL_ATTENUATION_INCLUDED

// The native buffer has six header float4s, then eight float4s per light.
// These records retain float/uint bit patterns. In particular record3.w is
// asfloat(NPRType), while record0.w/record5.w/record7.w are numeric floats.
// No resources, light enumeration, color-space conversion or shadows bind here.
struct EndfieldPunctualPackedLight
{
    float4 record0; // GPU color.rgb; Spot0/Point1/shadow-only Spot2/Point3
    float4 record1; // source-world position.xyz; 1 / range
    float4 record2; // encoded forward.xy; Spot cosOuter/inverseCosGap OR tubeLength/faceBits
    float4 record3; // shadow index/face bits; volumetric intensity; characterOnly; NPR type bits
    float4 record4; // GetLightNPRData float4
    float4 record5; // half-pair OBB rows, first 6 components; numeric flags
    float4 record6; // half-pair OBB rows, last 6 components; falloff exponent
    float4 record7; // OBB threshold; softSourceRadius; specularIntensity; numeric cookie index
};

struct EndfieldPunctualGeometry
{
    float3 direction;
    float3 axis;
    float volume;
    float attenuation;
};

float2 EndfieldEncodePunctualAxis(float3 forwardWS)
{
    // Native LightPacking_Direction, RVA 0xc059fb0. VisibleLight matrix column 2
    // enters without a negate. Its L1 normalization is not a URP spotDirection.
    float3 value = forwardWS / dot(abs(forwardWS), float3(1.0, 1.0, 1.0));
    float folded = clamp((0.5 - value.x * 0.5) + value.y * 0.5, 0.0, 1.0);
    return float2(value.z >= 0.0 ? abs(folded) : -abs(folded), value.y + value.x);
}

float3 EndfieldDecodePunctualAxis(float2 encoded)
{
    float x = mad(encoded.y, 0.5, 0.5) - abs(encoded.x);
    float y = encoded.y - x;
    float zMagnitude = max(1.0 - abs(x) - abs(y), 0.00048828125);
    float z = encoded.x >= 0.0 ? zMagnitude : -zMagnitude;
    float3 value = float3(y, z, x);
    return float3(x, y, z) * rsqrt(dot(value, value));
}

float2 EndfieldPunctualUnpackHalf2(float packed)
{
    uint bits = asuint(packed);
    return float2(f16tof32(bits & 65535u), f16tof32(bits >> 16u));
}

float4 EndfieldPunctualOBBRow0(float4 record5)
{
    return float4(EndfieldPunctualUnpackHalf2(record5.x), EndfieldPunctualUnpackHalf2(record5.y));
}

float4 EndfieldPunctualOBBRow1(float4 record5, float4 record6)
{
    return float4(EndfieldPunctualUnpackHalf2(record5.z), EndfieldPunctualUnpackHalf2(record6.x));
}

float4 EndfieldPunctualOBBRow2(float4 record6)
{
    return float4(EndfieldPunctualUnpackHalf2(record6.y), EndfieldPunctualUnpackHalf2(record6.z));
}

float EndfieldPunctualVolumeAttenuation(float3 relativePosition,
    float4 row0, float4 row1, float4 row2, float threshold)
{
    float4 relative = float4(relativePosition, 1.0);
    float box = max(abs(dot(relative, row2)), max(abs(dot(relative, row0)), abs(dot(relative, row1))));
    float value = (box - mad(threshold, 0.5, 0.5)) / mad(-threshold, 0.5, 0.5);
    float fade = 1.0 - saturate(value);
    return fade * fade;
}

float EndfieldPunctualEffectiveFalloff(float sourceFalloff, uint nprType, float4 npr)
{
    float fog = nprType == 4u ? 1.0 : 0.0;
    return mad(fog, max(npr.y + npr.y, 0.10000000149011612) - sourceFalloff, sourceFalloff);
}

float3 EndfieldPunctualProjectedDelta(float3 delta, float3 axis,
    uint packedType, uint nprType, float4 npr)
{
    float spot = (packedType & 1u) == 0u ? 1.0 : 0.0;
    float fogDirectional = nprType == 4u ? (npr.z > 0.5 ? 1.0 : 0.0) : 0.0;
    float projection = dot(delta.yzx, -axis.yzx);
    return mad(spot * fogDirectional, mad(-axis, projection, -delta), delta);
}

float3 EndfieldPunctualTubeDirection(float3 pointDirection, float3 axis)
{
    float3 value = cross(cross(axis, pointDirection), axis);
    return value * rsqrt(dot(value, value));
}

float EndfieldPunctualTubeAttenuation(float3 projectedDelta, float3 axis,
    float tubeLength, float3 tubeDirection)
{
    float3 minusEnd = mad(-axis * tubeLength, 0.5, projectedDelta);
    float3 plusEnd = mad(axis * tubeLength, 0.5, projectedDelta);
    float minusDistance = sqrt(dot(minusEnd, minusEnd));
    float plusDistance = sqrt(dot(plusEnd, plusEnd));
    float projected = saturate((dot(tubeDirection, minusEnd) / minusDistance
        + dot(tubeDirection, plusEnd) / plusDistance) * 0.5);
    return projected * (1.0 / mad(mad(minusDistance, plusDistance,
        dot(minusEnd, plusEnd)), 0.5, 1.0));
}

float EndfieldPunctualInverseSquareRange(float distanceSquared, float inverseRange,
    float tubeFlag, float tubeAttenuation)
{
    float normalizedDistanceSquared = distanceSquared * (inverseRange * inverseRange);
    float range = max(mad(-normalizedDistanceSquared, normalizedDistanceSquared, 1.0), 0.0);
    float inverseSquare = 1.0 / (distanceSquared + 1.0);
    return mad(tubeFlag, tubeAttenuation - inverseSquare, inverseSquare) * (range * range);
}

float EndfieldPunctualExponentRange(float3 projectedDelta, float inverseRange,
    float falloffExponent, float tubeAttenuation)
{
    float3 normalizedDelta = projectedDelta * inverseRange;
    // Source has no log floor. Zero exponent at/outside range can produce NaN.
    return exp2(falloffExponent * log2(1.0 - min(dot(normalizedDelta, normalizedDelta), 1.0)))
        * tubeAttenuation;
}

float EndfieldPunctualSpotAttenuation(float3 direction, float3 axis,
    float cosineOuter, float inverseCosineGap, uint packedType)
{
    float spot = (packedType & 1u) == 0u ? 1.0 : 0.0;
    float cone = saturate((dot(direction.yzx, -axis.yzx) - cosineOuter) * inverseCosineGap);
    return mad(spot, mad(cone, cone, -1.0), 1.0);
}

bool EndfieldPunctualMaterialEligible(EndfieldPunctualPackedLight light, float characterReceiver)
{
    return uint(light.record0.w) < 4u && light.record0.w < 1.5
        && asuint(light.record3.w) != 16u && characterReceiver + light.record3.z >= 0.5;
}

EndfieldPunctualGeometry EndfieldResolvePunctualGeometry(EndfieldPunctualPackedLight light,
    float3 positionWS, float characterReceiver, float resolvedCookie)
{
    EndfieldPunctualGeometry result;
    result.direction = 0.0;
    result.axis = 0.0;
    result.attenuation = 0.0;
    result.volume = 1.0;
    if ((uint(light.record5.w) & 1u) != 0u)
    {
        result.volume = EndfieldPunctualVolumeAttenuation(positionWS - light.record1.xyz,
            EndfieldPunctualOBBRow0(light.record5), EndfieldPunctualOBBRow1(light.record5, light.record6),
            EndfieldPunctualOBBRow2(light.record6), light.record7.x);
    }
    // Preserve source early rejection before unguarded direction math.
    if (result.volume < 0.0010000000474974513 || !EndfieldPunctualMaterialEligible(light, characterReceiver))
        return result;
    uint packedType = uint(light.record0.w);
    uint nprType = asuint(light.record3.w);
    result.axis = EndfieldDecodePunctualAxis(light.record2.xy);
    float falloff = EndfieldPunctualEffectiveFalloff(light.record6.w, nprType, light.record4);
    float3 delta = EndfieldPunctualProjectedDelta(light.record1.xyz - positionWS,
        result.axis, packedType, nprType, light.record4);
    float distanceSquared = dot(delta, delta);
    result.direction = delta * rsqrt(distanceSquared);
    float tubeAttenuation = 1.0;
    float tubeFlag = 0.0;
    if ((packedType & 1u) != 0u && light.record2.z > 0.0)
    {
        tubeFlag = 1.0;
        result.direction = EndfieldPunctualTubeDirection(result.direction, result.axis);
        tubeAttenuation = EndfieldPunctualTubeAttenuation(delta, result.axis, light.record2.z, result.direction);
    }
    float distanceAttenuation;
    if (falloff < 0.0)
        distanceAttenuation = EndfieldPunctualInverseSquareRange(distanceSquared, light.record1.w, tubeFlag, tubeAttenuation);
    else
        distanceAttenuation = EndfieldPunctualExponentRange(delta, light.record1.w, falloff, tubeAttenuation);
    float spotAttenuation = EndfieldPunctualSpotAttenuation(result.direction, result.axis,
        light.record2.z, light.record2.w, packedType);
    // Tubes never consume the cookie. Non-tubes without a cookie require 1.
    float cookie = tubeFlag != 0.0 ? 1.0 : resolvedCookie;
    result.attenuation = result.volume * (cookie * (spotAttenuation * distanceAttenuation));
    return result;
}

float3 EndfieldPunctualPublishRGB(float3 visibleLightFinalColor,
    float cameraDistanceFade, float flickerScale)
{
    // Producer cut point, not a serialized Light.m_Color conversion function.
    return (visibleLightFinalColor * cameraDistanceFade) * flickerScale;
}

#endif
