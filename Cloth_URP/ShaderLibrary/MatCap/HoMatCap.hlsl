#ifndef HO_SHARED_MATCAP_HOMATCAP_HLSL
#define HO_SHARED_MATCAP_HOMATCAP_HLSL

// A mask weights a blend, never multiplies the final colour.
float3 HoMaskedBlend(float3 original, float3 blended, float3 weight)
{
    return lerp(original,blended,saturate(weight));
}
float3 HoMatCapAddMultiply(float3 original, float3 matcap, float strength, float multiply)
{
    return multiply > 0.5 ? HoMaskedBlend(original,original*matcap,strength) : original+matcap*max(strength,0.0);
}

#endif
