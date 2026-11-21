#ifndef HOSHADER_ZZZ_OUTLINE_INCLUDED
#define HOSHADER_ZZZ_OUTLINE_INCLUDED

// Installed ordinary CharacterOutline VS24 / FaceOutline VS12 local geometry.
// No outline draw, MRT/stencil state, light producer or previous-frame history is installed.
float3 ZZZDecodeOutlineDirectionOS(float3 normalOS, float4 tangentOS, float2 uv1)
{
    float z = sqrt(1.0 - min(1.0, dot(uv1, uv1)));
    float3 bitangent = normalOS.yzx * tangentOS.zxy - tangentOS.yzx * normalOS.zxy;
    bitangent = tangentOS.w * bitangent;
    float3 direction = uv1.y * bitangent;
    direction = uv1.x * tangentOS.xyz + direction;
    return z * normalOS + direction;
}

// Rows are the exact world-to-object xyz coefficient vectors dotted by the source.
float3 ZZZTransformOutlineDirection(float3 directionOS, float3 inverseRow0,
    float3 inverseRow1, float3 inverseRow2)
{
    float3 direction = float3(dot(directionOS, inverseRow0), dot(directionOS, inverseRow1), dot(directionOS, inverseRow2));
    return direction * rsqrt(max(1.17549435e-38, dot(direction, direction)));
}

float2 ZZZOutlineDirectionViewXY(float3 directionWS, float2 viewX, float2 viewY, float2 viewZ)
{
    float2 direction = viewY * directionWS.y;
    direction = viewX * directionWS.x + direction;
    direction = viewZ * directionWS.z + direction;
    float3 normalizedInput = float3(direction, 9.99999975e-06);
    return direction * rsqrt(dot(normalizedInput, normalizedInput));
}

float ZZZOutlineBaseWidth(float viewZ, float inverseProjectionY, float4 orthoParams)
{
    float distance = -viewZ * inverseProjectionY;
    float3 factors = saturate(distance * float3(10.0, 1.0, 0.5) + float3(0.0, -0.100000001, -1.04999995));
    float width = 0.00104999996 * factors.x;
    float transition = -factors.x * 0.00104999996 + 0.00499999989;
    width = factors.y * transition + width;
    transition = 0.00350000011 - width;
    width = factors.z * transition + width;
    transition = orthoParams.y * 0.00499999989 - width;
    return orthoParams.w * transition + width;
}

float ZZZOutlineStyleScale(float viewZ, float inverseProjectionY, float4 charStyle)
{
    // charStyle.y must be nonzero when its branch is active, matching the source domain.
    float scale = viewZ * inverseProjectionY + charStyle.x;
    scale = scale / charStyle.y;
    scale = min(1.0, abs(scale));
    scale = scale * (1.0 - charStyle.z) + charStyle.z;
    return charStyle.w > 0.5 ? scale : 1.0;
}

float3 ZZZDisplaceOutlineViewPosition(float3 positionVS, float2 directionViewXY,
    float inverseProjectionY, float4 orthoParams, float4 charStyle, float outlineWidth,
    float vertexRed, float vertexGreen, float maximumZOffset)
{
    float width = ZZZOutlineBaseWidth(positionVS.z, inverseProjectionY, orthoParams);
    float vertexWidth = outlineWidth * vertexRed;
    width = vertexWidth * width;
    float2 displacement = directionViewXY * width;
    float styleScale = ZZZOutlineStyleScale(positionVS.z, inverseProjectionY, charStyle);
    positionVS.xy = displacement * styleScale + positionVS.xy;
    // Zero post-extrusion position has undefined source normalization and is excluded.
    float3 ray = positionVS * rsqrt(dot(positionVS, positionVS));
    ray = ray * (vertexGreen - 0.501999974);
    return ray * maximumZOffset + positionVS;
}

float ZZZFaceOutlineRegionCode(float vertexBlue)
{
    // Ordinary Face outline truncates. The Face surface's +0.5 packing is different.
    int packed = (int)(255.0 * vertexBlue);
    packed = packed & 3;
    return -(float)packed * 0.200000003 + 0.899999976;
}

#endif
