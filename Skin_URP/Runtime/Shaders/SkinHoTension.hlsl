#ifndef HOSHADER_SKIN_HO_TENSION_INCLUDED
#define HOSHADER_SKIN_HO_TENSION_INCLUDED

#if defined(_HO_GD_TENSION)
// GeometryData transport. Keep the two buffers and slot layout in sync with HoGeometryTension.hlsl.
struct SkinTensionEntry
{
    uint offset;
    uint count;
    uint valid;
    uint reserved;
};

StructuredBuffer<SkinTensionEntry> _HoGDTensionEntries;
StructuredBuffer<float4> _HoGDTensionValues;
uint _HoGDTensionEntryCount;
float _HoGDTensionAvailable;

float4 SkinReadTension(uint vertexId)
{
#if defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_USE_RENDERINGLAYER_ARRAY)
    return 0.0;
#else
    if (_HoGDTensionAvailable < 0.5 || _HoTesionEnabled < 0.5)
        return 0.0;

    uint slot = unity_RendererUserValue >> 16u;
    if (slot == 0u || slot >= _HoGDTensionEntryCount)
        return 0.0;

    SkinTensionEntry entry = _HoGDTensionEntries[slot];
    if (entry.valid == 0u || vertexId >= entry.count)
        return 0.0;

    return _HoGDTensionValues[entry.offset + vertexId];
#endif
}

float SkinTensionResponse(float value, float2 range)
{
    float start = max(0.0, range.x);
    float end = max(start, range.y);
    if (end - start < 1e-6)
        return value > start ? 1.0 : 0.0;
    return smoothstep(start, end, value);
}

float2 SkinTensionWeights(float4 tension, float2 maps)
{
    if (tension.w < 0.999 || !all(isfinite(tension)))
        return 0.0;

    float2 response = float2(SkinTensionResponse(tension.x, _HoTesionStretchRange.xy),
        SkinTensionResponse(tension.y, _HoTesionCompressionRange.xy));
    float2 weights = saturate(response * _HoTesionStrength *
        float2(_HoTesionStretchStrength, _HoTesionCompressionStrength)) * saturate(maps);
    return weights / max(1.0, weights.x + weights.y);
}

float3 SkinTensionAlbedo(float3 baseColor, float2 uv, float4 tension)
{
    float2 weights = SkinTensionWeights(tension, _HoTesionMaps.xy);
    float3 color = baseColor * (1.0 - weights.x - weights.y);
    UNITY_BRANCH if (weights.x > 0.0)
    {
        float2 targetUV = TRANSFORM_TEX(uv, _HoTesionStretchBaseColor);
        color += weights.x * _HoTesionStretchColor.rgb * SAMPLE_TEXTURE2D(
            _HoTesionStretchBaseColor, sampler_HoTesionStretchBaseColor, targetUV).rgb;
    }
    UNITY_BRANCH if (weights.y > 0.0)
    {
        float2 targetUV = TRANSFORM_TEX(uv, _HoTesionCompressionBaseColor);
        color += weights.y * _HoTesionCompressionColor.rgb * SAMPLE_TEXTURE2D(
            _HoTesionCompressionBaseColor, sampler_HoTesionCompressionBaseColor, targetUV).rgb;
    }
    return color;
}

half3 SkinTensionNormal(half3 baseNormal, float2 uv, float4 tension)
{
    float2 weights = SkinTensionWeights(tension, _HoTesionMaps.zw);
    float3 normal = baseNormal * (1.0 - weights.x - weights.y);
    UNITY_BRANCH if (weights.x > 0.0)
    {
        float2 targetUV = TRANSFORM_TEX(uv, _HoTesionStretchBaseColor);
        normal += weights.x * UnpackNormalScale(SAMPLE_TEXTURE2D(
            _HoTesionStretchNormal, sampler_HoTesionStretchNormal, targetUV), _HoTesionStretchNormalScale);
    }
    UNITY_BRANCH if (weights.y > 0.0)
    {
        float2 targetUV = TRANSFORM_TEX(uv, _HoTesionCompressionBaseColor);
        normal += weights.y * UnpackNormalScale(SAMPLE_TEXTURE2D(
            _HoTesionCompressionNormal, sampler_HoTesionCompressionNormal, targetUV), _HoTesionCompressionNormalScale);
    }
    float lengthSquared = dot(normal, normal);
    return lengthSquared > 1e-8 ? normal * rsqrt(lengthSquared) : baseNormal;
}
#endif

#endif
