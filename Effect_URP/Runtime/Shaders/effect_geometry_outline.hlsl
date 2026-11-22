#ifndef HO_EFFECT_GEOMETRY_OUTLINE_INCLUDED
#define HO_EFFECT_GEOMETRY_OUTLINE_INCLUDED

// Optional Ho-GeometryData consumer. Matches HoGeometryOutline.hlsl / HoOutlineDataRegistry
// in lilToon-URP-Extensions; keep this ABI in sync with that producer.
// Local declarations let Effect URP compile without installing the producer package.
struct EffectGDOutlineEntry { uint offset; uint count; uint valid; uint reserved; };
StructuredBuffer<EffectGDOutlineEntry> _HoGDOutlineEntries;
StructuredBuffer<float4> _HoGDOutlineValues;
uint _HoGDOutlineEntryCount;
float _HoGDOutlineAvailable;

bool EffectGDOutlineVertexColor(uint vertexID, out float4 correction)
{
    correction = 0;
    if(_HoGDOutlineAvailable < 0.5) return false;
    #if defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_USE_RENDERINGLAYER_ARRAY)
        return false;
    #else
        uint slot = unity_RendererUserValue >> 16u;
        if(slot == 0u || slot >= _HoGDOutlineEntryCount) return false;
        EffectGDOutlineEntry entry = _HoGDOutlineEntries[slot];
        if(entry.valid == 0u || vertexID >= entry.count) return false;
        correction = _HoGDOutlineValues[entry.offset + vertexID];
        return true;
    #endif
}
#endif
