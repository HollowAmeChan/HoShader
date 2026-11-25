#ifndef HOSHADER_HAIR_SURFACE_SEMANTIC_INCLUDED
#define HOSHADER_HAIR_SURFACE_SEMANTIC_INCLUDED

#include "HairInput.hlsl"

TEXTURE2D(_HoSemanticMask);
SAMPLER(sampler_HoSemanticMask);

struct HairSemanticAttributes
{
    float3 positionOS : POSITION;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct HairSemanticVaryings
{
    float4 positionCS : SV_POSITION;
#if defined(HOSHADER_HAIR_CORRELATED_SEMANTIC)
    sample float2 uv : TEXCOORD0;
#else
    float2 uv : TEXCOORD0;
#endif
    nointerpolation uint owner : TEXCOORD1;
    UNITY_VERTEX_OUTPUT_STEREO
};

HairSemanticVaryings HairSemanticVertex(HairSemanticAttributes input)
{
    HairSemanticVaryings output = (HairSemanticVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionCS = TransformObjectToHClip(input.positionOS);
    output.uv = input.uv;
    output.owner = unity_RendererUserValue & 0xFFFFu;
    return output;
}

float2 EncodeHairSemanticOwner(uint owner)
{
    return float2(owner >> 8u, owner & 0xFFu) / 255.0;
}

float GetHairSemanticWeight(float2 uv)
{
    return saturate(_HoSemanticWeight) * saturate(SAMPLE_TEXTURE2D(_HoSemanticMask, sampler_HoSemanticMask, uv).r);
}

#if defined(HOSHADER_HAIR_CORRELATED_SEMANTIC)

float4 HairCorrelatedSemanticFragment(HairSemanticVaryings input, uint sampleIndex : SV_SampleIndex) : SV_Target0
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(1.5h - _SurfaceMode);
    float2 uv = EvaluateAttributeAtSample(input.uv, sampleIndex);
#if defined(_ALPHATEST_ON)
    ClipHairAlpha(SampleHairBase(uv).a);
#endif
    clip((float)input.owner - 0.5);
    // Packet layout is owner high byte, owner low byte, scalar weight, written flag.
    return float4(EncodeHairSemanticOwner(input.owner), GetHairSemanticWeight(uv), 1.0);
}

#else

// Palette rows match HoObjectBufferPaletteData.cs: 64 bytes per part and 16 bytes per group.
struct HairSemanticPart
{
    uint partId;
    uint nameHash;
    uint tags;
    uint canonicalPartId;
    float thickness;
    float curvature;
    float transmittance;
    float roughness;
    float metallic;
    float reflectance;
    float planarReflectionStrength;
    uint materialClass;
    float4 displayColor;
};

struct HairSemanticGroup
{
    uint rowBase;
    uint slotCount;
    uint tags;
    uint reserved;
};

StructuredBuffer<HairSemanticPart> _HoObjectBufferEntries;
StructuredBuffer<HairSemanticGroup> _HoObjectBufferGroups;
float _HoObjectBufferPartCount;
float4 _HoSemanticLaneIds0;
float4 _HoSemanticLaneIds1;
float4 _HoSemanticLaneTagMasks0;
float4 _HoSemanticLaneTagMasks1;

uint GetHairSemanticPartTags(uint owner)
{
    uint groupId = owner >> 8u;
    uint slotId = owner & 0xFFu;
    uint partCount = (uint)max(0.0, _HoObjectBufferPartCount);
    if (groupId == 0u || partCount == 0u)
        return 0u;

    HairSemanticGroup group = _HoObjectBufferGroups[groupId];
    uint partRow = group.rowBase + slotId;
    if (slotId >= group.slotCount || partRow >= partCount)
        return 0u;

    return _HoObjectBufferEntries[partRow].tags;
}

float2 EncodeHairSemanticLane(float semanticId, float tagMask, uint partTags, float weight)
{
    uint mask = (uint)round(max(tagMask, 0.0));
    if ((partTags & mask) == 0u)
        return 0.0;

    // A declared semantic with weight zero is still an explicit write.
    return float2(round(clamp(semanticId, 0.0, 255.0)) / 255.0, weight);
}

float4 EncodeHairSemanticPair(float2 semanticIds, float2 tagMasks, uint partTags, float weight)
{
    return float4(EncodeHairSemanticLane(semanticIds.x, tagMasks.x, partTags, weight),
                  EncodeHairSemanticLane(semanticIds.y, tagMasks.y, partTags, weight));
}

struct HairSemanticOutput
{
    float4 owner : SV_Target0;
    float4 lanes01 : SV_Target1;
    float4 lanes23 : SV_Target2;
    float4 lanes45 : SV_Target3;
    float4 lanes67 : SV_Target4;
};

HairSemanticOutput HairSemanticFragment(HairSemanticVaryings input)
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(1.5h - _SurfaceMode);
#if defined(_ALPHATEST_ON)
    ClipHairAlpha(SampleHairBase(input.uv).a);
#endif

    uint partTags = GetHairSemanticPartTags(input.owner);
    float weight = GetHairSemanticWeight(input.uv);
    HairSemanticOutput output;
    output.owner = float4(EncodeHairSemanticOwner(input.owner), 0.0, 0.0);
    output.lanes01 = EncodeHairSemanticPair(_HoSemanticLaneIds0.xy, _HoSemanticLaneTagMasks0.xy, partTags, weight);
    output.lanes23 = EncodeHairSemanticPair(_HoSemanticLaneIds0.zw, _HoSemanticLaneTagMasks0.zw, partTags, weight);
    output.lanes45 = EncodeHairSemanticPair(_HoSemanticLaneIds1.xy, _HoSemanticLaneTagMasks1.xy, partTags, weight);
    output.lanes67 = EncodeHairSemanticPair(_HoSemanticLaneIds1.zw, _HoSemanticLaneTagMasks1.zw, partTags, weight);
    return output;
}

#endif
#endif
