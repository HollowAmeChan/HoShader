#ifndef HO_MATERIAL_REGION_INCLUDED
#define HO_MATERIAL_REGION_INCLUDED

// Match HoMaterialRegionKind. Apply before combining separate visibility samples.
// Each sample contributes (weighted coverage, explicitly written coverage) exactly once.
#define HO_MATERIAL_REGION_TAG 1u
#define HO_MATERIAL_REGION_WEIGHT 2u

float2 HoMaterialRegionContribution(uint kind, uint scope, uint visibleOwner, uint writerOwner,
    float visibleDepth, float writerDepth, float depthTolerance, bool written, float value, float coverage)
{
    if (!written || visibleOwner == 0u || writerOwner != visibleOwner ||
        (scope != 0u && (visibleOwner >> 8u) != scope) ||
        !(visibleDepth > 0.0 && writerDepth > 0.0 && abs(visibleDepth - writerDepth) <= depthTolerance) ||
        !isfinite(value) || !isfinite(coverage))
        return 0;

    if (kind != HO_MATERIAL_REGION_TAG && kind != HO_MATERIAL_REGION_WEIGHT)
        return 0;

    float amount = kind == HO_MATERIAL_REGION_TAG ? step(0.5, value) : saturate(value);
    return float2(amount, 1.0) * saturate(coverage);
}

float HoMaterialRegionMask(float2 accumulated, bool invert)
{
    float written = saturate(accumulated.y);
    float weight = clamp(accumulated.x, 0.0, written);
    return invert ? written - weight : weight;
}

#endif
