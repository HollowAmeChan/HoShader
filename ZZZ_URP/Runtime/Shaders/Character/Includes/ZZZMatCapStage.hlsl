#ifndef HOSHADER_ZZZ_MATCAP_STAGE_INCLUDED
#define HOSHADER_ZZZ_MATCAP_STAGE_INCLUDED

#include "ZZZMatCap.hlsl"

// Reconstruction input groups, not source buffer flags. A successful supplied
// stage does not qualify the native array allocator or material-table packer.
// Always required. This group includes complete post-overlay color AND explicit
// variant/global gate state, Hair selection, native A.rgb and material mask flags.
// Default globalEnable0 is not evidence of an explicitly supplied off state.
#define ZZZ_MATCAP_STAGE_POST_OVERLAY_AVAILABLE 1u
#define ZZZ_MATCAP_STAGE_TABLES_AVAILABLE 2u
#define ZZZ_MATCAP_STAGE_VIEW_TIME_AVAILABLE 4u
#define ZZZ_MATCAP_STAGE_SAMPLE_AVAILABLE 8u
#define ZZZ_MATCAP_STAGE_HAIR_HEAD_AVAILABLE 16u
#define ZZZ_MATCAP_STAGE_ALL_GROUPS 31u
#define ZZZ_MATCAP_STAGE_INVALID_DOMAIN 32u

// Rows use the verified decoded M.R material region 0..4 directly. That decoder
// already reverses M.R bands. These are not author _MatCapTex slot numbers, and
// declaring this layout does not recover a conversion from saved slot properties.
struct ZZZMatCapStageFiveRows
{
    float4 region0, region1, region2, region3, region4;
};

struct ZZZMatCapStageTables
{
    ZZZMatCapStageFiveRows refractST;
    ZZZMatCapStageFiveRows colorTint;
    ZZZMatCapStageFiveRows layerColorAlphaU; // layer, color burst, alpha burst, U speed
    ZZZMatCapStageFiveRows vBlendRefractDepth; // V speed, blend mode, refraction flag, depth
};

struct ZZZMatCapStageInputs
{
    uint providedMask, qualifiedMask;
    float3 diagnosticTintedAlbedo;
    float3 postOverlayAlbedo; // Complete tinted post-overlay RGB, before MatCap.
    uint materialRegion; // Verified native M.R decode, not actor/material-slot identity.
    float variantEnabled; // Explicit selected _MATCAP_ON variant state, not a producer.
    float globalEnable; // Native _CharacterMatCapEnable: inclusive >= .5 gate.
    float hair;
    float3 auxiliarySample; // Native A.rgb, decoded/saturated by the mask helper.
    float emissionEnabled, useMatCapMask;
    float3 normalWS; // Already recovered normalized world normal. Do not renormalize.
    float2 normalXToViewXY, normalYToViewXY, normalZToViewXY;
    float2 rawUV0;
    float ignoreTimeScale, timeA, timeB;
    float3 hairViewDelta; // CameraPosition-P, including orthographic cameras.
    float3 hairHead0, hairHead1;
};

// Prepare exposes the exact sample request before any resource read. The later
// resource-owning caller may sample a real Texture2DArray once when ready and
// sampleRequired are1. This include declares no resource, sampler or uniforms.
struct ZZZMatCapStagePrepared
{
    float3 diagnosticTintedAlbedo;
    float3 postOverlayAlbedo;
    float3 colorTint;
    float2 uv;
    float layer, colorBurst, alphaBurst, blendMode;
    float effectiveTransparency, matcapMask, emissionMask;
    uint requiredMask, providedMask, qualifiedMask;
    uint missingSupplied, unqualifiedNative, invalidDomain;
    uint ready, sampleRequired;
};

struct ZZZMatCapStageResult
{
    float3 color;
    float2 uv;
    float layer, effectiveTransparency, matcapMask, emissionMask;
    uint requiredMask, missingSupplied, unqualifiedNative, invalidDomain;
    uint evaluatedSupplied, sampleRequired, applied;
};

// Bit classification avoids compiler warnings when a bounded source expression
// is proved finite. No epsilon, clamp or replacement value is introduced.
bool ZZZMatCapStageFinite1(float value)
{
    return (asuint(value) & 0x7f800000u) != 0x7f800000u;
}

bool ZZZMatCapStageFinite2(float2 value)
{
    return all((asuint(value) & 0x7f800000u) != 0x7f800000u);
}

bool ZZZMatCapStageFinite3(float3 value)
{
    return all((asuint(value) & 0x7f800000u) != 0x7f800000u);
}

bool ZZZMatCapStageFinite4(float4 value)
{
    return all((asuint(value) & 0x7f800000u) != 0x7f800000u);
}

float4 ZZZSelectMatCapStageRow(uint region, ZZZMatCapStageFiveRows rows)
{
    if (region == 0u) return rows.region0;
    if (region == 1u) return rows.region1;
    if (region == 2u) return rows.region2;
    if (region == 3u) return rows.region3;
    return rows.region4;
}

void ZZZPrepareMatCapStageInto(ZZZMatCapStageInputs input,
    ZZZMatCapStageTables tables, out ZZZMatCapStagePrepared result)
{
    result = (ZZZMatCapStagePrepared)0;
    result.diagnosticTintedAlbedo = input.diagnosticTintedAlbedo;
    result.postOverlayAlbedo = input.diagnosticTintedAlbedo;
    result.providedMask = input.providedMask & ZZZ_MATCAP_STAGE_ALL_GROUPS;
    result.qualifiedMask = input.qualifiedMask & ZZZ_MATCAP_STAGE_ALL_GROUPS;
    bool hair = input.hair > 0.5;
    bool outerEnabled = input.variantEnabled > 0.5 && input.globalEnable >= 0.5;
    result.requiredMask = ZZZ_MATCAP_STAGE_POST_OVERLAY_AVAILABLE;
    if (hair) result.requiredMask |= ZZZ_MATCAP_STAGE_HAIR_HEAD_AVAILABLE;
    if (outerEnabled) result.requiredMask |= ZZZ_MATCAP_STAGE_TABLES_AVAILABLE;
    result.missingSupplied = result.requiredMask & ~result.providedMask;
    result.unqualifiedNative = result.requiredMask & ~(result.qualifiedMask & result.providedMask);
    // Missing producer state takes precedence over its undefined numerical data.
    if (result.missingSupplied != 0u) return;
    if (!ZZZMatCapStageFinite3(input.postOverlayAlbedo)
        || !ZZZMatCapStageFinite3(input.auxiliarySample)
        || !ZZZMatCapStageFinite1(input.emissionEnabled)
        || !ZZZMatCapStageFinite1(input.useMatCapMask)
        || !ZZZMatCapStageFinite1(input.variantEnabled)
        || !ZZZMatCapStageFinite1(input.globalEnable)
        || !ZZZMatCapStageFinite1(input.hair))
    {
        result.invalidDomain = ZZZ_MATCAP_STAGE_INVALID_DOMAIN;
        return;
    }

    ZZZMatCapMasks masks = ZZZDecodeMatCapMasks(input.auxiliarySample,
        input.emissionEnabled, input.useMatCapMask);
    float effectiveTransparency = masks.transparency;
    if (hair)
    {
        float viewSquared = dot(input.hairViewDelta, input.hairViewDelta);
        if (!ZZZMatCapStageFinite3(input.hairViewDelta)
            || !ZZZMatCapStageFinite1(viewSquared)
            || !ZZZMatCapStageFinite3(input.hairHead0)
            || !ZZZMatCapStageFinite3(input.hairHead1))
        {
            result.invalidDomain = ZZZ_MATCAP_STAGE_INVALID_DOMAIN;
            return;
        }
        // Hair PS3669 uses this native tiny max; head rows themselves stay raw.
        float3 hairView = input.hairViewDelta * rsqrt(max(1.17549435e-38, viewSquared));
        effectiveTransparency = ZZZCalculateHairMatCapTransparency(masks.transparency,
            hairView, input.hairHead0, input.hairHead1);
    }

    float4 layerColorAlphaU = 0.0;
    float4 vBlendRefractDepth = 0.0;
    float4 colorTint = 0.0;
    float4 refractST = 0.0;
    if (outerEnabled)
    {
        if (input.materialRegion > 4u)
        {
            result.invalidDomain = ZZZ_MATCAP_STAGE_INVALID_DOMAIN;
            return;
        }
        layerColorAlphaU = ZZZSelectMatCapStageRow(input.materialRegion, tables.layerColorAlphaU);
        if (!ZZZMatCapStageFinite1(layerColorAlphaU.x))
        {
            result.invalidDomain = ZZZ_MATCAP_STAGE_INVALID_DOMAIN;
            return;
        }
        result.sampleRequired = ZZZMatCapSampleEnabled(input.globalEnable, layerColorAlphaU.x) ? 1u : 0u;
        if (result.sampleRequired != 0u)
        {
            result.requiredMask |= ZZZ_MATCAP_STAGE_VIEW_TIME_AVAILABLE | ZZZ_MATCAP_STAGE_SAMPLE_AVAILABLE;
            // Sample availability is checked only after the caller has had an
            // opportunity to validate the real resource and perform that sample.
            uint requiredBeforeSample = result.requiredMask & ~ZZZ_MATCAP_STAGE_SAMPLE_AVAILABLE;
            result.missingSupplied = requiredBeforeSample & ~result.providedMask;
            result.unqualifiedNative = result.requiredMask & ~(result.qualifiedMask & result.providedMask);
            if (result.missingSupplied != 0u) return;
            // The native gate is layer<50 with no lower clamp. Negative or
            // fractional active layers are outside this supplied integral-layer
            // contract; report invalid rather than repair the source request.
            if (layerColorAlphaU.x < 0.0 || floor(layerColorAlphaU.x) != layerColorAlphaU.x)
            {
                result.invalidDomain = ZZZ_MATCAP_STAGE_INVALID_DOMAIN;
                return;
            }
            refractST = ZZZSelectMatCapStageRow(input.materialRegion, tables.refractST);
            colorTint = ZZZSelectMatCapStageRow(input.materialRegion, tables.colorTint);
            vBlendRefractDepth = ZZZSelectMatCapStageRow(input.materialRegion, tables.vBlendRefractDepth);
            float time = input.ignoreTimeScale > 0.5 ? input.timeA : input.timeB;
            float normalSquared = dot(input.normalWS, input.normalWS);
            if (!ZZZMatCapStageFinite3(input.normalWS)
                || !(normalSquared > 0.0) || !ZZZMatCapStageFinite1(normalSquared)
                || !ZZZMatCapStageFinite2(input.normalXToViewXY)
                || !ZZZMatCapStageFinite2(input.normalYToViewXY)
                || !ZZZMatCapStageFinite2(input.normalZToViewXY)
                || !ZZZMatCapStageFinite1(input.ignoreTimeScale)
                || !ZZZMatCapStageFinite1(time)
                || !ZZZMatCapStageFinite3(layerColorAlphaU.yzw)
                || !ZZZMatCapStageFinite3(vBlendRefractDepth.xyz)
                || !ZZZMatCapStageFinite3(colorTint.rgb)
                || (vBlendRefractDepth.z > 0.5 && (!ZZZMatCapStageFinite1(vBlendRefractDepth.w)
                    || !ZZZMatCapStageFinite4(refractST) || !ZZZMatCapStageFinite2(input.rawUV0))))
            {
                result.invalidDomain = ZZZ_MATCAP_STAGE_INVALID_DOMAIN;
                return;
            }
        }
    }
    if (!ZZZMatCapStageFinite1(effectiveTransparency))
    {
        result.invalidDomain = ZZZ_MATCAP_STAGE_INVALID_DOMAIN;
        return;
    }
    float2 uv = 0.0;
    if (result.sampleRequired != 0u)
    {
        uv = ZZZCalculateMatCapUV(input.normalWS, input.normalXToViewXY,
            input.normalYToViewXY, input.normalZToViewXY, input.rawUV0, refractST,
            vBlendRefractDepth.z, vBlendRefractDepth.w, effectiveTransparency,
            float2(layerColorAlphaU.w, vBlendRefractDepth.x), input.ignoreTimeScale,
            input.timeA, input.timeB);
        if (!ZZZMatCapStageFinite2(uv))
        {
            result.invalidDomain = ZZZ_MATCAP_STAGE_INVALID_DOMAIN;
            return;
        }
    }
    // Commit a complete, finite pre-sample calculation only. Inactive gates leave
    // UV zero and preserve post-overlay RGB, not a neutral MatCap sample.
    result.postOverlayAlbedo = input.postOverlayAlbedo;
    result.colorTint = colorTint.rgb;
    result.uv = uv;
    result.layer = layerColorAlphaU.x;
    result.colorBurst = result.sampleRequired != 0u ? layerColorAlphaU.y : 0.0;
    result.alphaBurst = result.sampleRequired != 0u ? layerColorAlphaU.z : 0.0;
    result.blendMode = vBlendRefractDepth.y;
    result.effectiveTransparency = effectiveTransparency;
    result.matcapMask = masks.matcap;
    result.emissionMask = masks.emission;
    result.ready = 1u;
}

ZZZMatCapStagePrepared ZZZPrepareMatCapStage(ZZZMatCapStageInputs input, ZZZMatCapStageTables tables)
{
    ZZZMatCapStagePrepared result;
    ZZZPrepareMatCapStageInto(input, tables, result);
    return result;
}

// callerSampleAvailable must describe an actual sample at the prepared UV/layer.
// A resource wrapper must clear it for missing/wrong-dimension arrays, invalid
// depth, or an unprovided sampler contract. This pure value consumer cannot infer
// those facts from RGBA and never declares a synthetic array native-qualified.
void ZZZFinishMatCapStageInto(ZZZMatCapStagePrepared prepared, float4 sampledMatCap,
    uint callerSampleAvailable, out ZZZMatCapStageResult result)
{
    result = (ZZZMatCapStageResult)0;
    result.color = prepared.diagnosticTintedAlbedo;
    result.requiredMask = prepared.requiredMask;
    result.sampleRequired = prepared.sampleRequired;
    uint effectiveProvided = prepared.providedMask;
    if (callerSampleAvailable == 0u) effectiveProvided &= ~ZZZ_MATCAP_STAGE_SAMPLE_AVAILABLE;
    result.missingSupplied = result.requiredMask & ~effectiveProvided;
    result.unqualifiedNative = result.requiredMask & ~(prepared.qualifiedMask & effectiveProvided);
    if (result.missingSupplied != 0u) return;
    result.invalidDomain = prepared.invalidDomain;
    if (prepared.ready == 0u || result.invalidDomain != 0u) return;
    float3 color = prepared.postOverlayAlbedo;
    if (prepared.sampleRequired != 0u)
    {
        if (!ZZZMatCapStageFinite4(sampledMatCap))
        {
            result.invalidDomain = ZZZ_MATCAP_STAGE_INVALID_DOMAIN;
            return;
        }
        color = ZZZBlendMatCap(color, sampledMatCap, prepared.colorTint,
            prepared.colorBurst, prepared.alphaBurst, prepared.matcapMask, prepared.blendMode);
    }
    if (!ZZZMatCapStageFinite3(color))
    {
        result.invalidDomain = ZZZ_MATCAP_STAGE_INVALID_DOMAIN;
        return;
    }
    result.color = color;
    result.uv = prepared.uv;
    result.layer = prepared.layer;
    result.effectiveTransparency = prepared.effectiveTransparency;
    result.matcapMask = prepared.matcapMask;
    result.emissionMask = prepared.emissionMask;
    result.evaluatedSupplied = 1u;
    result.applied = prepared.sampleRequired;
}

ZZZMatCapStageResult ZZZFinishMatCapStage(ZZZMatCapStagePrepared prepared,
    float4 sampledMatCap, uint callerSampleAvailable)
{
    ZZZMatCapStageResult result;
    ZZZFinishMatCapStageInto(prepared, sampledMatCap, callerSampleAvailable, result);
    return result;
}

ZZZMatCapStageResult ZZZEvaluateMatCapStage(ZZZMatCapStageInputs input,
    ZZZMatCapStageTables tables, float4 sampledMatCap, uint callerSampleAvailable)
{
    ZZZMatCapStagePrepared prepared;
    ZZZPrepareMatCapStageInto(input, tables, prepared);
    ZZZMatCapStageResult result;
    ZZZFinishMatCapStageInto(prepared, sampledMatCap, callerSampleAvailable, result);
    return result;
}

#endif
