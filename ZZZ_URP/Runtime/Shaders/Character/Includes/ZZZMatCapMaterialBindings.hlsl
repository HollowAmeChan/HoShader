#ifndef HOSHADER_ZZZ_MATCAP_MATERIAL_BINDINGS_INCLUDED
#define HOSHADER_ZZZ_MATCAP_MATERIAL_BINDINGS_INCLUDED

#include "ZZZMatCapStage.hlsl"

// The default preserves the existing complete supplied post-color route. Only
// mode1 evaluates this stage; an unsupported nonzero mode is unavailable.
#define ZZZ_MATCAP_EXISTING_POST_COLOR_MODE 0u
#define ZZZ_MATCAP_SUPPLIED_STAGE_MODE 1u

// Numerical bindings only. The root shader owns all twenty table uniforms, the
// post-overlay input texture, the real Texture2DArray and its independent sampler.
struct ZZZMatCapMaterialTables
{
    float4 refractST0, refractST1, refractST2, refractST3, refractST4;
    float4 tint0, tint1, tint2, tint3, tint4;
    float4 layerColorAlphaU0, layerColorAlphaU1, layerColorAlphaU2, layerColorAlphaU3, layerColorAlphaU4;
    float4 vBlendRefractDepth0, vBlendRefractDepth1, vBlendRefractDepth2, vBlendRefractDepth3, vBlendRefractDepth4;
};

ZZZMatCapStageTables ZZZPackMatCapStageTables(ZZZMatCapMaterialTables source)
{
    ZZZMatCapStageTables result;
    result.refractST.region0 = source.refractST0;
    result.refractST.region1 = source.refractST1;
    result.refractST.region2 = source.refractST2;
    result.refractST.region3 = source.refractST3;
    result.refractST.region4 = source.refractST4;
    result.colorTint.region0 = source.tint0;
    result.colorTint.region1 = source.tint1;
    result.colorTint.region2 = source.tint2;
    result.colorTint.region3 = source.tint3;
    result.colorTint.region4 = source.tint4;
    result.layerColorAlphaU.region0 = source.layerColorAlphaU0;
    result.layerColorAlphaU.region1 = source.layerColorAlphaU1;
    result.layerColorAlphaU.region2 = source.layerColorAlphaU2;
    result.layerColorAlphaU.region3 = source.layerColorAlphaU3;
    result.layerColorAlphaU.region4 = source.layerColorAlphaU4;
    result.vBlendRefractDepth.region0 = source.vBlendRefractDepth0;
    result.vBlendRefractDepth.region1 = source.vBlendRefractDepth1;
    result.vBlendRefractDepth.region2 = source.vBlendRefractDepth2;
    result.vBlendRefractDepth.region3 = source.vBlendRefractDepth3;
    result.vBlendRefractDepth.region4 = source.vBlendRefractDepth4;
    return result;
}

struct ZZZMatCapFragmentBindings
{
    float3 diagnosticTintedAlbedo;
    float3 postOverlayAlbedo; // Explicit complete tinted RGB before MatCap.
    uint postOverlayMissingInputs; // Actual caller stage, not just a broad mask.
    uint materialRegion; // The existing reverse M.R decoder result; do not flip.
    float3 auxiliarySample;
    float3 normalWS;
    float2 rawUV0; // Refraction always uses original UV0, even with diffuse UV3.
    float3 cameraPositionWS, positionWS;
};

struct ZZZMatCapSourceBindings
{
    uint providedMask, qualifiedMask;
    float valueMode;
    float variantEnabled, globalEnable, hair;
    float emissionEnabled, useMatCapMask;
    float ignoreTimeScale, timeA, timeB;
    float2 normalXToViewXY, normalYToViewXY, normalZToViewXY;
    float hairHeadProvided, hairHeadQualified;
    float3 hairHead0, hairHead1;
};

ZZZMatCapStageInputs ZZZPackMatCapStageInputs(ZZZMatCapFragmentBindings fragment,
    ZZZMatCapSourceBindings source)
{
    ZZZMatCapStageInputs result;
    result.providedMask = source.providedMask & ZZZ_MATCAP_STAGE_ALL_GROUPS;
    result.qualifiedMask = source.qualifiedMask & ZZZ_MATCAP_STAGE_ALL_GROUPS;
    if (!(source.valueMode > 0.5 && source.valueMode < 1.5)) result.providedMask = 0u;
    if (fragment.postOverlayMissingInputs != 0u)
        result.providedMask &= ~ZZZ_MATCAP_STAGE_POST_OVERLAY_AVAILABLE;
    if (!(source.hairHeadProvided > 0.5))
        result.providedMask &= ~ZZZ_MATCAP_STAGE_HAIR_HEAD_AVAILABLE;
    if (!(source.hairHeadQualified > 0.5))
        result.qualifiedMask &= ~ZZZ_MATCAP_STAGE_HAIR_HEAD_AVAILABLE;
    result.diagnosticTintedAlbedo = fragment.diagnosticTintedAlbedo;
    result.postOverlayAlbedo = fragment.postOverlayAlbedo;
    result.materialRegion = fragment.materialRegion;
    result.variantEnabled = source.variantEnabled;
    result.globalEnable = source.globalEnable;
    result.hair = source.hair;
    result.auxiliarySample = fragment.auxiliarySample;
    result.emissionEnabled = source.emissionEnabled;
    result.useMatCapMask = source.useMatCapMask;
    result.normalWS = fragment.normalWS;
    result.normalXToViewXY = source.normalXToViewXY;
    result.normalYToViewXY = source.normalYToViewXY;
    result.normalZToViewXY = source.normalZToViewXY;
    result.rawUV0 = fragment.rawUV0;
    result.ignoreTimeScale = source.ignoreTimeScale;
    result.timeA = source.timeA;
    result.timeB = source.timeB;
    result.hairViewDelta = fragment.cameraPositionWS - fragment.positionWS;
    result.hairHead0 = source.hairHead0;
    result.hairHead1 = source.hairHead1;
    return result;
}

struct ZZZMatCapArrayBindings
{
    uint resourceAvailable; // Explicit binding/lifetime, not inferred from default texture.
    uint samplerAvailable; // Independent explicit sampler/filter/wrap/mip contract.
    uint width, height, depth, mipCount; // Actual typed Texture2DArray.GetDimensions.
};

struct ZZZMatCapBoundPreparation
{
    ZZZMatCapStagePrepared stage;
    uint arraySampleAvailable;
    uint shouldSample;
};

bool ZZZMatCapArraySampleAvailable(ZZZMatCapStagePrepared stage, ZZZMatCapArrayBindings array)
{
    // Resource extent/sample provenance is a local availability guard. The pure
    // stage separately reports negative/fractional active layer domains. Here an
    // invalid actual extent/depth means no matching sample was provided, bit8.
    return array.resourceAvailable != 0u && array.samplerAvailable != 0u
        && array.width > 0u && array.height > 0u && array.depth > 0u && array.mipCount > 0u
        && stage.layer >= 0.0 && stage.layer < (float)array.depth;
}

ZZZMatCapBoundPreparation ZZZPrepareBoundMatCapStage(ZZZMatCapStageInputs input,
    ZZZMatCapStageTables tables, ZZZMatCapArrayBindings array)
{
    ZZZMatCapBoundPreparation result;
    ZZZPrepareMatCapStageInto(input, tables, result.stage);
    result.arraySampleAvailable = ZZZMatCapArraySampleAvailable(result.stage, array) ? 1u : 0u;
    uint effectiveProvided = result.stage.providedMask;
    if (result.arraySampleAvailable == 0u) effectiveProvided &= ~ZZZ_MATCAP_STAGE_SAMPLE_AVAILABLE;
    uint missing = result.stage.requiredMask & ~effectiveProvided;
    result.shouldSample = result.stage.ready != 0u && result.stage.sampleRequired != 0u
        && result.stage.invalidDomain == 0u && missing == 0u ? 1u : 0u;
    return result;
}

// The caller performs its real array.Sample(ownSampler,float3(stage.uv,stage.layer))
// only when shouldSample is1. Do not use diffuse mip bias, fixed LOD, sampler_MainTex
// or a substitute 2D texture. Finish rechecks actual didSample for active requests.
ZZZMatCapStageResult ZZZFinishBoundMatCapStage(ZZZMatCapBoundPreparation prepared,
    float4 sampledMatCap, uint didSample)
{
    uint actualSampleAvailable = prepared.arraySampleAvailable & (didSample != 0u ? 1u : 0u);
    // An already invalid stage must not turn a real resource into a missing
    // producer merely because no invalid sample request was executed. Finish
    // reports that domain before reading sampled RGBA; valid stages still need
    // an actual sample, while a genuinely unavailable array keeps bit8 missing.
    if (prepared.stage.invalidDomain != 0u && prepared.arraySampleAvailable != 0u)
        actualSampleAvailable = prepared.arraySampleAvailable;
    return ZZZFinishMatCapStage(prepared.stage, sampledMatCap, actualSampleAvailable);
}

struct ZZZMatCapStandardBaseBindings
{
    uint providedMask, qualifiedMask;
    uint baseColorMissingInputs;
};

// Standard bit32 is the existing complete post-overlay/MatCap base-color group.
// Completion can supply it; a synthetic upstream stage cannot qualify it. Native
// qualification still requires every actually required upstream producer bit.
ZZZMatCapStandardBaseBindings ZZZBindMatCapStageToStandardBase(ZZZMatCapStageResult stage,
    uint standardProvidedMask, uint standardQualifiedMask)
{
    ZZZMatCapStandardBaseBindings result;
    result.providedMask = standardProvidedMask & 63u;
    result.qualifiedMask = standardQualifiedMask & 63u;
    result.baseColorMissingInputs = stage.evaluatedSupplied == 0u
        || stage.missingSupplied != 0u || stage.invalidDomain != 0u ? 1u : 0u;
    if (result.baseColorMissingInputs != 0u)
        result.providedMask &= ~32u;
    if (result.baseColorMissingInputs != 0u || stage.unqualifiedNative != 0u)
        result.qualifiedMask &= ~32u;
    // Leave an unprovided caller bit unset even after a complete supplied stage.
    // The owning composition contract explicitly chooses its provided groups.
    return result;
}

// Optional convenience layer reads root-owned material uniforms. No resources,
// cbuffer, sampler, implicit source mask or native array/table producer is added.
#if defined(ZZZ_MATCAP_BINDINGS_MATERIAL_UNIFORMS)
ZZZMatCapStageTables ZZZReadMatCapStageTables()
{
    ZZZMatCapMaterialTables source;
    source.refractST0 = _ZZZMatCapRefractST0;
    source.refractST1 = _ZZZMatCapRefractST1;
    source.refractST2 = _ZZZMatCapRefractST2;
    source.refractST3 = _ZZZMatCapRefractST3;
    source.refractST4 = _ZZZMatCapRefractST4;
    source.tint0 = _ZZZMatCapTint0;
    source.tint1 = _ZZZMatCapTint1;
    source.tint2 = _ZZZMatCapTint2;
    source.tint3 = _ZZZMatCapTint3;
    source.tint4 = _ZZZMatCapTint4;
    source.layerColorAlphaU0 = _ZZZMatCapLayerColorAlphaU0;
    source.layerColorAlphaU1 = _ZZZMatCapLayerColorAlphaU1;
    source.layerColorAlphaU2 = _ZZZMatCapLayerColorAlphaU2;
    source.layerColorAlphaU3 = _ZZZMatCapLayerColorAlphaU3;
    source.layerColorAlphaU4 = _ZZZMatCapLayerColorAlphaU4;
    source.vBlendRefractDepth0 = _ZZZMatCapVBlendRefractDepth0;
    source.vBlendRefractDepth1 = _ZZZMatCapVBlendRefractDepth1;
    source.vBlendRefractDepth2 = _ZZZMatCapVBlendRefractDepth2;
    source.vBlendRefractDepth3 = _ZZZMatCapVBlendRefractDepth3;
    source.vBlendRefractDepth4 = _ZZZMatCapVBlendRefractDepth4;
    return ZZZPackMatCapStageTables(source);
}

ZZZMatCapSourceBindings ZZZReadMatCapSourceBindings(float4x4 viewMatrix)
{
    ZZZMatCapSourceBindings result;
    result.providedMask = (uint)_ZZZMatCapProvidedMask & ZZZ_MATCAP_STAGE_ALL_GROUPS;
    result.qualifiedMask = (uint)_ZZZMatCapQualifiedMask & ZZZ_MATCAP_STAGE_ALL_GROUPS;
    result.valueMode = _ZZZMatCapValueMode;
    result.variantEnabled = _ZZZMatCapVariantEnabled;
    result.globalEnable = _ZZZMatCapGlobalEnable;
    result.hair = _ZZZStandardHairInputs;
    result.emissionEnabled = _Emission;
    result.useMatCapMask = _UseMatCapMask;
    result.ignoreTimeScale = _ZZZMatCapIgnoreTimeScale;
    result.timeA = _ZZZMatCapTimeA;
    result.timeB = _ZZZMatCapTimeB;
    // Exactly the xy coefficients multiplying world N.x/y/z. Current Unity V
    // is a supplied same-space value; it does not qualify the native view source.
    result.normalXToViewXY = float2(viewMatrix[0][0], viewMatrix[1][0]);
    result.normalYToViewXY = float2(viewMatrix[0][1], viewMatrix[1][1]);
    result.normalZToViewXY = float2(viewMatrix[0][2], viewMatrix[1][2]);
    result.hairHeadProvided = _ZZZStandardHairHeadProvided;
    result.hairHeadQualified = _ZZZStandardHairHeadQualified;
    result.hairHead0 = _ZZZStandardHairHead0.xyz;
    result.hairHead1 = _ZZZStandardHairHead1.xyz;
    return result;
}

ZZZMatCapStageInputs ZZZReadMatCapStageInputs(ZZZMatCapFragmentBindings fragment,
    float4x4 viewMatrix)
{
    if (!(_ZZZMatCapPostOverlayAvailable > 0.5)) fragment.postOverlayMissingInputs = 1u;
    return ZZZPackMatCapStageInputs(fragment, ZZZReadMatCapSourceBindings(viewMatrix));
}

ZZZMatCapArrayBindings ZZZReadMatCapArrayBindings(uint width, uint height, uint depth, uint mipCount)
{
    ZZZMatCapArrayBindings result;
    result.resourceAvailable = _ZZZMatCapArrayAvailable > 0.5 ? 1u : 0u;
    result.samplerAvailable = _ZZZMatCapSamplerAvailable > 0.5 ? 1u : 0u;
    result.width = width;
    result.height = height;
    result.depth = depth;
    result.mipCount = mipCount;
    return result;
}
#endif

#endif
