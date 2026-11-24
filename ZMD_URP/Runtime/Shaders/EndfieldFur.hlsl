#ifndef HOSHADER_ENDFIELD_FUR_INCLUDED
#define HOSHADER_ENDFIELD_FUR_INCLUDED

#if defined(_CHARACTER_FUR)
#include "EndfieldFurDye.hlsl"
#include "EndfieldFurNoise.hlsl"
// Capture 031607 pixel shader cb1[26].x supplies the source-global bias. The VS
// direction-map length read is an independent explicit SampleLevel(0).
float4 EndfieldSampleFurDirection(float2 uv)
{
    return ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_FurDirMap, sampler_LinearRepeat, uv);
}

float4 EndfieldSampleFurNoise(float2 uv)
{
    return ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_FurMap, sampler_LinearRepeat, uv);
}

float3 EndfieldFurExpand(float3 positionWS, float3 normalWS, float2 uv, float layer)
{
    float3 n = SafeNormalize(normalWS);
    float3 gravity = lerp(n, float3(0, -1, 0), _FurGravityStrength);
    float3 direction = lerp(n, gravity, 0.5 * (1.0 - n.y) * layer);
    // The source VS always consumes A. DirMapEnable scales only PS RG flow.
    float lengthMap = SAMPLE_TEXTURE2D_LOD(_FurDirMap, sampler_LinearRepeat, uv, 0).a;
    return positionWS + direction * (0.01 * _FurLengthIntensity * layer * lengthMap);
}

float4 EndfieldFurColor(float4 albedo, float layer, float2 baseUV)
{
    // Original PS 587dae3af5b76673: tint before shadow-albedo construction.
    float weight = saturate(layer * _FurColorEnable * 0.5);
    float3 tint = mad(weight, _FurColor.rgb - 1.0, 1.0);
    return EndfieldFurDyeApply(_FurDyeMap, sampler_LinearRepeat, albedo, tint,
        baseUV, _BaseMap_ST, _FurDyeMap_ST, EndfieldNativeSamplingBias(1.0), _FurDyeIntensity);
}

float EndfieldFurCutoff(float layer)
{
    float cutoff = lerp(_FurCutoffStart, _FurCutoffEnd, layer);
    return mad(_FurSharpen, sqrt(cutoff) - cutoff, cutoff);
}

float EndfieldFurCoverage(float2 baseUV, float layer, float3 normalWS, float3 viewWS,
    out float noiseSampleR)
{
    float2 uv = (baseUV - _BaseMap_ST.zw) / max(abs(_BaseMap_ST.xy), 0.001);
    // B remains the source density even with directional flow disabled.
    float3 direction = EndfieldSampleFurDirection(uv).rgb;
    float2 flow = (direction.rg * 2.0 - 1.0) * _FurFlowBaseStrength;
    // Preserve the captured Noise=0 path; active Noise adds the same signed
    // layer hash to RG AFTER direction strength/enable and BEFORE layer UV.
    flow = _FurNoise == 0.0 ? flow * _FurDirMapEnable
        : EndfieldFurNoiseFlow(flow, layer, _FurDirMapEnable, _FurNoise);
    float2 noiseUV = mad(-flow, layer, baseUV) * _FurMap_ST.x + _FurMap_ST.zw;
    float noise = EndfieldSampleFurNoise(noiseUV).r;
    noiseSampleR = noise;
    float cutoff = EndfieldFurCutoff(layer);
    float density = smoothstep(max(0.0, cutoff - 0.25), min(1.0, cutoff + 0.25), direction.b * noise);
    if (layer <= 0.01) density = 1.0;
    // Coverage uses the interpolated normal before pixel normalization and face flipping.
    float edge = dot(normalWS, viewWS) - _FurEdgeFade + 1.0 - layer * layer * layer;
    return layer > 0.0 ? saturate(density * edge) : 1.0;
}

float EndfieldFurCoverage(float2 baseUV, float layer, float3 normalWS, float3 viewWS)
{
    float noiseSampleR;
    return EndfieldFurCoverage(baseUV, layer, normalWS, viewWS, noiseSampleR);
}
#endif

#endif
