#ifndef HOSHADER_COMMERCIAL_SKIN_MOTION_INCLUDED
#define HOSHADER_COMMERCIAL_SKIN_MOTION_INCLUDED
#include "skin_urp_input.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"
#if defined(LOD_FADE_CROSSFADE)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif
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
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    return output;
}
float4 SkinMotionFragment(SkinMotionVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    ApplyAlphaClip(SampleAlbedoAlpha(input.uv).a);
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(input.positionCS);
#endif
    return float4(CalcNdcMotionVectorFromCsPositions(input.positionNow, input.positionPrevious), 0.0, 0.0);
}
#endif
