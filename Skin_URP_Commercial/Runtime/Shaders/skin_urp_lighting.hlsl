#ifndef HOSHADER_SKIN_LIGHTING_INCLUDED
#define HOSHADER_SKIN_LIGHTING_INCLUDED

#include "skin_urp_specular.hlsl"

// Shadow module: X selects shade, Y selects cool/warm palette. No diffusion or blur in Y.
float2 SkinLutUV(float2 coordinate, float4 texelSize)
{
    return (0.5 + saturate(coordinate) * max(texelSize.zw - 1.0, 0.0)) * texelSize.xy;
}

half SkinCurve(half grade)
{
    if (_HasShadowCurveLUT < 0.5h) return grade;
    return saturate(SAMPLE_TEXTURE2D_LOD(_ShadowCurveLUT, sampler_LinearClamp,
        SkinLutUV(float2(grade, 0.0), _ShadowCurveLutSize), 0).r);
}

half3 SkinResponse(half grade)
{
    half weight = saturate(_SkinResponseWeight);
    if (_HasSkinResponseLUT < 0.5h)
    {
        if (_ShadowPaletteCustom > 0.5h) return grade.xxx;
        half3 cool = lerp(half3(0.37h, 0.33h, 0.46h), half3(0.91h, 0.94h, 0.98h), smoothstep(0.0h, 1.0h, grade));
        half3 warm = lerp(half3(0.46h, 0.29h, 0.33h), half3(0.99h, 0.94h, 0.86h), smoothstep(0.0h, 1.0h, grade));
        half3 color = lerp(cool, warm, weight);
        #ifndef UNITY_COLORSPACE_GAMMA
            color = SRGBToLinear(color);
        #endif
        return color;
    }
    return SAMPLE_TEXTURE2D_LOD(_SkinResponseLUT, sampler_LinearClamp,
        SkinLutUV(float2(grade, weight), _SkinResponseLutSize), 0).rgb;
}

struct SkinLightResult
{
    half3 diffuse;
    half3 specular;
    half shadow;
    half rawGrade;
    half curveGrade;
    half3 response;
};

SkinLightResult EvaluateSkinLight(SkinSpecularData specular, InputData inputData, half3 diffuseNormal,
    Light light, half aoForGrade)
{
    SkinLightResult result = (SkinLightResult)0;
    result.shadow = lerp(1.0h, saturate(light.shadowAttenuation), saturate(_ReceiveShadows));
    half h = saturate(dot(diffuseNormal, light.direction) * 0.5h + 0.5h);
    result.rawGrade = saturate(h * result.shadow * aoForGrade);
    result.curveGrade = SkinCurve(result.rawGrade);
    result.response = SkinResponse(result.curveGrade);
    // Artistic shadow palette: the dark entry is colored rather than subtracted away.
    // Visibility selects a shade; actual light color/distance supplies its illumination.
    result.diffuse = specular.wide.diffuse * result.response * light.color * light.distanceAttenuation;
    result.specular = SkinDirectSpecular(specular, inputData, light, result.shadow);
    return result;
}

half4 SkinFragmentLighting(InputData inputData, SurfaceData surfaceData, half3 diffuseNormal, half rawAO, float2 uv, SkinThicknessInput thickness)
{
    // Reserved for the future Rim/RimShade consumer. No additional lighting in the base version.
    SkinSpecularData specular = InitializeSkinSpecular(surfaceData, inputData, uv);
    BRDFData brdf = specular.wide;
    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surfaceData);
    half gradeAO = lerp(1.0h, rawAO, saturate(_AOToShadowStrength));
    gradeAO *= lerp(1.0h, GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV).indirectAmbientOcclusion,
        saturate(_SSAOToShadowStrength));
    Light mainLight = GetMainLight(inputData, shadowMask, ao);
    // Match Mixed Lighting's baked/realtime subtraction before accumulating diffuse.
    MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI);
    uint meshLayers = GetMeshRenderingLayer();
    SkinLightResult mainResult = EvaluateSkinLight(specular, inputData, diffuseNormal, mainLight, gradeAO);
    half3 directDiffuse = 0.0h;
    half3 directSpecular = 0.0h;
#ifdef _LIGHT_LAYERS
    if (IsMatchingLightLayer(mainLight.layerMask, meshLayers))
#endif
    {
        directDiffuse += mainResult.diffuse;
        directSpecular += mainResult.specular;
    }

#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        #ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(light.layerMask, meshLayers))
        #endif
        {
            SkinLightResult extra = EvaluateSkinLight(specular, inputData, diffuseNormal, light, gradeAO);
            directDiffuse += extra.diffuse;
            directSpecular += extra.specular;
        }
    }
    #endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        #ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(light.layerMask, meshLayers))
        #endif
        {
            SkinLightResult extra = EvaluateSkinLight(specular, inputData, diffuseNormal, light, gradeAO);
            directDiffuse += extra.diffuse;
            directSpecular += extra.specular;
        }
    LIGHT_LOOP_END
#endif
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    directDiffuse += inputData.vertexLighting * brdf.diffuse;
#endif
    half3 ambientTint = SkinResponse(SkinCurve(gradeAO));
    half3 indirectDiffuse = inputData.bakedGI * brdf.diffuse * ao.indirectAmbientOcclusion * ambientTint;
    half3 indirectSpecular = SkinIndirectSpecular(specular, inputData, ao.indirectAmbientOcclusion);

    half3 color = directDiffuse + directSpecular + indirectDiffuse + indirectSpecular;
    if (_SkinDebugMode > 0.5h)
    {
        int mode = (int)_SkinDebugMode;
        if (mode == 1) color = rawAO.xxx;
        else if (mode == 2) color = mainResult.shadow.xxx;
        else if (mode == 3) color = mainResult.rawGrade.xxx;
        else if (mode == 4) color = mainResult.curveGrade.xxx;
        else if (mode == 5) color = mainResult.response;
        else if (mode == 6) color = directDiffuse;
        else if (mode == 7) color = indirectDiffuse;
        else if (mode == 8) color = directSpecular + indirectSpecular;
        else if (mode == 9) color = directSpecular;
        else if (mode == 10) color = indirectSpecular;
        else if (mode == 11) color = specular.oilWeight.xxx;
        else if (mode == 12) color = half3(specular.wide.perceptualRoughness, specular.narrow.perceptualRoughness, 0);
    }
    return half4(color, surfaceData.alpha);
}
#endif
