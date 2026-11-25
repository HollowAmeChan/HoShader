#ifndef HOSHADER_ENDFIELD_STAGE_GEOMETRY_INCLUDED
#define HOSHADER_ENDFIELD_STAGE_GEOMETRY_INCLUDED

float4 EndfieldRimDepthProject(float3 relative,float4x4 projection)
{
    precise float4 clip=relative.y*float4(projection._m01,projection._m11,projection._m21,projection._m31);
    clip=mad(float4(projection._m00,projection._m10,projection._m20,projection._m30),relative.x,clip);
    clip=mad(float4(projection._m02,projection._m12,projection._m22,projection._m32),relative.z,clip);
    return clip+float4(projection._m03,projection._m13,projection._m23,projection._m33);
}
float3 EndfieldRimDepthStageRelativePosition(float3 positionOS,float4x4 objectToSource,float3 sourceCameraOrigin)
{
    precise float3 sourceLinear=positionOS.y*float3(objectToSource._m01,objectToSource._m11,objectToSource._m21);
    sourceLinear=mad(float3(objectToSource._m00,objectToSource._m10,objectToSource._m20),positionOS.x,sourceLinear);
    sourceLinear=mad(float3(objectToSource._m02,objectToSource._m12,objectToSource._m22),positionOS.z,sourceLinear);
    precise float3 offset=float3(objectToSource._m03,objectToSource._m13,objectToSource._m23)-sourceCameraOrigin;
    return sourceLinear+offset;
}
#endif
