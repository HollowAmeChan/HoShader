#ifndef HOSHADER_ENDFIELD_OUTLINE_GEOMETRY_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_GEOMETRY_INCLUDED

// Original post-skin Outline arithmetic. The caller supplies owned current-camera inputs.
// Exact Akekuri draw100 VS SHA4F58C14B...AE9E66C829D1061, suffix249..322.
// Inputs are post-skin current-Unity adapters; native palette/previous-pose
// producers and source matrices must be established separately by the caller.
struct EndfieldOutlineGeometryResult
{
    float4 positionCS;
    float3 currentExpandedXYW;
    float3 previousExpandedXYW;
};

float3 EndfieldOutlineNativeVertexNormalize(float3 direction)
{
    // Source Hair/Cloth VS pre-smooth N/T guard. Projected XY later has no
    // floor in the original program and intentionally retains that behavior.
    precise float inverseLength=rsqrt(max(dot(direction,direction),asfloat(0x00800000u)));
    return direction*inverseLength;
}

float EndfieldOutlineNativeHalfFov(float projectionY)
{
    precise float tangent = -1.0 / projectionY;
    precise float absolute = abs(tangent);
    precise float low = absolute < 1.0 ? absolute : 1.0 / absolute;
    precise float square = low * low;
    precise float polynomial = mad(square, asfloat(0x3db2c69fu), asfloat(0xbe9a91fbu));
    polynomial = mad(polynomial, square, 1.0);
    precise float small = low * polynomial;
    precise float large = mad(-polynomial, low, asfloat(0x3fc90fdbu));
    precise float angle = absolute < 1.0 ? small : large;
    return tangent < 0.0 ? -angle : angle;
}

float3 EndfieldOutlineNativeRasterNormal(float3 normalizedNormalWS,
    float4 normalizedTangentWS, float2 smoothNormalTS, float averageNormal)
{
    precise float z = sqrt(1.0 - min(dot(smoothNormalTS, smoothNormalTS), 1.0));
    precise float3 bitangent = cross(normalizedNormalWS, normalizedTangentWS.xyz) * normalizedTangentWS.w;
    precise float3 smooth = mad(normalizedTangentWS.xyz, smoothNormalTS.x, bitangent * smoothNormalTS.y);
    smooth = mad(normalizedNormalWS, z, smooth);
    // Source does not normalize the smooth result; its projected XY is
    // normalized later. The PS still receives normalizedNormalWS, not smooth.
    return averageNormal > .5 ? smooth : normalizedNormalWS;
}

EndfieldOutlineGeometryResult EndfieldOutlineNativeGeometry(
    float4 carrierClip, float3 previousClipXYW, float3 rasterNormalWS,
    float3x3 clipLinearFromWorld, float projectionY, float2 projectionDepth,
    float4 screenSize, float farPlane, float orthographic,
    float2 rasterJitterUV, float2 maskRG, float width, float offsetZ)
{
    // screenSize must be (width,height,1/width,1/height), NOT the Unity
    // _ScreenParams.zw=(1+1/width,1+1/height) convention.
    precise float angle = EndfieldOutlineNativeHalfFov(projectionY);
    precise float2 projected = mul(clipLinearFromWorld, rasterNormalWS).xy;
    projected *= rsqrt(dot(projected, projected));
    projected *= float2(screenSize.y / screenSize.x, 1.0);
    precise float widthScale = (asfloat(0x3ec90fd9u) / angle) * width;
    projected *= widthScale;
    precise float distance = saturate((carrierClip.w * angle) * asfloat(0x4092ad5du));
    projected *= distance;
    precise float2 candidate = projected * asfloat(0x3ba3d70au);
    precise float maxMinimumW = asfloat(0x3fc90fd9u) / angle;
    precise float minimumW = min(max(carrierClip.w, 0.0), maxMinimumW);
    precise float2 minimum = minimumW * screenSize.zw;
    precise float2 signedMinimum = sign(projected) * minimum;
    precise float2 offset = float2(abs(candidate.x) < minimum.x ? signedMinimum.x : candidate.x,
        abs(candidate.y) < minimum.y ? signedMinimum.y : candidate.y);
    EndfieldOutlineGeometryResult result;
    precise float2 raster = mad(-carrierClip.w * rasterJitterUV,
        float2(2.0, -2.0), carrierClip.xy);
    result.positionCS.xy = mad(offset, maskRG.x, raster);
    precise float maskedDepthOffset = maskRG.y * offsetZ;
    precise float displacedViewZ = mad(maskedDepthOffset, asfloat(0xbdcccccdu), -carrierClip.w);
    precise float displacedProjection = mad(displacedViewZ, projectionDepth.x, projectionDepth.y);
    precise float perspectiveDepth = (carrierClip.w * displacedProjection) / -displacedViewZ;
    precise float orthographicDepth = carrierClip.z + (maskedDepthOffset * asfloat(0xbdcccccdu)) / farPlane;
    result.positionCS.z = orthographic == 0.0 ? perspectiveDepth : orthographicDepth;
    result.positionCS.w = carrierClip.w;
    result.currentExpandedXYW = float3(mad(offset, maskRG.x, carrierClip.xy), carrierClip.w);
    result.previousExpandedXYW = float3(mad(offset, maskRG.x, previousClipXYW.xy), previousClipXYW.z);
    return result;
}

#endif
