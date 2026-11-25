#ifndef HOSHADER_ENDFIELD_NATIVE_RIM_DEPTH_INCLUDED
#define HOSHADER_ENDFIELD_NATIVE_RIM_DEPTH_INCLUDED
#include "EndfieldNativePreGB.hlsl"
#include "EndfieldOutlineNative.hlsl"
#include "EndfieldStageGeometry.hlsl"

struct EndfieldRimDepthHullAttributes
{
    float4 positionOS:POSITION;
    float3 normalOS:NORMAL;
    float4 tangentOS:TANGENT;
    float2 uv:TEXCOORD0;
    float2 smoothNormalTS:TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct EndfieldRimDepthVaryings
{
    float4 positionCS:SV_POSITION;
    float2 uv:TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
EndfieldRimDepthVaryings EndfieldRimDepthHullVertex(EndfieldRimDepthHullAttributes input)
{
    EndfieldRimDepthVaryings output=(EndfieldRimDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);UNITY_TRANSFER_INSTANCE_ID(input,output);
    if(_EndfieldOutlineMaterialNormalState.x!=1.0||_EndfieldOutlineCameraState.x!=1.0)return output;
    float3 carrierWS=TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS=TransformObjectToWorldNormal(input.normalOS,false);
    normalWS=EndfieldOutlineNativeVertexNormalize(normalWS);
    float3 tangentWS=TransformObjectToWorldDir(input.tangentOS.xyz,false);
    tangentWS=EndfieldOutlineNativeVertexNormalize(tangentWS);
    output.uv=TRANSFORM_TEX(input.uv,_BaseMap);
    output.positionCS=EndfieldOutlineNativePosition(carrierWS,normalWS,
        float4(tangentWS,input.tangentOS.w*GetOddNegativeScale()),input.smoothNormalTS,output.uv);
    return output;
}
float4 EndfieldRimDepthHullFragment(EndfieldRimDepthVaryings input):SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    EndfieldNativePreGBClip(input.uv);
    return 0;
}

float4 _EndfieldRimDepthStageState;
float4 _EndfieldRimDepthSourceCameraOrigin;
float4x4 _EndfieldRimDepthSourceObjectToWorld,_EndfieldRimDepthStageRelativeVP;
float4 EndfieldRimDepthStageVertex(float3 positionOS:POSITION):SV_Position
{
    if(_EndfieldRimDepthStageState.x!=1.0)return 0;
    float3 relative=EndfieldRimDepthStageRelativePosition(positionOS,
        _EndfieldRimDepthSourceObjectToWorld,_EndfieldRimDepthSourceCameraOrigin.xyz);
    return EndfieldRimDepthProject(relative,_EndfieldRimDepthStageRelativeVP);
}
float4 EndfieldRimDepthStageFragment():SV_Target{return 0;}

Texture2D<float> _EndfieldRimDepthCopySource;
EndfieldRimDepthVaryings EndfieldRimDepthCopyVertex(uint id:SV_VertexID)
{
    EndfieldRimDepthVaryings output=(EndfieldRimDepthVaryings)0;
    // Original Blit58 VS29650ea7d07a6c9a, unit scale/bias packet.
    float2 corner=float2((id<<1)&2u,id&2u);
    output.positionCS=float4(mad(corner,2.0,-1.0),1,1);
    output.uv=float2(corner.x,1.0-corner.y);
    return output;
}
float EndfieldRimDepthCopyFragment(EndfieldRimDepthVaryings input):SV_Target
{
    // Original PS369077d5c1ad162e: PointClamp, explicit mip0, raw R.
    return _EndfieldRimDepthCopySource.SampleLevel(sampler_PointClamp,input.uv,0);
}
#endif
