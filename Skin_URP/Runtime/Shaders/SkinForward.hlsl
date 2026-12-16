#ifndef HOSHADER_SKIN_FORWARD_INCLUDED
#define HOSHADER_SKIN_FORWARD_INCLUDED

#include "SkinSurface.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "../../ShaderLibrary/Environment/HoEnvironmentReflection.hlsl"
#include "SkinHoLighting.hlsl"
#include "../../ShaderLibrary/Shadow/HoThreeBandShadow.hlsl"
#include "../../ShaderLibrary/Lighting/HoAdditionalLightResponse.hlsl"

#if defined(_SKIN_FACE_SDF)
#include "SkinFace.hlsl"
#endif

TEXTURE2D_X(_HoAOTexture);
float _HoAOAvailable;

half SkinRealtimeAO(float2 screenUV, float2 surfaceUV)
{
    UNITY_BRANCH if (!HoAOUsesRealtime(_AOSource) || _HoAOAvailable <= 0.5 || _RealtimeAOStrength <= 0.0)
        return 1.0h;

    half realtime = SAMPLE_TEXTURE2D_X(_HoAOTexture, sampler_LinearClamp,
        UnityStereoTransformScreenSpaceTex(screenUV)).r;
    half contrast = _RealtimeAOContrast > 0.0 ? _RealtimeAOContrast : 1.0;
    realtime = HoAOFilter(realtime,contrast,_RealtimeAOLevel);
    half weight = saturate(_RealtimeAOStrength) * SAMPLE_TEXTURE2D(_RealtimeAOMask,
        sampler_RealtimeAOMask, surfaceUV).r;
    return lerp(1.0h, realtime, saturate(weight));
}

SkinVaryings SkinForwardVertex(SkinAttributes input)
{
    SkinVaryings output = SkinVertex(input);
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    if (_ShadowMode <= 0.5 && _UseShadow > 0.5)
        output.vertexLights = VertexLighting(output.positionWS, output.normalWS);
#endif
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    return output;
}

half3 SkinDiffuse(half grade, half shadow)
{
    half4 ramp = half4(1, 1, 1, smoothstep(0.36h, 0.68h, grade));
    UNITY_BRANCH if (_UseRamp > 0.5)
        ramp = SAMPLE_TEXTURE2D_LOD(_RampMap, sampler_LinearClamp, float2(grade, 0.5), 0);

    return lerp(_ShadowTint.rgb * ramp.rgb, 1.0h, saturate(ramp.a * shadow));
}

half3 SkinDirectSpecular(SkinSurface surface, BRDFData brdf, Light light, half3 viewWS, half shadow)
{
    if (_UseSpecular < 0.5) return 0.0h;
    half visibility = saturate(dot(surface.normalWS, light.direction)) * shadow;
    if (visibility <= 0.0h || surface.reflectance <= 0.0h)
        return 0.0h;

    return HoEvaluateGGX(surface.normalWS,viewWS,light.direction,brdf.roughness,brdf.specular)
        * shadow * _DirectSpecularStrength;
}

struct SkinThreeBandInputs
{
    bool enabled;
    float ao;
    float3 environment;
    float faceSign;
    float strengthMask;
    float receiveMask;
    float4 color1;
    float4 color2;
    float4 color3;
};

half3 SkinThreeBandDiffuse(SkinSurface surface, Light light, float visibility, SkinThreeBandInputs band,
    float3 coordinates)
{
    float castVisibility = _ReceiveCastShadows > 0.5
        ? lerp(1.0, saturate(visibility), saturate(_ReceiveShadows)) : 1.0;
    return HoEvaluateThreeBandShadow(surface.albedo, coordinates, castVisibility,
        band.ao.xxx, light.color, band.environment, band.faceSign, band.strengthMask, band.receiveMask,
        band.color1, band.color2, band.color3) * (1.0h - surface.reflectance);
}

half3 SkinPunctual(SkinSurface surface, BRDFData brdf, Light light, half3 viewWS,
    half3 diffuseNormalWS, SkinThreeBandInputs band)
{
#if defined(_LIGHT_LAYERS)
    if (!IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer()))
        return 0.0h;
#endif
    light.color = HoAdditionalLightColor(light.color, _AdditionalLightSaturation);
    half visibility = light.shadowAttenuation;
    half shadow = lerp(1.0h, visibility, _UseShadow > 0.5 ? _ReceiveShadows : 0.0h);
    half3 specular = 0.0h;
#if !defined(_ADDITIONAL_LIGHTS_VERTEX)
    specular = SkinDirectSpecular(surface, brdf, light, viewWS, shadow) * _AdditionalLightSpecular;
#endif
    UNITY_BRANCH if (band.enabled)
    {
        float3 coordinates = HoThreeBandCoordinates(surface.geometricNormalWS, surface.normalWS, light.direction);
        return (SkinThreeBandDiffuse(surface, light, visibility, band, coordinates) + specular * light.color)
            * light.distanceAttenuation;
    }

    half diffuse = _UseShadow > 0.5 ? saturate(dot(diffuseNormalWS, light.direction)) * shadow : 1.0h;
    return (brdf.diffuse * diffuse + specular) * light.color * light.distanceAttenuation;
}

half3 SkinAdditionalLights(SkinVaryings input, SkinSurface surface, BRDFData brdf,
    half3 viewWS, half3 diffuseNormalWS, SkinThreeBandInputs band)
{
    half3 color = 0.0h;
#if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    // ThreeBand needs a light direction per band and cannot use accumulated vertex lighting.
    UNITY_BRANCH if (_ShadowMode <= 0.5 && _UseShadow > 0.5)
        return HoAdditionalLightColor(input.vertexLights, _AdditionalLightSaturation) * brdf.diffuse;
#endif
    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    half4 shadowMask = unity_ProbesOcclusion;
    int screenLayer = SkinHoAdditionalScreenLayer(input.positionCS);
    #if USE_CLUSTER_LIGHT_LOOP
    UNITY_LOOP for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light light = SkinHoGetAdditionalLight(lightIndex, input.positionCS, input.positionWS, shadowMask, screenLayer);
        color += SkinPunctual(surface, brdf, light, viewWS, diffuseNormalWS, band);
    }
    #endif

    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light light = SkinHoGetAdditionalLight(lightIndex, input.positionCS, input.positionWS, shadowMask, screenLayer);
        color += SkinPunctual(surface, brdf, light, viewWS, diffuseNormalWS, band);
    LIGHT_LOOP_END
#endif
    return color;
}

half4 SkinForwardFragment(SkinVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    half faceSign = IS_FRONT_VFACE(face, 1.0h, -1.0h);
    SkinSurface surface = SkinEvaluateSurface(input, faceSign);
    half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
    float2 surfaceUV = TRANSFORM_TEX(input.uv, _BaseMap);
    half realtimeAO = SkinRealtimeAO(screenUV, surfaceUV);
    bool nativeShadow = _ShadowMode <= 0.5;

#if defined(HO_SKIN_SCREEN_SHADOW_RECEIVER)
    Light mainLight = HoShadowsMainLightWithoutShadow(input.positionWS);
    half visibility = SkinHoScreenMainCast(input.positionCS, input.positionWS);
#else
    float4 shadowCoord = 0.0;
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#endif
    Light mainLight = GetMainLight(shadowCoord, input.positionWS, unity_ProbesOcclusion);
    half visibility = mainLight.shadowAttenuation;
#endif
    half shadow = lerp(1.0h, visibility, _UseShadow > 0.5 ? _ReceiveShadows : 0.0h);
    half grade = saturate(dot(surface.normalWS, mainLight.direction) * 0.5h + 0.5h);
    half3 diffuseNormalWS = surface.normalWS;
#if defined(_SKIN_FACE_SDF)
    SkinFaceLighting faceLighting = (SkinFaceLighting)0;
    faceLighting.geometryBlend = 1.0;
    UNITY_BRANCH if (_UseShadow > 0.5 && _UseFaceSdf == 1.0)
    {
        faceLighting = SkinEvaluateFace(input.uv, surface.normalWS, mainLight.direction, viewWS);
        grade = faceLighting.grade;
        diffuseNormalWS = faceLighting.diffuseNormalWS;
    }
#endif

    half alpha = 1.0h;
    BRDFData brdf;
    half remaining = 1.0h - surface.reflectance;
    InitializeBRDFDataDirect(surface.albedo, surface.albedo * remaining, surface.reflectance.xxx,
        surface.reflectance, remaining, surface.smoothness, alpha, brdf);

    SkinThreeBandInputs band = (SkinThreeBandInputs)0;
    band.enabled = !nativeShadow && _UseShadow > 0.5;
    UNITY_BRANCH if (band.enabled)
    {
        band.ao = HoAOCombine(_AOSource,surface.ao.xxx,realtimeAO.xxx).x;
        band.environment = _UseEnvironmentLighting > 0.5
            ? max(SampleSH(diffuseNormalWS), 0.0h) * (_EnvironmentDiffuseStrength * _IndirectStrength) : 0.0;
        band.faceSign = faceSign;
        band.strengthMask = SAMPLE_TEXTURE2D(_ShadowStrengthMask, sampler_LinearRepeat, surfaceUV).r;
        band.receiveMask = SAMPLE_TEXTURE2D(_ShadowReceiveMask, sampler_BaseMap, surfaceUV).r;
        band.color1 = SAMPLE_TEXTURE2D(_ShadowColorTex, sampler_BaseMap, surfaceUV);
        band.color2 = SAMPLE_TEXTURE2D(_Shadow2ndColorTex, sampler_BaseMap, surfaceUV);
        band.color3 = SAMPLE_TEXTURE2D(_Shadow3rdColorTex, sampler_BaseMap, surfaceUV);
    }

    half3 direct = 0.0h;
#if defined(_LIGHT_LAYERS)
    if (IsMatchingLightLayer(mainLight.layerMask, GetMeshRenderingLayer()))
#endif
    {
        bool receiveCast = _ReceiveCastShadows > 0.5;
        half3 mainDiffuse = brdf.diffuse * mainLight.color;
        UNITY_BRANCH if (nativeShadow && _UseShadow > 0.5)
        {
            half rampVisibility = 1.0h;
            UNITY_BRANCH if (receiveCast)
            {
                half receiveMask = saturate(SAMPLE_TEXTURE2D(_ShadowReceiveMask, sampler_BaseMap, surfaceUV).r);
                rampVisibility = lerp(1.0h, shadow, receiveMask);
            }
            mainDiffuse = brdf.diffuse * SkinDiffuse(grade, rampVisibility) * mainLight.color;
        }
        else if (band.enabled)
        {
            float3 coordinates = HoThreeBandCoordinates(surface.geometricNormalWS, surface.normalWS, mainLight.direction);
#if defined(_SKIN_FACE_SDF)
            coordinates = lerp(faceLighting.sdfGrade.xxx, coordinates, faceLighting.geometryBlend);
#endif
            mainDiffuse = SkinThreeBandDiffuse(surface, mainLight, visibility, band, coordinates);
        }
        direct = (mainDiffuse + SkinDirectSpecular(surface, brdf, mainLight, viewWS, shadow) * mainLight.color)
            * (mainLight.distanceAttenuation * _MainLightStrength);
    }
    direct += HoLimitAdditionalLight(
        SkinAdditionalLights(input, surface, brdf, viewWS, diffuseNormalWS, band) * _AdditionalLightStrength,
        _AdditionalLightLimit);

    half ao = surface.ao;
#if defined(_SCREEN_SPACE_OCCLUSION)
    AmbientOcclusionFactor screenAO = GetScreenSpaceAmbientOcclusion(screenUV);
    if (HoAOUsesRealtime(_AOSource))
    {
        ao = min(ao, screenAO.indirectAmbientOcclusion);
        direct *= screenAO.directAmbientOcclusion;
    }
#endif
    ao = min(ao, realtimeAO);

    half3 indirect = _UseEnvironmentLighting > 0.5
        ? max(SampleSH(diffuseNormalWS), 0.0h) * brdf.diffuse * _EnvironmentDiffuseStrength : 0.0h;
    UNITY_BRANCH if (_UseEnvironmentLighting > 0.5 && surface.reflectance > 0.0h && _EnvironmentReflectionStrength > 0.0)
    {
        half3 reflection = HoEnvironmentReflection(reflect(-viewWS, surface.normalWS),
            input.positionWS, brdf.perceptualRoughness, 1.0h, screenUV);
        half fresnel = Pow4(1.0h - saturate(dot(surface.normalWS, viewWS)));
        indirect += reflection * EnvironmentBRDFSpecular(brdf, fresnel) * _EnvironmentReflectionStrength;
    }

    return half4(MixFog(direct + indirect * (ao * _IndirectStrength) + surface.emission, input.fogFactor), 1.0h);
}

#endif
