#ifndef HO_EFFECT_SEMANTIC_INCLUDED
#define HO_EFFECT_SEMANTIC_INCLUDED

#include "effect_forward.hlsl"
#include "Packages/jp.lilxyzw.liltoon.urp.extensions/Runtime/ObjectBuffer/Shaders/HoObjectBufferPalette.hlsl"
#include "Packages/jp.lilxyzw.liltoon.urp.extensions/Runtime/SurfaceBuffer/Shaders/HoSurfaceBufferCommon.hlsl"

float4 _HoSemanticLaneIds0;
float4 _HoSemanticLaneIds1;
float4 _HoSemanticLaneTagMasks0;
float4 _HoSemanticLaneTagMasks1;

struct EffectSurfaceSemanticOutput
{
    half4 owner : SV_Target0;
    half4 lane0 : SV_Target1;
    half4 lane1 : SV_Target2;
    half4 lane2 : SV_Target3;
    half4 lane3 : SV_Target4;
};

float EffectSemanticLaneId(uint laneIndex)
{
    float4 ids = laneIndex < 4u ? _HoSemanticLaneIds0 : _HoSemanticLaneIds1;
    return ids[laneIndex & 3u];
}

float EffectSemanticLaneTagMask(uint laneIndex)
{
    float4 masks = laneIndex < 4u ? _HoSemanticLaneTagMasks0 : _HoSemanticLaneTagMasks1;
    return masks[laneIndex & 3u];
}

float2 EffectSemanticLane(uint laneIndex, uint partTags, float weight)
{
    uint tagMask = (uint)round(max(0.0, EffectSemanticLaneTagMask(laneIndex)));
    if (tagMask == 0u || (partTags & tagMask) == 0u)
    {
        return float2(0.0, 0.0);
    }

    uint semanticId = (uint)round(clamp(EffectSemanticLaneId(laneIndex), 0.0, 255.0));
    return float2((float)semanticId / 255.0, saturate(weight));
}

float4 EffectSemanticPackRow(uint laneIndexA, uint laneIndexB, uint partTags, float weight)
{
    float2 laneA = EffectSemanticLane(laneIndexA, partTags, weight);
    float2 laneB = EffectSemanticLane(laneIndexB, partTags, weight);
    return float4(laneA.x, laneA.y, laneB.x, laneB.y);
}

EffectSurfaceSemanticOutput EffectSurfaceSemanticFrag(EffectVaryings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    clip(min(_SurfaceEnabled, _ZWrite) - 0.5);

    float faceSign = IS_FRONT_VFACE(facing, 1.0, -1.0);
    EffectSurface surface;
    surface.positionWS = input.positionWS;
    surface.normalWS = normalize(input.normalWS) * faceSign;
    surface.uv01 = input.uv01;
    surface.uv23 = input.uv23;
    surface.screenPos = input.screenPos;

    float4 layers = EffectEvaluateLayers(surface);
    EffectClip(layers.a);

    uint partId = unity_RendererUserValue & 0xFFFFu;
    uint partTags = HoObjectBufferLoadPart(partId).tags;
    float weight = saturate(_HoSemanticWeight);
    if (_HoSemanticMaskOn > 0.5)
    {
        weight *= saturate(EFFECT_SAMPLE(_HoSemanticWeightTex, input.uv01.xy).r);
    }

    EffectSurfaceSemanticOutput output;
    float2 owner = HoSurfaceOwnerEncode(partId);
    output.owner = half4((half2)owner, 0.0h, 0.0h);
    output.lane0 = (half4)EffectSemanticPackRow(0u, 1u, partTags, weight);
    output.lane1 = (half4)EffectSemanticPackRow(2u, 3u, partTags, weight);
    output.lane2 = (half4)EffectSemanticPackRow(4u, 5u, partTags, weight);
    output.lane3 = (half4)EffectSemanticPackRow(6u, 7u, partTags, weight);
    return output;
}

#endif
