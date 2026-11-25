#ifndef HOSHADER_ENDFIELD_OUTLINE_NATIVE_VERTEX_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_NATIVE_VERTEX_INCLUDED
#include "EndfieldOutlineGeometry.hlsl"

// Dedicated native outline and depth passes share these vertex inputs. These values are owned
// by the same camera's recorded raster pass, and cleared after this draw.
float4 _EndfieldOutlineCameraState, _EndfieldOutlineCameraProjection;
float4 _EndfieldOutlineCameraScreen, _EndfieldOutlineCameraRasterJitterUV;
float4x4 _EndfieldOutlineCameraNoJitterVP;

float4 EndfieldOutlineNativePosition(float3 carrierWS, float3 normalWS,
    float4 tangentWS, float2 smoothNormalTS, float2 sharedUV)
{
    float yScale=_EndfieldOutlineCameraState.z;
    float4x4 canonicalVP=_EndfieldOutlineCameraNoJitterVP;
    canonicalVP[1]*=yScale;
    float4 carrier=mul(canonicalVP,float4(carrierWS,1));
    float3 rasterNormal=EndfieldOutlineNativeRasterNormal(normalWS,tangentWS,
        smoothNormalTS,_OutlineAverageNormal);
    float2 mask=1.0;
    if(_OutlineMaskEnable>.5)
        mask=SAMPLE_TEXTURE2D_LOD(_OutlineMask,sampler_LinearRepeat,sharedUV,0).rg;
    float2 jitter=_EndfieldOutlineCameraRasterJitterUV.xy*float2(1,yScale);
    EndfieldOutlineGeometryResult geometry=EndfieldOutlineNativeGeometry(carrier,
        carrier.xyw,rasterNormal,(float3x3)canonicalVP,
        _EndfieldOutlineCameraProjection.x*yScale,_EndfieldOutlineCameraProjection.yz,
        _EndfieldOutlineCameraScreen,_EndfieldOutlineCameraProjection.w,
        _EndfieldOutlineCameraState.y,jitter,mask,_OutlineWidth,_OutlineOffsetZ);
    geometry.positionCS.y*=yScale;
    return geometry.positionCS;
}

#endif
