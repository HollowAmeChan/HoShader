#ifndef HOSHADER_SKIN_MOTION_INCLUDED
#define HOSHADER_SKIN_MOTION_INCLUDED
#if defined(HOSHADER_EYE_MOTION)
#include "EyeInput.hlsl"
#else
#include "SkinInput.hlsl"
#endif
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"

struct SkinMotionAttributes
{
    float4 positionOS : POSITION;
    float2 uv : TEXCOORD0;
    float3 previousPositionOS : TEXCOORD4;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct SkinMotionVaryings
{
    float4 positionCS : SV_POSITION;
    float4 positionNow : TEXCOORD0;
    float4 positionPrevious : TEXCOORD1;
    float2 uv : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};
SkinMotionVaryings SkinMotionVertex(SkinMotionAttributes input)
{
    SkinMotionVaryings output = (SkinMotionVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    float4 previous = unity_MotionVectorsParams.x == 1.0
        ? float4(input.previousPositionOS, 1.0) : input.positionOS;
    output.positionNow = mul(_NonJitteredViewProjMatrix, mul(UNITY_MATRIX_M, input.positionOS));
    output.positionPrevious = mul(_PrevViewProjMatrix, mul(UNITY_PREV_MATRIX_M, previous));
    output.uv = input.uv;
    return output;
}
float4 SkinMotionFragment(SkinMotionVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
#if defined(HOSHADER_EYE_MOTION)
    EyeClipSolidCoverage(TRANSFORM_TEX(input.uv, _BaseMap));
#else
    SkinClipCoverage(input.uv);
#endif
    return float4(CalcNdcMotionVectorFromCsPositions(input.positionNow, input.positionPrevious), 0.0, 0.0);
}
#endif
