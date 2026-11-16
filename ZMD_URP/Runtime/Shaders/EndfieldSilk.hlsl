#ifndef HOSHADER_ENDFIELD_SILK_INCLUDED
#define HOSHADER_ENDFIELD_SILK_INCLUDED

// HGRP/CharacterNPR LOD600 ForwardLit native696 -> parameter134,
// selected in all three Seraph captures (PS bb456dacd421499c).
// These are material cut points, before rain-streak/snow surface overlays.
struct EndfieldSilkMaterial
{
    float3 albedo;
    float3 shadowAlbedo;
    float roughness;
    float anisotropy;
    float viewOpacity;
    float specularIntensity;
};

EndfieldSilkMaterial EndfieldNativeSilkMaterial(float4 baseSample, float4 baseColor,
    float3 shadowAlbedo, float roughness, float normalView, float wetness, float4 mask)
{
    EndfieldSilkMaterial silk;
    float alpha=baseSample.a*baseColor.a;
    float intensity=lerp(_SilkStockingsSpecularMinAtMinWetness,1.0,wetness)*_SilkStockingsSpecularInt;
    if(_SilkStockingsAdvance>0.5)
    {
        silk.anisotropy=clamp(mask.g*2.0-1.0,-0.949999988079071,0.949999988079071);
        silk.viewOpacity=saturate(lerp(alpha,mask.a,wetness)+1.0-_SilkStockingsColor.a);
        silk.specularIntensity=intensity*mask.r;
        silk.roughness=lerp(roughness,1.0-mask.b,wetness);
    }
    else
    {
        silk.anisotropy=-lerp(_SilkStockingsAnisoDirection,0.5,saturate(alpha*0.5));
        silk.viewOpacity=saturate(alpha+1.0-_SilkStockingsColor.a);
        silk.specularIntensity=intensity;
        silk.roughness=roughness;
    }
    float3 tint=lerp(_SilkStockingsDryColor.rgb,_SilkStockingsWetColor.rgb,wetness);
    float affect=lerp(_SilkStockingsMinAffect,_SilkStockingsMaxAffect,
        min(exp2(log2(1.049999952316284-saturate(normalView))*(silk.viewOpacity*2.0)),1.0));
    silk.albedo=lerp(baseSample.rgb*baseColor.rgb*tint,_SilkStockingsColor.rgb,affect);
    silk.shadowAlbedo=lerp(shadowAlbedo*tint,_SilkStockingsColor.rgb,affect);
    return silk;
}

float3 EndfieldNativeSilkTangent(float3 normal, float3 tangent)
{
    // Source Gram-Schmidt uses the mapped normal rather than the geometric N.
    float3 projected=tangent-normal*dot(tangent,normal);
    return projected*rsqrt(dot(projected,projected));
}

float EndfieldNativeSilkAnisotropicLobe(float3 normal,float3 tangent,float tangentSign,
    float3 view,float3 clothHalf,float roughness,float anisotropy,float viewOpacity,float intensity)
{
    float alpha=max(roughness*roughness,0.0078125);
    float falloff=1.0-saturate(viewOpacity*_SilkStockingsSpecularFalloff);
    float2 axes=alpha*float2(1.0+anisotropy*falloff,1.0-anisotropy*falloff);
    float3 h=clothHalf+view*_SilkStockingsSpecularValue;
    h*=rsqrt(dot(h,h));
    float product=axes.x*axes.y;
    float3 projected=float3(axes.x*dot(tangent,h),axes.y*dot(cross(normal,tangent)*tangentSign,h),product*dot(normal,h));
    float squared=dot(projected,projected);
    float numerator=product*product*product;
    float denominator=squared*squared;
    // Preserve the native equal-numerator/denominator branch, including 0/0.
    return (denominator!=numerator?clamp(numerator/denominator,0.0,20.0):1.0)*intensity;
}
#endif
