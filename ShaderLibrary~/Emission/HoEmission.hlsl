#ifndef HO_SHARED_EMISSION_HOEMISSION_HLSL
#define HO_SHARED_EMISSION_HOEMISSION_HLSL

float3 HoEmission(float3 sampled, float3 tint, float3 albedo, float albedoWeight, float enabled)
{
    return enabled > 0.5 ? sampled*tint*lerp(1.0,albedo,saturate(albedoWeight)) : 0.0;
}

#endif
