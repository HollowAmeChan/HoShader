#ifndef HOSHADER_ENDFIELD_NATIVE_OUTLINE_ENTRY_INCLUDED
#define HOSHADER_ENDFIELD_NATIVE_OUTLINE_ENTRY_INCLUDED
#include "EndfieldInput.hlsl"
#include "EndfieldOutlineNativeVertex.hlsl"
#include "EndfieldOutlineWallGeometry.hlsl"

float4 _EndfieldOutlineEntryState; // valid, vertex-camera offset, instance gate, zero
float3 _EndfieldOutlineEntrySourceCamera;
float4x4 _EndfieldOutlineEntryObjectToSource,_EndfieldOutlineEntryRelativeVP;

struct EndfieldOutlineEntryAttributes
{
    float4 positionOS:POSITION;
    float3 normalOS:NORMAL;
    float4 tangentOS:TANGENT;
    float2 uv:TEXCOORD0;
    float2 smoothNormalTS:TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
float4 EndfieldOutlineEntryWallVertex(float3 positionOS:POSITION):SV_Position
{
    if(_EndfieldOutlineEntryState.x!=1.0)return 0;
    EndfieldOutlineWallResult wall=EndfieldOutlineWallPosition(positionOS,_EndfieldOutlineEntryObjectToSource,
        _EndfieldOutlineEntrySourceCamera,_EndfieldOutlineEntryState.y,_EndfieldOutlineEntryState.z);
    return EndfieldOutlineWallProject(wall.relativePosition,_EndfieldOutlineEntryRelativeVP);
}
float4 EndfieldOutlineEntryFloorVertex(float3 positionOS:POSITION):SV_Position
{
    if(_EndfieldOutlineEntryState.x!=1.0)return 0;
    float3 relative=EndfieldRimDepthStageRelativePosition(positionOS,_EndfieldOutlineEntryObjectToSource,_EndfieldOutlineEntrySourceCamera);
    return EndfieldRimDepthProject(relative,_EndfieldOutlineEntryRelativeVP);
}
float4 EndfieldOutlineEntryActorVertex(EndfieldOutlineEntryAttributes input):SV_Position
{
    UNITY_SETUP_INSTANCE_ID(input);
    if(_EndfieldOutlineEntryState.x!=1.0||_EndfieldOutlineCameraState.x!=1.0)return 0;
    float3 position=TransformObjectToWorld(input.positionOS.xyz);
    float3 normal=EndfieldOutlineNativeVertexNormalize(TransformObjectToWorldNormal(input.normalOS,false));
    float3 tangent=EndfieldOutlineNativeVertexNormalize(TransformObjectToWorldDir(input.tangentOS.xyz,false));
    return EndfieldOutlineNativePosition(position,normal,float4(tangent,input.tangentOS.w*GetOddNegativeScale()),
        input.smoothNormalTS,TRANSFORM_TEX(input.uv,_BaseMap));
}
float4 EndfieldOutlineEntryDepthFragment():SV_Target
{
    // Source88..93 have no coverage/depth side effects in their selected PS.
    // This guard rejects an unbound framework draw; qualified draws never clip.
    clip(_EndfieldOutlineEntryState.x==1.0?1.0:-1.0);
    return 0;
}
#endif
