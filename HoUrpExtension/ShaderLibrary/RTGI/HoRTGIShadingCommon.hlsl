// Copyright (c) 2020-2026, NVIDIA CORPORATION. All rights reserved.
// NVIDIA portions are governed by ../../Runtime/ThirdParty/RTXDI/LICENSE.txt.
// Shared original secondary estimator; compute and native raygen differ only
// in the scene-query implementation selected before the RAB bridge is included.
#ifndef HO_RTGI_SHADING_COMMON_INCLUDED
#define HO_RTGI_SHADING_COMMON_INCLUDED
#if defined(HO_RTGI_NATIVE_SHADING)
#include "HoRTGINativeSceneQuery.hlsl"
#endif
#include "HoRTGIApplicationBridge.hlsl"
#include "../../Runtime/ThirdParty/RTXDI/DI/InitialSampling.hlsl"
#include "../../Runtime/ThirdParty/RTXDI/GI/Reservoir.hlsl"
RTXDI_ReservoirBufferParameters HoGILayout()
{RTXDI_ReservoirBufferParameters p=(RTXDI_ReservoirBufferParameters)0;p.reservoirBlockRowPitch=(uint)_HoRTGIReservoirLayout.x;p.reservoirArrayPitch=(uint)_HoRTGIReservoirLayout.y;return p;}
// Temporal reads neighbours only from the last completed frame. Its own
// input and output share one slot. Spatial can then overwrite the old slot.
// Advancing the camera frame retains the pre-spatial result without copying.
uint HoGIPreviousSlot() { return (uint)_HoRTGIFrameIndex & 1u; }
uint HoGITemporalSlot() { return HoGIPreviousSlot() ^ 1u; }

// Preserve the SDK normal and LogLuv rounding at bypassed pass boundaries.
RTXDI_GIReservoir HoGIRoundTrip(RTXDI_GIReservoir reservoir)
{
    return RTXDI_UnpackGIReservoir(RTXDI_PackGIReservoir(reservoir,0));
}

RTXDI_GIReservoir HoGILoadFinal(uint2 pixel)
{
    if(_HoRTGIFlags.y>.5)
        return RTXDI_LoadGIReservoir(HoGILayout(),pixel,HoGIPreviousSlot());
    return HoGIRoundTrip(RTXDI_LoadGIReservoir(HoGILayout(),pixel,HoGITemporalSlot()));
}

bool HoGIInside(uint2 pixel) {return all(pixel<(uint2)_HoRTGIFrame.xy);}
RTXDI_RISBufferSegmentParameters HoGIEnvironmentRIS()
{RTXDI_RISBufferSegmentParameters p=(RTXDI_RISBufferSegmentParameters)0;p.tileSize=(uint)_HoRTGIEnvironmentRISLayout.x;p.tileCount=(uint)_HoRTGIEnvironmentRISLayout.y;return p;}

RTXDI_GIReservoir HoGISecondarySample(uint2 pixel,RAB_Surface primary)
{
    uint index=pixel.y*(uint)_HoRTGIFrame.x+pixel.x;
    HoRTGISecondaryData data=_HoRTGISecondary[index];
    RTXDI_GIReservoir reservoir=RTXDI_EmptyGIReservoir();
    if(data.flags!=0)
    {
        float3 radiance=data.emission;
        if(data.flags==1&&(_HoRTGIFrame.z>0||_HoRTGIEnvironment.z>.5))
        {
            RAB_Surface surface=RAB_EmptySurface();
            surface.worldPos=data.positionWS;surface.viewDepth=1;
            surface.normal=HoGIUnpackNormal(data.normal);surface.geoNormal=HoGIUnpackNormal(data.geometricNormal);
            surface.material.diffuseAlbedo=HoDIUnpack(data.diffuseAlbedo).rgb;
            float4 specular=HoDIUnpack(data.specularRoughness);surface.material.specularF0=specular.rgb;surface.material.roughness=specular.a;
            surface.viewDir=normalize(primary.worldPos-surface.worldPos);
            RTXDI_RandomSamplerState rng=RTXDI_InitRandomSampler(pixel,(uint)_HoRTGIFrameIndex,RTXDI_SECONDARY_DI_GENERATE_INITIAL_SAMPLES_RANDOM_SEED);
            RTXDI_RandomSamplerState tileRng=RTXDI_InitRandomSampler(pixel/16,(uint)_HoRTGIFrameIndex,RTXDI_SECONDARY_DI_GENERATE_INITIAL_SAMPLES_RANDOM_SEED);
            RTXDI_DIInitialSamplingParameters p=(RTXDI_DIInitialSamplingParameters)0;
            p.numLocalLightSamples=_HoRTGIFrame.z>0?(uint)_HoRTGISettings.x:0;
            p.numEnvironmentSamples=_HoRTGIEnvironment.z>.5?(uint)_HoRTGIEnvironment.y:0;
            p.enableInitialVisibility=0;p.brdfRayMinT=_HoRTGISettings.w;
            RTXDI_LightBufferParameters lights=(RTXDI_LightBufferParameters)0;lights.localLightBufferRegion.numLights=(uint)_HoRTGIFrame.z;
            lights.environmentLightParams.lightPresent=_HoRTGIEnvironment.z>.5?1:0;lights.environmentLightParams.lightIndex=HO_RTDI_ENVIRONMENT_LIGHT_INDEX;
            RAB_LightSample sample=RAB_EmptyLightSample();
            RTXDI_DIReservoir lightReservoir=RTXDI_SampleLightsForSurface(rng,tileRng,surface,p,lights,HoGIEnvironmentRIS(),HoGIEnvironmentRIS(),sample);
            if(RTXDI_IsValidDIReservoir(lightReservoir))
            {
                // Reconstruct the stored choice before visibility; the SDK's out
                // sample can diverge under Unity DXC with multiple candidates.
                sample=RAB_SamplePolymorphicLight(RAB_LoadLightInfo(RTXDI_GetDIReservoirLightIndex(lightReservoir),false),surface,RTXDI_GetDIReservoirSampleUV(lightReservoir));
                if(RAB_GetConservativeVisibility(surface,sample))
                {
                    float3 L;float distance;RAB_GetLightDirDistance(surface,sample,L,distance);
                    radiance+=RAB_SurfaceEvaluateBrdfTimesNoL(surface,L)*sample.radiance*RTXDI_GetDIReservoirInvPdf(lightReservoir)/max(sample.solidAnglePdf,1e-12);
                }
            }
        }
        // Keep HDR energy; the reference's optional firefly clamp is disabled.
        reservoir=RTXDI_MakeGIReservoir(data.positionWS,HoGIUnpackNormal(data.normal),radiance,data.pdf);
    }
    return HoGIRoundTrip(reservoir);
}
#endif
