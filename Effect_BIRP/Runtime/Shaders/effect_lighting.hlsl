#ifndef HO_EFFECT_LIGHTING_INCLUDED
#define HO_EFFECT_LIGHTING_INCLUDED
#include "effect_layers.hlsl"

#include "../../ShaderLibrary/Shadow/HoThreeBandShadow.hlsl"

float EffectAOVisibility(EffectSurface s)
{
    return lerp(1.0, saturate(EFFECT_SAMPLE_ST(_AOMap,EffectUV(s,_LightingUV)).r), saturate(_AOStrength));
}
float3 EffectThreeBand(float3 albedo, EffectSurface s, float3 lightDir, float castVisibility,
    float3 lightColor, float faceSign)
{
    if (_UseShadow < 0.5) return albedo*lightColor;
    float2 uv = EffectUV(s,_LightingUV);
    float3 coordinates = HoThreeBandCoordinates(s.normalWS,s.normalWS,lightDir);
    float3 indirect = 0.0;
    // The public lighting composition remains outside this shadow module. Only the
    // explicit shadow environment control needs an independent ambient colour.
    if (_ShadowEnvStrength > 0.0) indirect = max(ShadeSH9(float4(normalize(s.normalWS),1)),0.0) * _AmbientStrength;
    return HoEvaluateThreeBandShadow(albedo,coordinates,castVisibility,
        EffectAOVisibility(s).xxx,lightColor,indirect,faceSign,
        _ShadowStrengthMask.Sample(sampler_LinearRepeat,uv).r,_ShadowReceiveMask.Sample(sampler_LinearRepeat,uv).r,
        _ShadowColorTex.Sample(sampler_LinearRepeat,uv),_Shadow2ndColorTex.Sample(sampler_LinearRepeat,uv),_Shadow3rdColorTex.Sample(sampler_LinearRepeat,uv));
}
float3 EffectToon(float3 albedo, EffectSurface s, float3 lightDir, float castVisibility, float faceSign)
{
    float3 shaded = EffectThreeBand(albedo,s,lightDir,castVisibility,1.0,faceSign);
    return shaded * HoAODarkening(EffectAOVisibility(s).xxx,0.0,_AODarken,1.0);
}
void EffectBuiltinVertexInputs(float3 positionWS,out float4 x,out float4 y,out float4 z,out float4 attenuation)
{
    x=unity_4LightPosX0-positionWS.x;
    y=unity_4LightPosY0-positionWS.y;
    z=unity_4LightPosZ0-positionWS.z;
    float4 distanceSquared=max(x*x+y*y+z*z,0.000001);
    attenuation=rcp(1.0+distanceSquared*unity_4LightAtten0);
}
float3 EffectBuiltinVertexRadiance(float3 positionWS)
{
    float4 x,y,z,attenuation;EffectBuiltinVertexInputs(positionWS,x,y,z,attenuation);
    return unity_LightColor[0].rgb*attenuation.x+unity_LightColor[1].rgb*attenuation.y
        +unity_LightColor[2].rgb*attenuation.z+unity_LightColor[3].rgb*attenuation.w;
}
float3 EffectBuiltinVertexDiffuse(float3 albedo,EffectSurface s,float faceSign)
{
    float3 result=0.0;
#if defined(VERTEXLIGHT_ON)
    float4 x,y,z,attenuation;EffectBuiltinVertexInputs(s.positionWS,x,y,z,attenuation);
    [unroll] for(int index=0;index<4;index++)
    {
        float3 direction=float3(x[index],y[index],z[index]);
        direction*=rsqrt(max(dot(direction,direction),0.000001));
        result+=EffectThreeBand(albedo,s,direction,1.0,unity_LightColor[index].rgb,faceSign)*attenuation[index];
    }
#endif
    return result;
}
// MatCap/Rim shadow masks consume the first-band visibility, not a removed LUT alpha.
float EffectFirstBandVisibility(EffectSurface s, float3 lightDir, float castVisibility, float faceSign)
{
    if (_UseShadow < 0.5) return 1.0;
    float2 uv = EffectUV(s,_LightingUV);
    float coordinate = HoThreeBandCoordinates(s.normalWS,s.normalWS,lightDir).x;
    coordinate *= lerp(1.0,saturate(castVisibility),_ShadowReceive * _ShadowReceiveMask.Sample(sampler_LinearRepeat,uv).r);
    coordinate *= lerp(1.0,EffectAOVisibility(s),_ShadowAOInfluence);
    float visibility = HoThreeBandToon(coordinate,_ShadowBorder,_ShadowBlur,0.0);
    visibility *= faceSign < 0.0 ? 1.0-_BackfaceForceShadow : 1.0;
    float strength = _ShadowStrength;
#if defined(UNITY_COLORSPACE_GAMMA) || defined(LIL_COLORSPACE_GAMMA)
    strength = strength * (strength * (strength * 0.305306011 + 0.682171111) + 0.012522878);
#endif
    return lerp(1.0,visibility,strength * _ShadowStrengthMask.Sample(sampler_LinearRepeat,uv).r);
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
