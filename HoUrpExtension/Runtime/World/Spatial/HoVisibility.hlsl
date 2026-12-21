#ifndef HO_STATIC_VISIBILITY_INCLUDED
#define HO_STATIC_VISIBILITY_INCLUDED

TEXTURE3D(_HoLocalVisibility);
float3 _HoVisibilityOrigin, _HoVisibilityInverseSize;

#if defined(HO_VOLUME_SPARSE)
// Matches HoSpatialLayout. A single 32-bit lookup encodes eight child masks
// and their first brick, or one 9³ parent when subdivision would cost more.
StructuredBuffer<uint> _HoVisibilityTable;
float4 _HoVisibilityGrid;   // grid dimensions, start of the 9³ layers
float4 _HoVisibilityPages;  // table dimensions, inverse atlas depth

float3 HoBrickOrigin(uint index, uint columns, uint width)
{
    return uint3(index % columns, (index / columns) % columns, index / (columns * columns)) * width;
}
#endif

float HoVisibilityAt(float3 uvw)
{
    #if defined(HO_VOLUME_SPARSE)
    float3 p = clamp(uvw * _HoVisibilityGrid.xyz - .5, 0, _HoVisibilityGrid.xyz - 1);
    uint3 page = min((uint3)p >> 3, (uint3)_HoVisibilityPages.xyz - 1u);
    uint addr = page.x + (uint)_HoVisibilityPages.x * (page.y + page.z * (uint)_HoVisibilityPages.y);
    uint key = _HoVisibilityTable[addr];
    uint mask = key & 65535u;
    if (mask == 0 || mask == 65280u) return mask == 0 ? 0.0 : 1.0;

    float3 local = p - page * 8;
    uint index = key >> 16;
    float3 texel = 0;
    if (mask == 65535u)
        texel = HoBrickOrigin(index, 20u, 9u) + float3(0, 0, _HoVisibilityGrid.w) + local;
    else
    {
        // The last sample of a partial page belongs to the preceding interval.
        uint3 last = (uint3)max(_HoVisibilityGrid.xyz - 2, 0) >> 2;
        uint3 child = min(min((uint3)local >> 2, 1u), last - page * 2u);
        uint bit = 1u << (child.x + 2u * child.y + 4u * child.z);
        if ((mask & bit) == 0) return (mask & (bit << 8)) != 0u ? 1.0 : 0.0;
        index += countbits(mask & (bit - 1u));
        texel = HoBrickOrigin(index, 36u, 5u) + local - child * 4u;
    }
    uvw = (texel + .5) * float3(1.0 / 180, 1.0 / 180, _HoVisibilityPages.w);
    #endif
    return SAMPLE_TEXTURE3D_LOD(_HoLocalVisibility, sampler_LinearClamp, uvw, 0).r;
}
#endif
