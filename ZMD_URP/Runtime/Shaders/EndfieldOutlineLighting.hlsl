#ifndef HOSHADER_ENDFIELD_OUTLINE_LIGHTING_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_LIGHTING_INCLUDED
#include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldIllumination.hlsl"
#include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeMainComposition.hlsl"
#include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldSecondarySpecular.hlsl"
#include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldPunctualDiffuse.hlsl"
#include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldPunctualAttenuation.hlsl"
#include "EndfieldOutlinePrelight.hlsl"

// Audited Akekuri native523/ref453 PS A89F16C2...ECD048D5.
// Arithmetic module; the scoped native caller owns geometry, samplers, atlases and lights. Ardelia's opaque GBuffer normal route is NOT implemented.
// A caller must obtain all frame and visibility inputs from their true source
// producers; the flags below reject missing data instead of inventing a white
// visibility, normal, palette pivot or AutoIV/fog sample.
struct EndfieldOutlineAkeFrame
{
    float3 carrierWS;
    float4 carrierMainClip; // true unexpanded main clip; not raster SV_Position
    float3 paletteRadialWS; // original horizontal palette radial, mapped once
    float3 rawInterpolatedVSNormalWS; // actual PS v3, not a per-vertex unit guarantee
    float3 sourceNormalizedBiasNormalWS; // PS87..89 result r5, used by Role+Spot
    float3 viewWS;
    float3 cameraBackwardWS;
    float2 expandedRasterUV;
    uint2 expandedRasterPixel;
    float fragmentLinearEyeDepth;
    bool hasSourceCarrier, hasSourcePaletteRadial, hasSourceRawInterpolatedVSNormal;
    bool hasSourceNormalizedBiasNormal, hasSourceView;
};

// Execute the source PS normalization ONCE after interpolation. Both Role4
// and Spot9 receive this same result and must not normalize it again. A false
// domain result does not substitute an arbitrary unit/white normal.
bool EndfieldOutlineAkeNormalizeBiasNormal(inout EndfieldOutlineAkeFrame frame)
{
    frame.hasSourceNormalizedBiasNormal = false;
    if (!frame.hasSourceRawInterpolatedVSNormal) return false;
    precise float squared = dot(frame.rawInterpolatedVSNormalWS, frame.rawInterpolatedVSNormalWS);
    precise float inverseLength = rsqrt(squared);
    frame.sourceNormalizedBiasNormalWS = frame.rawInterpolatedVSNormalWS * inverseLength;
    frame.hasSourceNormalizedBiasNormal = squared > 0.0 && all(isfinite(frame.sourceNormalizedBiasNormalWS));
    return frame.hasSourceNormalizedBiasNormal;
}

// This helper operates in original source-world coordinates. If the preview
// basis rotates source up, map the result as a direction; do not re-flatten
// the mapped vector or guess a renderer/object/head pivot in preview space.
float3 EndfieldOutlineAkeSourceRadial(float3 sourceCarrierWS, float3 sourcePaletteOriginWS)
{
    precise float3 radial = float3(sourceCarrierWS.x - sourcePaletteOriginWS.x,
        asfloat(0x38800000u), sourceCarrierWS.z - sourcePaletteOriginWS.z);
    return radial * rsqrt(dot(radial, radial));
}

// Source654..659. The Forward binding's second RD-alpha fetch is not this gate.
float EndfieldOutlineAkeViewGate(float3 sourceLightNormal, float3 cameraBackward)
{
    precise float value = dot(sourceLightNormal, cameraBackward);
    value += asfloat(0xbe800000u);
    value = saturate(value * asfloat(0x3faaaaabu));
    precise float polynomial = mad(value, -2.0, 3.0);
    return (value * value) * polynomial;
}

float2 EndfieldOutlineAkeRampQuery(EndfieldOutlineAkeFrame frame,
    EndfieldCharacterParams cp, EndfieldIlluminationScene scene)
{
    EndfieldIlluminationMainLight light = EndfieldResolveIlluminationMainLight(cp, scene, false);
    return float2(EndfieldIlluminationClothHairRampU(cp, frame.paletteRadialWS,
        light.direction, frame.cameraBackwardWS), 0.5);
}

struct EndfieldOutlineAkeVisibility
{
    // Both are RAW inputs. Main applies source directional strength once;
    // CP1.z affects scene cast only. Role4 is not opaque Gather16/Fur9.
    float rawGeometryRole4;
    float rawSceneVisibility;
    bool hasGeometryRole4, hasSourceSceneVisibility;
};

struct EndfieldOutlineAkeShadowQuery
{
    float3 carrierWS;
    float3 sourceNormalizedBiasNormalWS;
    uint2 expandedRasterPixel;
};

EndfieldOutlineAkeShadowQuery EndfieldOutlineAkeBuildShadowQuery(
    EndfieldOutlineAkeFrame frame)
{
    EndfieldOutlineAkeShadowQuery query;
    query.carrierWS = frame.carrierWS;
    query.sourceNormalizedBiasNormalWS = frame.sourceNormalizedBiasNormalWS;
    query.expandedRasterPixel = frame.expandedRasterPixel;
    // Caller uses this for original Role4 and each required inline Spot9.
    // Expanded screen visibility from an opaque background is not that query.
    return query;
}

struct EndfieldOutlineAkeMain
{
    EndfieldIlluminationResult illumination;
    float3 originalPrelightRGB;
    float3 nativeDiffuseColor, nativeShadowColor;
    float3 composedMain;
    float roleG, castShadow, alphaPremultiply;
};

bool EndfieldOutlineAkeEvaluateMain(EndfieldOutlineAkeFrame frame,
    EndfieldCharacterParams cp, EndfieldIlluminationScene scene,
    EndfieldIlluminationEnvironment originalAutoIV, bool originalAutoIVValid,
    EndfieldOutlineAkeVisibility visibility,
    float4 originalPrelightRGBA, float4 originalRampSample,
    float3 originalShadowLutSampleRGB, float sourceAlphaPremultiply,
    out EndfieldOutlineAkeMain result)
{
    result = (EndfieldOutlineAkeMain)0;
    if (!frame.hasSourceCarrier || !frame.hasSourcePaletteRadial
        || !frame.hasSourceRawInterpolatedVSNormal || !frame.hasSourceNormalizedBiasNormal || !frame.hasSourceView
        || !visibility.hasGeometryRole4 || !visibility.hasSourceSceneVisibility
        || (cp.cp1.y < 0.5 && !originalAutoIVValid)) return false;

    EndfieldIlluminationMainLight light = EndfieldResolveIlluminationMainLight(cp, scene, false);
    EndfieldIlluminationEnvironment environment = EndfieldResolveIlluminationEnvironment(
        cp, scene, originalAutoIV, false);
    result.roleG = mad(scene.directionalShadowStrength, visibility.rawGeometryRole4 - 1.0, 1.0);
    result.castShadow = EndfieldResolveIlluminationCastShadow(cp, scene, visibility.rawSceneVisibility);
    EndfieldIlluminationMaterial material;
    material.diffuseColor = originalPrelightRGBA.rgb * asfloat(0x3f75c28fu);
    // Caller can reuse production EndfieldClothShadowLookup(prelight.rgb).
    // This is its actual LUT result, not ShadowBrightness or a white fallback.
    material.shadowColor = originalShadowLutSampleRGB * asfloat(0x3f75c28fu);
    material.ramp = originalRampSample;
    result.nativeDiffuseColor = material.diffuseColor;
    result.originalPrelightRGB = originalPrelightRGBA.rgb;
    result.nativeShadowColor = material.shadowColor;
    float viewGate = EndfieldOutlineAkeViewGate(frame.paletteRadialWS, frame.cameraBackwardWS);
    // AO=1 is a source literal: Outline has no packed/AO texture consumer.
    EndfieldIlluminationGates gates = EndfieldIlluminationClothHairGates(
        1.0, result.roleG, originalRampSample.a, viewGate);
    result.illumination = EndfieldEvaluateIllumination(cp, environment, light,
        frame.paletteRadialWS, result.castShadow, material, gates, false);
    precise float inverseAlphaFlag = 1.0 - sourceAlphaPremultiply;
    result.alphaPremultiply = mad(originalPrelightRGBA.a, sourceAlphaPremultiply, inverseAlphaFlag);
    precise float3 premultiplied = result.illumination.diffuse * result.alphaPremultiply;
    precise float luminance = EndfieldIlluminationLuminance(premultiplied);
    precise float excess = clamp(luminance - .5, 0.0, .5);
    precise float saturation = mad(excess, excess, 1.0);
    precise float3 delta = mad(result.illumination.diffuse, result.alphaPremultiply, -luminance);
    result.composedMain = mad(saturation, delta, luminance);
    // No strand/line/specular, cubemap, emission or CustomTintDefaultRim here.
    return true;
}

bool EndfieldOutlineAkeAddAutoRim(EndfieldOutlineAkeFrame frame,
    EndfieldCharacterParams cp, EndfieldOutlineAkeMain main,
    float3 sourceResolvedRimDirectionWS, bool rimDirectionValid, inout float3 color)
{
    if (!any(cp.cp8.rgb != 0.0) || cp.cp8.w == 0.0) return true;
    if (!frame.hasSourcePaletteRadial || !frame.hasSourceView || !rimDirectionValid) return false;
    float gate = EndfieldSecondaryAutoRimViewGate(frame.viewWS, frame.paletteRadialWS, cp.cp9.w);
    color += EndfieldSecondaryAutoRimColor(cp.cp8, cp.cp9, frame.paletteRadialWS,
        sourceResolvedRimDirectionWS, frame.paletteRadialWS, 1.0, main.roleG, gate, main.nativeDiffuseColor);
    return true;
}

// Source1125..1132: retain reciprocal-then-multiply and source MAD constants.
float EndfieldOutlineAkeRimWidthGate(float viewEdge, float width)
{
    precise float low = mad(width, asfloat(0xbf19999au), asfloat(0x3f4ccccdu));
    precise float high = mad(width, asfloat(0xbeccccccu), asfloat(0x3f666666u));
    precise float inverseWidth = 1.0 / (high - low);
    precise float value = saturate(inverseWidth * (viewEdge - low));
    precise float polynomial = mad(value, -2.0, 3.0);
    return (value * value) * polynomial;
}

// Returns the contribution BEFORE the source final alpha-factor MAD into the
// current color. Retain raw prelight RGB: source777 is mad(prelight,.96,-.5),
// not subtracting .5 from the previously rounded main diffuse-energy color.
float3 EndfieldOutlineAkeNpr3(EndfieldPunctualLight light,
    EndfieldOutlineAkeFrame frame, float3 originalPrelightRGB)
{
    precise float edge = 1.0 - abs(dot(frame.viewWS, frame.paletteRadialWS));
    precise float gate = EndfieldOutlineAkeRimWidthGate(edge, light.npr.x);
    precise float sourceVisibilityGate = light.shadow * gate;
    precise float weightedAttenuation = EndfieldPunctualActiveAttenuation(light.attenuation) * sourceVisibilityGate;
    float3 direction = EndfieldPunctualRimDirection(frame.cameraBackwardWS, light.direction);
    precise float normalLight = saturate(dot(frame.paletteRadialWS, direction));
    precise float3 tintOffset = mad(originalPrelightRGB, asfloat(0x3f75c28fu), -0.5);
    precise float3 tint = mad(light.npr.y, tintOffset, 0.5);
    precise float3 radiance = weightedAttenuation * light.color;
    return radiance * (normalLight * tint);
}

// Source951..953, before color-adjust/exposure. No npr.w/normal-direction
// factor or alpha-premultiply belongs to this source Outline Fog product.
float3 EndfieldOutlineAkeNpr4(float3 accumulatedColor,
    float3 sourceLightColor, float activeAttenuation, float sourceNprX)
{
    precise float alpha = activeAttenuation * sourceNprX;
    precise float3 delta = sourceLightColor - accumulatedColor;
    return mad(alpha, delta, accumulatedColor);
}

// Original unshadowed NPR1/3 eligibility. Shadow-requesting lamps instead
// require the actual source inline Spot query and its source fade/strength.
float EndfieldOutlineAkeUnshadowedEligibility(
    EndfieldOutlineAkeFrame frame, float3 sourceLightDirection)
{
    return saturate(dot(frame.paletteRadialWS, sourceLightDirection) + 1.0);
}

bool EndfieldOutlineAkeApplyPunctual(EndfieldPunctualLight light, uint nprType,
    EndfieldOutlineAkeFrame frame, EndfieldOutlineAkeMain main,
    float nativeVisibilityOrEligibility, bool nativeVisibilityResolved, inout float3 color)
{
    if (nprType > 4u || !frame.hasSourceCarrier || !frame.hasSourcePaletteRadial
        || !frame.hasSourceRawInterpolatedVSNormal || !frame.hasSourceNormalizedBiasNormal || !frame.hasSourceView) return false;
    float active = EndfieldPunctualActiveAttenuation(light.attenuation);
    if (active == 0.0 || nprType == 2u) return true; // source NPR2 material color=0
    if (nprType == 4u)
    {
        color = EndfieldOutlineAkeNpr4(color, light.color, active, light.npr.x);
        return true;
    }
    if ((nprType == 1u || nprType == 3u) && !nativeVisibilityResolved) return false;
    light.shadow = nativeVisibilityOrEligibility;
    if (nprType == 3u)
    {
        float3 contribution = EndfieldOutlineAkeNpr3(light, frame, main.originalPrelightRGB);
        color = mad(contribution, main.alphaPremultiply, color);
        return true;
    }
    float normalLight = dot(frame.paletteRadialWS, light.direction);
    if (nprType == 0u)
    {
        float3 adjusted = EndfieldPunctualDefaultLightColor(light, normalLight, main.castShadow, false);
        precise float3 contribution = EndfieldEvaluatePunctualDefault(light, adjusted, main.illumination.diffuseColor,
            0.0.xxx, 0.0, 1.0);
        color = mad(contribution, main.alphaPremultiply, color);
    }
    else
    {
        float gate = EndfieldPunctualRampGate(light, normalLight);
        precise float3 contribution = EndfieldEvaluatePunctualRamp(light, main.nativeDiffuseColor, main.nativeShadowColor,
            0.0.xxx, gate, 1.0);
        color = mad(contribution, main.alphaPremultiply, color);
    }
    return true;
}

struct EndfieldOutlineAkeGlobalFog
{
    float3 transmissionRGB, scatteringRGB;
    bool sourceResolved;
};

bool EndfieldOutlineAkeFinalize(float3 colorAfterOrderedLightsAndOptionalMaterialColorAdjust,
    float originalPrelightOpacity, float sourceSurfaceType, EndfieldCharacterParams cp,
    EndfieldIlluminationScene scene, EndfieldOutlineAkeGlobalFog fog, out float4 output)
{
    output = 0.0;
    if (cp.cp12.w < 0.5 && !fog.sourceResolved) return false;
    float3 exposed = EndfieldApplyIlluminationExposure(colorAfterOrderedLightsAndOptionalMaterialColorAdjust, scene);
    if (cp.cp12.w < 0.5) exposed = mad(exposed, fog.transmissionRGB, fog.scatteringRGB);
    output = float4(exposed, EndfieldOutlineFinalAlpha(originalPrelightOpacity, sourceSurfaceType));
    return true;
}

#endif
