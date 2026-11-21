#ifndef HOSHADER_ZZZ_BASE_COLOR_MATERIAL_BINDINGS_INCLUDED
#define HOSHADER_ZZZ_BASE_COLOR_MATERIAL_BINDINGS_INCLUDED

#include "ZZZBaseColor.hlsl"

// Reconstruction source routes, not native shader flags or external producers.
// Exact zero preserves every existing complete-input/explicit-stage route.
#define ZZZ_BASE_ASSET_MISSING_OVERLAY 1u
#define ZZZ_BASE_ASSET_MISSING_ASSET 2u
#define ZZZ_BASE_ASSET_UNSUPPORTED_ROUTE 4u
#define ZZZ_BASE_ASSET_MATCAP_REQUIRED 8u

bool ZZZAssetLocalBaseMode(float mode) { return mode > 0.5 && mode < 1.5; }
bool ZZZAssetLocalMatCapMode(float mode) { return mode > 1.5 && mode < 2.5; }

struct ZZZAssetBaseColorResult
{
    float3 color; // Tinted post-overlay, before MatCap / Eye LUT / Face nose.
    float originalDiffuseAlpha;
    uint missingInputs;
};

ZZZAssetBaseColorResult ZZZEvaluateAssetBaseColor(float4 rawDiffuse, float3 uploadedTint,
    float useOverlay, ZZZCharacterOverlayInput overlay, uint assetAvailable,
    float sourceMode, bool standardFamily, uint matcapProvidedMask,
    float matcapVariantEnabled, float matcapGlobalEnable)
{
    ZZZAssetBaseColorResult result;
    result.color = rawDiffuse.rgb * uploadedTint;
    result.originalDiffuseAlpha = rawDiffuse.a;
    result.missingInputs = assetAvailable != 0u ? 0u : ZZZ_BASE_ASSET_MISSING_ASSET;
    bool localBase = ZZZAssetLocalBaseMode(sourceMode);
    bool localStage = ZZZAssetLocalMatCapMode(sourceMode);
    if (!localBase && !(standardFamily && localStage))
        result.missingInputs |= ZZZ_BASE_ASSET_UNSUPPORTED_ROUTE;
    if (useOverlay > 0.5 && overlay.available == 0u)
        result.missingInputs |= ZZZ_BASE_ASSET_MISSING_OVERLAY;
    if (standardFamily && localBase)
    {
        // Group1 explicitly includes native variant/global state. Reconstruction
        // defaults or an active row's author ID100 do not establish an off gate.
        bool finiteGate = (asuint(matcapVariantEnabled) & 0x7f800000u) != 0x7f800000u
            && (asuint(matcapGlobalEnable) & 0x7f800000u) != 0x7f800000u;
        bool declaredGate = (matcapProvidedMask & 1u) != 0u;
        bool gateOff = matcapVariantEnabled <= 0.5 || matcapGlobalEnable < 0.5;
        if (!declaredGate || !finiteGate || !gateOff)
            result.missingInputs |= ZZZ_BASE_ASSET_MATCAP_REQUIRED;
    }
    // A missing asset/overlay/route keeps the diagnostic tinted MainTex input;
    // missing metadata is never repaired with a white or gray default texture.
    if (result.missingInputs != 0u) return result;
    ZZZCharacterBaseColorResult local = ZZZEvaluateCharacterBaseColor(rawDiffuse.rgb,
        uploadedTint, useOverlay, overlay);
    result.color = local.color;
    result.missingInputs = local.missingInputs;
    return result;
}

#endif
