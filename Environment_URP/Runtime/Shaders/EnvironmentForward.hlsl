#ifndef HO_ENVIRONMENT_FORWARD_INCLUDED
#define HO_ENVIRONMENT_FORWARD_INCLUDED

#include "EnvironmentBRDF.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "../../ShaderLibrary/Environment/HoEnvironmentReflection.hlsl"
#include "EnvironmentLightingHooks.hlsl"
#include "../../ShaderLibrary/Shadow/HoThreeBandShadow.hlsl"
#if defined(_ENVIRONMENT_BACKLIGHT)
#include "EnvironmentBacklight.hlsl"
#endif
#if defined(_ENVIRONMENT_RIM)
#include "EnvironmentRim.hlsl"
#endif

#if defined(LOD_FADE_CROSSFADE)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

#if defined(_ENVIRONMENT_DIFFUSE_LIMIT) || defined(_ENVIRONMENT_DIFFUSE_AO)
#define ENVIRONMENT_SPLIT_DIFFUSE
#endif

struct EnvironmentForwardAttributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 staticLightmapUV : TEXCOORD1;
    float2 dynamicLightmapUV : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct EnvironmentForwardVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3 normalWS : TEXCOORD2;
#if defined(_NORMALMAP)
    half4 tangentWS : TEXCOORD3;
#endif
    half4 fogAndVertexLight : TEXCOORD4;
#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    float4 shadowCoord : TEXCOORD5;
#endif
    DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 6);
#if defined(DYNAMICLIGHTMAP_ON)
    float2 dynamicLightmapUV : TEXCOORD7;
#endif
#if defined(USE_APV_PROBE_OCCLUSION)
    float4 probeOcclusion : TEXCOORD8;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

EnvironmentForwardVaryings EnvironmentForwardVertex(EnvironmentForwardAttributes input)
{
    EnvironmentForwardVaryings output = (EnvironmentForwardVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs position = GetVertexPositionInputs(input.positionOS);
    VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    output.positionCS = position.positionCS;
    output.positionWS = position.positionWS;
    output.normalWS = normal.normalWS;
    output.uv = input.uv;

#if defined(_NORMALMAP)
    output.tangentWS = half4(normal.tangentWS, input.tangentOS.w * GetOddNegativeScale());
#endif
#if !defined(_FOG_FRAGMENT)
    output.fogAndVertexLight.x = ComputeFogFactor(position.positionCS.z);
#endif
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    output.fogAndVertexLight.yzw = VertexLighting(position.positionWS, normal.normalWS);
#endif
#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    output.shadowCoord = GetShadowCoord(position);
#endif

    OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
#if defined(DYNAMICLIGHTMAP_ON)
    output.dynamicLightmapUV = input.dynamicLightmapUV * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
#endif
    OUTPUT_SH4(position.positionWS, normal.normalWS, GetWorldSpaceNormalizeViewDir(position.positionWS),
        output.vertexSH, output.probeOcclusion);
    return output;
}

InputData MakeEnvironmentInputData(EnvironmentForwardVaryings input, half3 normalTS, half faceSign)
{
    InputData data = (InputData)0;
    data.positionWS = input.positionWS;
    data.positionCS = input.positionCS;
    half4 tangentWS = 0.0h;
#if defined(_NORMALMAP)
    tangentWS = input.tangentWS;
    data.tangentToWorld = half3x3(tangentWS.xyz, tangentWS.w * cross(input.normalWS, tangentWS.xyz), input.normalWS);
#endif
    data.normalWS = GetEnvironmentNormalWS(input.normalWS, tangentWS, normalTS, faceSign);
    data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    data.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogAndVertexLight.x);
    data.vertexLighting = input.fogAndVertexLight.yzw;

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    data.shadowCoord = input.shadowCoord;
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    data.shadowCoord = TransformWorldToShadowCoord(data.positionWS);
#endif

#if defined(_SCREEN_SPACE_IRRADIANCE)
    data.bakedGI = SAMPLE_GI(_ScreenSpaceIrradiance, input.positionCS.xy);
#elif defined(DYNAMICLIGHTMAP_ON)
    data.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, data.normalWS);
    data.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
#elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
    data.bakedGI = SAMPLE_GI(input.vertexSH, GetAbsolutePositionWS(data.positionWS), data.normalWS,
        data.viewDirectionWS, input.positionCS.xy, input.probeOcclusion, data.shadowMask);
#else
    data.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, data.normalWS);
    data.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
#endif

#if defined(DEBUG_DISPLAY)
    #if defined(DYNAMICLIGHTMAP_ON)
    data.dynamicLightmapUV = input.dynamicLightmapUV;
    #endif
    #if defined(LIGHTMAP_ON)
    data.staticLightmapUV = input.staticLightmapUV;
    #else
    data.vertexSH = input.vertexSH;
    #endif
    #if defined(USE_APV_PROBE_OCCLUSION)
    data.probeOcclusion = input.probeOcclusion;
    #endif
    SETUP_DEBUG_TEXTURE_DATA(data, input.uv);
#endif
    return data;
}

struct EnvironmentShadowInputs
{
    float3 originalNormal;
    float3 ao;
    float faceSign;
    float strengthMask;
    float receiveMask;
    float4 color1;
    float4 color2;
    float4 color3;
};

EnvironmentShadowInputs BuildEnvironmentShadowInputs(EnvironmentSurface surface, InputData data,
    float3 meshNormal, float faceSign, float2 rawUV, AmbientOcclusionFactor ao)
{
    EnvironmentShadowInputs result = (EnvironmentShadowInputs)0;
    if (_UseShadow < 0.5) return result;
    float2 uv = TRANSFORM_TEX(rawUV, _BaseMap);
    result.originalNormal = NormalizeNormalPerPixel(meshNormal) * (_FlipNormal > 0.5 ? faceSign : 1.0);
    result.faceSign = faceSign;
    result.ao = min(surface.occlusion, ao.indirectAmbientOcclusion.xxx);
    if (HoAOUsesRealtime(_AOSource) && _HoAOAvailable > 0.5)
    {
        float visibility = SAMPLE_TEXTURE2D_X(_HoAOTexture, sampler_LinearClamp,
            UnityStereoTransformScreenSpaceTex(data.normalizedScreenSpaceUV)).r;
        if (_RealtimeAODiffuse > 0.5)
            visibility = saturate((visibility - 0.5) * (_RealtimeAOContrast > 0 ? _RealtimeAOContrast : 1) + 0.5 - _RealtimeAOLevel);
        result.ao = min(result.ao, lerp(1.0, visibility, saturate(_RealtimeAOStrength)));
    }
    result.strengthMask = SAMPLE_TEXTURE2D(_ShadowStrengthMask,sampler_BaseMap,uv).r;
    result.receiveMask = SAMPLE_TEXTURE2D(_ShadowReceiveMask,sampler_BaseMap,uv).r;
    result.color1 = SAMPLE_TEXTURE2D(_ShadowColorTex,sampler_BaseMap,uv);
    result.color2 = SAMPLE_TEXTURE2D(_Shadow2ndColorTex,sampler_BaseMap,uv);
    result.color3 = SAMPLE_TEXTURE2D(_Shadow3rdColorTex,sampler_BaseMap,uv);
    return result;
}

half3 EvaluateEnvironmentShadowLight(BRDFData brdf, EnvironmentSurface surface, Light light,
    InputData data, uint meshRenderingLayers, EnvironmentShadowInputs shadow, bool diffuseOnly, inout half3 diffuse)
{
#if defined(_LIGHT_LAYERS)
    if (!IsMatchingLightLayer(light.layerMask,meshRenderingLayers)) return 0.0h;
#endif
    float3 coordinates = HoThreeBandCoordinates(shadow.originalNormal,data.normalWS,light.direction);
    float3 response = HoEvaluateThreeBandShadow(surface.material.albedo,coordinates,light.shadowAttenuation,
        shadow.ao,light.color,max(data.bakedGI,0.0)*_EnvironmentDiffuseStrength*(_UseEnvironmentLighting > 0.5 ? 1.0 : 0.0),shadow.faceSign,
        shadow.strengthMask,shadow.receiveMask,shadow.color1,shadow.color2,shadow.color3);
    response *= (1.0-surface.dielectricF0)*(1.0-surface.material.metallic)*light.distanceAttenuation;
#if defined(_ALPHAPREMULTIPLY_ON)
    response *= surface.material.alpha;
#endif
    half3 specular = 0.0h;
    if (!diffuseOnly && _SpecularHighlights >= 0.5h)
    {
        half nDotL = saturate(dot(data.normalWS,light.direction));
        specular = HoEvaluateGGX(data.normalWS,data.viewDirectionWS,light.direction,brdf.roughness,brdf.specular)
            * light.color * (light.distanceAttenuation*light.shadowAttenuation);
    }
#if defined(ENVIRONMENT_SPLIT_DIFFUSE)
    diffuse += response;
    return specular;
#else
    return response + specular;
#endif
}

half3 EvaluateEnvironmentAdditional(uint lightIndex, BRDFData brdf, EnvironmentSurface surface,
    InputData inputData, half4 shadowMask, AmbientOcclusionFactor ao, uint meshRenderingLayers,
    EnvironmentShadowInputs shadow, bool diffuseOnly, bool screenReceive, inout half3 diffuse)
{
#if defined(HO_ENVIRONMENT_SCREEN_SHADOW_RECEIVER)
    Light light = HoShadowsGetAdditionalLight(lightIndex, (uint2)inputData.positionCS.xy, inputData.positionWS,
        shadowMask, screenReceive);
    #if defined(_SCREEN_SPACE_OCCLUSION)
        if (IsLightingFeatureEnabled(DEBUGLIGHTINGFEATUREFLAGS_AMBIENT_OCCLUSION))
            light.color *= ao.directAmbientOcclusion;
    #endif
#else
    Light light = GetAdditionalLight(lightIndex,inputData,shadowMask,ao);
#endif
    light.shadowAttenuation = _UseShadow > 0.5 && _ReceiveShadows > 0.5
        ? lerp(1.0h,light.shadowAttenuation,saturate(_AdditionalLightShadowStrength)) : 1.0h;
    return EvaluateEnvironmentShadowLight(brdf,surface,light,inputData,meshRenderingLayers,shadow,diffuseOnly,diffuse);
}

#if defined(HO_ENVIRONMENT_PLANAR_PROBE_TRANSPARENT) && defined(_SURFACE_TYPE_TRANSPARENT)
#include "EnvironmentPlanarProbeTransparent.hlsl"
#endif

half3 EvaluateEnvironmentIndirect(BRDFData brdf, EnvironmentSurface surface, InputData inputData,
    float3 meshNormalWS, AmbientOcclusionFactor ao, inout half3 diffuse)
{
    if (_UseEnvironmentLighting < 0.5)
    {
        diffuse = 0.0h;
        return 0.0h;
    }
    half3 diffuseIrradiance = inputData.bakedGI;
    half3 specularRadiance = 0.0h;
    bool reflectionsEnabled = _EnvironmentReflections > 0.5h && _EnvironmentReflectionStrength > 0.0h;
    [branch] if (reflectionsEnabled && _ProbeReflections > 0.5h)
    {
        half3 reflectDirection = reflect(-inputData.viewDirectionWS, inputData.normalWS);
        specularRadiance = HoEnvironmentReflection(reflectDirection, inputData.positionWS,
            brdf.perceptualRoughness, 1.0h, inputData.normalizedScreenSpaceUV);
    }

    half3 occlusion = min(surface.occlusion, ao.indirectAmbientOcclusion);
    EnvironmentAdjustIndirect(inputData, surface, brdf, diffuseIrradiance, specularRadiance, occlusion);
#if defined(HO_ENVIRONMENT_PLANAR_PROBE_TRANSPARENT) && defined(_SURFACE_TYPE_TRANSPARENT)
    if (reflectionsEnabled)
        specularRadiance += EnvironmentSamplePlanarProbe(inputData, meshNormalWS, surface.material.smoothness, brdf.perceptualRoughness);
#endif
    diffuseIrradiance *= _EnvironmentDiffuseStrength;
    specularRadiance *= reflectionsEnabled ? _EnvironmentReflectionStrength : 0.0h;
    half fresnel = Pow4(1.0h - saturate(dot(inputData.normalWS, inputData.viewDirectionWS)));
    if (IsOnlyAOLightingFeatureEnabled())
        return occlusion;
#if defined(ENVIRONMENT_SPLIT_DIFFUSE)
    diffuse = diffuseIrradiance * brdf.diffuse * occlusion;
    return specularRadiance * EnvironmentBRDFSpecular(brdf, fresnel) * occlusion;
#else
    half3 indirect = EnvironmentBRDF(brdf, diffuseIrradiance, specularRadiance, fresnel);
    return indirect * occlusion;
#endif
}

half4 ShadeEnvironment(InputData inputData, EnvironmentSurface surface, float3 meshNormalWS, half faceSign, float2 uv)
{
    float baseAlpha = surface.material.alpha;
    BRDFData brdf = InitializeEnvironmentBRDF(surface);
#if defined(DEBUG_DISPLAY)
    surface.material.occlusion = Luminance(surface.occlusion);
    half4 debugColor;
    if (CanDebugOverrideOutputColor(inputData, surface.material, brdf, debugColor))
        return debugColor;
#endif

    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
    if (!HoAOUsesRealtime(_AOSource))
    {
        ao.directAmbientOcclusion = 1.0;
        ao.indirectAmbientOcclusion = 1.0;
    }
    uint meshRenderingLayers = GetMeshRenderingLayer();
#if defined(HO_ENVIRONMENT_SCREEN_SHADOW_RECEIVER)
    Light mainLight = HoShadowsMainLightWithoutShadow(inputData.positionWS);
    #if defined(_SCREEN_SPACE_OCCLUSION)
        if (IsLightingFeatureEnabled(DEBUGLIGHTINGFEATUREFLAGS_AMBIENT_OCCLUSION))
            mainLight.color *= ao.directAmbientOcclusion;
    #endif
    bool receiveCharacter = _UseShadow > 0.5 && _ReceiveShadows > 0.5;
    mainLight.shadowAttenuation = HoShadowsResolveOpaqueMain(inputData.positionCS, inputData.positionWS,
        shadowMask, receiveCharacter, receiveCharacter && _HoRPShadowMode >= 1.5);
#else
    Light mainLight = GetMainLight(inputData, shadowMask, ao);
    if (_UseShadow > 0.5 && _ReceiveShadows > 0.5)
        mainLight.shadowAttenuation = EnvironmentShadowResponseVisibility(inputData,shadowMask);
#endif
    MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI);
    mainLight.shadowAttenuation = _UseShadow > 0.5 && _ReceiveShadows > 0.5
        ? lerp(1.0h,mainLight.shadowAttenuation,saturate(_MainLightShadowStrength)) : 1.0h;
    EnvironmentShadowInputs shadow = BuildEnvironmentShadowInputs(surface,inputData,meshNormalWS,faceSign,uv,ao);

    LightingData lighting = CreateLightingData(inputData, surface.material);
    LightingData diffuseLighting = (LightingData)0;
    lighting.giColor = EvaluateEnvironmentIndirect(brdf, surface, inputData, meshNormalWS, ao, diffuseLighting.giColor);
    lighting.mainLightColor = EvaluateEnvironmentShadowLight(brdf,surface,mainLight,inputData,meshRenderingLayers,
        shadow,false,diffuseLighting.mainLightColor);
#if defined(_ENVIRONMENT_BACKLIGHT)
    lighting.mainLightColor += EvaluateEnvironmentBacklight(mainLight, inputData, meshNormalWS, faceSign,
        uv, surface.material.albedo, meshRenderingLayers);
#endif
#if defined(_ENVIRONMENT_RIM)
    lighting.mainLightColor += EvaluateEnvironmentRim(mainLight, inputData, surface, meshNormalWS, faceSign,
        uv, meshRenderingLayers);
#endif

#if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
    [branch] if (_AdditionalLightIntensity > 0.0h
        )
    {
        // Native vertex lighting supplies diffuse only; restoring bands must not add specular.
        #if defined(_ADDITIONAL_LIGHTS_VERTEX)
        const bool additionalDiffuseOnly = true;
        #else
        const bool additionalDiffuseOnly = false;
        #endif
        half3 additional = 0.0h;
        bool screenReceive = false;
        #if defined(HO_ENVIRONMENT_SCREEN_SHADOW_RECEIVER)
        screenReceive = HoShadowsAcceptAdditionalSurface(inputData.positionCS,
            _UseShadow > 0.5 && _ReceiveShadows > 0.5 && _HoRPShadowMode >= 1.5);
        #endif
        #if USE_CLUSTER_LIGHT_LOOP
        [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
        {
            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
            additional += EvaluateEnvironmentAdditional(lightIndex,brdf,surface,inputData,shadowMask,ao,meshRenderingLayers,
                shadow,additionalDiffuseOnly,screenReceive,diffuseLighting.additionalLightsColor);
        }
        #endif

        uint additionalCount = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(additionalCount)
            additional += EvaluateEnvironmentAdditional(lightIndex,brdf,surface,inputData,shadowMask,ao,meshRenderingLayers,
                shadow,additionalDiffuseOnly,screenReceive,diffuseLighting.additionalLightsColor);
        LIGHT_LOOP_END
        lighting.additionalLightsColor = additional * _AdditionalLightIntensity;
        diffuseLighting.additionalLightsColor *= _AdditionalLightIntensity;
    }
#endif

    half4 color = CalculateFinalColor(lighting, surface.material.alpha);
#if defined(ENVIRONMENT_SPLIT_DIFFUSE)
    half3 diffuse = CalculateLightingColor(diffuseLighting, 1.0h);
    #if defined(_ENVIRONMENT_DIFFUSE_LIMIT)
    half3 ceiling = surface.material.albedo * _DiffuseLightLimit;
        #if defined(_ALPHAPREMULTIPLY_ON)
    // URP already premultiplied brdf.diffuse. Apply alpha only to the ceiling here.
    ceiling *= surface.material.alpha;
        #endif
    diffuse = _DiffuseLightLimit > 0.0 ? min(diffuse, ceiling) : diffuse;
    #endif
    #if defined(_ENVIRONMENT_DIFFUSE_AO)
    diffuse *= EnvironmentDiffuseAODarkening(inputData);
    #endif
    color.rgb += diffuse;
#endif
#if REAL_IS_HALF
    color = min(color, HALF_MAX);
#endif
    return color;
}

void EnvironmentForwardFragment(EnvironmentForwardVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC,
    out half4 outColor : SV_Target0
#if defined(_WRITE_RENDERING_LAYERS)
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(input.positionCS);
#endif
    EnvironmentSurface surface = SampleEnvironmentSurface(input.uv, true);
    half faceSign = IS_FRONT_VFACE(face, 1.0h, -1.0h);
    InputData inputData = MakeEnvironmentInputData(input, surface.material.normalTS, faceSign);
    half4 color = ShadeEnvironment(inputData, surface, input.normalWS, faceSign, input.uv);

#if defined(_ALPHAPREMULTIPLY_ON)
    color.rgb = MixFogColor(color.rgb, unity_FogColor.rgb * color.a, inputData.fogCoord);
#else
    color.rgb = MixFog(color.rgb, inputData.fogCoord);
#endif
    color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent(_Surface));
    outColor = color;
#if defined(_WRITE_RENDERING_LAYERS)
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
