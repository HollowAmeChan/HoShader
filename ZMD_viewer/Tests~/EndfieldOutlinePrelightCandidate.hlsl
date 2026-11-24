#ifndef HOSHADER_ENDFIELD_OUTLINE_PRELIGHT_CANDIDATE_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_PRELIGHT_CANDIDATE_INCLUDED

// Tests-only extraction of Akekuri native523/ref453 PS94..101 and Ardelia
// capture2 draw94 PS98..105. Inputs are decoded source texels/CB values.
// No source sampler precision, lighting, carrier/main-clip geometry or final
// Outline draw parity is implied. There is deliberately no Strength input.
float4 EndfieldOutlinePrelightCandidate(float4 baseSample, float4 baseColor,
    float brightness, float saturation, float tintEnable, float4 tintColor)
{
    precise float3 base = baseSample.rgb * baseColor.rgb;
    precise float3 scaled = base * brightness;
    precise float luminance = dot(scaled,
        float3(asfloat(0x3e59c6edu), asfloat(0x3f371437u), asfloat(0x3d93d07du)));
    // Retain the original MAD operands instead of subtracting luminance from
    // the already-rounded scaled value in the preceding instruction.
    precise float3 delta = mad(base, brightness, -luminance);
    precise float3 outline = mad(saturation, delta, luminance);
    outline = tintEnable != 0.0 ? tintColor.rgb : outline;
    precise float alpha = saturate(dot(baseSample.aa, baseColor.aa));
    return float4(outline, alpha);
}

// Source final output is an EXACT SurfaceType==1 test. It does not use the
// Outline enable/width/strength or TintColor.a as an opacity multiplier.
float EndfieldOutlineFinalAlphaCandidate(float sourceOpacity, float surfaceType)
{
    return surfaceType == 1.0 ? sourceOpacity : 1.0;
}

// Ardelia draw94 source PS75..78. Caller supplies the original shared BaseUV,
// not a second OutlineMask/HairBrowMask ST. SampleBias uses native scene bias.
float EndfieldOutlineBrowSampleCandidate(Texture2D<float4> browMap,
    SamplerState linearRepeatSampler, float2 sharedBaseUV, float sourceMipBias)
{
    return browMap.SampleBias(linearRepeatSampler, sharedBaseUV, sourceMipBias).r;
}

float EndfieldOutlineBrowDeltaCandidate(float sampledRed, float threshold)
{
    precise float delta = sampledRed + -threshold;
    return delta;
}

bool EndfieldOutlineBrowSurvivesCandidate(float sampledRed, float threshold)
{
    // Equality survives. A production caller can discard only when the same
    // comparison is true; this diagnostic returns coverage without discarding.
    return !(EndfieldOutlineBrowDeltaCandidate(sampledRed, threshold) < 0.0);
}

#endif
