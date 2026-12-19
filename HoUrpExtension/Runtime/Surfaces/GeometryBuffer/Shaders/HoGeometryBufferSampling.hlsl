#ifndef HO_EXT_GEOMETRY_BUFFER_SAMPLING_INCLUDED
#define HO_EXT_GEOMETRY_BUFFER_SAMPLING_INCLUDED

#define HO_EXT_GEOMETRY_BUFFER_DEPTH_EPSILON 0.0001
#define HO_EXT_GEOMETRY_BUFFER_NORMAL_EPSILON 0.0001

float _HoGeometryBufferCoverageTextureValid;
float _HoGeometryBufferOutlineCoverageTextureValid;
TEXTURE2D_X(_HoGeometryBufferCoverageTexture);
TEXTURE2D_X(_HoGeometryBufferOutlineCoverageTexture);

half HoExtGeometryBufferCoverage(half4 normalDepth)
{
    return step(HO_EXT_GEOMETRY_BUFFER_DEPTH_EPSILON, normalDepth.a);
}

half HoExtGeometryBufferCoverageAt(float2 uv, half4 normalDepth)
{
    half coverage = HoExtGeometryBufferCoverage(normalDepth);
    [branch] if (_HoGeometryBufferCoverageTextureValid > 0.5)
        coverage = SAMPLE_TEXTURE2D_X_LOD(_HoGeometryBufferCoverageTexture, sampler_PointClamp, uv, 0.0).r;
    return coverage;
}

half HoExtGeometryBufferOutlineCoverageAt(float2 uv, half4 outlineNormalDepth)
{
    half coverage = HoExtGeometryBufferCoverage(outlineNormalDepth);
    [branch] if (_HoGeometryBufferOutlineCoverageTextureValid > 0.5)
        coverage = SAMPLE_TEXTURE2D_X_LOD(_HoGeometryBufferOutlineCoverageTexture, sampler_PointClamp, uv, 0.0).r;
    return coverage;
}

half HoExtGeometryBufferNormalValid(half4 normalDepth)
{
    return HoExtGeometryBufferCoverage(normalDepth) * step(HO_EXT_GEOMETRY_BUFFER_NORMAL_EPSILON, dot(normalDepth.rgb, normalDepth.rgb));
}

float HoExtGeometryBufferLinearDepthOrFar(half4 normalDepth, float farDepth)
{
    return lerp(farDepth, (float)normalDepth.a, HoExtGeometryBufferCoverage(normalDepth));
}

half3 HoExtGeometryBufferEncodedNormalOrBlack(half4 normalDepth)
{
    return normalDepth.rgb * HoExtGeometryBufferNormalValid(normalDepth);
}

float3 HoExtGeometryBufferWorldNormalOrZero(half4 normalDepth)
{
    half validNormal = HoExtGeometryBufferNormalValid(normalDepth);
    if (validNormal < 0.5)
    {
        return 0.0;
    }

    return normalize((float3)normalDepth.rgb * 2.0 - 1.0);
}

#endif
