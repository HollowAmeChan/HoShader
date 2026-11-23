#ifndef HOSHADER_ENDFIELD_FUR_DYE_CANDIDATE_INCLUDED
#define HOSHADER_ENDFIELD_FUR_DYE_CANDIDATE_INCLUDED

// Offline candidate only. Original Ardelia PS 6c2a09200fc882b9, native769/ref198.
// Caller supplies already decoded source texture values and explicit source bias.
float2 EndfieldCandidateFurDyeUV(float2 baseUV, float4 baseST, float4 dyeST)
{
    precise float2 sourceUV = (baseUV - baseST.zw) / max(abs(baseST.xy), 0.0010000000474974513);
    return mad(sourceUV, dyeST.xy, dyeST.zw);
}

float3 EndfieldCandidateFurDyeBlend(float3 baseBeforeLayerTint, float3 layerTintFactor,
    float3 decodedDyeRGB, float dyeIntensity)
{
    // Keep the original operands and MAD sequence. Computing 1-(base*tint)
    // after storing the product can round differently from mad(-base,tint,1).
    precise float3 tinted = baseBeforeLayerTint * layerTintFactor;
    precise float3 inverseBase = mad(-baseBeforeLayerTint, layerTintFactor, 1.0);
    precise float3 inverseDye = 1.0 - decodedDyeRGB;
    precise float3 delta = mad(-inverseBase, inverseDye, -tinted);
    delta += 1.0;
    return mad(dyeIntensity, delta, tinted);
}

float4 EndfieldCandidateFurDyeSample(Texture2D<float4> dyeTexture, SamplerState linearRepeat,
    float2 baseUV, float4 baseST, float4 dyeST, float sourceMipBias)
{
    return dyeTexture.SampleBias(linearRepeat,
        EndfieldCandidateFurDyeUV(baseUV, baseST, dyeST), sourceMipBias);
}

float4 EndfieldCandidateFurDyeApply(Texture2D<float4> dyeTexture, SamplerState linearRepeat,
    float4 baseBeforeLayerTint, float3 layerTintFactor,
    float2 baseUV, float4 baseST, float4 dyeST, float sourceMipBias, float dyeIntensity)
{
    float4 output = float4(baseBeforeLayerTint.rgb * layerTintFactor, baseBeforeLayerTint.a);
    // The source toggle selects a compiled variant. It is not a second runtime
    // boolean beside DyeIntensity, and a bound dye texture must not enable it.
    #if defined(_CHARACTER_FUR_DYE)
    float3 dye = EndfieldCandidateFurDyeSample(dyeTexture, linearRepeat,
        baseUV, baseST, dyeST, sourceMipBias).rgb;
    output.rgb = EndfieldCandidateFurDyeBlend(baseBeforeLayerTint.rgb,
        layerTintFactor, dye, dyeIntensity);
    #endif
    return output;
}
#endif
