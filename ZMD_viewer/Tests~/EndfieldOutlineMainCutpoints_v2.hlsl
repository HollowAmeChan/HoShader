#ifndef HOSHADER_ENDFIELD_OUTLINE_MAIN_CUTPOINTS_V2_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_MAIN_CUTPOINTS_V2_INCLUDED
#include "EndfieldOutlineLightingCandidate.hlsl"

// TESTS ONLY: selected CustomTint Akekuri Outline Main arithmetic. These are
// injected *arithmetic cutpoints*, not a frame, normal, texture or shadow
// producer. No hasSource* flags are manufactured. The original source oracle
// independently executes PS instruction strings and does not call this code.
struct EndfieldOutlineMainCutpointsV2
{
    float3 nativeDiffuse, nativeShadow;
    float3 selectedDirection, selectedColor, shadowTint;
    float selectedIntensity, environmentIntensity;
    float roleG, castShadow, viewGate, rampU;
    float3 gates;
    float3 diffuseColor, radiance, diffuse, premultiplied, composed;
    float alphaFactor, luminance, excess;
};

bool EndfieldOutlineMainCutpointsEvaluateV2(EndfieldCharacterParams cp,
    EndfieldIlluminationScene scene, float3 paletteRadialCutpoint,
    float3 cameraBackwardCutpoint, float4 prelightCutpoint,
    float4 decodedRDCutpoint, float3 decodedInterpolatedLUTCutpoint,
    float rawRoleCutpoint, float rawSceneCutpoint, float sourceAlphaFlag,
    out EndfieldOutlineMainCutpointsV2 result)
{
    result = (EndfieldOutlineMainCutpointsV2)0;
    // Only the captured CustomTint/CP8=0 branch is audited here. Source AutoIV
    // and global-fog readiness remain external and false in the test report.
    if (cp.cp1.y < 0.5 || any(cp.cp8.rgb != 0.0)) return false;
    EndfieldIlluminationMainLight light = EndfieldResolveIlluminationMainLight(cp, scene, false);
    EndfieldIlluminationEnvironment unusedAutoIV = (EndfieldIlluminationEnvironment)0;
    EndfieldIlluminationEnvironment environment = EndfieldResolveIlluminationEnvironment(cp, scene, unusedAutoIV, false);
    result.selectedDirection = light.direction;
    result.selectedColor = light.color;
    result.selectedIntensity = light.intensity;
    result.shadowTint = environment.shadowTint;
    result.environmentIntensity = environment.intensity;
    result.roleG = mad(scene.directionalShadowStrength, rawRoleCutpoint - 1.0, 1.0);
    result.castShadow = EndfieldResolveIlluminationCastShadow(cp, scene, rawSceneCutpoint);
    result.viewGate = EndfieldOutlineAkeViewGateCandidate(paletteRadialCutpoint, cameraBackwardCutpoint);
    result.rampU = EndfieldIlluminationClothHairRampU(cp, paletteRadialCutpoint, light.direction, cameraBackwardCutpoint);
    EndfieldIlluminationMaterial material;
    result.nativeDiffuse = prelightCutpoint.rgb * asfloat(0x3f75c28fu);
    result.nativeShadow = decodedInterpolatedLUTCutpoint * asfloat(0x3f75c28fu);
    material.diffuseColor = result.nativeDiffuse;
    material.shadowColor = result.nativeShadow;
    material.ramp = decodedRDCutpoint;
    EndfieldIlluminationGates gates = EndfieldIlluminationClothHairGates(1.0, result.roleG, decodedRDCutpoint.a, result.viewGate);
    result.gates = float3(gates.direct, gates.fallback, gates.lift);
    EndfieldIlluminationResult illumination = EndfieldEvaluateIllumination(cp, environment,
        light, paletteRadialCutpoint, result.castShadow, material, gates, false);
    result.diffuseColor = illumination.diffuseColor;
    result.radiance = illumination.radiance;
    result.diffuse = illumination.diffuse;
    precise float inverseFlag = 1.0 - sourceAlphaFlag;
    result.alphaFactor = mad(prelightCutpoint.a, sourceAlphaFlag, inverseFlag);
    result.premultiplied = result.diffuse * result.alphaFactor;
    result.luminance = EndfieldIlluminationLuminance(result.premultiplied);
    result.excess = clamp(result.luminance - 0.5, 0.0, 0.5);
    // Source751 retains these original MAD operands. Captured alphaFlag=0
    // gives factor1. The fractional-flag controls retain the same source order
    // rather than replacing MAD(diffuse,alpha,-luma) with roundedPremult-luma.
    precise float saturation = mad(result.excess, result.excess, 1.0);
    precise float3 sourceDelta = mad(result.diffuse, result.alphaFactor, -result.luminance);
    result.composed = mad(saturation, sourceDelta, result.luminance);
    return true;
}
#endif
