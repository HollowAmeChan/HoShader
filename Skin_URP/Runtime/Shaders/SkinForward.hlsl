#ifndef HOSHADER_SKIN_FORWARD_INCLUDED
#define HOSHADER_SKIN_FORWARD_INCLUDED

#include "SkinSurface.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "SkinHoLighting.hlsl"
#include "HoShadowResponse.hlsl"

#if defined(_SKIN_FACE_SDF)
#include "SkinFace.hlsl"
#endif

TEXTURE2D_X(_HoAOTexture);
float _HoAOAvailable;

SkinVaryings SkinForwardVertex(SkinAttributes input)
{
    SkinVaryings output = SkinVertex(input);
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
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
    half visibility = saturate(dot(surface.normalWS, light.direction)) * shadow;
    if (visibility <= 0.0h || surface.reflectance <= 0.0h)
        return 0.0h;

    return brdf.specular * DirectBRDFSpecular(brdf, surface.normalWS, light.direction, viewWS)
        * visibility * _DirectSpecularStrength;
}

half3 SkinPunctual(SkinSurface surface, BRDFData brdf, Light light, half3 viewWS,
    half3 diffuseNormalWS, uint sourceLightIndex, float3 positionWS)
{
#if defined(_LIGHT_LAYERS)
    if (!IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer()))
        return 0.0h;
#endif
    half visibility = SkinHoResolveAdditionalShadow(sourceLightIndex, positionWS, light.shadowAttenuation);
    half shadow = lerp(1.0h, visibility, _ReceiveShadows);
    half diffuse = saturate(dot(diffuseNormalWS, light.direction)) * shadow;
    return (brdf.diffuse * diffuse + SkinDirectSpecular(surface, brdf, light, viewWS, shadow))
        * light.color * light.distanceAttenuation;
}

half3 SkinAdditionalLights(SkinVaryings input, SkinSurface surface, BRDFData brdf,
    half3 viewWS, half3 diffuseNormalWS)
{
    half3 color = 0.0h;
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    half4 shadowMask = 1.0h;
    #if USE_CLUSTER_LIGHT_LOOP
    UNITY_LOOP for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
        color += SkinPunctual(surface, brdf, light, viewWS, diffuseNormalWS, lightIndex, input.positionWS);
    }
    #endif

    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
        uint sourceLightIndex = lightIndex;
        #if !USE_CLUSTER_LIGHT_LOOP && defined(_SKIN_HO_CAST_SHADOWS)
        sourceLightIndex = GetPerObjectLightIndex(lightIndex);
        #endif
        color += SkinPunctual(surface, brdf, light, viewWS, diffuseNormalWS, sourceLightIndex, input.positionWS);
    LIGHT_LOOP_END
#elif defined(_ADDITIONAL_LIGHTS_VERTEX)
    color = input.vertexLights * brdf.diffuse;
#endif
    return color;
}

half4 SkinForwardFragment(SkinVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    SkinSurface surface = SkinEvaluateSurface(input, IS_FRONT_VFACE(face, 1.0h, -1.0h));
    half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);

    float4 shadowCoord = 0.0;
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#endif
    Light mainLight = GetMainLight(shadowCoord);
    half visibility = SkinHoResolveMainShadow(input.positionWS, mainLight.shadowAttenuation);
    half shadow = lerp(1.0h, visibility, _ReceiveShadows);
    half grade = saturate(dot(surface.normalWS, mainLight.direction) * 0.5h + 0.5h);
    half3 diffuseNormalWS = surface.normalWS;
#if defined(_SKIN_FACE_SDF)
    SkinFaceLighting faceLighting = SkinEvaluateFace(input.uv, surface.normalWS, mainLight.direction, viewWS);
    grade = faceLighting.grade;
    diffuseNormalWS = faceLighting.diffuseNormalWS;
#endif

    half alpha = 1.0h;
    BRDFData brdf;
    half remaining = 1.0h - surface.reflectance;
    InitializeBRDFDataDirect(surface.albedo, surface.albedo * remaining, surface.reflectance.xxx,
        surface.reflectance, remaining, surface.smoothness, alpha, brdf);

    half3 direct = 0.0h;
#if defined(_LIGHT_LAYERS)
    if (IsMatchingLightLayer(mainLight.layerMask, GetMeshRenderingLayer()))
#endif
    {
        float2 surfaceUV = TRANSFORM_TEX(input.uv, _BaseMap);
        bool receiveCast = _ReceiveCastShadows > 0.5;
        half3 mainDiffuse;
        UNITY_BRANCH if (_ShadowResponseMode > 0.5)
        {
            float rawAO = 1.0;
            UNITY_BRANCH if (_HoAOAvailable > 0.5)
                rawAO = SAMPLE_TEXTURE2D_X(_HoAOTexture, sampler_LinearClamp,
                    UnityStereoTransformScreenSpaceTex(screenUV)).r;
            float3 responseAO = HoShadowResponseAO(sampler_BaseMap, surfaceUV, _HoAOAvailable, rawAO);
            float responseVisibility = 1.0;
            UNITY_BRANCH if (receiveCast)
            {
#if defined(_SKIN_HO_CAST_SHADOWS)
                responseVisibility = visibility;
#else
                responseVisibility = SkinHoResolveShadowResponseMainShadow(input.positionWS, mainLight.shadowAttenuation);
#endif
            }
            // The layered response samples the migrated receive mask once, per lane.
            mainDiffuse = HoShadowResponseEvaluate(TEXTURE2D_ARGS(_RampMap, sampler_LinearClamp), _RampMap_TexelSize,
                sampler_BaseMap, surfaceUV, surface.albedo, surface.geometricNormalWS, surface.normalWS,
                mainLight.direction, responseVisibility, responseAO, mainLight.color,
                max(SampleSH(diffuseNormalWS), 0.0h) * (_EnvironmentDiffuseStrength * _IndirectStrength),
                IS_FRONT_VFACE(face, 1.0h, -1.0h)) * remaining;
        }
        else
        {
            half rampVisibility = 1.0h;
            UNITY_BRANCH if (receiveCast)
            {
                half receiveMask = saturate(SAMPLE_TEXTURE2D(_ShadowResponseReceiveMask, sampler_BaseMap, surfaceUV).r);
                rampVisibility = lerp(1.0h, shadow, receiveMask);
            }
            mainDiffuse = brdf.diffuse * SkinDiffuse(grade, rampVisibility) * mainLight.color;
        }
        direct = (mainDiffuse + SkinDirectSpecular(surface, brdf, mainLight, viewWS, shadow) * mainLight.color)
            * (mainLight.distanceAttenuation * _MainLightStrength);
    }
    direct += SkinAdditionalLights(input, surface, brdf, viewWS, diffuseNormalWS);

    half ao = surface.ao;
#if defined(_SCREEN_SPACE_OCCLUSION)
    AmbientOcclusionFactor screenAO = GetScreenSpaceAmbientOcclusion(screenUV);
    ao = min(ao, screenAO.indirectAmbientOcclusion);
    direct *= screenAO.directAmbientOcclusion;
#endif
    UNITY_BRANCH if (_HoAOAvailable > 0.5 && _RealtimeAOStrength > 0.0)
    {
        half realtime = SAMPLE_TEXTURE2D_X(_HoAOTexture, sampler_LinearClamp,
            UnityStereoTransformScreenSpaceTex(screenUV)).r;
        half contrast = _RealtimeAOContrast > 0.0 ? _RealtimeAOContrast : 1.0;
        realtime = saturate((realtime - 0.5h) * contrast + 0.5h - _RealtimeAOLevel);
        half weight = saturate(_RealtimeAOStrength) * SAMPLE_TEXTURE2D(_RealtimeAOMask,
            sampler_RealtimeAOMask, TRANSFORM_TEX(input.uv, _BaseMap)).r;
        ao = min(ao, lerp(1.0h, realtime, saturate(weight)));
    }

    half3 indirect = max(SampleSH(diffuseNormalWS), 0.0h) * brdf.diffuse * _EnvironmentDiffuseStrength;
    UNITY_BRANCH if (surface.reflectance > 0.0h && _EnvironmentReflectionStrength > 0.0)
    {
        half3 reflection = GlossyEnvironmentReflection(reflect(-viewWS, surface.normalWS),
            input.positionWS, brdf.perceptualRoughness, 1.0h, screenUV);
        half fresnel = Pow4(1.0h - saturate(dot(surface.normalWS, viewWS)));
        indirect += reflection * EnvironmentBRDFSpecular(brdf, fresnel) * _EnvironmentReflectionStrength;
    }

    return half4(MixFog(direct + indirect * (ao * _IndirectStrength) + surface.emission, input.fogFactor), 1.0h);
}

#endif
