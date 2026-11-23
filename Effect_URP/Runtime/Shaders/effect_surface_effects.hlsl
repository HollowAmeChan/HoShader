#ifndef HO_EFFECT_SURFACE_EFFECTS_INCLUDED
#define HO_EFFECT_SURFACE_EFFECTS_INCLUDED
#include "effect_view.hlsl"
// Adapted from lilToon's lilCalcMatCapUV / lilGetMatCap / lilGetRim.
// Copyright (c) 2020-2024 lilxyzw. MIT; see ThirdPartyNotices.md.

#if (defined(_EFFECT_MATCAP) || defined(_EFFECT_RIM)) && !defined(EFFECT_OUTLINE)
float EffectSurfaceShadowVisibility(EffectSurface s, float3 lightDir, float attenuation)
{
    if(_UseShadow < 0.5) return 1;
    float2 uv = EffectUV(s,_LightingUV);
    float ao = lerp(1,EFFECT_SAMPLE_ST(_AOMap,uv).r,_AOStrength);
    float offset = (EFFECT_SAMPLE_ST(_ShadowBorderMask,uv).r-0.5)*_ShadowBorderMaskStrength;
    float halfLambert = saturate(dot(s.normalWS,lightDir)*0.5+0.5);
    // lilToon's shadowmix is the first shading band, before colour/strength mixing.
    return EffectBand(halfLambert*ao*lerp(1,attenuation,_ReceiveShadow),_ShadowBorder+offset,_ShadowBlur);
}
float EffectSurfaceTooning(float value, float border, float blur)
{
    float lo = saturate(border-blur*0.5);
    float hi = saturate(border+blur*0.5);
    return saturate((value-lo)/max(saturate(hi-lo+fwidth(value)),0.0001));
}
void EffectBlendSurface(inout float3 color, float3 layer, float3 weight, float mode)
{
    color = lerp(color,ApplyLayerBlend(color,layer,mode),saturate(weight));
}

#if defined(_EFFECT_MATCAP)
float2 EffectMatCapUV(EffectSurface s)
{
    float2 uv = EffectMatCapCoordinates(s,_MatCapBlendUV1.xy,_MatCapZRotCancel,_MatCapPerspective,_MatCapVRParallaxStrength);
    // lilToon applies ST in the centred [-1,1] coordinates.
    return (uv*_MatCapTex_ST.xy+_MatCapTex_ST.zw)*0.5+0.5;
}
void EffectApplyMatCap(inout float3 color, float3 albedo, float alpha, EffectSurface s,
    float3 lightColor, float shadowVisibility, float facing)
{
    if(_UseMatCap < 0.5 || _MatCapBlend <= 0) return;
    if(_MatCapBackfaceMask > 0.5 && facing < 0) return;
    float4 matcap = EFFECT_SAMPLE_LOD(_MatCapTex,EffectMatCapUV(s),_MatCapLod)*_MatCapColor;
    matcap.rgb *= lerp(1,lightColor,_MatCapEnableLighting);
    matcap.rgb *= lerp(1,albedo,_MatCapMainStrength);
    float opacity = _MatCapBlend*matcap.a*lerp(1,shadowVisibility,_MatCapShadowMask);
    if(_RenderMode > 1.5 && _MatCapApplyTransparency > 0.5) opacity *= alpha;
    float3 mask = EFFECT_SAMPLE_ST(_MatCapBlendMask,EffectUV(s,_MatCapMaskUVMode)).rgb;
    EffectBlendSurface(color,matcap.rgb,mask*opacity,_MatCapBlendMode);
}
#endif

#if defined(_EFFECT_RIM)
void EffectApplyRim(inout float3 color, float3 albedo, float alpha, EffectSurface s,
    float3 lightDir, float3 lightColor, float shadowVisibility, float facing)
{
    if(_UseRim < 0.5 || _RimBlend <= 0) return;
    if(_RimBackfaceMask > 0.5 && facing < 0) return;
    float2 uv = EffectUV(s,_RimUVMode);
    float4 textureColor = EFFECT_SAMPLE_ST(_RimColorTex,uv);
    float4 rimColor = _RimColor*textureColor;
    float4 indirectColor = _RimIndirColor*textureColor;
    rimColor.rgb *= lerp(1,albedo,_RimMainStrength);
    float3 view = EffectViewDirection(s.positionWS,_RimVRParallaxStrength);
    float rim = pow(saturate(1-abs(dot(s.normalWS,view))),max(_RimFresnelPower,0.01));
    float ln = saturate(dot(lightDir,s.normalWS)*0.5+0.5);
    float directRange = saturate((ln+_RimDirRange)/max(1+_RimDirRange,0.0001));
    float indirectRange = saturate((1-ln+_RimIndirRange)/max(1+_RimIndirRange,0.0001));
    float direct = EffectSurfaceTooning(lerp(rim,rim*directRange,_RimDirStrength),_RimBorder,_RimBlur);
    float indirect = EffectSurfaceTooning(rim*indirectRange*_RimDirStrength,_RimIndirBorder,_RimIndirBlur);
    float opacity = _RimBlend*lerp(1,shadowVisibility,_RimShadowMask);
    if(_RenderMode > 1.5 && _RimApplyTransparency > 0.5) opacity *= alpha;
    opacity *= EFFECT_SAMPLE_ST(_RimBlendMask,uv).r;
    float3 illumination = lerp(1,lightColor,_RimEnableLighting);
    EffectBlendSurface(color,rimColor.rgb*illumination,(direct*rimColor.a*opacity).xxx,_RimBlendMode);
    EffectBlendSurface(color,indirectColor.rgb*illumination,(indirect*indirectColor.a*opacity).xxx,_RimBlendMode);
}
#endif

void EffectApplySurfaceEffects(inout float3 color, float3 albedo, float alpha, EffectSurface s,
    float3 lightDir, float attenuation, float3 lightColor, float facing)
{
    float shadowVisibility = 1;
    #if defined(_EFFECT_MATCAP)
        if(_MatCapShadowMask > 0) shadowVisibility = EffectSurfaceShadowVisibility(s,lightDir,attenuation);
        EffectApplyMatCap(color,albedo,alpha,s,lightColor,shadowVisibility,facing);
    #endif
    #if defined(_EFFECT_RIM)
        if(_RimShadowMask > 0) shadowVisibility = EffectSurfaceShadowVisibility(s,lightDir,attenuation);
        EffectApplyRim(color,albedo,alpha,s,lightDir,lightColor,shadowVisibility,facing);
    #endif
}
#endif
#endif
