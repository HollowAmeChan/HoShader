#ifndef HO_THREE_BAND_SHADOW_INCLUDED
#define HO_THREE_BAND_SHADOW_INCLUDED

// Contract copy. Material-owned declarations and texture sampling stay outside this pure math.
float HoThreeBandToon(float coordinate, float border, float blur, float extension)
{
    float lower = saturate(border - blur * 0.5 - extension);
    float upper = saturate(border + blur * 0.5);
    if (upper <= lower) return step(lower, coordinate);
    return saturate((coordinate - lower) / (upper - lower));
}

float3 HoThreeBandCoordinates(float3 originalN, float3 mappedN, float3 lightDirection)
{
    // Intentionally do not normalize these interpolated normals: this matches the old model.
    return saturate(float3(
        dot(lightDirection, lerp(originalN, mappedN, _ShadowNormalStrength)),
        dot(lightDirection, lerp(originalN, mappedN, _Shadow2ndNormalStrength)),
        dot(lightDirection, lerp(originalN, mappedN, _Shadow3rdNormalStrength))) * 0.5 + 0.5);
}

float3 HoEvaluateThreeBandShadow(float3 albedo, float3 coordinates, float castVisibility,
    float3 aoVisibility, float3 lightColor, float3 indLightColor, float faceSign,
    float strengthMask, float receiveMask, float4 colorTex1, float4 colorTex2, float4 colorTex3)
{
    float3 directColor = albedo * lightColor;
    if (_UseShadow < 0.5) return directColor;
    float3 receive = float3(_ShadowReceive, _Shadow2ndReceive, _Shadow3rdReceive);
    float3 h = coordinates * lerp(1.0, saturate(castVisibility), receive * receiveMask);
    h *= lerp(1.0, aoVisibility, _ShadowAOInfluence);
    float4 weights = float4(
        HoThreeBandToon(h.x, _ShadowBorder, _ShadowBlur, 0.0),
        HoThreeBandToon(h.y, _Shadow2ndBorder, _Shadow2ndBlur, 0.0),
        HoThreeBandToon(h.z, _Shadow3rdBorder, _Shadow3rdBlur, 0.0),
        HoThreeBandToon(h.x, _ShadowBorder, _ShadowBlur, _ShadowBorderRange));
    weights *= faceSign < 0.0 ? 1.0 - _BackfaceForceShadow : 1.0;
    float strength = _ShadowStrength;
#if defined(UNITY_COLORSPACE_GAMMA) || defined(LIL_COLORSPACE_GAMMA)
    // The old lilSRGBToLinear polynomial, not a different engine approximation.
    strength = strength * (strength * (strength * 0.305306011 + 0.682171111) + 0.012522878);
#endif
    weights.x = lerp(1.0, weights.x, strength * strengthMask);
    float3 shade = lerp(albedo, colorTex1.rgb, colorTex1.a) * _ShadowColor.rgb;
    float3 shade2 = lerp(albedo, colorTex2.rgb, colorTex2.a) * _Shadow2ndColor.rgb;
    float3 shade3 = lerp(albedo, colorTex3.rgb, colorTex3.a) * _Shadow3rdColor.rgb;
    shade = lerp(shade, shade2, _Shadow2ndColor.a * (1.0 - weights.y));
    shade = lerp(shade, shade3, _Shadow3rdColor.a * (1.0 - weights.z));
    shade = lerp(shade, shade * albedo, _ShadowMainStrength) * lightColor;
    shade = lerp(shade, albedo, saturate(indLightColor * _ShadowEnvStrength));
    shade = min(shade, directColor);
    shade = lerp(shade, directColor, weights.w * _ShadowBorderColor.rgb);
    return lerp(shade, directColor, weights.x);
}
#endif
