#ifndef HOSHADER_SKIN_LIGHTING_INCLUDED
#define HOSHADER_SKIN_LIGHTING_INCLUDED

// These LUTs are artistic diffuse responses, not a physical diffusion profile.
float2 SkinLutUV(float2 coordinate, float4 texelSize)
{
    return (0.5 + saturate(coordinate) * max(texelSize.zw - 1.0, 0.0)) * texelSize.xy;
}

half SkinCurve(half grade)
{
    if (grade <= 0.0h) return 0.0h;
    if (grade >= 1.0h) return 1.0h;
    if (_HasShadowCurveLUT < 0.5h) return grade;
    return saturate(SAMPLE_TEXTURE2D_LOD(_ShadowCurveLUT, sampler_LinearClamp,
        SkinLutUV(float2(grade, 0.0), _ShadowCurveLutSize), 0).r);
}

half3 SkinResponse(half grade)
{
    half weight = saturate(_SkinResponseWeight);
    if (_HasSkinResponseLUT < 0.5h)
    {
        half brightness = lerp(grade, smoothstep(0.0h, 1.0h, grade), weight * 0.65h);
        half warm = sin(grade * PI) * weight;
        return brightness * half3(1.0h + warm * 0.18h, 1.0h - warm * 0.10h, 1.0h - warm * 0.20h);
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

SkinLightResult EvaluateSkinLight(BRDFData brdf, InputData inputData, half3 diffuseNormal,
    Light light, half aoForGrade, half3 darkResponse)
{
    SkinLightResult result = (SkinLightResult)0;
    result.shadow = lerp(1.0h, saturate(light.shadowAttenuation), saturate(_ReceiveShadows));
    half h = saturate(dot(diffuseNormal, light.direction) * 0.5h + 0.5h);
    result.rawGrade = saturate(h * result.shadow * aoForGrade);
    result.curveGrade = SkinCurve(result.rawGrade);
    result.response = SkinResponse(result.curveGrade);
    // The darkest palette entry is an ambient tint, never a per-light energy floor.
    half3 directResponse = max(result.response - darkResponse, 0.0h);
    result.diffuse = brdf.diffuse * directResponse * light.color * light.distanceAttenuation;
    // A palette with a lifted black endpoint must still not light a fully occluded surface.
    if (result.shadow <= 0.0h || aoForGrade <= 0.0h) result.diffuse = 0.0h;
    half nl = saturate(dot(inputData.normalWS, light.direction));
    result.specular = brdf.specular * DirectBRDFSpecular(brdf, inputData.normalWS,
        light.direction, inputData.viewDirectionWS) * light.color *
        (nl * light.distanceAttenuation * result.shadow);
    return result;
}

half4 SkinFragmentLighting(InputData inputData, SurfaceData surfaceData, half3 diffuseNormal, half rawAO)
{
    BRDFData brdf;
    InitializeBRDFData(surfaceData, brdf);
    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surfaceData);
    half gradeAO = lerp(1.0h, rawAO, saturate(_AOToShadowStrength));
    gradeAO *= lerp(1.0h, GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV).indirectAmbientOcclusion,
        saturate(_SSAOToShadowStrength));
    Light mainLight = GetMainLight(inputData, shadowMask, ao);
    // Match Mixed Lighting's baked/realtime subtraction before accumulating diffuse.
    MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI);
    uint meshLayers = GetMeshRenderingLayer();
    half3 darkResponse = SkinResponse(0.0h);
    SkinLightResult mainResult = EvaluateSkinLight(brdf, inputData, diffuseNormal, mainLight, gradeAO, darkResponse);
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
            SkinLightResult extra = EvaluateSkinLight(brdf, inputData, diffuseNormal, light, gradeAO, darkResponse);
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
            SkinLightResult extra = EvaluateSkinLight(brdf, inputData, diffuseNormal, light, gradeAO, darkResponse);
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
    const BRDFData noCoat = (BRDFData)0;
    half3 indirectSpecular = GlobalIllumination(brdf, noCoat, 0.0h, half3(0, 0, 0),
        ao.indirectAmbientOcclusion, inputData.positionWS, inputData.normalWS,
        inputData.viewDirectionWS, inputData.normalizedScreenSpaceUV);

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
    }
    return half4(color, surfaceData.alpha);
}
#endif
