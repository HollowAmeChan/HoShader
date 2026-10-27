#ifndef HO_EFFECT_LIGHTING_INCLUDED
#define HO_EFFECT_LIGHTING_INCLUDED
#include "effect_layers.hlsl"

float EffectBand(float value, float border, float blur)
{
    float softness = max(blur*0.5, max(fwidth(value)*0.5,0.0001));
    return smoothstep(border-softness,border+softness,value);
}
float3 EffectToon(float3 baseColor, EffectSurface s, float3 lightDir, float shadow)
{
    if(_UseShadow < 0.5) return baseColor;
    float2 uv = EffectUV(s,_LightingUV);
    float ao = lerp(1,EFFECT_SAMPLE_ST(_AOMap,uv).r,_AOStrength);
    float borderOffset = (EFFECT_SAMPLE_ST(_ShadowBorderMask,uv).r-0.5)*_ShadowBorderMaskStrength;
    float halfLambert = saturate(dot(normalize(s.normalWS),lightDir)*0.5+0.5);
    float first = EffectBand(halfLambert*ao*lerp(1,shadow,_ReceiveShadow),_ShadowBorder+borderOffset,_ShadowBlur);
    float second = EffectBand(halfLambert*ao*lerp(1,shadow,_Shadow2Receive),min(_Shadow2Border,_ShadowBorder)+borderOffset,_Shadow2Blur);
    float third = EffectBand(halfLambert*ao*lerp(1,shadow,_Shadow3Receive),min(_Shadow3Border,min(_Shadow2Border,_ShadowBorder))+borderOffset,_Shadow3Blur);
    float3 brightColor = _BrightColor.rgb*EFFECT_SAMPLE_ST(_BrightColorTex,uv).rgb;
    float3 firstColor = _ShadowColor.rgb*EFFECT_SAMPLE_ST(_ShadowColorTex,uv).rgb;
    float3 secondColor = _Shadow2Color.rgb*EFFECT_SAMPLE_ST(_Shadow2ColorTex,uv).rgb;
    // Each shadow colour's alpha controls its strength, as in lilToon's shadow slots.
    float3 shade = lerp(brightColor,firstColor,(1-first)*saturate(_ShadowColor.a));
    shade = lerp(shade,secondColor,(1-second)*saturate(_Shadow2Color.a));
    if(_Shadow3Color.a > 0)
    {
        float3 thirdColor = _Shadow3Color.rgb*EFFECT_SAMPLE_ST(_Shadow3ColorTex,uv).rgb;
        shade = lerp(shade,thirdColor,(1-third)*saturate(_Shadow3Color.a));
    }
    float strength = saturate(_UseShadow*_ShadowStrength*EFFECT_SAMPLE_ST(_ShadowMask,uv).r);
    float3 blended = ApplyLayerBlend(baseColor,shade,_ShadowBlend);
    if(_ShadowSoftLightMode > 0.5 && (int)round(_ShadowBlend) == 10)
        blended = baseColor*baseColor + 2*shade*baseColor*(1-baseColor);
    float3 result = lerp(baseColor,blended,strength);
    float rawAO = EFFECT_SAMPLE_ST(_AOMap,uv).r;
    return result*lerp(1,rawAO,_AODarken*_UseShadow);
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
