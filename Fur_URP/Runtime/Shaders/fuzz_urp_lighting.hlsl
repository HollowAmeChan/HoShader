#ifndef HOSHADER_FUZZ_LIGHTING_INCLUDED
#define HOSHADER_FUZZ_LIGHTING_INCLUDED
#include "fuzz_urp_geometry.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

half3 FuzzNormal(FuzzVaryings input)
{
    half3 normal = NormalizeNormalPerPixel(input.normalWS);
    half3 tangent = SafeNormalize(input.tangentWS.xyz);
    half3 bitangent = cross(normal, tangent) * input.tangentWS.w;
    half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv), _NormalScale);
    return NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, half3x3(tangent, bitangent, normal)));
}

half3 FuzzDirect(BRDFData brdf, InputData inputData, Light light, half3 fiber,
    half fuzzWeight, half transmission)
{
    half3 n = inputData.normalWS;
    half3 v = inputData.viewDirectionWS;
    half3 l = light.direction;
    half nDotL = saturate(dot(n, l));
    half shadow = lerp(1.0h, saturate(light.shadowAttenuation), saturate(_ReceiveShadows));
    half attenuation = light.distanceAttenuation * shadow;
    half3 h = SafeNormalize(l + v);
    half diffuse = nDotL;
    half specular = DirectBRDFSpecular(brdf, n, l, v) * nDotL;
    half sheen = 0.0h;
    half through = 0.0h;
#if !defined(_FUZZ_LIGHTING_OFF)
    // Cylinder-like diffuse and broad longitudinal glints: artistic short-fiber approximation.
    half cylinder = sqrt(saturate(1.0h - Sq(dot(fiber, l))));
    half wrapped = saturate((dot(n, l) + 0.35h) / 1.35h);
    diffuse = lerp(nDotL, wrapped * lerp(1.0h, cylinder, 0.35h), fuzzWeight);
    float exponent = clamp(2.0 / max(brdf.perceptualRoughness * brdf.perceptualRoughness, 0.04) - 2.0, 1.0, 48.0);
    half longitudinal = sqrt(saturate(1.0h - Sq(dot(fiber, h))));
    half fiberSpecular = pow(longitudinal, exponent) * (exponent + 2.0) * (0.5 / PI);
    specular = lerp(specular, fiberSpecular * nDotL, fuzzWeight);
    sheen = _SheenStrength * fuzzWeight * Pow4(1.0h - saturate(dot(n, v))) * wrapped;
    through = transmission * fuzzWeight * Pow4(saturate(dot(-l, v))) * cylinder;
#endif
    half3 reflected = brdf.diffuse * diffuse + brdf.specular * (specular * _SpecularStrength);
    return (reflected + brdf.diffuse * (sheen + through)) * light.color * attenuation;
}

half4 FuzzFragment(FuzzVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    FuzzSample fuzz = FuzzEvaluate(input.uv, input.height);
    half coverage = fuzz.coverage;
    clip(coverage - max(_CoverageCutoff, 0.001h));
    half3 n = FuzzNormal(input);
    half3 fiber = SafeNormalize(input.fiberWS);
    // The procedural centerline tilt also drives shading, not just the coverage pattern.
    float2 uvDx = ddx(input.uv), uvDy = ddy(input.uv);
    float3 positionDx = ddx(input.positionWS), positionDy = ddy(input.positionWS);
    float determinant = uvDx.x * uvDy.y - uvDx.y * uvDy.x;
    if (abs(determinant) > 1e-10 && input.height > 0.0)
    {
        float3 surfaceU = (positionDx * uvDy.y - positionDy * uvDx.y) / determinant;
        float3 surfaceV = (positionDy * uvDx.x - positionDx * uvDy.x) / determinant;
        float localLength = max(_FurLength, 0.0) * saturate(SAMPLE_TEXTURE2D(_LengthMap, sampler_LengthMap, input.uv).r);
        fiber = SafeNormalize(fiber * localLength + surfaceU * fuzz.flowUV.x + surfaceV * fuzz.flowUV.y);
    }
    half fuzzWeight = input.height > 0.0 ? 1.0h : 0.0h;
    half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
    half3 albedo = baseSample.rgb * lerp(half3(1, 1, 1), _TipColor.rgb,
        saturate(input.height * _TipColorStrength));
    half roughness = clamp(_Roughness * SAMPLE_TEXTURE2D(_RoughnessMap, sampler_RoughnessMap, input.uv).r, 0.08h, 1.0h);
    half transmission = saturate(_Transmission * SAMPLE_TEXTURE2D(_TransmissionMap, sampler_TransmissionMap, input.uv).r);
    half localDensity = saturate(_FurDensity * SAMPLE_TEXTURE2D(_DensityMap, sampler_DensityMap, input.uv).r);
    half hasFuzz = (_EnableFuzz > 0.5 && _FurLength > 0.0 && _FurWidth > 0.0)
        ? localDensity * saturate(SAMPLE_TEXTURE2D(_LengthMap, sampler_LengthMap, input.uv).r) : 0.0h;
    half rootAO = 1.0h - saturate(_RootOcclusion) * hasFuzz * (1.0h - sqrt(saturate(input.height)));

    SurfaceData surface = (SurfaceData)0;
    surface.albedo = albedo;
    surface.alpha = coverage;
    surface.metallic = 0.0h;
    surface.smoothness = 1.0h - roughness;
    surface.occlusion = rootAO;
    surface.normalTS = half3(0, 0, 1);
    BRDFData brdf;
    InitializeBRDFData(surface, brdf);
    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.normalWS = n;
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    inputData.bakedGI = SAMPLE_GI(input.lightmapUV, SampleSH(n), n);
    inputData.shadowMask = SAMPLE_SHADOWMASK(input.lightmapUV);
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    inputData.shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#endif
    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surface);
    Light mainLight = GetMainLight(inputData, shadowMask, ao);
    MixRealtimeAndBakedGI(mainLight, n, inputData.bakedGI);
    uint layers = GetMeshRenderingLayer();
    half3 direct = 0.0h;
#ifdef _LIGHT_LAYERS
    if (IsMatchingLightLayer(mainLight.layerMask, layers))
#endif
        direct += FuzzDirect(brdf, inputData, mainLight, fiber, fuzzWeight, transmission);
#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        #ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(light.layerMask, layers))
        #endif
            direct += FuzzDirect(brdf, inputData, light, fiber, fuzzWeight, transmission);
    }
    #endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        #ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(light.layerMask, layers))
        #endif
            direct += FuzzDirect(brdf, inputData, light, fiber, fuzzWeight, transmission);
    LIGHT_LOOP_END
#elif defined(_ADDITIONAL_LIGHTS_VERTEX)
    direct += VertexLighting(input.positionWS, n) * brdf.diffuse;
#endif
    // Root darkening is an explicit artistic occlusion control, not simulated self-scattering.
    direct *= rootAO;
    half3 indirect = GlobalIllumination(brdf, inputData.bakedGI, ao.indirectAmbientOcclusion,
        input.positionWS, n, inputData.viewDirectionWS);
    half3 color = direct + indirect;
    int debug = (int)_DebugMode;
    if (debug == 1) color = saturate(SAMPLE_TEXTURE2D(_DensityMap, sampler_DensityMap, input.uv).r * _FurDensity).xxx;
    else if (debug == 2) color = SAMPLE_TEXTURE2D(_LengthMap, sampler_LengthMap, input.uv).rrr;
    else if (debug == 3) color = fiber * 0.5h + 0.5h;
    else if (debug == 4) color = input.height.xxx;
    else if (debug == 5) color = roughness.xxx;
    else if (debug == 6) color = transmission.xxx;
    else if (debug == 7) color = direct;
    else if (debug == 8) color = indirect;
    if (debug == 0) color = MixFog(color, input.fog);
    return half4(color, coverage);
}
#endif
