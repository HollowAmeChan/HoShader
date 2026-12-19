#ifndef HO_CHARACTER_REGION_MASKS_INCLUDED
#define HO_CHARACTER_REGION_MASKS_INCLUDED

#include "Packages/com.hoshader.urp-extension/Runtime/Surfaces/Queries/Shaders/HoACSurfaceSemantics.hlsl"

uint HoCharacterRegionMask(uint identity)
{
    return HoAC_SurfaceSemanticBits(identity);
}

#endif
