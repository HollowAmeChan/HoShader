#ifndef HOSHADER_WUWA_CHARACTER_LIGHTING_INCLUDED
#define HOSHADER_WUWA_CHARACTER_LIGHTING_INCLUDED

// The recovered character PS writes a deferred GBuffer. This helper is the
// first forward URP consumer for effects that do not require a renderer feature.
// Shadow and AO are deliberately opt-in until their independent passes are ported.
struct WuwaForwardSurface
{
    float3 baseColor;
    float3 normalWS;
    float3 positionWS;
    float3 viewDirWS;
    float alpha;
};

float3 WuwaEvaluateForwardLighting(WuwaForwardSurface surface,
    Light mainLight, float3 ambient, float shadowAttenuation,
    float enableShadow, float lightWrap, float rimStrength, float rimPower,
    float specularStrength, float roughness, float3 rimColor)
{
    float ndl = saturate(dot(surface.normalWS, mainLight.direction));
    float wrapped = saturate((ndl + lightWrap) / max(1.0 + lightWrap, 1e-4));
    float3 direct = mainLight.color * (wrapped * mainLight.distanceAttenuation);
    direct *= lerp(1.0, shadowAttenuation, step(0.5, enableShadow));

    float3 halfVector = SafeNormalize(mainLight.direction + surface.viewDirWS);
    float specular = pow(saturate(dot(surface.normalWS, halfVector)),
        lerp(128.0, 2.0, saturate(roughness))) * specularStrength;
    float rim = pow(saturate(1.0 - dot(surface.normalWS, surface.viewDirWS)),
        max(rimPower, 1e-3)) * rimStrength;
    return surface.baseColor * (ambient + direct) + mainLight.color * specular + rimColor * rim;
}

#endif
