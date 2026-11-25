#ifndef HO_ENVIRONMENT_RIM_INCLUDED
#define HO_ENVIRONMENT_RIM_INCLUDED

TEXTURE2D(_RimColorTex);
SAMPLER(sampler_RimColorTex);

float EvaluateEnvironmentRimEdge(float edge)
{
    float width = saturate(_RimWidth);
    float low = 0.8 - 0.6 * width;
    float high = 0.9 - 0.4 * width;
    float center = (low + high) * 0.5;
    float halfWidth = max((high - low) * saturate(_RimSoftness), max(fwidth(edge), 1e-4) * 0.5);
    return smoothstep(center - halfWidth, center + halfWidth, edge);
}

half3 EvaluateEnvironmentRim(Light resolvedMain, InputData inputData, EnvironmentSurface surface,
    float3 meshNormalWS, half faceSign, float2 uv, uint meshRenderingLayers)
{
    if (_UseRim < 0.5h || _RimStrength <= 0.0 || (_RimBackfaceMask > 0.5h && faceSign < 0.0h))
        return 0.0h;

    float normalSign = _FlipNormal > 0.5h ? faceSign : 1.0h;
    float3 geometricNormal = NormalizeNormalPerPixel(meshNormalWS) * normalSign;
    float3 blendedNormal = lerp(geometricNormal, inputData.normalWS, saturate(_RimNormalStrength));
    float3 normalWS = dot(blendedNormal, blendedNormal) > 1e-12 ? normalize(blendedNormal) : geometricNormal;
    float edge = 1.0 - saturate(abs(dot(normalWS, inputData.viewDirectionWS)));
    float response = EvaluateEnvironmentRimEdge(edge);

    // Direction and color use the real main light. Visibility is its resolved shadow value.
    Light mainLight = GetMainLight();
    bool hasMainLight = dot(mainLight.direction, mainLight.direction) > 1e-8
        && Max3(mainLight.color.r, mainLight.color.g, mainLight.color.b) > 1e-8
        && mainLight.distanceAttenuation > 0.0;
#if defined(_LIGHT_LAYERS)
    hasMainLight = hasMainLight && IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers);
#endif
    float3 lighting = 1.0;
    if (hasMainLight)
    {
        float3 cameraBackward = SafeNormalize(UNITY_MATRIX_V[2].xyz);
        float3 projected = mainLight.direction - cameraBackward * dot(cameraBackward, mainLight.direction);
        projected = dot(projected, projected) > 1e-12 ? normalize(projected) : 0.0;
        response *= lerp(1.0, saturate(dot(normalWS, projected)), saturate(_RimDirStrength));
        response *= lerp(1.0, saturate(resolvedMain.shadowAttenuation), saturate(_RimShadowMask));
#if defined(_LIGHT_COOKIES)
        mainLight.color *= SampleMainLightCookie(inputData.positionWS);
#endif
        lighting = lerp(1.0, max(mainLight.color, 0.0) * mainLight.distanceAttenuation, saturate(_RimEnableLighting));
    }

    half4 localColor = SAMPLE_TEXTURE2D(_RimColorTex, sampler_RimColorTex, TRANSFORM_TEX(uv, _RimColorTex));
    half coverage = saturate(localColor.a);
#if defined(_ALPHAPREMULTIPLY_ON)
    coverage *= saturate(surface.material.alpha);
#endif
    float diffuseWeight = (1.0 - surface.dielectricF0) * (1.0 - surface.material.metallic);
    float3 materialColor = lerp(0.5, max(surface.material.albedo, 0.0) * diffuseWeight, saturate(_RimMainStrength));
    return (response * _RimStrength * coverage) * max(_RimColor.rgb, 0.0) * lighting * materialColor * max(localColor.rgb, 0.0);
}

#endif
