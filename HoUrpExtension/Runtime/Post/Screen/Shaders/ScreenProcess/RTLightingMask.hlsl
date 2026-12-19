#ifndef HO_EXT_SCREEN_PROCESS_RT_LIGHTING_MASK_INCLUDED
#define HO_EXT_SCREEN_PROCESS_RT_LIGHTING_MASK_INCLUDED

#include "Packages/com.hoshader.urp-extension/Runtime/Surfaces/Queries/Shaders/HoACQuery.hlsl"

// Apply the same edge rule to the HDR contribution and its LayerBlit preview.
// In strict mode even partial ownership rejects this pixel. Keep the domain
// coverage outside the selection, including partially covered geometry.
float HoScreenProcessRTMask(float2 uv, float4 query, float inversion)
{
    float mask = HoAC_QueryMask(uv, query, inversion > 0.5);
    if (inversion > 1.5)
    {
        float domain = saturate(HoAC_DomainCoverage(uv, (uint)round(query.z)));
        mask = mask < domain ? 0.0 : mask;
    }
    return mask;
}

#endif
