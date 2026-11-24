#ifndef HOSHADER_TEST_FUR_NORMAL_OCCLUSION_CANDIDATE_INCLUDED
#define HOSHADER_TEST_FUR_NORMAL_OCCLUSION_CANDIDATE_INCLUDED

// Source PS871A71CA/native769, lines122..130. Input is the single original
// t20 SampleBias result, already decoded by its sRGB sampler. This cut point
// follows the exact source Z floor0x24e69595 and precedes BumpScale, TBN
// combination, normalization and VFACE multiplication. Decimal disassembly
// prints this tiny positive immediate as0; only the HEX value is authoritative.
float EndfieldFurCandidateNormalZBeforeScale(float4 packedNormal)
{
    float redAlpha = packedNormal.r * packedNormal.a;
    float2 xy = mad(float2(redAlpha, packedNormal.g), 2.0, -1.0);
    return max(sqrt(1.0 - min(dot(xy, xy), 1.0)), asfloat(0x24e69595));
}

// Source lines761..766. No AO, layer or authoring-parameter clamp is added.
// In particular, no-map Z=1 retains the existing scalar FurAO layer contract;
// that no-map ABI is not an oracle claim about this mapped PS769 variant.
float EndfieldFurCandidateNormalOcclusion(float normalZBeforeScale,
    float furAO, float layer)
{
    float normalTerm = min(normalZBeforeScale + normalZBeforeScale, 1.0);
    normalTerm *= normalTerm;
    float rootOcclusion = normalTerm * furAO;
    float layerSlope = mad(-normalTerm, furAO, 1.0);
    return mad(layer, layerSlope, rootOcclusion);
}

// Source lines767..769; all three captured instance masks prove this input0.
// Synthetic nonzero controls only audit the original arithmetic. They do not
// restore the missing terrain/snow producer or qualify a weather variant.
float EndfieldFurCandidateWeatherOcclusion(float normalOcclusion,
    float sourceWeatherAOBlend)
{
    float lifted = max(normalOcclusion, asfloat(0x3f6147ae)); // .8799999952
    return mad(sourceWeatherAOBlend, lifted - normalOcclusion, normalOcclusion);
}

#endif
