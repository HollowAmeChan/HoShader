#ifndef HOSHADER_ZZZ_FACE_EYE_SURFACE_INCLUDED
#define HOSHADER_ZZZ_FACE_EYE_SURFACE_INCLUDED

// Installed 3.3.0 Face PS1500/VS60 and Eye PS480/VS0: local operations only.
// Head matrices, signed light angle, entity data and texture producers are explicit inputs.
// No missing producer is replaced by a light or neutral texture here.
struct ZZZFaceVertexBlue
{
    uint packed;
    float useLightmap;
    float regionCode;
    uint region;
};

uint ZZZFaceRegion(float regionCode)
{
    return regionCode < 0.600000024 ? 2u : (regionCode < 0.800000012 ? 1u : 0u);
}

ZZZFaceVertexBlue ZZZDecodeFaceVertexBlue(float blue)
{
    ZZZFaceVertexBlue result;
    // Source COLOR is UNorm. Conversion outside [0,1] is intentionally unqualified.
    result.packed = (uint)(blue * 255.0 + 0.5);
    result.useLightmap = (float)(result.packed & 16u);
    result.regionCode = -(float)(result.packed & 3u) * 0.200000003 + 0.899999976;
    result.region = ZZZFaceRegion(result.regionCode);
    return result;
}

float2 ZZZFaceEyeLightmapUV(float2 uv0, float signedLightAngle)
{
    return float2(signedLightAngle > 0.0 ? 1.0 - uv0.x : uv0.x, uv0.y);
}

float ZZZFaceEyeFallbackThreshold(float2 uv3, float signedLightAngle)
{
    return signedLightAngle > 0.0 ? uv3.y : uv3.x;
}

struct ZZZFaceEyeLightmap
{
    float threshold;
    float lighting;
    float blend;
    float noseMask;
};

ZZZFaceEyeLightmap ZZZDecodeFaceEyeLightmap(float4 selectedSample, float4 uv0Sample,
    float useLightmap, float fallbackThreshold)
{
    float3 selected = saturate(selectedSample.rga);
    ZZZFaceEyeLightmap result;
    result.threshold = useLightmap > 0.5 ? selected.x : fallbackThreshold;
    result.lighting = selected.y > 0.400000006 && selected.y < 0.949999988
        ? selected.y : saturate(uv0Sample.g);
    result.blend = useLightmap > 0.5 ? selected.z : 1.0;
    result.noseMask = saturate(uv0Sample.b); // Face PS only; Eye does not read B.
    return result;
}

float3 ZZZFaceEyeGeometricNormal(float3 interpolatedNormal)
{
    // The selected Face/Eye fragments normalize the geometric normal and do not
    // branch on SV_IsFrontFace. A zero-length input is undefined in the source.
    return interpolatedNormal * rsqrt(dot(interpolatedNormal, interpolatedNormal));
}

float ZZZFaceNoseLineSelector(float3 normalizedView, float3 headRow0, float3 headRow1,
    float horizontalDisplacement, float lookDownDisplacement, float diffuseAlpha)
{
    float horizontal = dot(headRow0, normalizedView);
    float vertical = dot(headRow1, normalizedView);
    float threshold = saturate((0.850000024 + horizontal) * 1.33333337);
    threshold = threshold * (horizontalDisplacement - lookDownDisplacement) + lookDownDisplacement;
    float selector = saturate((vertical - threshold) * 50.0);
    return selector - diffuseAlpha >= 0.0 ? 1.0 : 0.0;
}

int2 ZZZEyeLookupCoordinate(float vertexRed)
{
    // Eye VS0 uses truncation, unlike the +0.5 conversion of COLOR.b above.
    uint packed = (uint)(255.0 * vertexRed);
    return int2((int)(packed & 15u), 15 - (int)(packed >> 4u));
}

float4 ZZZDecodeEyeLookup(float4 texel)
{
    // Load at integer coordinates in the vertex stage, then interpolate this value.
    return texel * float4(2.0, 2.0, 2.0, 1.0);
}

float4 ZZZApplyEyeLookup(float4 tintedOverlayDiffuse, float4 interpolatedLookup)
{
    return tintedOverlayDiffuse * interpolatedLookup;
}

#endif
