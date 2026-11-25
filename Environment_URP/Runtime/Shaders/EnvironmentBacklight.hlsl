#ifndef HO_ENVIRONMENT_BACKLIGHT_INCLUDED
#define HO_ENVIRONMENT_BACKLIGHT_INCLUDED

TEXTURE2D(_BacklightColorTex);
SAMPLER(sampler_BacklightColorTex);

half3 EvaluateEnvironmentBacklight(Light mainLight, InputData inputData, float3 meshNormalWS, half faceSign,
    float2 uv, half3 albedo, uint meshRenderingLayers)
{
    if (_UseBacklight < 0.5h || mainLight.distanceAttenuation <= 0.0 || (_BacklightBackfaceMask > 0.5h && faceSign < 0.0h))
        return 0.0h;
#if defined(_LIGHT_LAYERS)
    if (!IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers))
        return 0.0h;
#endif

    float meshFaceSign = _FlipNormal > 0.5h ? faceSign : 1.0h;
    float3 geometricNormal = NormalizeNormalPerPixel(meshNormalWS) * meshFaceSign;
    float3 normalWS = lerp(geometricNormal, inputData.normalWS, _BacklightNormalStrength);
    float3 viewWS = inputData.viewDirectionWS;
    float viewOpposition = saturate(0.5 - 0.5 * dot(viewWS, mainLight.direction));
    float viewWeight = _BacklightDirectivity > 0.0 ? pow(viewOpposition, _BacklightDirectivity) : 1.0;
    float3 biasedLight = SafeNormalize(mainLight.direction - viewWS * _BacklightViewStrength);
    float response = dot(biasedLight, normalWS) * 0.5 + 0.5;
    if (_BacklightReceiveShadow > 0.5h)
        response *= saturate(mainLight.shadowAttenuation);

    float rampStart = saturate(_BacklightBorder - _BacklightBlur * 0.5);
    float rampEnd = saturate(_BacklightBorder + _BacklightBlur * 0.5);
    float ramp = rampEnd > rampStart ? saturate((response - rampStart) / (rampEnd - rampStart)) : step(rampStart, response);
    half4 tint = _BacklightColor * SAMPLE_TEXTURE2D(_BacklightColorTex, sampler_BacklightColorTex,
        TRANSFORM_TEX(uv, _BacklightColorTex));
    half3 color = tint.rgb * lerp(1.0h, albedo, _BacklightMainStrength);
    return color * (tint.a * viewWeight * ramp * mainLight.distanceAttenuation) * mainLight.color;
}

#endif
