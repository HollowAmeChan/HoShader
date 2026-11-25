#ifndef HOSHADER_HAIR_OBJECT_BUFFER_INCLUDED
#define HOSHADER_HAIR_OBJECT_BUFFER_INCLUDED

#include "HairInput.hlsl"

struct HairObjectBufferAttributes
{
    float3 positionOS : POSITION;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct HairObjectBufferVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    nointerpolation uint owner : TEXCOORD1;
    UNITY_VERTEX_OUTPUT_STEREO
};

HairObjectBufferVaryings HairObjectBufferVertex(HairObjectBufferAttributes input)
{
    HairObjectBufferVaryings output = (HairObjectBufferVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionCS = TransformObjectToHClip(input.positionOS);
    output.uv = input.uv;
    output.owner = unity_RendererUserValue & 0xFFFFu;
    return output;
}

// The renderer selects the output signature to match its actual attachments.
struct HairObjectBufferOutput
{
#if defined(_HO_OBJECT_BUFFER_MSAA)
    float sampleId : SV_Target0;
    #if defined(_HO_OBJECT_BUFFER_SELECTION)
    float4 selection : SV_Target1;
    #endif
#else
    float4 id0 : SV_Target0;
    float4 id1 : SV_Target1;
    float4 coverage : SV_Target2;
    #if defined(_HO_OBJECT_BUFFER_SELECTION)
    float4 selection : SV_Target3;
    #endif
#endif
};

HairObjectBufferOutput HairObjectBufferFragment(HairObjectBufferVaryings input)
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    ClipHairHoFrontCoverage(input.uv);

    // Owner zero is the cleared background, and must not occlude a registered surface here.
    clip((float)input.owner - 0.5);

    HairObjectBufferOutput output = (HairObjectBufferOutput)0;
#if defined(_HO_OBJECT_BUFFER_MSAA)
    output.sampleId = (float)input.owner / 65535.0;
#else
    output.id0.rg = float2(input.owner >> 8u, input.owner & 0xFFu) / 255.0;
    output.coverage.r = 1.0;
#endif
    // The native material writer leaves the legacy Selection attachment cleared.
    return output;
}

#endif
