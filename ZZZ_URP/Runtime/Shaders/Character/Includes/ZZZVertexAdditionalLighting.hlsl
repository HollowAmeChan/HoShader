#ifndef HOSHADER_ZZZ_VERTEX_ADDITIONAL_LIGHTING_INCLUDED
#define HOSHADER_ZZZ_VERTEX_ADDITIONAL_LIGHTING_INCLUDED

// Installed Standard VS60/65/69, Face VS60 and Eye VS0 share this arithmetic.
// These groups describe supplied values, never the native record producer.
#define ZZZ_VERTEX_ADDITIONAL_COUNT_AVAILABLE 1u
#define ZZZ_VERTEX_ADDITIONAL_POSITION_AVAILABLE 2u
#define ZZZ_VERTEX_ADDITIONAL_GLOBAL_AVAILABLE 4u
#define ZZZ_VERTEX_ADDITIONAL_LIGHT0_AVAILABLE 8u
#define ZZZ_VERTEX_ADDITIONAL_LIGHT1_AVAILABLE 16u
#define ZZZ_VERTEX_ADDITIONAL_LIGHT2_AVAILABLE 32u
#define ZZZ_VERTEX_ADDITIONAL_LIGHT3_AVAILABLE 64u
#define ZZZ_VERTEX_ADDITIONAL_ALL_GROUPS 127u
#define ZZZ_VERTEX_ADDITIONAL_INVALID_DOMAIN 128u

struct ZZZVertexAdditionalRecord
{
    float4 position; // Native record byte0; xyz only.
    float4 angularVector; // Byte16; xyz raw, not normalized.
    float4 distanceAngular; // Byte32: distance scale, mode, angular scale/bias.
    float4 color; // Byte48; RGB only, not clamped.
};

struct ZZZVertexAdditionalInputs
{
    uint providedMask, qualifiedMask;
    float sourceCount; // Native float count: min(count,4), then signed truncation.
    float3 positionWS;
    float globalIntensity;
    ZZZVertexAdditionalRecord light0, light1, light2, light3;
};

struct ZZZVertexAdditionalResult
{
    float3 color;
    float4 weights;
    uint activeCount, requiredMask, missingSupplied, unqualifiedNative;
    uint invalidDomain, evaluatedSupplied;
};

bool ZZZVertexAdditionalFinite1(float value)
{
    return (asuint(value) & 0x7f800000u) != 0x7f800000u;
}

bool ZZZVertexAdditionalFinite3(float3 value)
{
    return all((asuint(value) & 0x7f800000u) != 0x7f800000u);
}

bool ZZZVertexAdditionalFinite4(float4 value)
{
    return all((asuint(value) & 0x7f800000u) != 0x7f800000u);
}

// Finite selected-path diagnostic contract. Inactive records and row padding W
// are not operands. An unselected u*u overflow cannot invalidate a smooth/hard
// noninverse path. Selected nonsaturated arithmetic/arguments must be finite;
// this interface does not invent native fallback values for their overflow.
bool ZZZTryVertexAdditionalWeight(float3 positionWS, float globalIntensity,
    ZZZVertexAdditionalRecord light, out float weight)
{
    weight = 0.0;
    if (!ZZZVertexAdditionalFinite3(light.position.xyz)
        || !ZZZVertexAdditionalFinite3(light.angularVector.xyz)
        || !ZZZVertexAdditionalFinite4(light.distanceAngular)
        || !ZZZVertexAdditionalFinite3(light.color.rgb)) return false;
    precise float3 delta = light.position.xyz - positionWS;
    float squaredDistance = dot(delta, delta);
    if (!ZZZVertexAdditionalFinite3(delta) || !ZZZVertexAdditionalFinite1(squaredDistance)) return false;
    // Exact native DXBC immediate 0x00800000, not a guessed distance epsilon.
    float distanceSquared = max(asfloat(0x00800000u), squaredDistance);
    float3 direction = delta * rsqrt(distanceSquared);
    if (!ZZZVertexAdditionalFinite3(direction)) return false;
    precise float u = distanceSquared * light.distanceAngular.x;
    float inverseFactor = 1.0;
    float argument = u;
    if (light.distanceAngular.y > -0.5)
    {
        inverseFactor = 1.0 / distanceSquared;
        argument = u * u;
    }
    if (light.distanceAngular.y < -1.5)
        argument = argument >= 1.0 ? 1.0 : 0.0;
    if (!ZZZVertexAdditionalFinite1(argument)) return false;
    precise float radial = saturate(1.0 - argument);
    radial = radial * radial;
    radial = radial * inverseFactor;
    float projection = dot(light.angularVector.xyz, direction);
    precise float angularLinear = mad(projection, light.distanceAngular.z, light.distanceAngular.w);
    if (!ZZZVertexAdditionalFinite1(angularLinear)) return false;
    precise float angular = saturate(angularLinear);
    angular = angular * angular;
    precise float localWeight = radial * angular;
    localWeight = localWeight * globalIntensity;
    if (!ZZZVertexAdditionalFinite1(radial) || !ZZZVertexAdditionalFinite1(localWeight)) return false;
    weight = localWeight;
    return true;
}

// Missing values precede source-domain evaluation. A supplied count<=0 needs
// no world/global/record groups; a default unprovided count0 is still missing.
// Commit derived fields only after every active record/ordered sum succeeds.
void ZZZEvaluateVertexAdditionalInto(ZZZVertexAdditionalInputs input,
    out ZZZVertexAdditionalResult result)
{
    result.color = 0.0;
    result.weights = 0.0;
    result.activeCount = 0u;
    result.requiredMask = ZZZ_VERTEX_ADDITIONAL_COUNT_AVAILABLE;
    result.missingSupplied = result.requiredMask & ~input.providedMask;
    result.unqualifiedNative = result.requiredMask & ~(input.providedMask & input.qualifiedMask);
    result.invalidDomain = 0u;
    result.evaluatedSupplied = 0u;
    if (result.missingSupplied != 0u) return;
    // Positive finite counts cap4 before conversion. Negative counts retain
    // signed truncation; reject values outside the explicit signed-int domain.
    if (!ZZZVertexAdditionalFinite1(input.sourceCount) || input.sourceCount < -2147483648.0)
    {
        result.invalidDomain = ZZZ_VERTEX_ADDITIONAL_INVALID_DOMAIN;
        return;
    }
    float limitedCount = min(input.sourceCount, 4.0);
    int integerCount = (int)limitedCount;
    uint activeCount = integerCount > 0 ? (uint)integerCount : 0u;
    if (activeCount == 0u)
    {
        result.evaluatedSupplied = 1u;
        return;
    }
    result.requiredMask |= ZZZ_VERTEX_ADDITIONAL_POSITION_AVAILABLE | ZZZ_VERTEX_ADDITIONAL_GLOBAL_AVAILABLE;
    result.requiredMask |= ZZZ_VERTEX_ADDITIONAL_LIGHT0_AVAILABLE;
    if (activeCount > 1u) result.requiredMask |= ZZZ_VERTEX_ADDITIONAL_LIGHT1_AVAILABLE;
    if (activeCount > 2u) result.requiredMask |= ZZZ_VERTEX_ADDITIONAL_LIGHT2_AVAILABLE;
    if (activeCount > 3u) result.requiredMask |= ZZZ_VERTEX_ADDITIONAL_LIGHT3_AVAILABLE;
    result.missingSupplied = result.requiredMask & ~input.providedMask;
    result.unqualifiedNative = result.requiredMask & ~(input.providedMask & input.qualifiedMask);
    if (result.missingSupplied != 0u) return;
    if (!ZZZVertexAdditionalFinite3(input.positionWS) || !ZZZVertexAdditionalFinite1(input.globalIntensity))
    {
        result.invalidDomain = ZZZ_VERTEX_ADDITIONAL_INVALID_DOMAIN;
        return;
    }

    float4 weights = 0.0;
    precise float3 sum = 0.0;
    [unroll] for (uint index = 0u; index < 4u; ++index)
    {
        if (index < activeCount)
        {
            ZZZVertexAdditionalRecord light = input.light0;
            if (index == 1u) light = input.light1;
            if (index == 2u) light = input.light2;
            if (index == 3u) light = input.light3;
            float weight;
            if (!ZZZTryVertexAdditionalWeight(input.positionWS, input.globalIntensity, light, weight))
            {
                result.invalidDomain = ZZZ_VERTEX_ADDITIONAL_INVALID_DOMAIN;
                return;
            }
            weights[index] = weight;
            // Native first active color is MUL; each later color is one MAD.
            if (index == 0u) sum = light.color.rgb * weight;
            else sum = mad(light.color.rgb, weight, sum);
            if (!ZZZVertexAdditionalFinite3(sum))
            {
                result.invalidDomain = ZZZ_VERTEX_ADDITIONAL_INVALID_DOMAIN;
                return;
            }
        }
    }
    result.color = sum;
    result.weights = weights;
    result.activeCount = activeCount;
    result.evaluatedSupplied = 1u;
}

ZZZVertexAdditionalResult ZZZEvaluateVertexAdditional(ZZZVertexAdditionalInputs input)
{
    ZZZVertexAdditionalResult result;
    ZZZEvaluateVertexAdditionalInto(input, result);
    return result;
}

#endif
