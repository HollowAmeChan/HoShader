#ifndef HOSHADER_ZZZ_SHADOW_CASTER_GEOMETRY_INCLUDED
#define HOSHADER_ZZZ_SHADOW_CASTER_GEOMETRY_INCLUDED

// Installed Standard ShadowCaster VS0/PS16 and Face ShadowCaster VS0/PS8.
// These are supplied-value groups, not native pass/global/atlas producers.
#define ZZZ_SHADOW_CASTER_STANDARD 0u
#define ZZZ_SHADOW_CASTER_FACE 1u
#define ZZZ_SHADOW_CASTER_CONTROL_AVAILABLE 1u
#define ZZZ_SHADOW_CASTER_OBJECT_AVAILABLE 2u
#define ZZZ_SHADOW_CASTER_DIRECTION_CAMERA_AVAILABLE 4u
#define ZZZ_SHADOW_CASTER_PROJECTION_AVAILABLE 8u
#define ZZZ_SHADOW_CASTER_PER_OBJECT_AVAILABLE 16u
#define ZZZ_SHADOW_CASTER_PANCAKE_BRANCH_AVAILABLE 32u
#define ZZZ_SHADOW_CASTER_VERTEX_BLUE_AVAILABLE 64u
#define ZZZ_SHADOW_CASTER_WHOLE_MESH_AVAILABLE 128u
#define ZZZ_SHADOW_CASTER_ALL_GROUPS 255u
#define ZZZ_SHADOW_CASTER_INVALID_DOMAIN 256u

struct ZZZShadowCasterGeometryInputs
{
    uint providedMask, qualifiedMask, sourceFamily;
    float shadowPancaking;
    float3 positionOS;
    // Source transform coefficient vectors, not transposed dot-product rows.
    // Only xyz of ObjectToWorld is consumed; its padding W is ignored.
    float4 objectToWorld0, objectToWorld1, objectToWorld2, objectToWorld3;
    float3 lightDirectionWS, cameraPositionWS;
    float4 viewProjection0, viewProjection1, viewProjection2, viewProjection3;
    float3 perObjectOffsetWS;
    float perObjectCasting;
    // Branch group mixes material ZOffset and supplied global BiasX; neither is
    // a producer. Required only for exact1. Face ignores both selector fields.
    float shadowZOffset, shadowBiasX, vertexBlue, shadowZOffsetWholeMesh;
};

struct ZZZShadowCasterGeometryResult
{
    float3 originalPositionWS, pancakedPositionWS, distanceShiftedPositionWS, finalPositionWS;
    float4 positionCS;
    float distancePower, standardSelector;
    uint requiredMask, missingSupplied, unqualifiedNative, invalidDomain, evaluatedSupplied;
};

bool ZZZShadowCasterGeometryFinite1(float value)
{
    return (asuint(value) & 0x7f800000u) != 0x7f800000u;
}

bool ZZZShadowCasterGeometryFinite3(float3 value)
{
    return all((asuint(value) & 0x7f800000u) != 0x7f800000u);
}

bool ZZZShadowCasterGeometryFinite4(float4 value)
{
    return all((asuint(value) & 0x7f800000u) != 0x7f800000u);
}

// Missing supplied groups take precedence over numeric-domain diagnostics.
// Finite controls/selected operands and intermediates are reconstruction guards,
// not source fallback rules. No unit-vector, positive-W, or nonzero-distance
// requirement is invented. Commit all derived fields only after full success.
void ZZZEvaluateShadowCasterGeometryInto(ZZZShadowCasterGeometryInputs input,
    out ZZZShadowCasterGeometryResult result)
{
    result.originalPositionWS = 0.0;
    result.pancakedPositionWS = 0.0;
    result.distanceShiftedPositionWS = 0.0;
    result.finalPositionWS = 0.0;
    result.positionCS = 0.0;
    result.distancePower = 0.0;
    result.standardSelector = 0.0;
    result.requiredMask = ZZZ_SHADOW_CASTER_CONTROL_AVAILABLE
        | ZZZ_SHADOW_CASTER_OBJECT_AVAILABLE
        | ZZZ_SHADOW_CASTER_DIRECTION_CAMERA_AVAILABLE
        | ZZZ_SHADOW_CASTER_PROJECTION_AVAILABLE
        | ZZZ_SHADOW_CASTER_PER_OBJECT_AVAILABLE;
    result.invalidDomain = 0u;
    result.evaluatedSupplied = 0u;
    bool knownFamily = input.sourceFamily == ZZZ_SHADOW_CASTER_STANDARD
        || input.sourceFamily == ZZZ_SHADOW_CASTER_FACE;
    // An unprovided control must not invent conditional dependencies.
    bool usePancake = (input.providedMask & ZZZ_SHADOW_CASTER_CONTROL_AVAILABLE) != 0u
        && knownFamily && input.shadowPancaking == 1.0;
    if (usePancake)
    {
        result.requiredMask |= ZZZ_SHADOW_CASTER_PANCAKE_BRANCH_AVAILABLE;
        if (input.sourceFamily == ZZZ_SHADOW_CASTER_STANDARD)
            result.requiredMask |= ZZZ_SHADOW_CASTER_VERTEX_BLUE_AVAILABLE
                | ZZZ_SHADOW_CASTER_WHOLE_MESH_AVAILABLE;
    }
    result.missingSupplied = result.requiredMask & ~input.providedMask;
    result.unqualifiedNative = result.requiredMask & ~(input.providedMask & input.qualifiedMask);
    if (result.missingSupplied != 0u) return;
    if (!knownFamily || !ZZZShadowCasterGeometryFinite1(input.shadowPancaking)
        || !ZZZShadowCasterGeometryFinite3(input.positionOS)
        || !ZZZShadowCasterGeometryFinite3(input.objectToWorld0.xyz)
        || !ZZZShadowCasterGeometryFinite3(input.objectToWorld1.xyz)
        || !ZZZShadowCasterGeometryFinite3(input.objectToWorld2.xyz)
        || !ZZZShadowCasterGeometryFinite3(input.objectToWorld3.xyz)
        || !ZZZShadowCasterGeometryFinite3(input.lightDirectionWS)
        || !ZZZShadowCasterGeometryFinite3(input.cameraPositionWS)
        || !ZZZShadowCasterGeometryFinite4(input.viewProjection0)
        || !ZZZShadowCasterGeometryFinite4(input.viewProjection1)
        || !ZZZShadowCasterGeometryFinite4(input.viewProjection2)
        || !ZZZShadowCasterGeometryFinite4(input.viewProjection3)
        || !ZZZShadowCasterGeometryFinite3(input.perObjectOffsetWS)
        || !ZZZShadowCasterGeometryFinite1(input.perObjectCasting))
    {
        result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
        return;
    }
    if (usePancake && (!ZZZShadowCasterGeometryFinite1(input.shadowZOffset)
        || !ZZZShadowCasterGeometryFinite1(input.shadowBiasX)))
    {
        result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
        return;
    }

    precise float selector = 0.0;
    if (usePancake && input.sourceFamily == ZZZ_SHADOW_CASTER_STANDARD)
    {
        precise float scaledBlue = input.vertexBlue * 255.0;
        // Bound the actual float product before native ftou; blue is not limited
        // to [0,1]. The exclusive upper bound avoids undefined uint conversion.
        if (!ZZZShadowCasterGeometryFinite1(scaledBlue) || scaledBlue < 0.0
            || scaledBlue >= 4294967296.0
            || !ZZZShadowCasterGeometryFinite1(input.shadowZOffsetWholeMesh))
        {
            result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
            return;
        }
        uint packedBlue = (uint)scaledBlue;
        float selectedBit = (packedBlue & 128u) != 0u ? 1.0 : 0.0;
        selector = max(selectedBit, input.shadowZOffsetWholeMesh);
    }

    // Native coefficient order: Y MUL, X MAD, Z MAD, translation ADD.
    precise float3 positionWS = input.positionOS.y * input.objectToWorld1.xyz;
    if (!ZZZShadowCasterGeometryFinite3(positionWS))
    {
        result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
        return;
    }
    positionWS = mad(input.objectToWorld0.xyz, input.positionOS.x, positionWS);
    if (!ZZZShadowCasterGeometryFinite3(positionWS))
    {
        result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
        return;
    }
    positionWS = mad(input.objectToWorld2.xyz, input.positionOS.z, positionWS);
    if (!ZZZShadowCasterGeometryFinite3(positionWS))
    {
        result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
        return;
    }
    positionWS = positionWS + input.objectToWorld3.xyz;
    if (!ZZZShadowCasterGeometryFinite3(positionWS))
    {
        result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
        return;
    }
    precise float3 originalPosition = positionWS;
    if (usePancake)
    {
        if (input.sourceFamily == ZZZ_SHADOW_CASTER_STANDARD)
        {
            // Standard has a separately rounded MUL even when selector is zero.
            precise float3 offset = input.lightDirectionWS * input.shadowZOffset;
            if (!ZZZShadowCasterGeometryFinite3(offset))
            {
                result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
                return;
            }
            positionWS = mad(-offset, selector, positionWS);
        }
        else
        {
            // Face is one MAD: do not reuse Standard's separately rounded MUL.
            positionWS = mad(-input.shadowZOffset, input.lightDirectionWS, positionWS);
        }
        if (!ZZZShadowCasterGeometryFinite3(positionWS))
        {
            result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
            return;
        }
        positionWS = mad(input.lightDirectionWS, input.shadowBiasX, positionWS);
        if (!ZZZShadowCasterGeometryFinite3(positionWS))
        {
            result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
            return;
        }
    }
    precise float3 pancakedPosition = positionWS;
    precise float3 delta = -positionWS + input.cameraPositionWS;
    precise float squaredDistance = dot(delta, delta);
    if (!ZZZShadowCasterGeometryFinite3(delta) || !ZZZShadowCasterGeometryFinite1(squaredDistance))
    {
        result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
        return;
    }
    precise float distance = sqrt(squaredDistance);
    precise float distancePower = sqrt(distance);
    precise float3 distanceDirection = distancePower * input.lightDirectionWS;
    if (!ZZZShadowCasterGeometryFinite1(distance) || !ZZZShadowCasterGeometryFinite1(distancePower)
        || !ZZZShadowCasterGeometryFinite3(distanceDirection))
    {
        result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
        return;
    }
    positionWS = mad(-distanceDirection, 0.009999999776482582, positionWS);
    if (!ZZZShadowCasterGeometryFinite3(positionWS))
    {
        result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
        return;
    }
    precise float3 distanceShiftedPosition = positionWS;
    positionWS = mad(-input.perObjectOffsetWS, input.perObjectCasting, positionWS);
    if (!ZZZShadowCasterGeometryFinite3(positionWS))
    {
        result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
        return;
    }

    precise float4 clip = positionWS.y * input.viewProjection1;
    if (!ZZZShadowCasterGeometryFinite4(clip))
    {
        result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
        return;
    }
    clip = mad(input.viewProjection0, positionWS.x, clip);
    if (!ZZZShadowCasterGeometryFinite4(clip))
    {
        result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
        return;
    }
    clip = mad(input.viewProjection2, positionWS.z, clip);
    if (!ZZZShadowCasterGeometryFinite4(clip))
    {
        result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
        return;
    }
    clip = clip + input.viewProjection3;
    if (!ZZZShadowCasterGeometryFinite4(clip))
    {
        result.invalidDomain = ZZZ_SHADOW_CASTER_INVALID_DOMAIN;
        return;
    }
    clip.z = min(clip.w, clip.z);

    result.originalPositionWS = originalPosition;
    result.pancakedPositionWS = pancakedPosition;
    result.distanceShiftedPositionWS = distanceShiftedPosition;
    result.finalPositionWS = positionWS;
    result.positionCS = clip;
    result.distancePower = distancePower;
    result.standardSelector = selector;
    result.evaluatedSupplied = 1u;
}

ZZZShadowCasterGeometryResult ZZZEvaluateShadowCasterGeometry(ZZZShadowCasterGeometryInputs input)
{
    ZZZShadowCasterGeometryResult result;
    ZZZEvaluateShadowCasterGeometryInto(input, result);
    return result;
}

#endif
