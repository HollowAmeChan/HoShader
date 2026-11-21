#ifndef HOSHADER_WUWA_SURFACE_DECODE_INCLUDED
#define HOSHADER_WUWA_SURFACE_DECODE_INCLUDED

// Recovered from the exact captured SM5 body PS 9e859bf355d88069.
// Scope: its tangent-normal reconstruction, before TBN transformation.
// Source instruction sequence: sample t0.xywz, xy*2-1, clamp residual,
// sqrt, then scale x/y and lerp z from 1 by native cb4[91].z.
// Preserve the nonstandard Z clamp; do not substitute UnpackNormal/normalize.
float3 WuwaDecodeBodyTangentNormal(float2 packedXY, float nativeStrength)
{
    float2 xy = packedXY * 2.0 - 1.0;
    float z = sqrt(clamp(1.0 - dot(xy, xy), 0.00784299988, 0.992156982));
    return float3(xy * nativeStrength, (z - 1.0) * nativeStrength + 1.0);
}

// Native body PS samples RegionIDTex.r at explicit mip cb0[149].y and
// selects the low/high nibble using TypeMask.a. A zero high nibble is absent.
// This helper decodes that selector; it does not assign a physical meaning to an ID.
uint WuwaDecodeBodyRegionID(float packedRegion, float typeMaskAlpha)
{
    uint packedID = (uint)(packedRegion * 255.5);
    uint lowID = packedID & 15u;
    uint highID = packedID >> 4;
    return highID > 0u && typeMaskAlpha >= 0.5 ? highID : lowID;
}

// MRT6.w is a byte-normalized field assembled by the native surface writers.
// The AO source is quantized to a byte and its low four bits are replaced by
// the material FFT response nibble. Keep the two domains separate because the
// FFT nibble is not an AO value and its producer remains feature-dependent.
void WuwaDecodeMrt6PackedAOFFT(float packedValue, out float materialAOWeight, out uint fftNibble)
{
    uint packed = (uint)round(saturate(packedValue) * 255.0);
    uint aoBits = packed & 0xf0u;
    materialAOWeight = (float)aoBits / 255.0;
    fftNibble = packed & 0x0fu;
}

// Native MRT2 RGB stores sqrt(saturate(surfaceColor)); deferred consumers must
// decode it before lighting. This is not an sRGB transfer function.
float3 WuwaEncodeBodyGBufferColor(float3 surfaceColor)
{
    return sqrt(saturate(surfaceColor));
}

// Octahedral encoding observed in the same native GBuffer writer.
// Caller supplies the original normalized world normal. This is encoding only,
// not a replacement for the original material response or deferred lighting.
float2 WuwaEncodeGBufferNormal(float3 normalWS)
{
    float2 p = normalWS.xy / dot(abs(normalWS), float3(1.0, 1.0, 1.0));
    float2 signs = float2(p.x >= 0.0 ? 1.0 : -1.0, p.y >= 0.0 ? 1.0 : -1.0);
    float2 reflected = (1.0 - abs(p.yx)) * signs;
    p = normalWS.z <= 0.0 ? reflected : p;
    return p * 0.5 + 0.5;
}

#endif
