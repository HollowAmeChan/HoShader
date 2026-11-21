#ifndef HOSHADER_ZZZ_STANDARD_MATERIAL_BINDINGS_INCLUDED
#define HOSHADER_ZZZ_STANDARD_MATERIAL_BINDINGS_INCLUDED

#include "ZZZStandardSurface.hlsl"
#include "ZZZStandardComposition.hlsl"

// Value binding only. Uniform declarations remain owned by the calling shader.
// Provided values and independently qualified native producers are separate.
struct ZZZStandardFiveColors
{
    float3 region0;
    float3 region1;
    float3 region2;
    float3 region3;
    float3 region4;
};

struct ZZZStandardRegionProperties
{
    float4 albedoSmoothness0123;
    float albedoSmoothness4;
    float4 highlightShape0123;
    float highlightShape4;
    float4 shapeSoftness0123;
    float shapeSoftness4;
    float4 specularRange0123;
    float specularRange4;
    float4 toonSpecular0123;
    float toonSpecular4;
    float4 modelSize0123;
    float modelSize4;
    ZZZStandardFiveColors shallow;
    ZZZStandardFiveColors shadow;
    ZZZStandardFiveColors specular;
    ZZZStandardFiveColors emission;
};

struct ZZZStandardRegionBindings
{
    float albedoSmoothness;
    float highlightShape;
    float shapeSoftness;
    float specularRange;
    float toonSpecular;
    float modelSize;
    float3 shallow;
    float3 shadow;
    float3 specular;
    float3 emission;
};

float3 ZZZSelectStandardFiveColors(uint region, ZZZStandardFiveColors colors)
{
    return ZZZSelectStandardRegionColor(region, colors.region0, colors.region1,
        colors.region2, colors.region3, colors.region4);
}

ZZZStandardRegionBindings ZZZSelectStandardRegionBindings(uint region, ZZZStandardRegionProperties properties)
{
    ZZZStandardRegionBindings result;
    result.albedoSmoothness = ZZZSelectStandardRegionScalar(region, properties.albedoSmoothness0123, properties.albedoSmoothness4);
    result.highlightShape = ZZZSelectStandardRegionScalar(region, properties.highlightShape0123, properties.highlightShape4);
    result.shapeSoftness = ZZZSelectStandardRegionScalar(region, properties.shapeSoftness0123, properties.shapeSoftness4);
    result.specularRange = ZZZSelectStandardRegionScalar(region, properties.specularRange0123, properties.specularRange4);
    result.toonSpecular = ZZZSelectStandardRegionScalar(region, properties.toonSpecular0123, properties.toonSpecular4);
    result.modelSize = ZZZSelectStandardRegionScalar(region, properties.modelSize0123, properties.modelSize4);
    result.shallow = ZZZSelectStandardFiveColors(region, properties.shallow);
    result.shadow = ZZZSelectStandardFiveColors(region, properties.shadow);
    result.specular = ZZZSelectStandardFiveColors(region, properties.specular);
    result.emission = ZZZSelectStandardFiveColors(region, properties.emission);
    return result;
}

struct ZZZStandardSharedBindings
{
    int skinMaterialID;
    float colorAlpha;
    float shadowColorFadeByZ;
    float glossiness;
    float specularIntensity;
    float emissionEnabled;
    float useMatcapMask;
    float receiveShadows;
    float2 decolorizationContrast;
    float overrideAmount;
    float4 overrideColor;
};

// Must be produced in VS, then normally/perspectively interpolated as floats.
// No uniform final-J input exists. actor13 alone is per actor, COLOR.a is per vertex.
float3 ZZZBuildStandardVertexControls(float4 nativeColor, float actor13)
{
    uint blue = (uint)(nativeColor.b * 255.0 + 0.5);
    bool flag = (blue & 32u) != 0u;
    float control = mad(-actor13, nativeColor.a, 1.0);
    return float3(control, flag ? 0.0 : nativeColor.a, flag ? 1.0 : 0.0);
}

struct ZZZStandardFragmentBindings
{
    float3 diagnosticTintedAlbedo;
    float3 postOverlayMatcapAlbedo;
    float3 recoveredNormalWS;
    float3 interpolatedGeometricNormal;
    float3 positionWS;
    float3 cameraPositionWS;
    ZZZStandardPackedData packed;
    float diffuseBias;
    float3 interpolatedControls;
    float3 interpolatedAdditionalLight;
    uint baseColorMissingInputs; // Copy the actual base-color evaluator's missing mask.
};

ZZZStandardMaterialInputs ZZZPackStandardMaterialInputs(ZZZStandardFragmentBindings fragment,
    ZZZStandardRegionBindings region, ZZZStandardSharedBindings materialShared)
{
    ZZZStandardMaterialInputs result = (ZZZStandardMaterialInputs)0;
    result.diagnosticTintedAlbedo = fragment.diagnosticTintedAlbedo;
    result.postOverlayMatcapAlbedo = fragment.postOverlayMatcapAlbedo;
    result.normalWS = fragment.recoveredNormalWS;
    result.interpolatedGeometricNormal = fragment.interpolatedGeometricNormal;
    result.positionWS = fragment.positionWS;
    precise float3 view = fragment.cameraPositionWS - fragment.positionWS;
    float distanceSquared = dot(view, view);
    result.cameraDistance = sqrt(distanceSquared);
    // Match the source's unguarded camera-normalization domain. A zero camera
    // distance is not silently repaired by a reconstruction-specific epsilon.
    result.viewDirection = view * rsqrt(distanceSquared);
    result.metallic = fragment.packed.metallic;
    result.specularMask = fragment.packed.specularMask;
    result.smoothness = fragment.packed.smoothness;
    result.auxiliarySample = float3(fragment.packed.transparency, fragment.packed.smoothness, fragment.packed.emissionMask);
    result.vertexControl = fragment.interpolatedControls.x;
    result.vertexAlphaWeight = fragment.interpolatedControls.y;
    result.vertexBlueFlag = fragment.interpolatedControls.z;
    result.region = fragment.packed.region;
    result.skinMaterialID = materialShared.skinMaterialID;
    result.colorAlpha = materialShared.colorAlpha;
    result.diffuseBias = fragment.diffuseBias;
    result.albedoSmoothness = region.albedoSmoothness;
    result.shallowColor = region.shallow;
    result.shadowColor = region.shadow;
    result.shadowColorFadeByZ = materialShared.shadowColorFadeByZ;
    result.glossiness = materialShared.glossiness;
    result.highlightShape = region.highlightShape;
    result.shapeSoftness = region.shapeSoftness;
    result.specularRange = region.specularRange;
    result.toonSpecular = region.toonSpecular;
    result.modelSize = region.modelSize;
    result.specularIntensity = materialShared.specularIntensity;
    result.specularColor = region.specular;
    result.emissionEnabled = materialShared.emissionEnabled;
    result.useMatcapMask = materialShared.useMatcapMask;
    result.emissionColor = region.emission;
    result.receiveShadows = materialShared.receiveShadows;
    result.decolorizationContrast = materialShared.decolorizationContrast;
    result.overrideAmount = materialShared.overrideAmount;
    result.overrideColor = materialShared.overrideColor;
    return result;
}

struct ZZZStandardSourceBindings
{
    float valueMode;
    uint providedMask;
    uint qualifiedMask;
    float4 actorPositionRadius;
    float4 actorColor7;
    float4 actor8_13_entityY_packedW;
    float4 avatarMainColor;
    float4 ambientGradientShape;
    float4 ambientGradientColor;
    float4 characterAmbientBlackCanvas;
    float2 lightTonemapRange;
    float4 shadowState;
    float3 actorAmbientSkin;
    float3 actorAmbientOther;
    ZZZStandardPalette skinPalette;
    ZZZStandardPalette otherPalette;
};

ZZZStandardCompositionSources ZZZPackStandardCompositionSources(ZZZStandardSourceBindings bindings,
    float3 interpolatedAdditionalLight)
{
    ZZZStandardCompositionSources result = (ZZZStandardCompositionSources)0;
    result.availableMask = bindings.providedMask & ZZZ_STANDARD_COMPOSITION_REQUIRED;
    result.actorPosition = bindings.actorPositionRadius.xyz;
    result.actorRadius = bindings.actorPositionRadius.w;
    result.actorColor = bindings.actorColor7.xyz;
    result.actor7 = bindings.actorColor7.w;
    result.actor8 = bindings.actor8_13_entityY_packedW.x;
    result.actorAmbientSkin = bindings.actorAmbientSkin;
    result.actorAmbientOther = bindings.actorAmbientOther;
    result.avatarMainColor = bindings.avatarMainColor;
    result.entityInfoY = bindings.actor8_13_entityY_packedW.z;
    result.packedParams0W = bindings.actor8_13_entityY_packedW.w;
    result.ambientGradientShape = bindings.ambientGradientShape;
    result.ambientGradientColor = bindings.ambientGradientColor;
    result.skinPalette = bindings.skinPalette;
    result.otherPalette = bindings.otherPalette;
    result.characterAmbient = bindings.characterAmbientBlackCanvas.xyz;
    result.lightTonemapRange = bindings.lightTonemapRange;
    result.blackCanvas = bindings.characterAmbientBlackCanvas.w;
    result.sampledMainShadow = bindings.shadowState.z;
    result.perObjectShadowDelta = bindings.shadowState.w;
    result.mainShadowsOn = bindings.shadowState.x;
    result.perObjectEnabled = bindings.shadowState.y;
    result.vertexAdditionalLight = interpolatedAdditionalLight;
    return result;
}

struct ZZZStandardBoundResult
{
    ZZZStandardMaterialResult material;
    uint missingSupplied;
    uint unqualifiedNative;
    uint evaluatedSupplied;
};

ZZZStandardBoundResult ZZZEvaluateStandardBoundValues(ZZZStandardFragmentBindings fragment,
    ZZZStandardRegionBindings region, ZZZStandardSharedBindings materialShared, ZZZStandardSourceBindings bindings)
{
    ZZZStandardBoundResult result;
    result.material.color = fragment.diagnosticTintedAlbedo;
    result.material.missingInputs = 0u;
    result.material.adjustedAlbedo = 0.0;
    result.material.composedLight = 0.0;
    result.material.specularOverflow = 0.0;
    result.material.toneRatio = 0.0;
    result.evaluatedSupplied = 0u;
    ZZZStandardCompositionSources sources = ZZZPackStandardCompositionSources(bindings, fragment.interpolatedAdditionalLight);
    // Only the explicitly documented enum value 1 enables this value consumer.
    bool enabled = bindings.valueMode > 0.5 && bindings.valueMode < 1.5;
    if (!enabled) sources.availableMask = 0u;
    // A caller-provided broad mask cannot conceal a missing overlay reported by
    // the actual base-color evaluator. MatCap post-color provenance is separate.
    if (fragment.baseColorMissingInputs != 0u)
        sources.availableMask &= ~ZZZ_STANDARD_BASE_COLOR_AVAILABLE;
    uint qualifiedProvided = bindings.qualifiedMask & sources.availableMask;
    result.unqualifiedNative = ZZZ_STANDARD_COMPOSITION_REQUIRED & ~qualifiedProvided;
    result.missingSupplied = ZZZ_STANDARD_COMPOSITION_REQUIRED & ~sources.availableMask;
    if (result.missingSupplied != 0u)
    {
        result.material.color = fragment.diagnosticTintedAlbedo;
        result.material.missingInputs = result.missingSupplied;
        return result;
    }
    result.material = ZZZEvaluateStandardMaterial(ZZZPackStandardMaterialInputs(fragment, region, materialShared), sources);
    result.evaluatedSupplied = result.material.missingInputs == 0u ? 1u : 0u;
    return result;
}

// Enable only after the calling shader has declared its single shared material
// cbuffer. This optional layer reads values; it still declares no uniforms.
#if defined(ZZZ_STANDARD_BINDINGS_MATERIAL_UNIFORMS)
ZZZStandardRegionBindings ZZZReadStandardRegionBindings(uint region)
{
    ZZZStandardRegionBindings result;
    result.albedoSmoothness = ZZZSelectStandardRegionScalar(region, float4(_AlbedoSmoothness, _AlbedoSmoothness2, _AlbedoSmoothness3, _AlbedoSmoothness4), _AlbedoSmoothness5);
    result.highlightShape = ZZZSelectStandardRegionScalar(region, float4(_HighlightShape, _HighlightShape2, _HighlightShape3, _HighlightShape4), _HighlightShape5);
    result.shapeSoftness = ZZZSelectStandardRegionScalar(region, float4(_ShapeSoftness, _ShapeSoftness2, _ShapeSoftness3, _ShapeSoftness4), _ShapeSoftness5);
    result.specularRange = ZZZSelectStandardRegionScalar(region, float4(_SpecularRange, _SpecularRange2, _SpecularRange3, _SpecularRange4), _SpecularRange5);
    result.toonSpecular = ZZZSelectStandardRegionScalar(region, float4(_ToonSpecular, _ToonSpecular2, _ToonSpecular3, _ToonSpecular4), _ToonSpecular5);
    result.modelSize = ZZZSelectStandardRegionScalar(region, float4(_ModelSize, _ModelSize2, _ModelSize3, _ModelSize4), _ModelSize5);
    result.shallow = ZZZSelectStandardRegionColor(region, _ShallowColor.rgb, _ShallowColor2.rgb, _ShallowColor3.rgb, _ShallowColor4.rgb, _ShallowColor5.rgb);
    result.shadow = ZZZSelectStandardRegionColor(region, _ShadowColor.rgb, _ShadowColor2.rgb, _ShadowColor3.rgb, _ShadowColor4.rgb, _ShadowColor5.rgb);
    result.specular = ZZZSelectStandardRegionColor(region, _SpecularColor.rgb, _SpecularColor2.rgb, _SpecularColor3.rgb, _SpecularColor4.rgb, _SpecularColor5.rgb);
    result.emission = ZZZSelectStandardRegionColor(region, _EmissionColor.rgb, _EmissionColor2.rgb, _EmissionColor3.rgb, _EmissionColor4.rgb, _EmissionColor5.rgb);
    return result;
}

ZZZStandardSharedBindings ZZZReadStandardSharedBindings()
{
    ZZZStandardSharedBindings result;
    result.skinMaterialID = (int)_SkinMatId;
    result.colorAlpha = _Color.a;
    result.shadowColorFadeByZ = _ShadowColorFadeByZ;
    result.glossiness = _Glossiness;
    result.specularIntensity = _SpecIntensity;
    result.emissionEnabled = _Emission;
    result.useMatcapMask = _UseMatCapMask;
    result.receiveShadows = _ReceiveShadows;
    result.decolorizationContrast = _DecolorizationContrast.xy;
    result.overrideAmount = _Override;
    result.overrideColor = _OverrideColor;
    return result;
}

ZZZStandardSourceBindings ZZZReadStandardSourceBindings()
{
    ZZZStandardSourceBindings result;
    result.valueMode = _ZZZStandardValueMode;
    result.providedMask = (uint)_ZZZStandardProvidedMask & ZZZ_STANDARD_COMPOSITION_REQUIRED;
    result.qualifiedMask = (uint)_ZZZStandardQualifiedMask & ZZZ_STANDARD_COMPOSITION_REQUIRED;
    result.actorPositionRadius = _ZZZStandardActorPositionRadius;
    result.actorColor7 = _ZZZStandardActorColor7;
    result.actor8_13_entityY_packedW = _ZZZStandardActor8_13_EntityY_PackedW;
    result.avatarMainColor = _ZZZStandardAvatarMainColor;
    result.ambientGradientShape = _ZZZStandardAmbientGradientShape;
    result.ambientGradientColor = _ZZZStandardAmbientGradientColor;
    result.characterAmbientBlackCanvas = _ZZZStandardCharacterAmbientBlackCanvas;
    result.lightTonemapRange = _ZZZStandardLightTonemap.xy;
    result.shadowState = _ZZZStandardShadowState;
    result.actorAmbientSkin = _ZZZStandardActorAmbientSkin.xyz;
    result.actorAmbientOther = _ZZZStandardActorAmbientOther.xyz;
    result.skinPalette.shallow = _ZZZStandardSkinShallowTint.rgb;
    result.skinPalette.shallowFade = _ZZZStandardSkinShallowFadeTint.rgb;
    result.skinPalette.shadow = _ZZZStandardSkinShadowTint.rgb;
    result.skinPalette.front = _ZZZStandardSkinFrontTint.rgb;
    result.skinPalette.sss = _ZZZStandardSkinSssTint.rgb;
    result.skinPalette.shadowFade = _ZZZStandardSkinShadowFadeTint.rgb;
    result.otherPalette.shallow = _ZZZStandardPostShallowTint.rgb;
    result.otherPalette.shallowFade = _ZZZStandardPostShallowFadeTint.rgb;
    result.otherPalette.shadow = _ZZZStandardPostShadowTint.rgb;
    result.otherPalette.front = _ZZZStandardPostFrontTint.rgb;
    result.otherPalette.sss = _ZZZStandardPostSssTint.rgb;
    result.otherPalette.shadowFade = _ZZZStandardPostShadowFadeTint.rgb;
    return result;
}

float3 ZZZReadStandardVertexControls(float4 nativeColor)
{
    return ZZZBuildStandardVertexControls(nativeColor, _ZZZStandardActor8_13_EntityY_PackedW.y);
}

ZZZStandardBoundResult ZZZBindAndEvaluateStandard(ZZZStandardFragmentBindings fragment)
{
    return ZZZEvaluateStandardBoundValues(fragment, ZZZReadStandardRegionBindings(fragment.packed.region),
        ZZZReadStandardSharedBindings(), ZZZReadStandardSourceBindings());
}
#endif

#endif
