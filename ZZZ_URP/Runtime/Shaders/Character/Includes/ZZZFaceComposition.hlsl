#ifndef HOSHADER_ZZZ_FACE_COMPOSITION_INCLUDED
#define HOSHADER_ZZZ_FACE_COMPOSITION_INCLUDED

#include "ZZZFaceLighting.hlsl"

// Reconstruction value groups, not a native GPU buffer layout or producer.
// Installed Face VS60 / PS1500; all actor/global/head/shadow values are explicit.
#define ZZZ_FACE_BASE_COLOR_AVAILABLE 1u
#define ZZZ_FACE_SURFACE_AVAILABLE 2u
#define ZZZ_FACE_ACTOR_AVAILABLE 4u
#define ZZZ_FACE_HEAD_AVAILABLE 8u
#define ZZZ_FACE_SHADOW_AVAILABLE 16u
#define ZZZ_FACE_PALETTE_AVAILABLE 32u
#define ZZZ_FACE_AMBIENT_AVAILABLE 64u
#define ZZZ_FACE_ADDITIONAL_AVAILABLE 128u
#define ZZZ_FACE_GLOBALS_AVAILABLE 256u
#define ZZZ_FACE_REQUIRED 511u
#define ZZZ_FACE_INVALID_DOMAIN 512u

struct ZZZFaceMaterialInputs
{
    float3 diagnosticTintedAlbedo;
    float3 tintedPostOverlayAlbedo; // Complete tinted RGB, before the nose factor.
    float diffuseAlpha; // Original MainTex alpha, not Color.a or vertex COLOR.a.
    float regionCode; // VS-decoded low-two-bit code, then interpolated as float.
    float vertexAlpha; // Interpolated native COLOR.a: skin classification only.
    float signedLightAngle;
    float vertexReceiver; // VS 1-actor.byte52, then interpolated.
    ZZZFaceEyeLightmap lightmap;
    float3 interpolatedNormal; // Preserve raw interpolated VS normal for response.
    float3 interpolatedView; // VS cameraPosition-worldPosition, then interpolated.
    float3 positionWS;
    float materialColorAlpha; // Source Color.a: prepared L/color interpolation.
    float3 albedoSmoothness; // Unsuffixed, suffix2, suffix3.
    float3 shallow0, shallow1, shallow2;
    float3 shadow0, shadow1, shadow2;
    float3 outline0, outline1, outline2; // Source HDR properties, already uploaded.
    float2 noseDisplacement; // Hori, LookDown.
    float fadeByZ, receiveShadows;
    float2 decolorizationContrast;
    float overrideAmount;
    float4 overrideColor;
};

struct ZZZFaceCompositionSources
{
    uint availableMask;
    float3 cameraPosition;
    float3 actorPosition;
    float actorRadius;
    float3 actorColor;
    float actor16W, actor28, actor32, actor52;
    float3 actorAmbientSkin, actorAmbientOther; // Structured bytes96 and112.
    float4 avatarColor;
    float entityY, packedParams0W;
    float4 gradientShape, gradientColor;
    float3 headRow0, headRow1, headRow2;
    ZZZFaceScenePalette skinPalette, otherPalette; // Actual named native tints.
    float3 characterAmbient, vertexAdditionalLight;
    float2 tonemapRange;
    float blackCanvas;
    float mainShadowsOn, sampledMainVisibility, perObjectDelta, perObjectEnabled;
    float stencilReceiver;
};

struct ZZZFaceMaterialResult
{
    float4 target0, target1, target3;
    float3 albedo, noseFactor, composedLight, preparedLightDirection;
    float2 shadows;
    ZZZFaceWeights weights;
    uint skinBranch, region, missingInputs;
};

float ZZZSelectFaceRegionScalar(uint region, float3 values)
{
    return region == 0u ? values.x : (region == 1u ? values.y : values.z);
}

float3 ZZZSelectFaceRegionColor(uint region, float3 color0, float3 color1, float3 color2)
{
    return region == 0u ? color0 : (region == 1u ? color1 : color2);
}

// Missing inputs take precedence over undefined domains. Derived fields are
// committed only after the complete calculation succeeds, including late guards.
// Diagnostic RGB / invalid-domain512 are reconstruction contracts, not recovered
// native fallback behavior. Nothing here installs MRTs or qualifies a producer.
void ZZZEvaluateFaceMaterialInto(ZZZFaceMaterialInputs material,
    ZZZFaceCompositionSources sources, out ZZZFaceMaterialResult result)
{
    result.target0 = float4(material.diagnosticTintedAlbedo, 1.0);
    result.target1 = 0.0;
    result.target3 = float4(0.5, 0.5, 0.5, 1.0);
    result.albedo = 0.0;
    result.noseFactor = 0.0;
    result.composedLight = 0.0;
    result.preparedLightDirection = 0.0;
    result.shadows = 0.0;
    result.weights = (ZZZFaceWeights)0;
    result.skinBranch = 0u;
    result.region = 0u;
    result.missingInputs = ZZZ_FACE_REQUIRED & ~sources.availableMask;
    if (result.missingInputs != 0u) return;

    // The exact float around the shared ramp's mathematical 2/3 singularity is
    // still outside its qualified domain. Report unavailable rather than clamp
    // it to an invented native value. Adjacent qualified inputs are unchanged.
    uint region = ZZZFaceRegion(material.regionCode);
    float smoothness = ZZZSelectFaceRegionScalar(region, material.albedoSmoothness);
    float rampSmoothness = max(9.99999975e-06, smoothness);
    precise float rampDenominator = mad(-rampSmoothness, 3.0, 2.0);
    precise float3 lightViewDelta = sources.cameraPosition - material.positionWS;
    float lightViewSquared = dot(lightViewDelta, lightViewDelta);
    float normalSquared = dot(material.interpolatedNormal, material.interpolatedNormal);
    float toneRange = sources.tonemapRange.y - sources.tonemapRange.x;
    if (!(normalSquared > 0.0) || !(lightViewSquared > 0.0)
        || !(abs(toneRange) > 0.0) || rampSmoothness == 0.666666687
        || !(abs(rampDenominator) > 0.0) || any(material.tintedPostOverlayAlbedo < 0.0))
    {
        result.missingInputs = ZZZ_FACE_INVALID_DOMAIN;
        return;
    }

    float3 normal = ZZZFaceEyeGeometricNormal(material.interpolatedNormal);
    float3 lightView = lightViewDelta * rsqrt(lightViewSquared);
    // Native PS113..116 clamps only this interpolated nose-view normalization.
    // A zero nose-view input therefore produces zero, independently of lightView.
    float noseViewSquared = max(1.17549435e-38,
        dot(material.interpolatedView, material.interpolatedView));
    float3 noseView = material.interpolatedView * rsqrt(noseViewSquared);
    bool skin = material.regionCode > 0.850000024 && material.vertexAlpha < 0.5;
    ZZZFaceScenePalette palette = sources.otherPalette;
    if (skin) palette = sources.skinPalette;
    float3 shallow = ZZZSelectFaceRegionColor(region, material.shallow0, material.shallow1, material.shallow2);
    float3 shadowColor = ZZZSelectFaceRegionColor(region, material.shadow0, material.shadow1, material.shadow2);

    ZZZFaceNoseAlbedoResult nose = ZZZFaceNoseAlbedo(material.tintedPostOverlayAlbedo,
        material.diffuseAlpha, material.regionCode, material.outline0, material.outline1,
        material.outline2, noseView, sources.headRow0, sources.headRow1,
        material.noseDisplacement.x, material.noseDisplacement.y);
    // Zero channels remain supported by the positive-exponent log2/exp2 path.
    if (any(nose.albedo < 0.0))
    {
        result.missingInputs = ZZZ_FACE_INVALID_DOMAIN;
        return;
    }
    ZZZFacePreparedLight light = ZZZFacePrepareLight(sources.actorPosition,
        sources.actorRadius, sources.actorColor, sources.avatarColor.rgb,
        material.positionWS, lightView, material.materialColorAlpha,
        sources.gradientShape, sources.gradientColor);
    if (light.valid == 0u)
    {
        result.missingInputs = ZZZ_FACE_INVALID_DOMAIN;
        return;
    }
    // The native outer off branch yields exactly (1,1). This cannot be replaced
    // by passing visibility1 through a resolver with nonneutral actor controls.
    float2 shadows = 1.0;
    if (sources.mainShadowsOn > 0.5)
        shadows = ZZZFaceResolveShadowInputs(sources.sampledMainVisibility,
            sources.entityY, sources.actor16W, sources.actor32, sources.perObjectDelta,
            sources.perObjectEnabled, material.receiveShadows, sources.avatarColor.a,
            sources.packedParams0W);
    ZZZFaceWeights weights = ZZZFaceLightingWeights(material.lightmap,
        material.signedLightAngle, smoothness, normal, light.direction,
        sources.actor28, sources.actor32, sources.actor52, material.vertexReceiver,
        sources.entityY, sources.avatarColor.a, sources.stencilReceiver, shadows.x, shadows.y);
    float3 lighting = ZZZFacePaletteLighting(weights, shallow, shadowColor, palette,
        light.color, light.falloff, sources.actor32, material.materialColorAlpha,
        sqrt(lightViewSquared), sources.packedParams0W, material.fadeByZ);
    ZZZFaceExtraNoseLightResult extraNose = ZZZTryFaceExtraNoseLight(lighting,
        light.direction, noseView, sources.headRow1, sources.headRow2,
        material.shallow0, material.lightmap.noseMask, shadows.y);
    if (extraNose.valid == 0u)
    {
        result.missingInputs = ZZZ_FACE_INVALID_DOMAIN;
        return;
    }
    lighting = extraNose.color;
    float3 albedo = ZZZFaceAlbedoResponse(nose.albedo, material.tintedPostOverlayAlbedo,
        nose.factor, light.direction, normal, material.interpolatedNormal, skin);
    float3 indirect = skin ? sources.actorAmbientSkin : sources.actorAmbientOther;
    indirect = sources.blackCanvas > 0.5 ? 0.0500000007.xxx : indirect;

    // Check the real active scalar tone denominators before the final helper.
    float luminance = dot(sources.characterAmbient + lighting + sources.vertexAdditionalLight,
        float3(0.212672904, 0.715152204, 0.0721750036));
    float inverseToneRange = 1.0 / toneRange;
    float toneDenominator = luminance * inverseToneRange
        + (-sources.tonemapRange.x * inverseToneRange + 1.0);
    if (!(abs(9.99999975e-05 + luminance) > 0.0)
        || (luminance >= sources.tonemapRange.x && !(abs(toneDenominator) > 0.0)))
    {
        result.missingInputs = ZZZ_FACE_INVALID_DOMAIN;
        return;
    }
    ZZZFaceFinalColor finalColor = ZZZFaceComposeColor(lighting, albedo,
        sources.characterAmbient, sources.vertexAdditionalLight, indirect,
        sources.tonemapRange, material.decolorizationContrast.x,
        material.decolorizationContrast.y, material.overrideColor, material.overrideAmount);
    // The bounded auxiliary triggers FXC X3577 for isfinite. Classify its bits
    // explicitly to retain the complete finite-output contract, including NaN.
    bool auxiliaryFinite = (asuint(finalColor.auxiliary) & 0x7f800000u) != 0x7f800000u;
    if (!all(isfinite(finalColor.color)) || !auxiliaryFinite
        || !all(isfinite(albedo)) || !all(isfinite(nose.factor))
        || !all(isfinite(lighting)) || !all(isfinite(normal))
        || !all(isfinite(light.direction)) || !all(isfinite(shadows))
        || !all(isfinite(float4(weights.shallow, weights.shallowFade, weights.shadow, weights.shadowFade)))
        || !all(isfinite(float3(weights.front, weights.sss, weights.white))))
    {
        result.missingInputs = ZZZ_FACE_INVALID_DOMAIN;
        return;
    }

    result.target0 = float4(finalColor.color, 1.0);
    result.target1 = float4(finalColor.auxiliary.xxx, 0.0);
    result.target3 = float4(normal * 0.5 + 0.5, 1.0);
    result.albedo = albedo;
    result.noseFactor = nose.factor;
    result.composedLight = lighting;
    result.preparedLightDirection = light.direction;
    result.shadows = shadows;
    result.weights = weights;
    result.skinBranch = skin ? 1u : 0u;
    result.region = region;
}

ZZZFaceMaterialResult ZZZEvaluateFaceMaterial(ZZZFaceMaterialInputs material,
    ZZZFaceCompositionSources sources)
{
    ZZZFaceMaterialResult result;
    ZZZEvaluateFaceMaterialInto(material, sources, result);
    return result;
}

#endif
