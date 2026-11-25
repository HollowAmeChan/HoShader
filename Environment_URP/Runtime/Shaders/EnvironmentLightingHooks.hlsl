#ifndef HO_ENVIRONMENT_LIGHTING_HOOKS_INCLUDED
#define HO_ENVIRONMENT_LIGHTING_HOOKS_INCLUDED

#include "EnvironmentHoLighting.hlsl"
#include "EnvironmentHoShadow.hlsl"

void EnvironmentAdjustAdditionalLight(uint lightIndex, InputData inputData, half4 shadowMask, inout Light light)
{
    EnvironmentResolveHoAdditionalShadow(lightIndex, inputData, shadowMask, light);
}

void EnvironmentAdjustIndirect(InputData inputData, EnvironmentSurface surface, BRDFData brdf,
    inout half3 diffuseIrradiance, inout half3 specularRadiance, inout half3 occlusion)
{
    EnvironmentAdjustHoIndirect(inputData, surface, brdf, specularRadiance, occlusion);
}

#endif
