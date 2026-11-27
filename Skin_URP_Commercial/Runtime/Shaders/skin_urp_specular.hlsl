#ifndef HOSHADER_SKIN_SPECULAR_INCLUDED
#define HOSHADER_SKIN_SPECULAR_INCLUDED
#include "../../ShaderLibrary/Environment/HoEnvironmentReflection.hlsl"

// Two distributions of the same dielectric surface. Weights sum to one; no extra coat.
struct SkinSpecularData
{
    BRDFData wide;
    BRDFData narrow;
    half oilWeight;
    half strength;
};

SkinSpecularData InitializeSkinSpecular(SurfaceData surface, InputData inputData, float2 uv)
{
    SkinSpecularData result;
    half smoothnessMask = saturate(SAMPLE_TEXTURE2D(_SmoothnessMap, sampler_SmoothnessMap, uv).r);
    half wideSmoothness = min(saturate(_Smoothness * smoothnessMask), 0.95h);
    half narrowSmoothness = lerp(wideSmoothness, 0.95h, saturate(_OilSharpness));
    float variance = GeometricNormalVariance(inputData.normalWS, saturate(_SpecularAA) * 0.25);
    // Unity's normal filtering broadens both lobes as their screen-space normal footprint grows.
    wideSmoothness = NormalFiltering(wideSmoothness, variance, 0.2);
    narrowSmoothness = NormalFiltering(narrowSmoothness, variance, 0.2);
    surface.smoothness = wideSmoothness;
    InitializeBRDFData(surface, result.wide);
    surface.smoothness = narrowSmoothness;
    InitializeBRDFData(surface, result.narrow);
    result.oilWeight = saturate(_OilWeight * SAMPLE_TEXTURE2D(_OilMap, sampler_OilMap, uv).r);
    result.strength = max(_SpecularStrength, 0.0h);
    return result;
}

half3 SkinDirectSpecular(SkinSpecularData specular, InputData inputData, Light light, half shadow)
{
    if (_UseSpecular < 0.5) return 0.0h;
    float3 wide=HoEvaluateGGX(inputData.normalWS,inputData.viewDirectionWS,light.direction,
        specular.wide.roughness,specular.wide.specular);
    float3 narrow=HoEvaluateGGX(inputData.normalWS,inputData.viewDirectionWS,light.direction,
        specular.narrow.roughness,specular.narrow.specular);
    return lerp(wide,narrow,specular.oilWeight)*specular.strength*light.color
        *(light.distanceAttenuation*shadow);
}

half3 SkinIndirectLobe(BRDFData brdf, InputData inputData, half occlusion)
{
    half3 radiance=HoEnvironmentReflection(reflect(-inputData.viewDirectionWS,inputData.normalWS),
        inputData.positionWS,brdf.perceptualRoughness,1.0h,inputData.normalizedScreenSpaceUV);
    half fresnel=Pow4(1.0h-saturate(dot(inputData.normalWS,inputData.viewDirectionWS)));
    return radiance*EnvironmentBRDFSpecular(brdf,fresnel)*occlusion;
}

half3 SkinIndirectSpecular(SkinSpecularData specular, InputData inputData, half occlusion)
{
    half3 wide = SkinIndirectLobe(specular.wide, inputData, occlusion);
    // Zero oil and zero sharpness retain the single-lobe reflection path.
    if (specular.oilWeight <= 0.0h || _OilSharpness <= 0.0h) return wide * specular.strength;
    half3 narrow = SkinIndirectLobe(specular.narrow, inputData, occlusion);
    return lerp(wide, narrow, specular.oilWeight) * specular.strength;
}
#endif
