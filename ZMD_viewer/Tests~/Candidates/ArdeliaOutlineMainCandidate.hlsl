#ifndef HOSHADER_TEST_ARDELIA_OUTLINE_MAIN_CANDIDATE_INCLUDED
#define HOSHADER_TEST_ARDELIA_OUTLINE_MAIN_CANDIDATE_INCLUDED
#include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineLighting.hlsl"

// TESTS ONLY: Hair01 opaque Outline94, PS75576a00d3d97fdf/native526/ref455.
// These are separate source cut points. A Main call never converts radial or
// geometric/bias normals into a substitute for the decoded material normal.
struct EndfieldOutlineArdeliaFrameCandidate
{
    float3 carrierWS;
    float3 sourceMaterialNormalWS; // original PS r10 after t13 oct decode/normalize
    float3 paletteRadialWS; // original PS r5: eligibility, not Main light/probe
    float3 rawInterpolatedVSNormalWS; // original PS v3, not raster smooth normal
    float3 sourceNormalizedBiasNormalWS; // original PS91..93 r6; Spot bias only
    float3 viewWS;
    float3 cameraBackwardWS;
    bool hasSourceCarrier, hasSourceMaterialNormal, hasSourceView;
    bool hasSourcePaletteRadial, hasSourceRawInterpolatedVSNormal, hasSourceNormalizedBiasNormal;
};

struct EndfieldOutlineArdeliaVisibilityCandidate
{
    float opaqueScreenRoleG; // exact carrier pixel t5.G; no repeated strength
    float opaqueScreenSceneR; // source Resolve endpoint; Main applies its R strength
    bool hasSourceOpaqueRoleG, hasSourceSceneR;
};

struct EndfieldOutlineArdeliaMainCandidate
{
    EndfieldIlluminationResult illumination;
    EndfieldIlluminationGates gates;
    EndfieldIlluminationMainLight light;
    EndfieldIlluminationEnvironment environment;
    float3 originalPrelightRGB, nativeDiffuseColor, nativeShadowColor;
    float3 premultiplied, composedMain;
    float roleG, castShadow, viewGate, rampU;
    float alphaPremultiply, luminance, excess;
};

// Original106 and329..332. Preserve MAD(prelight,brightness,-luma): using
// an already-rounded scaled shadow color in that subtraction is not identical.
float3 EndfieldOutlineArdeliaShadowCandidate(float3 prelight,
    float sourceShadowBrightness, float sourceShadowSaturation)
{
    precise float3 scaled = prelight * sourceShadowBrightness;
    precise float luma = EndfieldIlluminationLuminance(scaled);
    precise float3 delta = mad(prelight, sourceShadowBrightness, -luma);
    precise float3 shadow = mad(sourceShadowSaturation, delta, luma);
    return shadow * asfloat(0x3f75c28fu);
}

float2 EndfieldOutlineArdeliaRampQueryCandidate(
    float3 sourceMaterialNormalWS, float3 cameraBackwardWS,
    EndfieldCharacterParams cp, EndfieldIlluminationScene scene)
{
    EndfieldIlluminationMainLight light = EndfieldResolveIlluminationMainLight(cp, scene, false);
    // This input is already the normalized source t13 result. No additional
    // normalization and no radial/geometric-normal substitution occurs here.
    return float2(EndfieldIlluminationClothHairRampU(cp, sourceMaterialNormalWS,
        light.direction, cameraBackwardWS), 0.5);
}

bool EndfieldOutlineArdeliaEvaluateMainCandidate(
    EndfieldOutlineArdeliaFrameCandidate frame, EndfieldCharacterParams cp,
    EndfieldIlluminationScene scene, EndfieldOutlineArdeliaVisibilityCandidate visibility,
    float4 originalPrelightRGBA, float4 originalRampSample,
    float sourceShadowBrightness, float sourceShadowSaturation,
    float sourceAlphaPremultiply, out EndfieldOutlineArdeliaMainCandidate result)
{
    result = (EndfieldOutlineArdeliaMainCandidate)0;
    // Captured selected branch only. Zero unusedAutoIV below is never read by
    // this branch and must not be presented as a recovered white volume.
    if (!frame.hasSourceCarrier || !frame.hasSourceMaterialNormal || !frame.hasSourceView
        || !visibility.hasSourceOpaqueRoleG || !visibility.hasSourceSceneR
        || cp.cp1.y < 0.5 || any(cp.cp8.rgb != 0.0)) return false;
    result.light = EndfieldResolveIlluminationMainLight(cp, scene, false);
    EndfieldIlluminationEnvironment unusedAutoIV = (EndfieldIlluminationEnvironment)0;
    result.environment = EndfieldResolveIlluminationEnvironment(cp, scene, unusedAutoIV, false);
    result.roleG = visibility.opaqueScreenRoleG;
    result.castShadow = EndfieldResolveIlluminationCastShadow(cp, scene, visibility.opaqueScreenSceneR);
    result.rampU = EndfieldOutlineArdeliaRampQueryCandidate(frame.sourceMaterialNormalWS,
        frame.cameraBackwardWS, cp, scene).x;
    // Source400..405 is the same scalar kernel as Ake654..659, but Ardelia
    // supplies the material normal rather than Ake's palette radial.
    result.viewGate = EndfieldOutlineAkeViewGate(frame.sourceMaterialNormalWS, frame.cameraBackwardWS);
    result.gates = EndfieldIlluminationClothHairGates(1.0, result.roleG,
        originalRampSample.a, result.viewGate);
    result.originalPrelightRGB = originalPrelightRGBA.rgb;
    result.nativeDiffuseColor = originalPrelightRGBA.rgb * asfloat(0x3f75c28fu);
    result.nativeShadowColor = EndfieldOutlineArdeliaShadowCandidate(originalPrelightRGBA.rgb,
        sourceShadowBrightness, sourceShadowSaturation);
    EndfieldIlluminationMaterial material;
    material.diffuseColor = result.nativeDiffuseColor;
    material.shadowColor = result.nativeShadowColor;
    material.ramp = originalRampSample;
    result.illumination = EndfieldEvaluateIllumination(cp, result.environment, result.light,
        frame.sourceMaterialNormalWS, result.castShadow, material, result.gates, false);
    precise float inverseFlag = 1.0 - sourceAlphaPremultiply;
    result.alphaPremultiply = mad(originalPrelightRGBA.a, sourceAlphaPremultiply, inverseFlag);
    result.premultiplied = result.illumination.diffuse * result.alphaPremultiply;
    result.luminance = EndfieldIlluminationLuminance(result.premultiplied);
    result.excess = clamp(result.luminance - 0.5, 0.0, 0.5);
    precise float saturation = mad(result.excess, result.excess, 1.0);
    precise float3 sourceDelta = mad(result.illumination.diffuse, result.alphaPremultiply, -result.luminance);
    result.composedMain = mad(saturation, sourceDelta, result.luminance);
    // Palette radial and VS-bias inputs are intentionally not read by Main.
    // The separate punctual/Spot dispatcher must validate and consume them.
    // No ShadowLUT, strand specular, cube, emission or default surface Rim.
    return true;
}

#endif
