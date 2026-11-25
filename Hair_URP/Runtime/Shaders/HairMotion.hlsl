#include "HairInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"

struct HairMotionAttributes
{
    float4 positionOS : POSITION;
    float2 uv : TEXCOORD0;
    float3 previousPositionOS : TEXCOORD4;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct HairMotionVaryings
{
    float4 positionCS : SV_POSITION;
    float4 positionNow : TEXCOORD0;
    float4 positionPrevious : TEXCOORD1;
    float2 uv : TEXCOORD2;
    UNITY_VERTEX_OUTPUT_STEREO
};

HairMotionVaryings HairMotionVertex(HairMotionAttributes input)
{
    HairMotionVaryings output = (HairMotionVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    float4 previous = unity_MotionVectorsParams.x > 0.5
        ? float4(input.previousPositionOS, 1.0) : input.positionOS;
    output.positionNow = mul(_NonJitteredViewProjMatrix, mul(UNITY_MATRIX_M, input.positionOS));
    output.positionPrevious = mul(_PrevViewProjMatrix, mul(UNITY_PREV_MATRIX_M, previous));
    output.uv = input.uv;
    return output;
}

float4 HairMotionFragment(HairMotionVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(1.5h - _SurfaceMode);
#if defined(_ALPHATEST_ON)
    ClipHairAlpha(SampleHairBase(input.uv).a);
#endif
    return float4(CalcNdcMotionVectorFromCsPositions(input.positionNow, input.positionPrevious), 0.0, 0.0);
}
