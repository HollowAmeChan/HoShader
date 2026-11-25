#ifndef HOSHADER_CLOTH_HO_RIM_INCLUDED
#define HOSHADER_CLOTH_HO_RIM_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

#if defined(_HO_HAIR_RIM_AVAILABLE)

// These layouts match the Ho character Rim and object palette producer buffers.
struct ClothHoRimSource
{
    float4 directionWidth;
    float4 colorSoftness;
    float4 region;
    float4 shadow;
    float4 tile;
    float4x4 worldToShadow;
};

struct ClothHoRimPart
{
    uint4 identityData; // Identity, name hash, tags, and canonical identity.
    float4 materialData0;
    uint4 materialData1;
    float4 displayColor;
};

StructuredBuffer<ClothHoRimSource> _HoRimLights;
StructuredBuffer<ClothHoRimPart> _HoObjectBufferEntries;
StructuredBuffer<uint4> _HoObjectBufferGroups;
StructuredBuffer<uint> _HoOBSelectionMembership;
float4 _HoRimGroupRanges[256];
float4 _HoRimAtlasSize;
float _HoRimActive;
uint _HoRimLightCount;
float _HoObjectBufferPartCount;
float _HoObjectBufferSelectionCount;
float _HoOBSelectionMembershipCount;
TEXTURE2D_FLOAT(_HoRimShadowAtlas);

bool ClothHoRimReceivesIdentity(uint identity, float4 query)
{
    uint kind = (uint)round(query.x);
    uint value = (uint)round(query.y);
    uint group = identity >> 8u;
    if (kind == 2u) // Group
        return group == value;
    if (kind == 3u && identity == value) // Identity
        return true;
    if (kind != 3u && kind != 7u) // SelectionGroup
        return false;

    uint4 groupRow = _HoObjectBufferGroups[group];
    uint slot = identity & 0xFFu;
    uint row = groupRow.x + slot;
    if (slot >= groupRow.y || row >= (uint)_HoObjectBufferPartCount)
        return false;

    if (kind == 3u)
        return value >= 256u && value <= 65535u && _HoObjectBufferEntries[row].identityData.w == value;

    if (value == 0u || value > (uint)_HoObjectBufferSelectionCount || row >= (uint)_HoOBSelectionMembershipCount)
        return false;

    uint bit = value - 1u;
    uint word = _HoOBSelectionMembership[row * 8u + (bit >> 5u)];
    return (word & (1u << (bit & 31u))) != 0u;
}

float ClothHoRimVisibility(ClothHoRimSource source, float3 positionWS, float3 normalWS)
{
    if (source.shadow.x < 0.5)
        return 1.0;

    float3 projected = mul(source.worldToShadow, float4(positionWS + normalWS * source.shadow.z, 1.0)).xyz;
    float strength = saturate(source.shadow.y);
    if (any(projected < 0.0) || any(projected > 1.0))
        return 1.0 - strength;

    float2 texelSize = _HoRimAtlasSize.xy;
    float2 uv = source.tile.xy + projected.xy * source.tile.zw;
    float2 tileMin = source.tile.xy + texelSize * 0.5;
    float2 tileMax = source.tile.xy + source.tile.zw - texelSize * 0.5;
    float visibleSamples = 0.0;
    [unroll] for (int y = -1; y <= 1; ++y)
    {
        [unroll] for (int x = -1; x <= 1; ++x)
        {
            float2 shadowUV = clamp(uv + float2(x, y) * texelSize, tileMin, tileMax);
            float rawDepth = SAMPLE_TEXTURE2D_LOD(_HoRimShadowAtlas, sampler_PointClamp, shadowUV, 0).r;
#if UNITY_REVERSED_Z
            visibleSamples += step(rawDepth, projected.z + source.shadow.w);
#else
            visibleSamples += step(projected.z - source.shadow.w, rawDepth);
#endif
        }
    }
    return lerp(1.0, visibleSamples / 9.0, strength);
}

float ClothHoRimEdge(float edge, float edgeDerivative, float width, float softness)
{
    float low = lerp(0.8, 0.2, saturate(width));
    float high = lerp(0.9, 0.5, saturate(width));
    float midpoint = (low + high) * 0.5;
    float feather = max((high - low) * saturate(softness), max(edgeDerivative, 1e-4) * 0.5);
    return smoothstep(midpoint - feather, midpoint + feather, edge);
}

#endif

half3 EvaluateClothHoRim(float3 positionWS, float3 normalWS, float3 viewDirection, uint identity)
{
#if defined(_HO_HAIR_RIM_AVAILABLE)
    uint group = identity >> 8u;
    if (_HoRimActive < 0.5 || group == 0u || _HoRimLightCount == 0u)
        return 0.0;

    float4 range = _HoRimGroupRanges[group];
    uint begin = min((uint)range.x, _HoRimLightCount);
    uint end = min(begin + (uint)range.y, _HoRimLightCount);
    float3 cameraBackward = normalize(UNITY_MATRIX_V[2].xyz);
    float edge = 1.0 - saturate(abs(dot(normalWS, viewDirection)));
    float edgeDerivative = fwidth(edge);
    float3 radiance = 0.0;
    [loop] for (uint i = begin; i < end; ++i)
    {
        ClothHoRimSource source = _HoRimLights[i];
        if (!ClothHoRimReceivesIdentity(identity, source.region))
            continue;

        float3 direction = source.directionWidth.xyz;
        direction -= cameraBackward * dot(cameraBackward, direction);
        float lengthSquared = dot(direction, direction);
        if (lengthSquared < 1e-8)
            continue;

        float side = saturate(dot(normalWS, direction * rsqrt(lengthSquared)));
        float edgeGate = ClothHoRimEdge(edge, edgeDerivative, source.directionWidth.w, source.colorSoftness.w);
        float response = side * edgeGate;
        if (response > 0.0)
            radiance += source.colorSoftness.rgb * response * ClothHoRimVisibility(source, positionWS, normalWS);
    }
    return (half3)radiance;
#else
    return 0.0;
#endif
}

#endif
