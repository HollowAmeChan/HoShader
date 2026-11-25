#include "SkinSurface.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float3 _LightDirection;
float3 _LightPosition;

struct SkinDepthVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_OUTPUT_STEREO
};

SkinDepthVaryings SkinDepthVertex(SkinAttributes input)
{
    SkinDepthVaryings output = (SkinDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    output.uv = input.uv;
    return output;
}

SkinDepthVaryings SkinShadowVertex(SkinAttributes input)
{
    SkinDepthVaryings output = (SkinDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
    float3 lightWS = _LightDirection;
#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    lightWS = SafeNormalize(_LightPosition - positionWS);
#endif
    output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightWS)));
    output.uv = input.uv;
    return output;
}

half SkinDepthFragment(SkinDepthVaryings input) : SV_Target
{
    SkinClipCoverage(input.uv);
    return input.positionCS.z;
}

void SkinDepthNormalsFragment(SkinVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC,
    out half4 normal : SV_Target0
#if defined(_WRITE_RENDERING_LAYERS)
    , out uint layer : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    SkinClipCoverage(input.uv);
    half3 normalWS = SkinNormalWS(input, NormalizeNormalPerPixel(input.normalWS)) * IS_FRONT_VFACE(face, 1.0h, -1.0h);
#if defined(_GBUFFER_NORMALS_OCT)
    float2 oct = PackNormalOctQuadEncode(normalWS);
    normal = half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0.0h);
#else
    normal = half4(normalWS, 0.0h);
#endif
#if defined(_WRITE_RENDERING_LAYERS)
    layer = EncodeMeshRenderingLayer();
#endif
}
