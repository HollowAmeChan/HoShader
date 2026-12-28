#ifndef HO_CURRENT_FRAME_INCLUDED
#define HO_CURRENT_FRAME_INCLUDED
TEXTURE2D(_HoCurrentFrame);
float4 _HoCurrentJitterUV;
float4 HoResolveCurrentFrame(float4 positionCS)
{
    float2 uv=GetNormalizedScreenSpaceUV(positionCS);
    return SAMPLE_TEXTURE2D_LOD(_HoCurrentFrame,sampler_LinearClamp,uv+_HoCurrentJitterUV.xy,0);
}
#endif
