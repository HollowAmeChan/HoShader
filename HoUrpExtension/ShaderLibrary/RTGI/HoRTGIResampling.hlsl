// Copyright (c) 2020-2026, NVIDIA CORPORATION. All rights reserved.
// NVIDIA portions are governed by ../../Runtime/ThirdParty/RTXDI/LICENSE.txt.
// Same pinned SDK resampling and application callbacks for both backends.
#ifndef HO_RTGI_RESAMPLING_INCLUDED
#define HO_RTGI_RESAMPLING_INCLUDED
#include "HoRTGIShadingCommon.hlsl"
#include "../../Runtime/ThirdParty/RTXDI/GI/TemporalResampling.hlsl"
#include "../../Runtime/ThirdParty/RTXDI/GI/SpatialResampling.hlsl"
RTXDI_RuntimeParameters HoGIRuntime()
{RTXDI_RuntimeParameters p=(RTXDI_RuntimeParameters)0;p.neighborOffsetMask=255;p.frameIndex=(uint)_HoRTGIFrameIndex;return p;}

// The initial sample belongs to this pixel alone. Reuse it immediately,
// while temporal neighbours still come from the previous slot.
void HoGIShadeSecondary(uint2 pixel)
{
    if(!HoGIInside(pixel))return;
    RAB_Surface surface=RAB_GetGBufferSurface(pixel,false);
    // GenerateSecondary leaves rejected pixels unwritten. Never read their
    // scratch data, but still invalidate the temporal slot for the next frame.
    if(!RAB_IsSurfaceValid(surface))
    {
        RTXDI_StoreGIReservoir(RTXDI_EmptyGIReservoir(),HoGILayout(),pixel,HoGITemporalSlot());
        return;
    }
    RTXDI_GIReservoir reservoir=HoGISecondarySample(pixel,surface);
    if(_HoRTGIFlags.x>.5)
    {
        float4 clip=mul(_HoRTGIPreviousVP,float4(surface.worldPos,1));
        float previousDepth=-dot(_HoRTGIPreviousViewZ,float4(surface.worldPos,1));
        if(all(isfinite(clip))&&clip.w>1e-6&&previousDepth>0)
        {
            float2 uv=clip.xy/clip.w*float2(.5,-.5)+.5;
            float3 motion=float3(uv*_HoRTGIFrame.xy-.5-float2(pixel),previousDepth-surface.viewDepth);
            RTXDI_GITemporalResamplingParameters p=(RTXDI_GITemporalResamplingParameters)0;
            p.depthThreshold=.1;p.normalThreshold=.9;p.maxHistoryLength=(uint)_HoRTGIFlags.z;p.maxReservoirAge=(uint)_HoRTGIFlags.z;
            p.biasCorrectionMode=RTXDI_BIAS_CORRECTION_RAY_TRACED;
            RTXDI_RandomSamplerState rng=RTXDI_InitRandomSampler(pixel,(uint)_HoRTGIFrameIndex,RTXDI_GI_TEMPORAL_RESAMPLING_RANDOM_SEED);
            reservoir=RTXDI_GITemporalResampling(pixel,surface,motion,HoGIPreviousSlot(),reservoir,rng,HoGIRuntime(),HoGILayout(),p);
        }
    }
    RTXDI_StoreGIReservoir(reservoir,HoGILayout(),pixel,HoGITemporalSlot());
}

RTXDI_GIReservoir HoGISpatialSample(uint2 pixel,RAB_Surface surface)
{
    RTXDI_GIReservoir reservoir=RTXDI_LoadGIReservoir(HoGILayout(),pixel,HoGITemporalSlot());
    if(RAB_IsSurfaceValid(surface))
    {
        RTXDI_GISpatialResamplingParameters p=(RTXDI_GISpatialResamplingParameters)0;
        p.depthThreshold=.1;p.normalThreshold=.9;p.numSamples=(uint)_HoRTGISettings.y;p.samplingRadius=_HoRTGISettings.z;
        p.biasCorrectionMode=RTXDI_BIAS_CORRECTION_RAY_TRACED;
        RTXDI_RandomSamplerState rng=RTXDI_InitRandomSampler(pixel,(uint)_HoRTGIFrameIndex,RTXDI_GI_SPATIAL_RESAMPLING_RANDOM_SEED);
        reservoir=RTXDI_GISpatialResampling(pixel,surface,HoGITemporalSlot(),reservoir,rng,HoGIRuntime(),HoGILayout(),p);
    }
    return reservoir;
}
#endif
