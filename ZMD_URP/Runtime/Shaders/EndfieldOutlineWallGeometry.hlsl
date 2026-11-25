#ifndef HOSHADER_ENDFIELD_OUTLINE_WALL_GEOMETRY_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_WALL_GEOMETRY_INCLUDED
#include "EndfieldStageGeometry.hlsl"

struct EndfieldOutlineWallResult
{
    float3 relativePosition;
    float3 radialOffset;
};

EndfieldOutlineWallResult EndfieldOutlineWallPosition(float3 positionOS,float4x4 objectToSource,
    float3 sourceCameraOrigin,float vertexCameraOffset,float instanceCameraGate)
{
    // Original Wall88 VS0b2c21d04a1299b5, static source151..167.
    // The absolute-position path used for direction and the independently
    // camera-relative carrier have different float32 cancellation points.
    precise float3 sourceLinear=positionOS.y*float3(objectToSource._m01,objectToSource._m11,objectToSource._m21);
    sourceLinear=mad(float3(objectToSource._m00,objectToSource._m10,objectToSource._m20),positionOS.x,sourceLinear);
    sourceLinear=mad(float3(objectToSource._m02,objectToSource._m12,objectToSource._m22),positionOS.z,sourceLinear);
    precise float3 translation=float3(objectToSource._m03,objectToSource._m13,objectToSource._m23);
    precise float3 absolute=sourceLinear+translation;
    precise float3 toCamera=sourceCameraOrigin-absolute;
    precise float distance=sqrt(dot(toCamera,toCamera));
    precise float3 direction=toCamera/distance;
    precise float displaced=max(distance-1.0,0.0);
    displaced=min(displaced,vertexCameraOffset);
    displaced=displaced+asfloat(0x3a83126fu);
    EndfieldOutlineWallResult result;
    result.radialOffset=displaced*direction;
    precise float scale=1.0-instanceCameraGate;
    precise float3 relativeTranslation=translation-sourceCameraOrigin;
    precise float3 relative=sourceLinear+relativeTranslation;
    result.relativePosition=mad(result.radialOffset,scale,relative);
    return result;
}

float4 EndfieldOutlineWallProject(float3 relative,float4x4 projection)
{
    return EndfieldRimDepthProject(relative,projection);
}
#endif
