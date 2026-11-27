#ifndef HOSHADER_SKIN_LIGHTING_INCLUDED
#define HOSHADER_SKIN_LIGHTING_INCLUDED

#include "skin_urp_specular.hlsl"
#include "skin_urp_rim.hlsl"
#include "../../ShaderLibrary/Environment/HoEnvironmentReflection.hlsl"
#include "../../ShaderLibrary/Shadow/HoThreeBandShadow.hlsl"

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
    half3 response = SAMPLE_TEXTURE2D_LOD(_SkinResponseLUT, sampler_LinearClamp,
        SkinLutUV(float2(grade, weight), _SkinResponseLutSize), 0).rgb;
    #ifndef UNITY_COLORSPACE_GAMMA
        if (_SkinResponseManualSRGB > 0.5h) response = SRGBToLinear(response);
    #endif
    return response;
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
    Light light, half aoForGrade, float2 uv, half3 geometricNormal, half3 albedo, half publicAO)
{
    SkinLightResult result = (SkinLightResult)0;
    result.shadow = lerp(1.0h, saturate(light.shadowAttenuation), saturate(_ReceiveShadows));
    if (_UseShadow < 0.5)
    {
        result.rawGrade = result.curveGrade = 1.0h;
        result.response = 1.0h;
        result.diffuse = specular.wide.diffuse * light.color * light.distanceAttenuation;
        result.specular = SkinDirectSpecular(specular,inputData,light,1.0h);
        return result;
    }
    if (_ShadowMode > 0.5h)
    {
        float3 coordinates = HoThreeBandCoordinates(geometricNormal,inputData.normalWS,light.direction);
        float receiveMask = SAMPLE_TEXTURE2D(_ShadowReceiveMask,sampler_LinearRepeat,uv).r;
        result.rawGrade = coordinates.x * lerp(1.0,result.shadow,_ShadowReceive * receiveMask)
            * lerp(1.0,publicAO,_ShadowAOInfluence);
        result.curveGrade = HoThreeBandToon(result.rawGrade,_ShadowBorder,_ShadowBlur,0.0);
        result.response = HoEvaluateThreeBandShadow(albedo,coordinates,result.shadow,
            publicAO.xxx,light.color,inputData.bakedGI,1.0,
            SAMPLE_TEXTURE2D(_ShadowStrengthMask,sampler_LinearRepeat,uv).r,receiveMask,
            SAMPLE_TEXTURE2D(_ShadowColorTex,sampler_LinearRepeat,uv),
            SAMPLE_TEXTURE2D(_Shadow2ndColorTex,sampler_LinearRepeat,uv),
            SAMPLE_TEXTURE2D(_Shadow3rdColorTex,sampler_LinearRepeat,uv));
        result.diffuse = result.response * (1.0h-specular.wide.reflectivity) * light.distanceAttenuation;
        // Native specular, reflection, thickness and Rim paths do not become toon lobes.
        result.specular = SkinDirectSpecular(specular,inputData,light,result.shadow);
        return result;
    }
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

half4 SkinFragmentLighting(InputData inputData, SurfaceData surfaceData, half3 diffuseNormal, half rawAO, float2 uv, SkinThicknessInput thickness, half3 geometricNormal)
{
#if defined(_SKIN_RIM)
    SkinRimData rim = InitializeSkinRim(inputData, geometricNormal, surfaceData.albedo, uv, thickness);
    half3 rimLight = SkinUnlitRim(rim);
#endif
#if defined(_SKIN_RIMSHADE)
    half rimShade = SkinRimShadeFactor(inputData, geometricNormal, uv, thickness);
#endif
    SkinSpecularData specular = InitializeSkinSpecular(surfaceData, inputData, uv);
    BRDFData brdf = specular.wide;
    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surfaceData);
    if (!HoAOUsesRealtime(_AOSource))
    {
        ao.directAmbientOcclusion = 1.0h;
        ao.indirectAmbientOcclusion = surfaceData.occlusion;
    }
    half gradeAO = lerp(1.0h, rawAO, saturate(_AOToShadowStrength));
    gradeAO *= lerp(1.0h, GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV).indirectAmbientOcclusion,
        saturate(_SSAOToShadowStrength) * (HoAOUsesRealtime(_AOSource) ? 1.0 : 0.0));
    Light mainLight = GetMainLight(inputData, shadowMask, ao);
    // Match Mixed Lighting's baked/realtime subtraction before accumulating diffuse.
    MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI);
    uint meshLayers = GetMeshRenderingLayer();
    SkinLightResult mainResult = EvaluateSkinLight(specular,inputData,diffuseNormal,mainLight,gradeAO,uv,geometricNormal,surfaceData.albedo,ao.indirectAmbientOcclusion);
    half3 directDiffuse = 0.0h;
    half3 directSpecular = 0.0h;
#ifdef _LIGHT_LAYERS
    if (IsMatchingLightLayer(mainLight.layerMask, meshLayers))
#endif
    {
        directDiffuse += mainResult.diffuse;
        directSpecular += mainResult.specular;
        #if defined(_SKIN_RIM)
        rimLight += SkinRimLight(rim, mainLight);
        #endif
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
            SkinLightResult extra = EvaluateSkinLight(specular,inputData,diffuseNormal,light,gradeAO,uv,geometricNormal,surfaceData.albedo,ao.indirectAmbientOcclusion);
            directDiffuse += extra.diffuse;
            directSpecular += extra.specular;
            #if defined(_SKIN_RIM)
            rimLight += SkinRimLight(rim, light);
            #endif
        }
    }
    #endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        #ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(light.layerMask, meshLayers))
        #endif
        {
            SkinLightResult extra = EvaluateSkinLight(specular,inputData,diffuseNormal,light,gradeAO,uv,geometricNormal,surfaceData.albedo,ao.indirectAmbientOcclusion);
            directDiffuse += extra.diffuse;
            directSpecular += extra.specular;
            #if defined(_SKIN_RIM)
            rimLight += SkinRimLight(rim, light);
            #endif
        }
    LIGHT_LOOP_END
#endif
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    if (_ShadowMode > 0.5h || _UseShadow < 0.5h)
    {
        // Preserve the native vertex path when disabled. The banded variant needs
        // each light direction before aggregation and still contributes diffuse only.
        uint vertexLightCount = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(vertexLightCount)
            Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
            #ifdef _LIGHT_LAYERS
            if (IsMatchingLightLayer(light.layerMask, meshLayers))
            #endif
            {
                SkinLightResult extra = EvaluateSkinLight(specular,inputData,diffuseNormal,light,gradeAO,uv,geometricNormal,surfaceData.albedo,ao.indirectAmbientOcclusion);
                directDiffuse += extra.diffuse;
            }
        LIGHT_LOOP_END
    }
    else
        directDiffuse += inputData.vertexLighting * brdf.diffuse;
#endif
    half3 ambientTint = 1.0h;
    if (_ShadowMode <= 0.5h && _UseShadow > 0.5h)
    {
        ambientTint = SkinResponse(SkinCurve(gradeAO));
    }
    half3 indirectDiffuse = _UseEnvironmentLighting > 0.5
        ? inputData.bakedGI * brdf.diffuse * ao.indirectAmbientOcclusion * ambientTint * _EnvironmentDiffuseStrength : 0.0;
    half3 indirectSpecular = _UseEnvironmentLighting > 0.5
        ? SkinIndirectSpecular(specular, inputData, ao.indirectAmbientOcclusion) * _EnvironmentReflectionStrength : 0.0;

    half3 diffuseColor = directDiffuse + indirectDiffuse;
#if defined(_SKIN_RIMSHADE)
    diffuseColor *= lerp(half3(1, 1, 1), saturate(_RimShadeColor.rgb), rimShade);
#endif
    half3 color = diffuseColor + directSpecular + indirectSpecular;
#if defined(_SKIN_RIM)
    color += rimLight;
#endif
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
        else if (mode == 13)
        {
            color = 0;
            #if defined(_SKIN_RIM)
            color = rimLight;
            #endif
        }
        else if (mode == 14)
        {
            color = 0;
            #if defined(_SKIN_RIMSHADE)
            color = rimShade.xxx;
            #endif
        }
    }
    return half4(color, surfaceData.alpha);
}
#endif
