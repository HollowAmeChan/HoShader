#ifndef HOSHADER_SKIN_RIM_INCLUDED
#define HOSHADER_SKIN_RIM_INCLUDED

// Independent implementations of the view-edge / directional-rim / multiplicative-shade controls
// studied in lilToon. No template generation or pipeline dependency.
#if defined(_SKIN_RIM) || defined(_SKIN_RIMSHADE)
half SkinRimBandAA(half value, half border, half blur, float aaWidth)
{
    float width = max((float)blur * 0.5, max(aaWidth, 0.0001));
    return smoothstep(border - width, border + width, value);
}

half SkinRimBand(half value, half border, half blur)
{
    return SkinRimBandAA(value, border, blur, fwidth((float)value));
}

half SkinViewEdge(half3 normalWS, half3 viewWS, half power)
{
    return pow(saturate(1.0h - abs(dot(normalWS, viewWS))), max(power, 0.01h));
}
#endif

#if defined(_SKIN_RIM)
struct SkinRimData
{
    half3 normalWS;
    half edge;
    float edgeAA;
    half mask;
    half3 frontColor;
    half3 backColor;
};

SkinRimData InitializeSkinRim(InputData input, half3 geometricNormal, half3 albedo, float2 uv, SkinThicknessInput thickness)
{
    SkinRimData rim;
    rim.normalWS = SafeNormalize(lerp(geometricNormal, input.normalWS, _RimNormalStrength));
    rim.edge = SkinViewEdge(rim.normalWS, input.viewDirectionWS, _RimPower);
    rim.edgeAA = fwidth((float)rim.edge);
    half thicknessWeight = thickness.valid * saturate(_RimThicknessInfluence);
    rim.mask = saturate(SAMPLE_TEXTURE2D(_RimMask, sampler_RimMask, uv).r) *
        lerp(1.0h, thickness.thinness, thicknessWeight);
    half3 baseTint = lerp(half3(1, 1, 1), albedo, saturate(_RimAlbedoMix));
    rim.frontColor = _RimColor.rgb * _RimColor.a * baseTint;
    rim.backColor = _RimBackColor.rgb * _RimBackColor.a * baseTint;
    return rim;
}

half3 SkinRimLight(SkinRimData rim, Light light)
{
    half frontInput = rim.edge;
    half3 backLight = 0;
    if (_RimDirectionStrength > 0.0h)
    {
        half ln = saturate(dot(rim.normalWS, light.direction) * 0.5h + 0.5h);
        half frontDirection = saturate((ln + _RimDirectionRange) / max(1.0h + _RimDirectionRange, 0.01h));
        frontInput *= lerp(1.0h, frontDirection, _RimDirectionStrength);
        if (_RimBackIntensity > 0.0h)
        {
            half backDirection = saturate((1.0h - ln + _RimBackRange) / max(1.0h + _RimBackRange, 0.01h));
            half back = SkinRimBandAA(rim.edge * backDirection * _RimDirectionStrength, _RimBackBorder, _RimBackBlur, rim.edgeAA);
            backLight = rim.backColor * back * _RimBackIntensity;
        }
    }
    half front = SkinRimBandAA(frontInput, _RimBorder, _RimBlur, rim.edgeAA);
    half shadow = lerp(1.0h, saturate(light.shadowAttenuation), _RimShadowInfluence);
    return (rim.frontColor * front + backLight) * light.color *
        (rim.mask * _RimIntensity * light.distanceAttenuation * shadow * _RimLighting);
}

half3 SkinUnlitRim(SkinRimData rim)
{
    // Art-directed unlit fraction is added once, never once per additional light.
    if (_RimLighting >= 1.0h) return 0.0h;
    return rim.frontColor * (SkinRimBandAA(rim.edge, _RimBorder, _RimBlur, rim.edgeAA) *
        rim.mask * _RimIntensity * (1.0h - _RimLighting));
}
#endif

#if defined(_SKIN_RIMSHADE)
half SkinRimShadeFactor(InputData input, half3 geometricNormal, float2 uv, SkinThicknessInput thickness)
{
    half3 normal = SafeNormalize(lerp(geometricNormal, input.normalWS, _RimShadeNormalStrength));
    half edge = SkinViewEdge(normal, input.viewDirectionWS, _RimShadePower);
    half factor = SkinRimBand(edge, _RimShadeBorder, _RimShadeBlur);
    factor *= SAMPLE_TEXTURE2D(_RimShadeMask, sampler_RimShadeMask, uv).r;
    factor *= lerp(1.0h, 1.0h - thickness.thinness, thickness.valid * _RimShadeThicknessInfluence);
    return saturate(factor * _RimShadeIntensity * _RimShadeColor.a);
}
#endif

#endif
