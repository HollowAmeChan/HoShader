#include "EnvironmentInput.hlsl"

#if defined(LOD_FADE_CROSSFADE)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

struct EnvironmentDepthNormalsAttributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct EnvironmentDepthNormalsVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    half3 normalWS : TEXCOORD1;
#if defined(_NORMALMAP)
    half4 tangentWS : TEXCOORD2;
#endif
#if defined(HO_ENVIRONMENT_GEOMETRY_BUFFER)
    float3 positionWS : TEXCOORD3;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

EnvironmentDepthNormalsVaryings EnvironmentDepthNormalsVertex(EnvironmentDepthNormalsAttributes input)
{
    EnvironmentDepthNormalsVaryings output = (EnvironmentDepthNormalsVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    VertexPositionInputs position = GetVertexPositionInputs(input.positionOS);
    output.positionCS = position.positionCS;
#if defined(HO_ENVIRONMENT_GEOMETRY_BUFFER)
    output.positionWS = position.positionWS;
#endif
    output.uv = input.uv;
    VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    output.normalWS = normal.normalWS;
#if defined(_NORMALMAP)
    output.tangentWS = half4(normal.tangentWS, input.tangentOS.w * GetOddNegativeScale());
#endif
    return output;
}

void ClipEnvironmentDepthNormalCoverage(EnvironmentDepthNormalsVaryings input)
{
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(input.positionCS);
#endif
#if defined(HO_ENVIRONMENT_GEOMETRY_BUFFER)
    if (_Surface > 0.5h)
    {
        clip(_TransparentHoCoverage - 0.5h);
        half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(input.uv, _BaseMap)).a * _BaseColor.a;
        // Ho post consumes the visible transparent surface. Use its forward coverage.
        clip(alpha - _Cutoff);
        clip(alpha > 0.0h ? 1.0h : -1.0h);
        return;
    }
#endif
#if defined(_ALPHATEST_ON)
    half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(input.uv, _BaseMap)).a;
    EnvironmentSubpassAlpha(alpha, _BaseColor, _Cutoff);
#endif
}

float3 SampleEnvironmentDepthNormal(EnvironmentDepthNormalsVaryings input, half faceSign)
{
    ClipEnvironmentDepthNormalCoverage(input);
    half4 tangentWS = 0.0h;
#if defined(_NORMALMAP)
    tangentWS = input.tangentWS;
#endif
    return GetEnvironmentNormalWS(input.normalWS, tangentWS, SampleEnvironmentNormal(input.uv), faceSign);
}

#if defined(HO_ENVIRONMENT_GEOMETRY_BUFFER)
float4 EnvironmentGeometryBufferFragment(EnvironmentDepthNormalsVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC)
    : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    float3 normalWS = SampleEnvironmentDepthNormal(input, IS_FRONT_VFACE(face, 1.0h, -1.0h));
    float eyeDepth = -TransformWorldToView(input.positionWS).z;
    return float4(HoBufferNormalRGBEncode(normalWS), eyeDepth);
}
#else
void EnvironmentDepthNormalsFragment(EnvironmentDepthNormalsVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC,
    out half4 outNormalWS : SV_Target0
#if defined(_WRITE_RENDERING_LAYERS)
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    float3 normalWS = SampleEnvironmentDepthNormal(input, IS_FRONT_VFACE(face, 1.0h, -1.0h));
#if defined(_GBUFFER_NORMALS_OCT)
    float2 octNormal = saturate(PackNormalOctQuadEncode(normalWS) * 0.5 + 0.5);
    outNormalWS = half4(PackFloat2To888(octNormal), 0.0h);
#else
    outNormalWS = half4(normalWS, 0.0h);
#endif
#if defined(_WRITE_RENDERING_LAYERS)
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}
#endif
