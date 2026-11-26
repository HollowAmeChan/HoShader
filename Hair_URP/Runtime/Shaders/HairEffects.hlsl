#ifndef HOSHADER_HAIR_EFFECTS_INCLUDED
#define HOSHADER_HAIR_EFFECTS_INCLUDED

#include "HairInput.hlsl"

TEXTURE2D(_AOMap);
SAMPLER(sampler_AOMap);
TEXTURE2D_X(_HoAOTexture);
float _HoAOAvailable;
TEXTURE2D(_MatCapMap);
TEXTURE2D(_CardLineMap);
SAMPLER(sampler_CardLineMap);

float HairAOVisibility(float2 uv, float4 positionCS)
{
    if (_AOInput < 0.5h) return 1.0;
    float visibility = 1.0;
    if (_AOInput < 1.5h || _AOInput > 2.5h)
        visibility = SAMPLE_TEXTURE2D(_AOMap,sampler_AOMap,TRANSFORM_TEX(uv,_AOMap)).r;
    if (_AOInput > 1.5h && _HoAOAvailable > 0.5)
        visibility *= SAMPLE_TEXTURE2D_X(_HoAOTexture,sampler_LinearClamp,
            UnityStereoTransformScreenSpaceTex(GetNormalizedScreenSpaceUV(positionCS))).r;
    return visibility;
}

half3 ApplyHairAO(half3 color, float visibility)
{
    if (_UseAODarkening < 0.5h || _AOInput < 0.5h || _AODarkStrength <= 0.0h) return color;
    return lerp(color,color * _AODarkColor.rgb,saturate((1.0 - visibility) * _AODarkStrength));
}

half3 ApplyHairMatCap(half3 color, half3 normalWS, float2 rawUV)
{
    [branch] if (_UseMatCap < 0.5h || _MatCapStrength <= 0.0h)
        return color;

    float2 uv = TransformWorldToViewDir(normalWS).xy * 0.5 + 0.5;
    half4 sampleValue = SAMPLE_TEXTURE2D(_MatCapMap, sampler_LinearClamp, uv);
    half3 matCap = sampleValue.rgb * _MatCapColor.rgb;
    half strength = sampleValue.a * _MatCapColor.a * _MatCapStrength * saturate(SAMPLE_TEXTURE2D(_MatCapMask, sampler_MatCapMask, TRANSFORM_TEX(rawUV, _MatCapMask)).r);
    if (_MatCapBlend > 0.5h)
        return lerp(color, color * matCap, saturate(strength));
    return color + matCap * strength;
}

half3 EvaluateHairRim(half3 normalWS, float3 viewDirection, float3 mainLightDirection)
{
    [branch] if (_UseRim < 0.5h || _RimStrength <= 0.0h) return 0.0h;
    half edge = 1.0h - saturate(abs(dot(normalWS, viewDirection)));
    half threshold = 1.0h - _RimWidth;
    half transition = max(fwidth(edge), _RimWidth * _RimSoftness * 0.5h);
    half gate = smoothstep(threshold - transition, threshold + transition + 1e-4h, edge);
    float3 cameraAxis = UNITY_MATRIX_V[2].xyz;
    float3 projectedLight = mainLightDirection - cameraAxis * dot(mainLightDirection, cameraAxis);
    half direction = saturate(dot(normalWS, SafeNormalize(projectedLight)));
    gate *= lerp(1.0h, direction, _RimDirectionStrength);
    return _RimColor.rgb * (_RimColor.a * _RimStrength * gate);
}

half3 ApplyHairCardLine(half3 color, float2 uv)
{
    [branch] if (_SurfaceMode > 0.5h && _CardLineStrength > 0.0h)
    {
        half mask = SAMPLE_TEXTURE2D(_CardLineMap, sampler_CardLineMap, TRANSFORM_TEX(uv, _CardLineMap)).r;
        return lerp(color, color * _CardLineColor.rgb, saturate(mask * _CardLineStrength));
    }
    return color;
}

#endif
