#ifndef HOSHADER_CLOTH_WEIGHTED_OIT_COVERAGE_INCLUDED
#define HOSHADER_CLOTH_WEIGHTED_OIT_COVERAGE_INCLUDED

#include "ClothAlpha.hlsl"

float _HoOITActive, _HoOITAlphaClipThreshold;
float4 _HoOITQueueRange;

bool ClothUsesOIT()
{
    return ClothIsTransparent() && _UseHoOIT > 0.5 && _HoOITActive > 0.5
        && _HoOITMaterialQueue > 2500.0 && _HoOITMaterialQueue >= _HoOITQueueRange.x
        && _HoOITMaterialQueue <= _HoOITQueueRange.y;
}

void ClothClipOITCoverage(float alpha)
{
    clip(alpha - _HoOITAlphaClipThreshold);
}

#endif
