#ifndef HO_AC_LANE_TABLE_INCLUDED
#define HO_AC_LANE_TABLE_INCLUDED

// HoSemanticSchema supplies two entries per RGBA8 selection target, four targets total.
float4 _HoACLaneTable[8];
struct HoACLaneData
{
    uint semanticId;
    uint objectTagBit;
    uint sourceMode;
};

HoACLaneData HoAC_Lane(uint index)
{
    uint3 values = (uint3)_HoACLaneTable[index].xyz;
    HoACLaneData entry;
    entry.semanticId = values.x;
    entry.objectTagBit = values.y;
    entry.sourceMode = values.z;
    return entry;
}

#endif
