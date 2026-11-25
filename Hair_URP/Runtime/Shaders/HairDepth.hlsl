#ifndef HOSHADER_HAIR_DEPTH_INCLUDED
#define HOSHADER_HAIR_DEPTH_INCLUDED

#include "HairInput.hlsl"

struct HairDepthAttributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct HairDepthVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_OUTPUT_STEREO
};

HairDepthVaryings HairDepthVertex(HairDepthAttributes input)
{
    HairDepthVaryings output = (HairDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionCS = TransformObjectToHClip(input.positionOS);
    output.uv = input.uv;
    return output;
}

float HairDepthFragment(HairDepthVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(1.5h - _SurfaceMode);
#if defined(_ALPHATEST_ON)
    ClipHairAlpha(SampleHairBase(input.uv).a);
#endif
    return input.positionCS.z;
}

#endif
