#ifndef HOSHADER_EYE_FORWARD_INCLUDED
#define HOSHADER_EYE_FORWARD_INCLUDED

#include "EyeInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "../../ShaderLibrary/Environment/HoEnvironmentReflection.hlsl"
#include "SkinHoLighting.hlsl"
#include "../../ShaderLibrary/Shadow/HoThreeBandShadow.hlsl"
#include "../../ShaderLibrary/Lighting/HoAdditionalLightResponse.hlsl"

TEXTURE2D_X(_HoAOTexture);
float _HoAOAvailable;

EyeVaryings EyeForwardVertex(EyeAttributes input)
{
    EyeVaryings output = EyeVertex(input);
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    if (_ShadowMode <= 0.5 && _UseShadow > 0.5)
        output.vertexLights = VertexLighting(output.positionWS, output.normalWS);
#endif
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    return output;
}

half3 EyeDirectSpecular(BRDFData brdf, Light light, half3 normalWS, half3 viewWS, half visibility)
{
    if (_UseSpecular < 0.5) return 0.0h;
    half ndotl = saturate(dot(normalWS, light.direction));
    return HoEvaluateGGX(normalWS,viewWS,light.direction,brdf.roughness,brdf.specular)
        * (visibility * _SpecularStrength);
}

struct EyeThreeBandInputs
{
    bool enabled;
    half3 geometricNormalWS;
    half3 indLightColor;
    half facing;
    float aoVisibility;
    float strengthMask;
    float receiveMask;
    float4 color1;
    float4 color2;
    float4 color3;
};

half3 EyeThreeBandDiffuse(BRDFData brdf, Light light, half3 normalWS, float castVisibility,
    EyeThreeBandInputs threeBand)
{
    float3 coordinates = HoThreeBandCoordinates(threeBand.geometricNormalWS, normalWS, light.direction);
    float receiveVisibility = lerp(1.0, saturate(castVisibility), (_UseShadow > 0.5 ? saturate(_ReceiveShadows) : 0.0));
    return HoEvaluateThreeBandShadow(brdf.albedo, coordinates, receiveVisibility, threeBand.aoVisibility.xxx,
        light.color, threeBand.indLightColor, threeBand.facing, threeBand.strengthMask, threeBand.receiveMask,
        threeBand.color1, threeBand.color2, threeBand.color3) * 0.96h;
}

half3 EyeAdditionalLight(Light light, BRDFData brdf, half3 normalWS, half3 viewWS, EyeThreeBandInputs threeBand)
{
#if defined(_LIGHT_LAYERS)
    if (!IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer()))
        return 0.0h;
#endif
    light.color = HoAdditionalLightColor(light.color, _AdditionalLightSaturation);
    float castVisibility = light.shadowAttenuation;
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    // Vertex lighting has never contributed per-light specular.
    return EyeThreeBandDiffuse(brdf, light, normalWS, castVisibility, threeBand) * light.distanceAttenuation;
#else
    half visibility = castVisibility;
    visibility = lerp(1.0h, visibility, _UseShadow > 0.5 ? _ReceiveShadows : 0.0h);
    UNITY_BRANCH if (threeBand.enabled)
    {
        half3 diffuse = EyeThreeBandDiffuse(brdf, light, normalWS, castVisibility, threeBand)
            * light.distanceAttenuation;
        return diffuse + EyeDirectSpecular(brdf, light, normalWS, viewWS, visibility) * _AdditionalLightSpecular
            * (light.color * light.distanceAttenuation);
    }

    half diffuse = _UseShadow > 0.5 ? saturate(dot(normalWS, light.direction)) * visibility : 1.0h;
    return (brdf.diffuse * diffuse + EyeDirectSpecular(brdf, light, normalWS, viewWS, visibility) * _AdditionalLightSpecular)
        * (light.color * light.distanceAttenuation);
#endif
}

half3 EyeShade(EyeVaryings input, half facing)
{
    half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
    half3 albedo = baseSample.rgb * _BaseColor.rgb;
    half ao = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, input.uv).r;
    ao = HoAOUsesBaked(_AOSource) ? lerp(1.0h,saturate(ao),saturate(_OcclusionStrength)) : 1.0h;
    half3 geometricNormalWS = NormalizeNormalPerPixel(input.normalWS);
    half3 normalWS = EyeNormalWS(input, geometricNormalWS) * facing;
    half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    half alpha = 1.0h;
    BRDFData brdf;
    InitializeBRDFDataDirect(albedo, albedo * 0.96h, half3(0.04h, 0.04h, 0.04h),
        0.04h, 0.96h, EyeSmoothness(input.rawUV), alpha, brdf);

#if defined(HO_SKIN_SCREEN_SHADOW_RECEIVER)
    Light mainLight = HoShadowsMainLightWithoutShadow(input.positionWS);
#else
    float4 shadowCoord = 0.0;
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
    shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#endif
    Light mainLight = GetMainLight(shadowCoord, input.positionWS, unity_ProbesOcclusion);
#endif
    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
    // Share the screen sample while keeping the authored/real-time combination
    // distinct for shadow coordinates and the native indirect response.
    float realtimeAO = 1.0;
    half indirectAO = ao;
    UNITY_BRANCH if (HoAOUsesRealtime(_AOSource) && _HoAOAvailable > 0.5)
    {
        float visibility = SAMPLE_TEXTURE2D_X(_HoAOTexture, sampler_LinearClamp,
            UnityStereoTransformScreenSpaceTex(screenUV)).r;
        float contrast = _RealtimeAOContrast > 0.0 ? _RealtimeAOContrast : 1.0;
        visibility = HoAOFilter(visibility,contrast,_RealtimeAOLevel);
        float weight = saturate(_RealtimeAOStrength) * SAMPLE_TEXTURE2D(_RealtimeAOMask, sampler_RealtimeAOMask, input.uv).r;
        realtimeAO = lerp(1.0, visibility, weight);
        indirectAO = min(ao, realtimeAO);
    }

    half3 environmentSH = _UseEnvironmentLighting > 0.5 ? max(SampleSH(normalWS), 0.0h) : 0.0h;
    EyeThreeBandInputs threeBand = (EyeThreeBandInputs)0;
    threeBand.enabled = _ShadowMode > 0.5 && _UseShadow > 0.5;
    UNITY_BRANCH if (threeBand.enabled)
    {
        threeBand.geometricNormalWS = geometricNormalWS * facing;
        threeBand.indLightColor = environmentSH * _EnvironmentDiffuse;
        threeBand.facing = facing;
        threeBand.aoVisibility = HoAOCombine(_AOSource,ao.xxx,realtimeAO.xxx).x;
        threeBand.strengthMask = SAMPLE_TEXTURE2D(_ShadowStrengthMask, sampler_LinearRepeat, input.uv).r;
        threeBand.receiveMask = SAMPLE_TEXTURE2D(_ShadowReceiveMask, sampler_BaseMap, input.uv).r;
        threeBand.color1 = SAMPLE_TEXTURE2D(_ShadowColorTex, sampler_BaseMap, input.uv);
        threeBand.color2 = SAMPLE_TEXTURE2D(_Shadow2ndColorTex, sampler_BaseMap, input.uv);
        threeBand.color3 = SAMPLE_TEXTURE2D(_Shadow3rdColorTex, sampler_BaseMap, input.uv);
    }

    half3 direct = 0.0h;
#if defined(_LIGHT_LAYERS)
    if (IsMatchingLightLayer(mainLight.layerMask, GetMeshRenderingLayer()))
#endif
    {
#if defined(HO_SKIN_SCREEN_SHADOW_RECEIVER)
        half visibility = SkinHoScreenMainCast(input.positionCS, input.positionWS);
#else
        half visibility = mainLight.shadowAttenuation;
#endif
        half specularVisibility = lerp(1.0h, visibility, _UseShadow > 0.5 ? _ReceiveShadows : 0.0h);
        half3 mainDiffuse = brdf.diffuse * mainLight.color;
        UNITY_BRANCH if (_ShadowMode > 0.5)
        {
            UNITY_BRANCH if (threeBand.enabled)
            {
                float castVisibility = visibility;
                mainDiffuse = EyeThreeBandDiffuse(brdf, mainLight, normalWS, castVisibility, threeBand);
            }
        }
        else if (_UseShadow > 0.5)
        {
            half grade = dot(normalWS, mainLight.direction) * 0.5h + 0.5h;
            half3 diffuseTint = lerp(_ShadowTint.rgb, 1.0h, smoothstep(0.36h, 0.68h, grade) * specularVisibility);
            mainDiffuse = brdf.diffuse * diffuseTint * mainLight.color;
        }
        direct = (mainDiffuse + EyeDirectSpecular(brdf, mainLight, normalWS, viewWS, specularVisibility) * mainLight.color)
            * (mainLight.distanceAttenuation * _MainLightStrength);
    }

#if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
    // Keep the original half-precision accumulation order unless the group needs scaling.
    bool separateAdditional = _AdditionalLightLimit > 0.0 || _AdditionalLightStrength != 1.0;
    half3 additional = separateAdditional ? 0.0h : direct;
    #if defined(_ADDITIONAL_LIGHTS_VERTEX)
    UNITY_BRANCH if (_ShadowMode <= 0.5 && _UseShadow > 0.5)
        additional += HoAdditionalLightColor(input.vertexLights, _AdditionalLightSaturation) * brdf.diffuse;
    else
    #endif
    {
        InputData inputData = (InputData)0;
        inputData.positionWS = input.positionWS;
        inputData.normalizedScreenSpaceUV = screenUV;
        half4 shadowMask = unity_ProbesOcclusion;
        int screenLayer = SkinHoAdditionalScreenLayer(input.positionCS);
        #if USE_CLUSTER_LIGHT_LOOP
        UNITY_LOOP for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
        {
            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
            Light light = SkinHoGetAdditionalLight(lightIndex, input.positionCS, input.positionWS, shadowMask, screenLayer);
            additional += EyeAdditionalLight(light, brdf, normalWS, viewWS, threeBand);
        }
        #endif

        uint lightCount = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(lightCount)
            Light light = SkinHoGetAdditionalLight(lightIndex, input.positionCS, input.positionWS, shadowMask, screenLayer);
            additional += EyeAdditionalLight(light, brdf, normalWS, viewWS, threeBand);
        LIGHT_LOOP_END
    }
    direct = separateAdditional
        ? direct + HoLimitAdditionalLight(additional * _AdditionalLightStrength, _AdditionalLightLimit)
        : additional;
#endif

    half3 environment = environmentSH * brdf.diffuse * _EnvironmentDiffuse;
    UNITY_BRANCH if (_UseEnvironmentLighting > 0.5 && _EnvironmentReflection > 0.0h)
    {
        half3 reflection = HoEnvironmentReflection(reflect(-viewWS, normalWS), input.positionWS,
            brdf.perceptualRoughness, 1.0h, screenUV);
        half fresnel = Pow4(1.0h - saturate(dot(normalWS, viewWS)));
        environment += reflection * EnvironmentBRDFSpecular(brdf, fresnel) * _EnvironmentReflection;
    }
    return MixFog(direct + environment * indirectAO + EyeEmission(input.rawUV,albedo), input.fogFactor);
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
