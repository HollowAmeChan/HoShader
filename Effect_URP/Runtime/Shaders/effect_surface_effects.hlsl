#ifndef HO_EFFECT_SURFACE_EFFECTS_INCLUDED
#define HO_EFFECT_SURFACE_EFFECTS_INCLUDED
#include "effect_view.hlsl"
// Adapted from lilToon's lilCalcMatCapUV / lilGetMatCap / lilGetRim.
// Copyright (c) 2020-2024 lilxyzw. MIT; see ThirdPartyNotices.md.

#if (defined(_EFFECT_MATCAP) || defined(_EFFECT_RIM)) && !defined(EFFECT_OUTLINE)
float EffectSurfaceShadowVisibility(EffectSurface s, float3 lightDir, float castVisibility, float faceSign)
{
    return EffectFirstBandVisibility(s,lightDir,castVisibility,faceSign);
}
float EffectSurfaceTooning(float value, float border, float blur)
{
    float lo = saturate(border-blur*0.5);
    float hi = saturate(border+blur*0.5);
    return saturate((value-lo)/max(saturate(hi-lo+fwidth(value)),0.0001));
}
void EffectBlendSurface(inout float3 color, float3 layer, float3 weight, float mode)
{
    color = HoMaskedBlend(color,ApplyLayerBlend(color,layer,mode),weight);
}

#if defined(_EFFECT_MATCAP)
float2 EffectMatCapUV(EffectSurface s)
{
    float2 uv = EffectMatCapCoordinates(s,_MatCapBlendUV1.xy,_MatCapZRotCancel,_MatCapPerspective,_MatCapVRParallaxStrength);
    // lilToon applies ST in the centred [-1,1] coordinates.
    return (uv*_MatCapTex_ST.xy+_MatCapTex_ST.zw)*0.5+0.5;
}
void EffectApplyMatCap(inout float3 color, float3 albedo, float alpha, EffectSurface s,
    float3 lightColor, EffectAdditionalLighting additional, float shadowVisibility, float facing)
{
    if(_UseMatCap < 0.5 || _MatCapBlend <= 0) return;
    if(_MatCapBackfaceMask > 0.5 && facing < 0) return;
    float4 matcap = EFFECT_SAMPLE_LOD(_MatCapTex,EffectMatCapUV(s),_MatCapLod)*_MatCapColor;
    matcap.rgb *= lerp(1,albedo,_MatCapMainStrength);
    float3 lit = matcap.rgb * lerp(1,lightColor,_MatCapEnableLighting);
    float mainVisibility = lerp(1,shadowVisibility,_MatCapShadowMask);
    float3 visibility = mainVisibility;
    #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
        if (_MatCapEnableLighting > 0 && any(additional.matcapUnshadowed > 0))
        {
            float3 source = matcap.rgb * (_MatCapEnableLighting*_AdditionalLightStrength);
            float3 unshadowed = lit + HoLimitAdditionalLight(source*additional.matcapUnshadowed,_AdditionalLightLimit);
            float3 shadowed = lit*mainVisibility + HoLimitAdditionalLight(source*additional.matcap,_AdditionalLightLimit);
            // Blend only once, including Normal/Multiply. A dark main light cannot
            // mask an unrelated additional light; no added light keeps the old opacity.
            float3 denominator = abs(unshadowed) > 0.000001 ? unshadowed : 1.0;
            visibility = abs(unshadowed) > 0.000001 ? saturate(shadowed/denominator) : mainVisibility;
            lit = unshadowed;
        }
    #endif
    float opacity = _MatCapBlend*matcap.a;
    if(_RenderMode > 1.5 && _MatCapApplyTransparency > 0.5) opacity *= alpha;
    float3 mask = EFFECT_SAMPLE_ST(_MatCapBlendMask,EffectUV(s,_MatCapMaskUVMode)).rgb;
    EffectBlendSurface(color,lit,mask*opacity*visibility,_MatCapBlendMode);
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
    float3 lightDir, float attenuation, float3 lightColor, EffectAdditionalLighting additional, float facing)
{
    float shadowVisibility = 1;
    #if defined(_EFFECT_MATCAP)
        if(_MatCapShadowMask > 0) shadowVisibility = EffectSurfaceShadowVisibility(s,lightDir,attenuation,facing);
        EffectApplyMatCap(color,albedo,alpha,s,lightColor,additional,shadowVisibility,facing);
    #endif
    #if defined(_EFFECT_RIM)
        if(_RimShadowMask > 0) shadowVisibility = EffectSurfaceShadowVisibility(s,lightDir,attenuation,facing);
        EffectApplyRim(color,albedo,alpha,s,lightDir,lightColor,shadowVisibility,facing);
    #endif
}
#endif
#endif
