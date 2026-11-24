#ifndef HOSHADER_ENDFIELD_CLOTH_VFX_INCLUDED
#define HOSHADER_ENDFIELD_CLOTH_VFX_INCLUDED

// Source arithmetic extracted from original PS
// 871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9
// (runtime 6c2a09200fc882b9, native 769 / reflection 198).
// The source oracle consumes this same DXBC SHA and exports fixtures in
// TestResults/ArdeliaFurSource/fur-vfx-fixtures.json. This include deliberately
// declares no Unity globals, texture objects, samplers, keywords or pass state.

struct EndfieldClothVfxParameters
{
    // cb6[22]: FresnelBias, FresnelAffectOpacity, FresnelPower, FresnelFlip.
    float4 fresnel;
    // cb6[23]: UseMainAsAlpha, MainUVSet, ColorIntensity, ColorAlpha.
    float4 mainMode;
    // cb6[24]: UseBlendUVSet, BlendUVSet, AlphaAffectTotalMat, reserved.
    float4 blendMode;
    // cb6[25]: FresnelUseNormalMap, SpecialDissolveScheduleOffset,
    // BlendTexRForDisturb, ScreenUVUseDepth.
    float4 dissolve;
    // cb6[26]: MainUV velocity xy, BlendUV velocity zw.
    float4 specialParam;
    // cb6[27] BlendTint, cb6[28] FresnelColor, cb6[29] VFXColor,
    // cb6[30] MainTex ST and cb6[31] BlendTex ST.
    float4 blendTint;
    float4 fresnelColor;
    float4 vfxColor;
    float4 mainST;
    float4 blendST;
};

// Original branches at PS 523-526 and 571-575 accept mesh UV selectors only
// while selector < 1.5. Values >= 1.5 enter view/screen/projection paths that
// are outside the audited CPU fixtures; do not guess or silently map them.
bool EndfieldClothVfxSupportsMeshUv(float uvSet)
{
    return uvSet < 1.5;
}

// Matches mad(selector, uv1 - uv0, uv0) in the original UV0/UV1 branch.
bool EndfieldClothVfxTrySelectMeshUv(float2 uv0, float2 uv1, float uvSet,
    out float2 selectedUv)
{
    selectedUv = 0.0;
    if (!EndfieldClothVfxSupportsMeshUv(uvSet)) return false;
    precise float2 uvDelta = uv1 - uv0;
    selectedUv = mad(uvSet, uvDelta, uv0);
    return true;
}

// MainUVSet is cb6[23].y. For the audited mesh-UV branch, v1.xy is UV0 and
// v1.zw is UV1. The returned coordinate is pre-scroll and pre-ST, as at PS 526.
bool EndfieldClothVfxTryMainBaseUv(float2 uv0, float2 uv1,
    EndfieldClothVfxParameters p, out float2 baseUv)
{
    return EndfieldClothVfxTrySelectMeshUv(uv0, uv1, p.mainMode.y, baseUv);
}

// Sample order in the source is t23 Blend at PS 623, then t22 Main at PS 627;
// both are SampleLevel(0) through source s1 linear-repeat. Main UV is selected
// first, then Blend.R disturbance, velocity * _VFXParams0.w, and texture ST.
// _VFXParams0.w is passed explicitly to keep this core independent of Unity.
bool EndfieldClothVfxTryMainSampleUv(float2 selectedMainBaseUv, float blendR,
    float vfxTime, EndfieldClothVfxParameters p, out float2 sampleUv)
{
    sampleUv = 0.0;
    // PS 624: Blend.R disturbance is applied before main scroll and Main ST.
    precise float2 disturbed = mad(p.dissolve.z, blendR.xx, selectedMainBaseUv);
    precise float2 scrolled = mad(vfxTime, p.specialParam.xy, disturbed);
    sampleUv = mad(scrolled, p.mainST.xy, p.mainST.zw);
    return true;
}

// UseBlendUVSet is the strict comparison cb6[24].x > 0.5 (PS 571, 620).
// When false, Blend reuses the selected Main base UV. Blend velocity is applied
// before Blend ST (PS 621-623). A requested non-mesh blend set is unsupported.
bool EndfieldClothVfxTryBlendSampleUv(float2 uv0, float2 uv1,
    float2 selectedMainBaseUv, float vfxTime, EndfieldClothVfxParameters p,
    out float2 sampleUv)
{
    sampleUv = 0.0;
    precise float2 selectedBlendBaseUv = selectedMainBaseUv;
    if (p.blendMode.x > 0.5)
    {
        if (!EndfieldClothVfxTrySelectMeshUv(uv0, uv1, p.blendMode.y,
            selectedBlendBaseUv)) return false;
    }
    precise float2 scrolled = mad(vfxTime, p.specialParam.zw, selectedBlendBaseUv);
    sampleUv = mad(scrolled, p.blendST.xy, p.blendST.zw);
    return true;
}

// PS 633: mad(SpecialDissolveScheduleOffset, 2.02, -1.01).
float EndfieldClothVfxDissolveThreshold(EndfieldClothVfxParameters p)
{
    return mad(p.dissolve.y, asfloat(0x400147ae), asfloat(0xbf8147ae));
}

// PS 627-632. Input texels are already decoded by the caller. The Main-as-alpha
// selector is the original unrestricted lerp factor; it is not keyword-gated.
float4 EndfieldClothVfxMainTint(float4 sampledMain,
    EndfieldClothVfxParameters p, out float selectedMainAlpha)
{
    precise float4 mainAsAlpha = float4(1.0, 1.0, 1.0, sampledMain.r);
    precise float4 selectedMain = mad(p.mainMode.x,
        mainAsAlpha - sampledMain, sampledMain);
    precise float4 tintScale = p.mainMode.zzzw * p.vfxColor;
    selectedMainAlpha = selectedMain.a;
    return tintScale * selectedMain;
}

// PS 634-636. Coverage is intentionally returned before the later saturation
// at PS 1435; material alpha and VFX color-alpha inputs may exceed one.
float EndfieldClothVfxRawCoverage(float blendR, float threshold,
    float mainTintAlpha)
{
    precise float dissolveCoverage = saturate(blendR - threshold);
    return dissolveCoverage * mainTintAlpha;
}

float EndfieldClothVfxDissolveEdge(float blendR, float threshold)
{
    return saturate(threshold - blendR);
}

// PS 743-752. rawNormal and mappedNormal must be supplied in the same stage
// space as source v3 and r12.xyz. They are not normalized here; source dot uses
// them as provided. View is the source r2.yzw direction.
float EndfieldClothVfxFresnel(float3 rawNormal, float3 mappedNormal,
    float3 view, EndfieldClothVfxParameters p)
{
    precise float3 selectedNormal = p.dissolve.x < 0.5 ? rawNormal : mappedNormal;
    precise float facing = saturate(dot(view, selectedNormal) + p.fresnel.x);
    precise float fresnelPower = exp2(log2(facing) * p.fresnel.z);
    precise float inverseFresnel = 1.0 - fresnelPower;
    precise float fresnelDelta = fresnelPower - inverseFresnel;
    return mad(p.fresnel.w, fresnelDelta, inverseFresnel);
}

// PS 697-698. This optional factor is separate from additive VFX color and only
// controls whole-material opacity. The source enable comparison is > 0.5.
float EndfieldClothVfxTotalMaterialAlphaFactor(float rawCoverage,
    EndfieldClothVfxParameters p)
{
    return p.blendMode.z > 0.5 ? rawCoverage : 1.0;
}

float EndfieldClothVfxApplyTotalMaterialAlpha(float totalMaterialAlpha,
    float rawCoverage, EndfieldClothVfxParameters p)
{
    return totalMaterialAlpha *
        EndfieldClothVfxTotalMaterialAlphaFactor(rawCoverage, p);
}

// PS 1425-1440: source-order HDR tint and final additive composition.
// sourcePremultiply is original r18.w; priorRgb is original r18.xyz. The caller
// supplies raw coverage from EndfieldClothVfxRawCoverage and the selected source
// Fresnel value. The independent optional whole-material alpha factor above is
// not folded into this color path.
float3 EndfieldClothVfxAddToPrior(float4 mainTint, float4 blendSample,
    float selectedMainAlpha, float edge, float rawCoverage, float fresnel,
    float sourcePremultiply, float3 priorRgb,
    EndfieldClothVfxParameters p, out float3 additiveTint,
    out float additiveOpacity)
{
    // 1425-1428: BlendTint weight and base tint, retaining operation ordering.
    precise float4 tintScale = p.mainMode.zzzw * p.vfxColor;
    precise float blendWeightBase = mad(tintScale.w,
        selectedMainAlpha, blendSample.a);
    precise float blendWeight = saturate(blendWeightBase * p.blendTint.a);
    precise float3 weightedBlend = blendSample.rgb * blendWeight;
    precise float3 tint = mad(weightedBlend, p.blendTint.rgb, mainTint.rgb);

    // 1429-1434: edge-color and Fresnel-color lerps are HDR and unclamped.
    precise float3 edgeTarget = edge * p.fresnelColor.rgb;
    precise float3 edgeDelta = mad(edgeTarget, p.mainMode.z, -tint);
    tint = mad(edge, edgeDelta, tint);
    precise float fresnelColorWeight = fresnel * p.fresnelColor.a;
    tint = mad(fresnelColorWeight, p.fresnelColor.rgb - tint, tint);

    // 1435-1440: coverage is saturated here; opacity Fresnel is an unrestricted
    // lerp factor, then source premultiply/add is applied in a separate MAD.
    precise float colorCoverage = saturate(rawCoverage);
    precise float inverseFresnelOpacity = 1.0 - p.fresnel.y;
    precise float fresnelOpacity = mad(fresnel, p.fresnel.y,
        inverseFresnelOpacity);
    additiveOpacity = fresnelOpacity * colorCoverage;
    additiveTint = tint * additiveOpacity;
    return mad(additiveTint, sourcePremultiply.xxx, priorRgb);
}

#endif
