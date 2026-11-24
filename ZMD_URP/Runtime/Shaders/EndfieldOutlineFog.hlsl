#ifndef HOSHADER_ENDFIELD_OUTLINE_FOG_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_FOG_INCLUDED
#include "EndfieldOutlineFogNoVolume.hlsl"
// Same source rows as the Overlay producer, rebound for this scoped draw.
float4 _EndfieldOverlayFog[17];
float4x4 _EndfieldOverlayWorldToSource;
float4 _EndfieldOverlaySourceCamera, _EndfieldOverlaySourceCameraBackward;
float4 _EndfieldOverlayFrame;
float4 _EndfieldOutlineFogState;
bool EndfieldOutlineFog(float3 sourcePosition,out EndfieldOutlineFogRGBNoVolume result)
{
    return EndfieldOutlineFogRGBNoVolumeEvaluate(_EndfieldOverlayFog,
        sourcePosition-_EndfieldOverlaySourceCamera.xyz,_EndfieldOverlaySourceCamera.xyz,
        _EndfieldOverlaySourceCameraBackward.xyz,_EndfieldOverlayFrame.y,
        _EndfieldCharacterParams12.w,_EndfieldOutlineFogState.x==1.0,result);
}
#endif
