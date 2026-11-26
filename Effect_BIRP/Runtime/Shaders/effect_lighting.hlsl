#ifndef HO_EFFECT_LIGHTING_INCLUDED
#define HO_EFFECT_LIGHTING_INCLUDED
#include "effect_layers.hlsl"

// RGBA response contract: linear RGB shade, A lit/visibility mask. No band thresholds at runtime.
float EffectShadowCoordinate(EffectSurface s, float3 lightDir, float shadow)
{
    float2 uv = EffectUV(s,_LightingUV);
    float ao = lerp(1,EFFECT_SAMPLE_ST(_AOMap,uv).r,saturate(_AOStrength));
    float offset = (EFFECT_SAMPLE_ST(_ShadowBorderMask,uv).r-0.5)*_ShadowBorderMaskStrength;
    float halfLambert = saturate(dot(normalize(s.normalWS),lightDir)*0.5+0.5);
    return saturate(halfLambert*ao*lerp(1,shadow,saturate(_ReceiveShadow))-offset);
}
float4 EffectShadowResponse(float coordinate)
{
    coordinate = saturate(coordinate);
    if(_HasShadowResponseLUT < 0.5) return float4(lerp(0.5,1.0,coordinate).xxx,coordinate);
    float width = max(_ShadowResponseLUT_TexelSize.z,1.0);
    float2 uv = float2((0.5+coordinate*(width-1.0))/width,0.5);
    return _ShadowResponseLUT.SampleLevel(sampler_LinearClamp,uv,0);
}
float3 EffectToon(float3 baseColor, EffectSurface s, float3 lightDir, float shadow)
{
    float2 uv = EffectUV(s,_LightingUV);
    float strength = saturate(_ShadowStrength*EFFECT_SAMPLE_ST(_ShadowMask,uv).r);
    float3 result = baseColor;
    if(strength > 0)
    {
        float3 shade = EffectShadowResponse(EffectShadowCoordinate(s,lightDir,shadow)).rgb;
        float3 blended = ApplyLayerBlend(baseColor,shade,_ShadowBlend);
        if(_ShadowSoftLightMode > 0.5 && (int)round(_ShadowBlend) == 10)
            blended = baseColor*baseColor + 2*shade*baseColor*(1-baseColor);
        result = lerp(baseColor,blended,strength);
    }
    return result*lerp(1,EFFECT_SAMPLE_ST(_AOMap,uv).r,saturate(_AODarken));
}

float3 EffectLightDirection(EffectSurface s)
{
    float3 direction = UnityWorldSpaceLightDir(s.positionWS);
    if(dot(direction,direction) < 0.00001)
        direction = unity_SHAr.xyz + unity_SHAg.xyz + unity_SHAb.xyz;
    if(dot(direction,direction) < 0.00001) direction = float3(0,1,0);
    return normalize(direction);
}
float3 EffectLightColor(EffectSurface s, float3 vertexLight)
{
    float3 ambient = max(ShadeSH9(float4(normalize(s.normalWS),1)),0)*_AmbientStrength;
    return clamp(ambient + _LightColor0.rgb + vertexLight*_AdditionalLightStrength,_LightMin,_LightMax);
}
#endif
