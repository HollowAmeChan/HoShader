#ifndef HOSHADER_CLOTH_DEPTH_INCLUDED
#define HOSHADER_CLOTH_DEPTH_INCLUDED
#include "ClothAlpha.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

struct ClothDepthAttributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct ClothDepthVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_OUTPUT_STEREO
};
ClothDepthVaryings ClothDepthVertex(ClothDepthAttributes input)
{
    ClothDepthVaryings output = (ClothDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionCS = TransformObjectToHClip(input.positionOS);
    output.uv = input.uv;
    return output;
}
float ClothDepthFragment(ClothDepthVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(1.5-_SurfaceMode);
    ClothClipAlpha(ClothAlpha(input.uv,ClothSampleBase(input.uv).a));
    return 0.0;
}

float3 _LightDirection,_LightPosition;
ClothDepthVaryings ClothShadowVertex(ClothDepthAttributes input)
{
    ClothDepthVaryings output = (ClothDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    float3 position = TransformObjectToWorld(input.positionOS);
    float3 normal = TransformObjectToWorldNormal(input.normalOS);
#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 direction = normalize(_LightPosition-position);
#else
    float3 direction = _LightDirection;
#endif
    output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position,normal,direction)));
    output.uv = input.uv;
    return output;
}
float ClothShadowFragment(ClothDepthVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(_CastShadows-0.5);
    float alpha = ClothAlpha(input.uv,ClothSampleBase(input.uv).a);
    if (ClothIsTransparent()) clip(alpha-max(_Cutoff,0.001));
    else ClothClipAlpha(alpha);
    return 0.0;
}
#endif
