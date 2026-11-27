#ifndef HO_SHARED_AO_HOAMBIENTOCCLUSION_HLSL
#define HO_SHARED_AO_HOAMBIENTOCCLUSION_HLSL

// Shared source ABI: Off=0, Baked=1, Realtime=2, Mixed=3.
bool HoAOUsesBaked(float source) { return source > 0.5 && (source < 1.5 || source > 2.5); }
bool HoAOUsesRealtime(float source) { return source > 1.5; }
float3 HoAOCombine(float source, float3 baked, float3 realtime)
{
    float3 result = HoAOUsesBaked(source) ? saturate(baked) : 1.0;
    return HoAOUsesRealtime(source) ? min(result,saturate(realtime)) : result;
}
float HoAOFilter(float visibility, float contrast, float level)
{
    return saturate((visibility-0.5)*max(contrast,0.0)+0.5-level);
}
float3 HoAODarkening(float3 visibility, float3 tint, float strength, float enabled)
{
    return enabled > 0.5 ? lerp(1.0,tint,(1.0-saturate(visibility))*saturate(strength)) : 1.0;
}

#endif
