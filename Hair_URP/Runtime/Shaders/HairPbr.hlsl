#ifndef HOSHADER_HAIR_PBR_INCLUDED
#define HOSHADER_HAIR_PBR_INCLUDED

#include "HairInput.hlsl"

TEXTURE2D(_HairFlowMap);
SAMPLER(sampler_HairFlowMap);
TEXTURE2D(_HairShiftMap);
SAMPLER(sampler_HairShiftMap);
TEXTURE2D(_HairPrimaryMask);
SAMPLER(sampler_HairPrimaryMask);
TEXTURE2D(_HairSecondaryMask);
SAMPLER(sampler_HairSecondaryMask);
TEXTURE2D(_HairPackedMap);
SAMPLER(sampler_HairPackedMap);

struct HairPbrData
{
    float2 direction;
    half shift;
    half primaryMask;
    half secondaryWeight;
};

float DecodeHairSigned(float value)
{
    float signedValue = value * 2.0 - 1.0;
    // Both neighboring UNorm8 codes represent neutral midgray.
    return abs(signedValue) <= (1.0 / 255.0 + 1e-6) ? 0.0 : signedValue;
}

HairPbrData SampleHairPbr(float2 uv)
{
    float4 encoded;
    [branch] if (_HairInputMode > 0.5h)
    {
        encoded = SAMPLE_TEXTURE2D(_HairPackedMap, sampler_HairPackedMap, TRANSFORM_TEX(uv, _HairPackedMap));
        // White is the unbound packed fallback. RG white lies outside the valid unit disk.
        if (all(encoded == 1.0))
            encoded = float4(0.5, 0.5, 0.5, 1.0);
    }
    else
    {
        encoded.rg = SAMPLE_TEXTURE2D(_HairFlowMap, sampler_HairFlowMap, TRANSFORM_TEX(uv, _HairFlowMap)).rg;
        encoded.b = SAMPLE_TEXTURE2D(_HairShiftMap, sampler_HairShiftMap, TRANSFORM_TEX(uv, _HairShiftMap)).r;
        encoded.a = SAMPLE_TEXTURE2D(_HairSecondaryMask, sampler_HairSecondaryMask, TRANSFORM_TEX(uv, _HairSecondaryMask)).r;
    }

    float2 fallback = _StrandAxis > 0.5h ? float2(0.0, 1.0) : float2(1.0, 0.0);
    float2 mapped = float2(DecodeHairSigned(encoded.r), DecodeHairSigned(encoded.g));
    float mappedLengthSq = dot(mapped, mapped);
    float2 mixed = fallback;
    if (mappedLengthSq > 1e-6)
        mixed = lerp(fallback, mapped * rsqrt(mappedLengthSq), _HairFlowStrength);

    HairPbrData data;
    data.direction = dot(mixed, mixed) > 1e-6 ? normalize(mixed) : fallback;
    data.shift = DecodeHairSigned(encoded.b) * _HairShiftStrength;
    data.primaryMask = 1.0h;
    [branch] if (_PrimaryHighlightStrength > 0.0h)
        data.primaryMask = saturate(SAMPLE_TEXTURE2D(_HairPrimaryMask, sampler_HairPrimaryMask,
            TRANSFORM_TEX(uv, _HairPrimaryMask)).r);
    data.secondaryWeight = saturate(encoded.a);
    return data;
}

#endif
