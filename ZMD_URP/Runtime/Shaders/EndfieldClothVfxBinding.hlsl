#ifndef HOSHADER_ENDFIELD_CLOTH_VFX_BINDING_INCLUDED
#define HOSHADER_ENDFIELD_CLOTH_VFX_BINDING_INCLUDED
#include "EndfieldClothVfx.hlsl"

// Source ShaderVariablesGlobal _VFXParams0.w is independent of the light
// profile. Renderer MPB wins, followed by the explicit camera API. Unity time
// is an adapter for preview playback when no original time was supplied.
float4 _EndfieldActorVfxTime, _EndfieldNativeVfxTime;
float EndfieldClothVfxTime(float unityTime)
{
    if (_EndfieldActorVfxTime.x > .5) return _EndfieldActorVfxTime.y;
    if (_EndfieldNativeVfxTime.x > .5) return _EndfieldNativeVfxTime.y;
    return unityTime;
}

EndfieldClothVfxParameters EndfieldBoundClothVfxParameters()
{
    EndfieldClothVfxParameters p;
    p.fresnel=float4(_VFXFresnelBias,_VFXFresnelAffectOpacity,_VFXFresnelPower,_VFXFresnelFlip);
    p.mainMode=float4(_UseVFXMainTexAsAlpha,_VFXMainUVSet,_VFXColorIntensity,_VFXColorAlpha);
    p.blendMode=float4(_UseBlendUVSet,_VFXBlendUVSet,_VFXAlphaAffectTotalMat,0);
    p.dissolve=float4(_VFXFresnelUseNormalMap,_SpecialDissolveScheduleOffset,_VFXSpecialBlendTexRForDisturb,0);
    p.specialParam=_VFXSpecialParam;
    p.blendTint=_VFXBlendTint;p.fresnelColor=_VFXFresnelColor;p.vfxColor=_VFXColor;
    p.mainST=_VFXSpecialMainTex_ST;p.blendST=_VFXSpecialBlendTex_ST;
    return p;
}

struct EndfieldClothVfxSamples
{
    float4 blend, mainTint;
    float selectedMainAlpha, rawCoverage, edge;
    bool valid;
};
EndfieldClothVfxSamples EndfieldSampleClothVfx(float2 baseUV,float2 uv1,
    EndfieldClothVfxParameters p,float sourceTime)
{
    EndfieldClothVfxSamples s=(EndfieldClothVfxSamples)0;
    float2 selectedMain,blendUV,mainUV;
    s.valid=EndfieldClothVfxTryMainBaseUv(baseUV,uv1,p,selectedMain);
    s.valid=EndfieldClothVfxTryBlendSampleUv(baseUV,uv1,selectedMain,sourceTime,p,blendUV)&&s.valid;
    // Unported screen/projection selectors are explicit unsupported inputs;
    // never silently substitute UV1. Importer also reports this contract gap.
    if(!s.valid)return s;
    s.blend=SAMPLE_TEXTURE2D_LOD(_VFXSpecialBlendTex,sampler_LinearRepeat,blendUV,0);
    EndfieldClothVfxTryMainSampleUv(selectedMain,s.blend.r,sourceTime,p,mainUV);
    float4 main=SAMPLE_TEXTURE2D_LOD(_VFXSpecialMainTex,sampler_LinearRepeat,mainUV,0);
    s.mainTint=EndfieldClothVfxMainTint(main,p,s.selectedMainAlpha);
    float threshold=EndfieldClothVfxDissolveThreshold(p);
    s.rawCoverage=EndfieldClothVfxRawCoverage(s.blend.r,threshold,s.mainTint.a);
    s.edge=EndfieldClothVfxDissolveEdge(s.blend.r,threshold);
    return s;
}

float3 EndfieldClothVfxEmission(EndfieldClothVfxSamples s,EndfieldClothVfxParameters p,
    float3 rawNormal,float3 mappedNormal,float3 view)
{
    if(!s.valid)return 0;
    float fresnel=EndfieldClothVfxFresnel(rawNormal,mappedNormal,view,p);
    float3 tint;float opacity;
    return EndfieldClothVfxAddToPrior(s.mainTint,s.blend,s.selectedMainAlpha,s.edge,s.rawCoverage,
        fresnel,1.0,0.0,p,tint,opacity);
}
#endif
