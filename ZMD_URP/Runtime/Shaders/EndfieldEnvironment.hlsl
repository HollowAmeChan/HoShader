#ifndef HOSHADER_ENDFIELD_ENVIRONMENT_INCLUDED
#define HOSHADER_ENDFIELD_ENVIRONMENT_INCLUDED

#include "EndfieldIllumination.hlsl"

// Release build 20261016_66da2b09, the four selected female Endministrator
// Cloth programs. Body/Face/Hair/HairT/Iris/Brow have no TextureCube consumer
// in their selected programs. This include does not add reflection to them.
// No sampler, cubemap resource, exposure or URP fallback is bound here.
struct EndfieldEnvironmentSampleQuery
{
    float3 direction;
    float mip;
};

struct EndfieldEnvironmentBrdf
{
    float scale;
    float bias;
    float energy;
};

EndfieldEnvironmentSampleQuery EndfieldClothEnvironmentQuery(
    float3 environmentNormalWS, float3 viewDirectionWS,
    float environmentRoughness, float2 yawSinCos)
{
    // Both vectors are original upstream cut points. In weather variants this
    // normal is BEFORE the later snow shading-normal modification. Do not
    // normalize again here or replace it with the final snow normal.
    float incidentNormal = dot(-viewDirectionWS, environmentNormalWS);
    float twiceReflection = -2.0 * incidentNormal;
    float3 reflection = mad(environmentNormalWS, twiceReflection, -viewDirectionWS);
    EndfieldEnvironmentSampleQuery query;
    query.direction = float3(
        mad(reflection.z, yawSinCos.x, reflection.x * yawSinCos.y),
        reflection.y,
        mad(reflection.z, yawSinCos.y, -reflection.x * yawSinCos.x));
    // CP16.xy contains sine/cosine already. No angle conversion, re-normalizing
    // of CP16.xy, or explicit mip clamping occurs in the selected source.
    query.mip = mad(log2(max(environmentRoughness, 0.0010000000474974513)),
        1.2000000476837158, 5.0);
    return query;
}

EndfieldEnvironmentBrdf EndfieldEvaluateEnvironmentBrdf(
    float saturatedNormalView, float environmentRoughness)
{
    // The caller supplies the source saturate(dot(environmentNormalWS, V)).
    // The rational fit and the unguarded energy denominator are preserved.
    float nv = saturatedNormalView;
    float nv2 = nv * nv;
    float nv3 = nv * nv2;
    float r2 = environmentRoughness * environmentRoughness;
    float r6 = r2 * (r2 * r2);
    float scaleNumerator = dot(float2(
        dot(float2(3.3270699977874756, 1.0), float2(nv, asfloat(1024831891u))),
        dot(float2(-9.04755973815918, 1.0), float2(nv, asfloat(1091633886u)))),
        float2(1.0, r2));
    float scaleDenominator = dot(float3(
        dot(float3(3.5968499183654785, -1.3677200078964233, 1.0), float3(nv2, nv3, 1.0)),
        dot(float3(-16.317399978637695, 1.0, 9.229490280151367), float3(nv2, asfloat(1091613764u), nv3)),
        dot(float3(1.0, 19.78860092163086, -20.212299346923828), float3(asfloat(1085414341u), nv2, nv3))),
        float3(1.0, r2, r6));
    float biasNumerator = dot(float2(
        dot(float2(-1.285140037536621, 1.0), float2(nv, asfloat(1065192826u))),
        dot(float2(1.0, -0.7559069991111755), float2(asfloat(1067842787u), nv))),
        float2(1.0, r2));
    float biasDenominator = dot(float3(
        dot(float3(2.923379898071289, 59.418800354003906, 1.0), float3(nv, nv3, 1.0)),
        dot(float3(1.0, -27.03019905090332, 222.5919952392578), float3(asfloat(1101173883u), nv, nv3)),
        dot(float3(626.1300048828125, 316.62701416015625, 1.0), float3(nv, nv3, asfloat(1123229762u)))),
        float3(1.0, r2, r6));
    EndfieldEnvironmentBrdf brdf;
    brdf.scale = scaleNumerator / scaleDenominator;
    brdf.bias = biasNumerator / biasDenominator;
    brdf.energy = brdf.scale + brdf.bias;
    return brdf;
}

float3 EndfieldClothEnvironmentReflectance(
    float3 effectiveEnvironmentF0, EndfieldEnvironmentBrdf brdf)
{
    // The source IBL F0 cut point is lerp(F0, F0*RS, SpecRampIridescentMode).
    // Female Endministrator's selected materials publish mode=0; Rossi's
    // qualified Cloth03 uses mode=1. Direct-specular F0*RS is not an
    // interchangeable input for other mode values. No input/result clamps.
    float3 singleScatter = mad(effectiveEnvironmentF0, brdf.scale, brdf.bias);
    float missingEnergy = (1.0 - brdf.energy) / brdf.energy;
    return mad(missingEnergy * effectiveEnvironmentF0, singleScatter, singleScatter);
}

float EndfieldClothEnvironmentOuterFactor(
    EndfieldCharacterParams cp, EndfieldIlluminationEnvironment environment,
    EndfieldIlluminationGates gates, float castShadow)
{
    float gate = lerp(gates.fallback, gates.direct, castShadow);
    float shadowFactor = lerp(cp.cp0.z, 1.0, gate);
    // Deliberately excludes (gate*.5+.5), main radiance, CP13.w and CP0.y.
    return shadowFactor * (clamp(environment.intensity, 0.5, 1.5) * cp.cp0.w);
}

float3 EndfieldEvaluateClothEnvironment(
    EndfieldCharacterParams cp, EndfieldIlluminationEnvironment environment,
    EndfieldIlluminationGates gates, float castShadow,
    float3 environmentNormalWS, float3 viewDirectionWS,
    float environmentRoughness, float3 effectiveEnvironmentF0,
    float3 sampledCubemapRGB)
{
    EndfieldEnvironmentBrdf brdf = EndfieldEvaluateEnvironmentBrdf(
        saturate(dot(environmentNormalWS, viewDirectionWS)), environmentRoughness);
    float3 reflectance = EndfieldClothEnvironmentReflectance(effectiveEnvironmentF0, brdf);
    float outerFactor = EndfieldClothEnvironmentOuterFactor(cp, environment, gates, castShadow);
    // Raw original _CharMaxCubemap RGB: the selected source has no HDR decode
    // here and never consumes its alpha. Exposure.y belongs to final assembly.
    return (outerFactor * (reflectance * sampledCubemapRGB)) * environment.shadowTint;
}

#endif
