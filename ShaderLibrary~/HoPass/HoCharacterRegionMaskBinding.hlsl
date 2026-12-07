#ifndef HO_CHARACTER_REGION_MASK_BINDING_INCLUDED
#define HO_CHARACTER_REGION_MASK_BINDING_INCLUDED

// Published by HoCharacterSpecializationRegions when the optional Ho producer is present.
StructuredBuffer<uint> _HoCharacterRegionMasks;
float _HoCharacterRegionMasksEnabled;

bool HoTryGetCharacterRegionMask(uint identity, out uint tags)
{
    tags = 0u;
    if (_HoCharacterRegionMasksEnabled < 0.5 || identity == 0u || identity > 0xffffu)
        return false;

    // Bit 8 marks entries owned by a named region configuration, including empty roles.
    uint mask = _HoCharacterRegionMasks[identity];
    tags = mask & 0xffu;
    return mask != 0u;
}

#endif
