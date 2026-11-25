#ifndef HO_ENVIRONMENT_BRDF_INCLUDED
#define HO_ENVIRONMENT_BRDF_INCLUDED

#include "EnvironmentInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/BRDF.hlsl"

BRDFData InitializeEnvironmentBRDF(inout EnvironmentSurface surface)
{
    half oneMinusReflectivity = (1.0h - surface.dielectricF0) * (1.0h - surface.material.metallic);
    surface.material.specular = lerp(surface.dielectricF0.xxx, surface.material.albedo, surface.material.metallic);
    BRDFData brdf;
    InitializeBRDFDataDirect(surface.material.albedo, surface.material.albedo * oneMinusReflectivity,
        surface.material.specular, 1.0h - oneMinusReflectivity, oneMinusReflectivity,
        surface.material.smoothness, surface.material.alpha, brdf);
    return brdf;
}

#endif
