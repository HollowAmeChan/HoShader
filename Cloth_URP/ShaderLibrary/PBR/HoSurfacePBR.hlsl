#ifndef HO_SHARED_PBR_HOSURFACEPBR_HLSL
#define HO_SHARED_PBR_HOSURFACEPBR_HLSL

// Missing maps never multiply away a scalar default. Inputs are linear.
float HoPBRScalar(float constantValue, float mapValue, float multiplier, float assigned)
{
    return saturate(assigned > 0.5 ? mapValue*multiplier : constantValue);
}
float3 HoPBRF0(float3 albedo, float dielectricF0, float metallic)
{
    return lerp(saturate(dielectricF0).xxx,saturate(albedo),saturate(metallic));
}
float HoPBRDiffuseWeight(float dielectricF0, float metallic)
{
    return (1.0-saturate(dielectricF0))*(1.0-saturate(metallic));
}
// Final shading-normal derivatives estimate subpixel variance and broaden the lobe.
// This is not image/MSAA or shadow filtering.
float HoFilterSmoothness(float smoothness, float3 normalDx, float3 normalDy, float strength)
{
    float perceptual = 1.0-saturate(smoothness);
    float variance = min(dot(normalDx,normalDx)+dot(normalDy,normalDy),1.0)*saturate(strength);
    return 1.0-sqrt(saturate(perceptual*perceptual+variance));
}

#endif
