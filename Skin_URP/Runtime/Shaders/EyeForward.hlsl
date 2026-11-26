#ifndef HOSHADER_EYE_FORWARD_INCLUDED
#define HOSHADER_EYE_FORWARD_INCLUDED

#include "EyeInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "SkinHoLighting.hlsl"
#include "HoShadowResponse.hlsl"

TEXTURE2D_X(_HoAOTexture);
float _HoAOAvailable;

EyeVaryings EyeForwardVertex(EyeAttributes input)
{
    EyeVaryings output = EyeVertex(input);
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    output.vertexLights = VertexLighting(output.positionWS, output.normalWS);
#endif
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    return output;
}

half3 EyeDirectSpecular(BRDFData brdf, Light light, half3 normalWS, half3 viewWS, half visibility)
{
    half ndotl = saturate(dot(normalWS, light.direction));
    return brdf.specular * DirectBRDFSpecular(brdf, normalWS, light.direction, viewWS)
        * (ndotl * visibility * _SpecularStrength);
}

half3 EyeAdditionalLight(Light light, BRDFData brdf, half3 normalWS, half3 viewWS,
    float3 positionWS, uint sourceLightIndex)
{
#if defined(_LIGHT_LAYERS)
    if (!IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer()))
        return 0.0h;
#endif
    half visibility = SkinHoResolveAdditionalShadow(sourceLightIndex, positionWS, light.shadowAttenuation);
    visibility = lerp(1.0h, visibility, _ReceiveShadows);
    half diffuse = saturate(dot(normalWS, light.direction)) * visibility;
    return (brdf.diffuse * diffuse + EyeDirectSpecular(brdf, light, normalWS, viewWS, visibility))
        * (light.color * light.distanceAttenuation);
}

half3 EyeShade(EyeVaryings input, half facing)
{
    half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
    half3 albedo = baseSample.rgb * _BaseColor.rgb;
    half ao = _OcclusionSource > 0.5 ? baseSample.a
        : SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, input.uv).r;
    ao = lerp(1.0h, ao, saturate(_OcclusionStrength));
    half3 normalWS = EyeNormalWS(input, NormalizeNormalPerPixel(input.normalWS)) * facing;
    half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    half alpha = 1.0h;
    BRDFData brdf;
    InitializeBRDFDataDirect(albedo, albedo * 0.96h, half3(0.04h, 0.04h, 0.04h),
        0.04h, 0.96h, EyeSmoothness(input.rawUV), alpha, brdf);

    float4 shadowCoord = 0.0;
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
    shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#endif
    Light mainLight = GetMainLight(shadowCoord);
    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
    half3 direct = 0.0h;
#if defined(_LIGHT_LAYERS)
    if (IsMatchingLightLayer(mainLight.layerMask, GetMeshRenderingLayer()))
#endif
    {
        half visibility = SkinHoResolveMainShadow(input.positionWS, mainLight.shadowAttenuation);
        half specularVisibility = lerp(1.0h, visibility, _ReceiveShadows);
        half grade = dot(normalWS, mainLight.direction) * 0.5h + 0.5h;
        half3 diffuseTint = lerp(_ShadowTint.rgb, 1.0h, smoothstep(0.36h, 0.68h, grade) * specularVisibility);
        half3 mainDiffuse = brdf.diffuse * diffuseTint * mainLight.color;
        UNITY_BRANCH if (_ShadowResponseMode > 0.5)
        {
            float rawAO = 1.0;
            UNITY_BRANCH if (_HoAOAvailable > 0.5)
                rawAO = SAMPLE_TEXTURE2D_X(_HoAOTexture, sampler_LinearClamp,
                    UnityStereoTransformScreenSpaceTex(screenUV)).r;
            float3 responseAO = HoShadowResponseAO(sampler_BaseMap, input.uv, _HoAOAvailable, rawAO);
            float responseVisibility = visibility;
#if !defined(_SKIN_HO_CAST_SHADOWS)
            responseVisibility = SkinHoResolveShadowResponseMainShadow(input.positionWS, mainLight.shadowAttenuation);
#endif
            mainDiffuse = HoShadowResponseEvaluate(TEXTURE2D_ARGS(_ShadowRamp, sampler_LinearClamp), _ShadowRamp_TexelSize,
                sampler_BaseMap, input.uv, albedo, NormalizeNormalPerPixel(input.normalWS) * facing, normalWS,
                mainLight.direction, responseVisibility, responseAO, mainLight.color,
                max(SampleSH(normalWS), 0.0h) * _EnvironmentDiffuse, facing) * 0.96h;
        }
        direct = (mainDiffuse + EyeDirectSpecular(brdf, mainLight, normalWS, viewWS, specularVisibility) * mainLight.color)
            * (mainLight.distanceAttenuation * _MainLightStrength);
    }

#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.normalizedScreenSpaceUV = screenUV;
    half4 shadowMask = 1.0h;
    #if USE_CLUSTER_LIGHT_LOOP
    UNITY_LOOP for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
        direct += EyeAdditionalLight(light, brdf, normalWS, viewWS, input.positionWS, lightIndex);
    }
    #endif

    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
        uint sourceLightIndex = lightIndex;
        #if !USE_CLUSTER_LIGHT_LOOP && defined(_SKIN_HO_CAST_SHADOWS)
        sourceLightIndex = GetPerObjectLightIndex(lightIndex);
        #endif
        direct += EyeAdditionalLight(light, brdf, normalWS, viewWS, input.positionWS, sourceLightIndex);
    LIGHT_LOOP_END
#elif defined(_ADDITIONAL_LIGHTS_VERTEX)
    direct += input.vertexLights * brdf.diffuse;
#endif

    // Ho screen-space visibility affects this native indirect response only.
    // Missing HoAO is neutral even with non-default remap controls.
    UNITY_BRANCH if (_HoAOAvailable > 0.5)
    {
        float visibility = SAMPLE_TEXTURE2D_X(_HoAOTexture, sampler_LinearClamp,
            UnityStereoTransformScreenSpaceTex(screenUV)).r;
        float contrast = _RealtimeAOContrast > 0.0 ? _RealtimeAOContrast : 1.0;
        visibility = saturate((visibility - 0.5) * contrast + 0.5 - _RealtimeAOLevel);
        float weight = saturate(_RealtimeAOStrength) * SAMPLE_TEXTURE2D(_RealtimeAOMask, sampler_RealtimeAOMask, input.uv).r;
        ao = min(ao, lerp(1.0, visibility, weight));
    }

    half3 environment = max(SampleSH(normalWS), 0.0h) * brdf.diffuse * _EnvironmentDiffuse;
    UNITY_BRANCH if (_EnvironmentReflection > 0.0h)
    {
        half3 reflection = GlossyEnvironmentReflection(reflect(-viewWS, normalWS), input.positionWS,
            brdf.perceptualRoughness, 1.0h, screenUV);
        half fresnel = Pow4(1.0h - saturate(dot(normalWS, viewWS)));
        environment += reflection * EnvironmentBRDFSpecular(brdf, fresnel) * _EnvironmentReflection;
    }
    return MixFog(direct + environment * ao + EyeEmission(input.rawUV,albedo), input.fogFactor);
}

half4 EyeForwardFragment(EyeVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    half alpha = EyeDisplayAlpha(input.uv, true);
    half3 color = EyeShade(input, IS_FRONT_VFACE(face, 1.0h, -1.0h));
    return half4(_SurfaceMode >= 1.5 ? color * alpha : color, alpha);
}

#endif
