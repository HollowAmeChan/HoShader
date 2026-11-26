#include "EnvironmentInput.hlsl"

#if defined(LOD_FADE_CROSSFADE)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

struct EnvironmentObjectBufferAttributes
{
    float3 positionOS : POSITION;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct EnvironmentObjectBufferVaryings
{
    float4 positionCS : SV_POSITION;
    float2 baseUV : TEXCOORD0;
    nointerpolation uint owner : TEXCOORD1;
    UNITY_VERTEX_OUTPUT_STEREO
};

EnvironmentObjectBufferVaryings EnvironmentObjectBufferVertex(EnvironmentObjectBufferAttributes input)
{
    EnvironmentObjectBufferVaryings output = (EnvironmentObjectBufferVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionCS = TransformObjectToHClip(input.positionOS);
    output.baseUV = TRANSFORM_TEX(input.uv, _BaseMap);
    output.owner = unity_RendererUserValue & 0xFFFFu;
    return output;
}

struct EnvironmentObjectBufferOutput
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

EnvironmentObjectBufferOutput EnvironmentObjectBufferFragment(EnvironmentObjectBufferVaryings input)
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(0.5h - _Surface);
    // Owner zero is the cleared background and cannot claim a registered surface's depth.
    clip((float)input.owner - 0.5);
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(input.positionCS);
#endif
#if defined(_ALPHATEST_ON)
    EnvironmentCoverage(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.baseUV).a, false);
#endif

    EnvironmentObjectBufferOutput output = (EnvironmentObjectBufferOutput)0;
#if defined(_HO_OBJECT_BUFFER_MSAA)
    output.sampleId = HoBufferOwnerSampleEncode(input.owner);
#else
    output.id0.rg = EncodeEnvironmentOwner(input.owner);
    output.coverage.r = 1.0;
#endif
    return output;
}
