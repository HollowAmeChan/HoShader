#ifndef HOSHADER_ENDFIELD_PUNCTUAL_DIFFUSE_INCLUDED
#define HOSHADER_ENDFIELD_PUNCTUAL_DIFFUSE_INCLUDED

#include "EndfieldPunctual.hlsl"

// Default0/Ramp1 are distinct consumers, not generic additional-light BRDFs.
// All source color inputs below are material cut points BEFORE light radiance
// and BEFORE final scene exposure. No light/depth/shadow resource is declared.
float EndfieldPunctualDefaultAutoLimitScale(float castShadow)
{
    return mad(1.0 - castShadow, -0.25, 0.75);
}

float3 EndfieldPunctualDefaultLightColor(EndfieldPunctualLight light,
    float rawDefaultNormalLight, float castShadow, bool skinFaceVariant)
{
    float maximumRadiance = max(light.attenuation * light.color.z,
        max(light.attenuation * light.color.y, light.attenuation * light.color.x));
    float inverseLimit = 1.0 / max(
        EndfieldPunctualDefaultAutoLimitScale(castShadow) * maximumRadiance, 1.0);
    float autoLimit = mad(inverseLimit, light.npr.y, 1.0 - light.npr.y);
    // Body/Face use factor .5; the other selected families use .25. Face also
    // uses a separate CMM.G-blended default normal at this cut point.
    float contrastScale = skinFaceVariant ? 0.5 : 0.25;
    float contrast = mad(saturate(rawDefaultNormalLight + 0.5),
        mad(-light.npr.x, contrastScale, 1.0), contrastScale * light.npr.x);
    return contrast * (autoLimit * light.color);
}

float3 EndfieldPunctualSkinClothUnmaskedSpecularColor(EndfieldPunctualLight light,
    float3 specularNormal, float3 viewDirection, float saturatedNormalView,
    float roughness, float3 sourceMainSpecularColor, float3 coatSpecular = 0.0)
{
    // Default0 and Ramp1 have source mask=1, source roughnessBias=0.
    float alpha = max(roughness * roughness, 0.0078125);
    float lobe = EndfieldPunctualSkinClothLobe(specularNormal, viewDirection,
        light.direction, saturatedNormalView, alpha, 0.0);
    return mad(lobe, sourceMainSpecularColor, coatSpecular) * light.specularMultiplier;
}

float3 EndfieldPunctualHairPrimarySpecularColor(EndfieldPunctualLight light,
    float reflectivity, float nativeEdgeFade, float weatherSpecularScale,
    float anisotropyIntensity, EndfieldPunctualHairSpecularQuery query,
    float3 sampledSpecRampRGB)
{
    float f0 = reflectivity * 0.03999999910593033;
    return ((weatherSpecularScale * ((f0
        * (nativeEdgeFade * (sampledSpecRampRGB * query.strand)))
        * anisotropyIntensity)) * 5.0) * light.specularMultiplier;
}

float3 EndfieldEvaluatePunctualDefault(EndfieldPunctualLight light,
    float3 adjustedDefaultLightColor, float3 sourceMainDiffuseColor,
    float3 punctualUnmaskedSpecularColor, float saturatedSpecularNormalLight,
    float alphaPremultiply)
{
    // The source puts the SAME main resolved diffuse color in both sides of
    // its diffuse interpolation. NoL is not another diffuse multiplier here.
    // Iris/Brow supply a zero specular color; Body/Face use premultiply=1.
    float3 radiance = EndfieldPunctualActiveAttenuation(light.attenuation)
        * adjustedDefaultLightColor;
    return (radiance * sourceMainDiffuseColor) * alphaPremultiply
        + saturatedSpecularNormalLight * (punctualUnmaskedSpecularColor * radiance);
}

float EndfieldPunctualRampGate(EndfieldPunctualLight light, float rawNormalLight)
{
    return light.shadow * saturate(max(rawNormalLight + light.npr.x, -1.0));
}

float EndfieldPunctualFaceRampGate(EndfieldPunctualLight light,
    float rawNormalLight, float cmmGreen, float sourceMainDirectionSdfAlpha)
{
    // Reuse the source main-direction _SDFLightmap.A sample. Do not sample a
    // new mirrored SDF using the punctual light's direction.
    float dramatic = saturate((sourceMainDirectionSdfAlpha - light.npr.w) * -5.0);
    float inverseWidth = 1.0 / mad(cmmGreen, 0.8999999761581421, 0.10000000149011612);
    float biasedNormal = clamp(rawNormalLight + light.npr.x, -1.0, 1.0);
    float normalGate = saturate(inverseWidth
        * mad(light.npr.z, 1.0 - cmmGreen, biasedNormal));
    return max(light.shadow * EndfieldPunctualSmooth(normalGate),
        EndfieldPunctualSmooth(dramatic));
}

float3 EndfieldEvaluatePunctualRamp(EndfieldPunctualLight light,
    float3 nativeDiffuseColor, float3 nativeShadowColor,
    float3 punctualUnmaskedSpecularColor, float familyRampGate,
    float alphaPremultiply)
{
    float3 shadowColor = nativeShadowColor * light.npr.y;
    float3 diffuseColor = mad(familyRampGate, nativeDiffuseColor - shadowColor, shadowColor);
    float3 radiance = EndfieldPunctualActiveAttenuation(light.attenuation) * light.color;
    // The source Ramp gate also replaces NoL on the specular product.
    return (radiance * diffuseColor) * alphaPremultiply
        + familyRampGate * (punctualUnmaskedSpecularColor * radiance);
}

#endif
