#ifndef HOSHADER_ZZZ_STANDARD_COMPOSITION_INCLUDED
#define HOSHADER_ZZZ_STANDARD_COMPOSITION_INCLUDED

#include "ZZZStandardLighting.hlsl"
#include "ZZZMatCap.hlsl"

// Installed Standard PS3665 / Hair PS3669. Pure values only: no global resources,
// actor producer, shadow atlas, palette producer, or deferred resolve is installed.
struct ZZZStandardActorLightSeed
{
    float3 color;
    float attenuation;
};

ZZZStandardActorLightSeed ZZZStandardPrepareActorLight(float3 positionWS,
    float3 actorPosition, float actorRadius, float3 actorColor,
    float3 avatarMainColor, float colorAlpha)
{
    precise float3 displacement = actorPosition - positionWS;
    float distanceSquared = max(1.17549435e-38, dot(displacement, displacement));
    precise float radiusSquared = actorRadius * actorRadius;
    float amount = max(0.0, 1.0 - distanceSquared / radiusSquared);
    precise float3 delta = actorColor - avatarMainColor;
    precise float3 mixed = mad(amount, delta, avatarMainColor);
    mixed = mixed - 0.800000012;
    ZZZStandardActorLightSeed result;
    result.color = mad(colorAlpha, mixed, 0.800000012);
    precise float amountMinusOne = amount - 1.0;
    result.attenuation = mad(amount, amountMinusOne, 1.0);
    return result;
}

float3 ZZZStandardAmbientGradient(float3 seedColor, float3 positionWS,
    float4 gradientShape, float4 gradientColor)
{
    if (gradientShape.w == 0.0) return seedColor;
    float weight = saturate(dot(gradientShape.xyz, positionWS) - gradientShape.w);
    precise float3 multiply = gradientColor.rgb * seedColor;
    precise float3 sum = gradientColor.rgb + seedColor;
    precise float3 screen = mad(-seedColor, gradientColor.rgb, sum);
    precise float3 target = mad(gradientColor.a, screen, multiply);
    precise float3 delta = target - seedColor;
    return mad(weight, delta, seedColor);
}

struct ZZZStandardShadowPair
{
    float ordinary;
    float modified;
};

// sampledMain and perObjectDelta are explicit post-filter values. This function
// consumes their results; it neither samples nor validates a shadow producer.
ZZZStandardShadowPair ZZZStandardPrepareShadows(float sampledMain, float perObjectDelta,
    float mainShadowsOn, float perObjectEnabled, float actor7, float actor8,
    float avatarAlpha, float receiveShadows, float entityInfoY, float packedParams0W)
{
    ZZZStandardShadowPair result;
    if (mainShadowsOn > 0.5)
    {
        precise float inverseActor7 = 1.0 - actor7;
        float main = mad(entityInfoY, inverseActor7, actor7) * sampledMain;
        float enabledAmount = saturate(mad(actor8, 2.0, -1.0));
        precise float contribution = avatarAlpha * enabledAmount;
        float objectVisibility = min(1.0, mad(enabledAmount, perObjectDelta, 1.0));
        objectVisibility = perObjectEnabled > 0.5 ? objectVisibility : 1.0;
        precise float combined = objectVisibility * main;
        precise float inverseReceive = 1.0 - receiveShadows;
        result.ordinary = mad(combined, receiveShadows, inverseReceive);
        precise float scale = receiveShadows * contribution;
        precise float inverseScale = mad(-contribution, receiveShadows, 1.0);
        result.modified = mad(combined, scale, inverseScale);
    }
    else
    {
        result.ordinary = 1.0;
        result.modified = 1.0;
    }
    float packed = saturate(2.5 * packedParams0W);
    precise float inversePacked = 1.0 - packed;
    result.modified = mad(inversePacked, result.modified, packed);
    return result;
}

float3 ZZZStandardShadowTriplet(ZZZStandardShadowPair visibility, float entityInfoY,
    float avatarAlpha, float actor7, float actor8)
{
    precise float delta = visibility.ordinary - visibility.modified;
    float coordinate = mad(entityInfoY, delta, visibility.modified);
    float4 basis = mad(coordinate, float4(2.0, 2.0, -2.0, -2.0), float4(0.0, -1.0, 1.0, 2.0));
    precise float3 triplet = float3(saturate(min(basis.x, basis.w)), saturate(basis.y), saturate(basis.z));
    if (entityInfoY > 0.5)
    {
        precise float scale = avatarAlpha * actor8;
        precise float a = triplet.x * scale;
        precise float2 residual = mad(-triplet.zx, scale, triplet.zx);
        precise float sum = residual.x + residual.y;
        precise float b = triplet.y + sum;
        precise float2 reduced = float2(a, b) * actor7;
        precise float2 residual2 = mad(-float2(a, b), actor7, float2(a, b));
        precise float sum2 = residual2.x + residual2.y;
        triplet.z = mad(triplet.z, scale, sum2);
        triplet.xy = reduced;
    }
    else triplet.xz = triplet.xz * actor8;
    return triplet;
}

struct ZZZStandardCompositionWeights
{
    float4 regional; // shallow, shallowFade, shadow, shadowFade.
    float3 scene; // front, sss, whiteFront.
};

ZZZStandardCompositionWeights ZZZStandardMixWeights(ZZZStandardDiffuseRampWeights ramp,
    float3 shadowTriplet, float vertexControl)
{
    ZZZStandardCompositionWeights result;
    precise float residual = 1.0 - ramp.lower.x;
    residual = residual - ramp.lower.y;
    residual = residual - ramp.lower.z;
    result.regional.y = mad(shadowTriplet.z, residual, ramp.lower.z);
    precise float tripletSum = shadowTriplet.x + shadowTriplet.y;
    result.regional.x = ramp.lower.w * tripletSum;
    precise float upperSum = ramp.upper.y + ramp.upper.z;
    precise float sssRemainder = ramp.upper.x * tripletSum;
    result.scene.y = mad(upperSum, shadowTriplet.x, sssRemainder);
    result.scene.x = shadowTriplet.y * ramp.upper.y;
    result.scene.z = shadowTriplet.y * ramp.upper.z;
    result.regional.w = vertexControl * ramp.lower.x;
    precise float shadowRemainder = mad(-ramp.lower.x, vertexControl, ramp.lower.x);
    result.regional.z = ramp.lower.y + shadowRemainder;
    return result;
}

struct ZZZStandardPalette
{
    float3 shallow;
    float3 shallowFade;
    float3 shadow;
    float3 front;
    float3 sss;
    float3 shadowFade;
};

float3 ZZZStandardComposeDiffuseLight(float3 baseLight, float actorAttenuation,
    float actor8, float colorAlpha, float3 adjustedShallow, float3 adjustedShadow,
    ZZZStandardPalette palette, ZZZStandardCompositionWeights weights)
{
    precise float3 shallow = adjustedShallow * palette.shallow;
    precise float3 shallowFade = adjustedShallow * palette.shallowFade;
    precise float3 shadow = adjustedShadow * palette.shadow;
    precise float3 shadowFade = adjustedShadow * palette.shadowFade;
    precise float3 epsilonColor = baseLight + 1.17549435e-38;
    float normalization = rcp(max(max(epsilonColor.x, epsilonColor.y), epsilonColor.z));
    precise float inverseAttenuation = 1.0 - actorAttenuation;
    float attenuation = mad(actor8, inverseAttenuation, actorAttenuation);
    precise float3 scaledLight = baseLight * attenuation;
    float scale = min(1.0, normalization);
    precise float3 normalizedLight = scaledLight * scale;
    precise float3 scene = palette.front * weights.scene.x;
    scene = mad(palette.sss, weights.scene.y, scene);
    scene = mad(weights.scene.z, 1.0, scene);
    precise float3 regional = shadow * weights.regional.z;
    regional = mad(shadowFade, weights.regional.w, regional);
    regional = mad(shallowFade, weights.regional.y, regional);
    regional = mad(shallow, weights.regional.x, regional);
    precise float3 result = regional * normalizedLight;
    result = mad(scaledLight, scene, result);
    result = result - baseLight;
    return mad(colorAlpha, result, baseLight);
}

// post-overlay / post-MatCap RGB only. Negative logarithm domains and zero^0
// remain undefined source inputs; do not add a guessed epsilon or clamp.
float3 ZZZStandardAlbedoResponse(float3 albedo, float3 normalWS,
    float3 interpolatedGeometricNormal, float3 lightDirection, float vertexBlueFlag, bool skin)
{
    if (skin) return albedo;
    float3 selectedNormal = vertexBlueFlag > 0.5 ? normalWS : interpolatedGeometricNormal;
    float luminance = dot(albedo, float3(0.289999992, 0.600000024, 0.109999999));
    precise float2 exponents = mad(luminance, float2(0.287499994, 0.400000006), float2(1.4375, 1.0));
    float ndotl = dot(normalWS, lightDirection);
    float selectedDot = dot(lightDirection, selectedNormal);
    precise float difference = selectedDot - ndotl;
    float weight = saturate(mad(-difference, 3.0, 1.0));
    precise float twiceWeight = weight + weight;
    weight = sqrt(weight);
    weight = twiceWeight * weight;
    weight = min(1.0, weight);
    float halfLambert = mad(ndotl, 0.5, 0.5);
    float clampedDot = saturate(ndotl);
    weight = mad(halfLambert, weight, -clampedDot);
    weight = mad(weight, 0.5, clampedDot);
    selectedDot = saturate(selectedDot);
    float maximum = max(max(albedo.y, albedo.z), albedo.x);
    float3 normalizedAlbedo = maximum > 1.0 ? albedo / maximum : albedo;
    precise float exponentDelta = 1.0 - exponents.x;
    float exponent = mad(weight, exponentDelta, exponents.x);
    precise float3 powered = log2(normalizedAlbedo);
    powered = powered * exponent;
    powered = exp2(powered);
    precise float3 midpoint = powered - albedo;
    midpoint = mad(midpoint, 0.5, albedo);
    precise float3 poweredDelta = powered - midpoint;
    float3 regular = mad(selectedDot, poweredDelta, midpoint);
    float multiplier = mad(-luminance, 0.0500000007, 1.04999995);
    precise float3 flagged = log2(albedo);
    flagged = flagged * exponents.y;
    flagged = exp2(flagged);
    flagged = flagged * multiplier;
    return vertexBlueFlag < 0.5 ? regular : flagged;
}

float ZZZStandardLightTonemap(float3 composedLight, float3 characterAmbient,
    float3 vertexAdditionalLight, float2 tonemapRange)
{
    precise float3 luminanceInput = characterAmbient + composedLight;
    luminanceInput = vertexAdditionalLight + luminanceInput;
    float luminance = dot(luminanceInput, float3(0.212672904, 0.715152204, 0.0721750036));
    precise float range = tonemapRange.y - tonemapRange.x;
    float inverseRange = 1.0 / range;
    float offset = mad(-tonemapRange.x, inverseRange, 1.0);
    float reciprocal = mad(luminance, inverseRange, offset);
    reciprocal = rcp(reciprocal);
    float mapped = mad(-range, reciprocal, tonemapRange.y);
    mapped = luminance < tonemapRange.x ? luminance : mapped;
    precise float denominator = 9.99999975e-05 + luminance;
    return mapped / denominator;
}

struct ZZZStandardLitComposition
{
    float3 color;
    float3 specularOverflow;
};

ZZZStandardLitComposition ZZZStandardComposeLitColor(float3 albedo, float3 diffuseColor,
    float3 localSpecularColor, float3 composedLight, float3 vertexAdditionalLight,
    float toneRatio, float3 actorSkinAmbient, float3 actorOtherAmbient,
    bool skin, float blackCanvas)
{
    precise float3 mainLight = composedLight * toneRatio;
    precise float3 specular = localSpecularColor * mainLight;
    ZZZStandardLitComposition result;
    result.specularOverflow = max(0.0, mad(localSpecularColor, mainLight, -1.0));
    precise float3 color = mad(diffuseColor, mainLight, specular);
    precise float3 additional = vertexAdditionalLight * toneRatio;
    color = mad(additional, diffuseColor, color);
    float3 actorAmbient = skin ? actorSkinAmbient : actorOtherAmbient;
    actorAmbient = blackCanvas > 0.5 ? 0.0500000007.xxx : actorAmbient;
    precise float3 ambientAlbedo = toneRatio * albedo;
    color = mad(actorAmbient, ambientAlbedo, color);
    result.color = color + result.specularOverflow;
    return result;
}

float3 ZZZStandardEmission(float3 albedo, float3 emissionColor,
    float emissionFactor, float emissionEnabled)
{
    precise float3 result = emissionColor * emissionFactor;
    result = result * albedo;
    return emissionEnabled >= 0.5 ? result : 0.0;
}

float3 ZZZStandardFinalizeColor(float3 litColor, float3 emission, float2 decolorizationContrast,
    float overrideAmount, float4 overrideColor)
{
    precise float3 color = litColor + emission;
    float luminance = dot(color, float3(0.298999995, 0.587000012, 0.114));
    color = color - luminance;
    color = mad(decolorizationContrast.x, color, luminance);
    color = color - 0.5;
    color = mad(decolorizationContrast.y, color, 0.5);
    color = max(0.0, color);
    precise float overrideWeight = overrideAmount * overrideColor.a;
    precise float3 overrideDelta = overrideColor.rgb - color;
    return mad(overrideWeight, overrideDelta, color);
}

// Reconstruction contract bits, not native buffer flags. A caller may set one
// only after qualifying that producer/layout for its actual scene and build.
#define ZZZ_STANDARD_ACTOR_AVAILABLE 1u
#define ZZZ_STANDARD_SHADOW_AVAILABLE 2u
#define ZZZ_STANDARD_PALETTE_AVAILABLE 4u
#define ZZZ_STANDARD_AMBIENT_AVAILABLE 8u
#define ZZZ_STANDARD_ADDITIONAL_AVAILABLE 16u
#define ZZZ_STANDARD_BASE_COLOR_AVAILABLE 32u
#define ZZZ_STANDARD_COMPOSITION_REQUIRED 63u

struct ZZZStandardMaterialInputs
{
    float3 diagnosticTintedAlbedo;
    float3 postOverlayMatcapAlbedo;
    float3 normalWS;
    float3 interpolatedGeometricNormal;
    float3 positionWS;
    float3 viewDirection; // normalized camera-P, source-valid nonzero distance.
    float cameraDistance;
    float metallic;
    float specularMask;
    float smoothness;
    float3 auxiliarySample; // native A.rgb for the qualified emission mask.
    float vertexControl; // interpolated VS v7.x, contains actor float13.
    float vertexAlphaWeight; // interpolated VS v7.y, decoded before interpolation.
    float vertexBlueFlag; // interpolated VS v7.z, decoded before interpolation.
    uint region;
    int skinMaterialID;
    float colorAlpha;
    float diffuseBias;
    float albedoSmoothness;
    float3 shallowColor;
    float3 shadowColor;
    float shadowColorFadeByZ;
    float glossiness;
    float highlightShape;
    float shapeSoftness;
    float specularRange;
    float toonSpecular;
    float modelSize;
    float specularIntensity;
    float3 specularColor;
    float emissionEnabled;
    float useMatcapMask;
    float3 emissionColor;
    float receiveShadows;
    float2 decolorizationContrast;
    float overrideAmount;
    float4 overrideColor;
};

struct ZZZStandardCompositionSources
{
    uint availableMask;
    float3 actorPosition;
    float actorRadius;
    float3 actorColor;
    float actor7;
    float actor8;
    float3 actorAmbientSkin;
    float3 actorAmbientOther;
    float4 avatarMainColor;
    float entityInfoY;
    float packedParams0W;
    float4 ambientGradientShape;
    float4 ambientGradientColor;
    ZZZStandardPalette skinPalette;
    ZZZStandardPalette otherPalette;
    float3 characterAmbient;
    float2 lightTonemapRange;
    float blackCanvas;
    float sampledMainShadow;
    float perObjectShadowDelta;
    float mainShadowsOn;
    float perObjectEnabled;
    float3 vertexAdditionalLight;
};

struct ZZZStandardMaterialResult
{
    float3 color;
    uint missingInputs;
    float3 adjustedAlbedo;
    float3 composedLight;
    float3 specularOverflow;
    float toneRatio;
};

ZZZStandardMaterialResult ZZZEvaluateStandardMaterial(ZZZStandardMaterialInputs material,
    ZZZStandardCompositionSources sources)
{
    ZZZStandardMaterialResult result = (ZZZStandardMaterialResult)0;
    result.missingInputs = ZZZ_STANDARD_COMPOSITION_REQUIRED & ~sources.availableMask;
    result.color = material.diagnosticTintedAlbedo;
    if (result.missingInputs != 0u) return result;
    bool skin = (int)material.region == material.skinMaterialID;
    ZZZStandardActorLightSeed seed = ZZZStandardPrepareActorLight(material.positionWS,
        sources.actorPosition, sources.actorRadius, sources.actorColor, sources.avatarMainColor.rgb, material.colorAlpha);
    float3 baseLight = ZZZStandardAmbientGradient(seed.color, material.positionWS,
        sources.ambientGradientShape, sources.ambientGradientColor);
    precise float3 displacement = sources.actorPosition - material.positionWS;
    float inverseActorDistance = rsqrt(max(1.17549435e-38, dot(displacement, displacement)));
    precise float3 directionDelta = mad(displacement, inverseActorDistance, -material.viewDirection);
    float3 lightDirection = mad(material.colorAlpha, directionDelta, material.viewDirection);
    float coordinate = ZZZStandardDiffuseCoordinate(material.diffuseBias,
        ZZZStandardCorrectedNdotL(material.normalWS, lightDirection, material.vertexAlphaWeight));
    ZZZStandardDiffuseRampWeights ramp = ZZZStandardDiffuseRamp(coordinate, material.albedoSmoothness);
    ZZZStandardShadowPair shadows = ZZZStandardPrepareShadows(sources.sampledMainShadow,
        sources.perObjectShadowDelta, sources.mainShadowsOn, sources.perObjectEnabled,
        sources.actor7, sources.actor8, sources.avatarMainColor.a, material.receiveShadows,
        sources.entityInfoY, sources.packedParams0W);
    float3 triplet = ZZZStandardShadowTriplet(shadows, sources.entityInfoY,
        sources.avatarMainColor.a, sources.actor7, sources.actor8);
    ZZZStandardCompositionWeights weights = ZZZStandardMixWeights(ramp, triplet, material.vertexControl);
    float3 shallow = ZZZStandardFadeShadowColor(material.shallowColor, material.cameraDistance,
        sources.packedParams0W, material.shadowColorFadeByZ);
    float3 shadow = ZZZStandardFadeShadowColor(material.shadowColor, material.cameraDistance,
        sources.packedParams0W, material.shadowColorFadeByZ);
    ZZZStandardPalette palette = sources.otherPalette;
    if (skin) palette = sources.skinPalette;
    result.composedLight = ZZZStandardComposeDiffuseLight(baseLight, seed.attenuation,
        sources.actor8, material.colorAlpha, shallow, shadow, palette, weights);
    result.adjustedAlbedo = ZZZStandardAlbedoResponse(material.postOverlayMatcapAlbedo,
        material.normalWS, material.interpolatedGeometricNormal, lightDirection, material.vertexBlueFlag, skin);
    result.toneRatio = ZZZStandardLightTonemap(result.composedLight, sources.characterAmbient,
        sources.vertexAdditionalLight, sources.lightTonemapRange);
    ZZZStandardSpecularResult specular = ZZZStandardSpecular(result.adjustedAlbedo,
        material.metallic, material.specularMask, material.smoothness, material.glossiness,
        material.normalWS, material.viewDirection, lightDirection, coordinate, material.highlightShape,
        material.shapeSoftness, material.specularRange, material.toonSpecular, material.modelSize,
        material.specularIntensity, material.specularColor);
    ZZZStandardLitComposition lit = ZZZStandardComposeLitColor(result.adjustedAlbedo,
        specular.diffuseColor, specular.color, result.composedLight, sources.vertexAdditionalLight,
        result.toneRatio, sources.actorAmbientSkin, sources.actorAmbientOther, skin, sources.blackCanvas);
    result.specularOverflow = lit.specularOverflow;
    ZZZMatCapMasks masks = ZZZDecodeMatCapMasks(material.auxiliarySample,
        material.emissionEnabled, material.useMatcapMask);
    float3 emission = ZZZStandardEmission(result.adjustedAlbedo, material.emissionColor,
        masks.emission, material.emissionEnabled);
    result.color = ZZZStandardFinalizeColor(lit.color, emission, material.decolorizationContrast,
        material.overrideAmount, material.overrideColor);
    return result;
}

#endif
