#ifndef HOSHADER_ENDFIELD_FUR_INCLUDED
#define HOSHADER_ENDFIELD_FUR_INCLUDED

#if defined(_CHARACTER_FUR)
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
    float lengthMap = _FurDirMapEnable > 0.5
        ? SAMPLE_TEXTURE2D_LOD(_FurDirMap, sampler_LinearRepeat, uv, 0).a : 1.0;
    return positionWS + direction * (0.01 * _FurLengthIntensity * layer * lengthMap);
}

float EndfieldFurCoverage(float2 baseUV, float layer, float3 normalWS, float3 viewWS)
{
    float2 uv = (baseUV - _BaseMap_ST.zw) / max(abs(_BaseMap_ST.xy), 0.001);
    float3 direction = _FurDirMapEnable > 0.5
        ? EndfieldSampleFurDirection(uv).rgb : float3(0.5, 0.5, 1.0);
    float2 noiseUV = (baseUV - layer * _FurFlowBaseStrength * (direction.rg * 2.0 - 1.0))
        * _FurMap_ST.x + _FurMap_ST.zw;
    float noise = EndfieldSampleFurNoise(noiseUV).r;
    float cutoff = lerp(_FurCutoffStart, _FurCutoffEnd, layer);
    float density = smoothstep(max(0.0, cutoff - 0.25), min(1.0, cutoff + 0.25), direction.b * noise);
    if (layer <= 0.01) density = 1.0;
    // Coverage uses the interpolated normal before pixel normalization and face flipping.
    float edge = dot(normalWS, viewWS) - _FurEdgeFade + 1.0 - layer * layer * layer;
    return layer > 0.0 ? saturate(density * edge) : 1.0;
}
#endif

#endif
