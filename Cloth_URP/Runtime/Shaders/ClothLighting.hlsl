#ifndef HOSHADER_CLOTH_LIGHTING_INCLUDED
#define HOSHADER_CLOTH_LIGHTING_INCLUDED

#include "ClothSurface.hlsl"
#include "../../ShaderLibrary/Environment/HoEnvironmentReflection.hlsl"
#include "ClothHoRim.hlsl"
#include "../../ShaderLibrary/Shadow/HoThreeBandShadow.hlsl"
#if defined(HO_CLOTH_OIT_SHADOW_RECEIVER)
#define HO_CLOTH_LAYERED_SCREEN_SHADOW
#elif defined(HO_CLOTH_FORWARD_SCREEN_RECEIVER) && defined(_SURFACE_TYPE_TRANSPARENT) \
    && (defined(_CLOTH_TRANSPARENT_SCREEN_SHADOW_SURFACE) || defined(_CLOTH_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE))
#define HO_CLOTH_LAYERED_SCREEN_SHADOW
#if defined(_CLOTH_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE)
#define HO_EARLY_TRANSPARENT_SHADOW_RECEIVER
#endif
#endif

#if defined(_HO_SHADOWS_SCREEN_PREVIEW) && (!defined(_SURFACE_TYPE_TRANSPARENT) || defined(HO_CLOTH_LAYERED_SCREEN_SHADOW))
#define HO_CLOTH_SCREEN_SHADOW_PREVIEW
#if defined(HO_CLOTH_LAYERED_SCREEN_SHADOW)
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowsLayeredReceiver.hlsl"
#else
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowsScreenReceiver.hlsl"
#endif
#else
// Global reception gates the provider once; each diffuse band then applies its own receive weight.
#define HO_SHADOW_CAST_CAPACITY_HIGH 1
#define HO_SHADOW_CAST_MIN_ATTENUATION 0.0
#define HO_SHADOW_CAST_MIN_RECEIVER_ATTENUATION 0.0
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowCastSampling.hlsl"
#include "../../ShaderLibrary/Shadow/Receiver/HoCharacterShadowSampling.hlsl"
#endif

TEXTURE2D_X(_HoAOTexture);
float _HoAOAvailable;
TEXTURE2D(_LILPBRPlanarReflectionTexture);
float4 _LILPBRPlanarReflectionParams;

float3 ClothAO(ClothSurface surface,InputData data,float2 rawUV)
{
    float3 visibility = 1.0;
    if (HoAOUsesBaked(_AOSource))
        visibility = surface.bakedAO;
    [branch] if (HoAOUsesRealtime(_AOSource) && _HoAOAvailable > 0.5)
    {
        float realAO = SAMPLE_TEXTURE2D_X(_HoAOTexture,sampler_LinearClamp,
            UnityStereoTransformScreenSpaceTex(data.normalizedScreenSpaceUV)).r;
        float weight = saturate(_RealtimeAOStrength) * SAMPLE_TEXTURE2D(_RealtimeAOMask,
            sampler_RealtimeAOMask, TRANSFORM_TEX(rawUV,_BaseMap)).r;
        visibility = min(visibility,lerp(1.0,saturate(realAO),saturate(weight)));
    }
    return visibility;
}

float ClothResolveMainVisibility(InputData data,Light light,half4 shadowMask)
{
    if (_UseShadow < 0.5) return 1.0;
    if (_ReceiveShadows < 0.5) return 1.0;
#if defined(HO_CLOTH_SCREEN_SHADOW_PREVIEW)
    #if defined(HO_CLOTH_LAYERED_SCREEN_SHADOW)
    HoShadowsMainSample source = HoShadowsLoadLayerMain(data.positionCS);
    float visibility = HoShadowsMixCharacterMain(source, HoShadowsMixBakedMain(source, data.positionWS, shadowMask));
    #else
    float visibility = HoShadowsResolveOpaqueMain(data.positionCS, data.positionWS, shadowMask, true, _HoRPShadowMode >= 1.5);
    #endif
#else
    float visibility = HoCSResolveMainCast(data.positionWS,light.shadowAttenuation)
        * HoShadowCastMainAttenuation(data.positionWS);
#endif
    return lerp(1.0,saturate(visibility),saturate(_MainLightShadowStrength));
}

float3 ClothDirectLight(ClothSurface surface,InputData data,Light light,float visibility,
    float3 aoVisibility,float3 aoDark,float2 rawUV,float faceSign,bool diffuseOnly)
{
#if defined(_LIGHT_LAYERS)
    if (!IsMatchingLightLayer(light.layerMask,GetMeshRenderingLayer())) return 0.0;
#endif
    float3 diffuse = surface.albedo * surface.diffuseWeight * max(light.color,0.0);
    if (_UseShadow > 0.5)
    {
        float2 uv = TRANSFORM_TEX(rawUV,_BaseMap);
        float3 indirect = _UseEnvironmentLighting > 0.5
            ? max(data.bakedGI,0.0) * max(_EnvironmentDiffuseStrength,0.0) : 0.0;
        diffuse = HoEvaluateThreeBandShadow(surface.albedo,
            HoThreeBandCoordinates(surface.geometricNormalWS,surface.normalWS,light.direction),
            visibility,aoVisibility,max(light.color,0.0),indirect,faceSign,
            SAMPLE_TEXTURE2D(_ShadowStrengthMask,sampler_LinearRepeat,uv).r,
            SAMPLE_TEXTURE2D(_ShadowReceiveMask,sampler_BaseMap,uv).r,
            SAMPLE_TEXTURE2D(_ShadowColorTex,sampler_BaseMap,uv),
            SAMPLE_TEXTURE2D(_Shadow2ndColorTex,sampler_BaseMap,uv),
            SAMPLE_TEXTURE2D(_Shadow3rdColorTex,sampler_BaseMap,uv)) * surface.diffuseWeight;
    }
    float3 other = 0.0;
    [branch] if (!diffuseOnly && _UseSpecular > 0.5 && _SpecularStrength > 0.0)
    {
        float3 specular = 0.0;
        if (_ApplySpecular > 0.5)
            specular += ClothEvaluateGGX(surface.normalWS,data.viewDirectionWS,light.direction,
                surface.roughness,surface.f0);
        if (_UseSilk > 0.5 && _SilkStrength > 0.0)
            specular += ClothEvaluateNativeSilk(surface.normalWS,data.viewDirectionWS,light.direction,
                surface.tangentWS,surface.bitangentWS,surface.roughness,surface.f0,
                _SilkAnisotropy,_SilkViewShift) * saturate(_SilkStrength);
        other += specular * saturate(_SpecularStrength);
    }
    [branch] if (!diffuseOnly && _UseBacklight > 0.5 && _BacklightStrength > 0.0)
    {
        float back = pow(saturate(-dot(surface.normalWS,light.direction)),
            lerp(8.0,1.0,saturate(_BacklightWidth)));
        other += surface.albedo * surface.diffuseWeight * _BacklightColor.rgb * back * _BacklightStrength;
    }
    // The band evaluator has already applied light color and per-band cast visibility.
    return (diffuse * aoDark + other * max(light.color,0.0) * saturate(visibility))
        * max(light.distanceAttenuation,0.0);
}

float3 ClothAdditionalLight(uint index,ClothSurface surface,InputData data,half4 shadowMask,
    AmbientOcclusionFactor ao,float3 aoDark,float3 aoVisibility,float2 rawUV,float faceSign,bool diffuseOnly,int screenLayer)
{
#if defined(HO_CLOTH_SCREEN_SHADOW_PREVIEW)
    #if defined(HO_CLOTH_LAYERED_SCREEN_SHADOW)
    int sourceIndex = HoShadowsAdditionalShaderIndex(index);
    half realtime = HoShadowsLoadLayerAdditional(sourceIndex, (uint2)data.positionCS.xy, screenLayer);
    Light light = HoShadowsEvaluateAdditionalLight(sourceIndex, data.positionWS, shadowMask, realtime);
    #else
    Light light = HoShadowsGetAdditionalLight(index, (uint2)data.positionCS.xy, data.positionWS, shadowMask, screenLayer >= 0);
    #endif
    #if defined(_SCREEN_SPACE_OCCLUSION) && !defined(_SURFACE_TYPE_TRANSPARENT)
        if (IsLightingFeatureEnabled(DEBUGLIGHTINGFEATUREFLAGS_AMBIENT_OCCLUSION))
            light.color *= ao.directAmbientOcclusion;
    #endif
    float visibility = light.shadowAttenuation;
#else
    Light light = GetAdditionalLight(index,data,shadowMask,ao);
    float visibility = light.shadowAttenuation;
    #if USE_CLUSTER_LIGHT_LOOP
    uint sourceIndex = index;
    #else
    uint sourceIndex = (uint)GetPerObjectLightIndex(index);
    #endif
    float hoVisibility;
    if (_HoRPShadowMode >= 1.5 && HoShadowCastTryGetAdditionalLightAttenuation(sourceIndex,data.positionWS,hoVisibility))
    {
        // The Ho provider owns its coverage and fade. Native shadow-map fade can
        // be one when URP maps are disabled and would erase a valid Ho source.
        visibility = hoVisibility;
    }
#endif
    visibility = _UseShadow > 0.5 && _ReceiveShadows > 0.5
        ? lerp(1.0,saturate(visibility),saturate(_AdditionalLightShadowStrength)) : 1.0;
    return ClothDirectLight(surface,data,light,visibility,aoVisibility,aoDark,rawUV,faceSign,diffuseOnly);
}

float3 ClothPlanarRadiance(ClothSurface surface,InputData data)
{
    [branch] if (_UsePlanarReflection < 0.5 || _PlanarReflectionStrength <= 0.0 || _LILPBRPlanarReflectionParams.x < 0.5)
        return 0.0;
    float minimum = saturate(_PlanarReflectionMinSmoothness);
    float smoothWeight = minimum >= 1.0 ? step(1.0,surface.smoothness)
        : saturate((surface.smoothness-minimum)/(1.0-minimum));
    float mip = surface.perceptualRoughness * max(_LILPBRPlanarReflectionParams.w,0.0);
    return SAMPLE_TEXTURE2D_LOD(_LILPBRPlanarReflectionTexture,sampler_LinearClamp,
        data.normalizedScreenSpaceUV,mip).rgb * _PlanarReflectionTint.rgb
        * saturate(_PlanarReflectionStrength * _PlanarReflectionTint.a * smoothWeight);
}

float3 ClothIndirect(ClothSurface surface,InputData data,float3 ao)
{
    if (_UseEnvironmentLighting < 0.5) return 0.0;
    float3 diffuse = max(data.bakedGI,0.0) * surface.albedo * surface.diffuseWeight
        * max(_EnvironmentDiffuseStrength,0.0);
    float3 specular = 0.0;
    [branch] if (_EnvironmentReflections > 0.5 && _EnvironmentReflectionStrength > 0.0)
    {
        float3 radiance = ClothPlanarRadiance(surface,data);
        if (_ProbeReflections > 0.5)
            radiance += HoEnvironmentReflection(reflect(-data.viewDirectionWS,surface.normalWS),
                data.positionWS,surface.perceptualRoughness,1.0,data.normalizedScreenSpaceUV);
        // Keep the existing shared isotropic environment response; silk adds no IBL lobe.
        float grazing = saturate(surface.smoothness+1.0-surface.diffuseWeight);
        float fresnel = Pow4(1.0-saturate(dot(surface.normalWS,data.viewDirectionWS)));
        float reduction = rcp(surface.roughness*surface.roughness+1.0);
        specular = radiance * reduction * lerp(surface.f0,grazing.xxx,fresnel)
            * saturate(_EnvironmentReflectionStrength);
    }
    return (diffuse+specular) * ao;
}

float3 ClothShade(ClothVaryings input,ClothSurface surface,InputData inputData,float faceSign)
{
    AmbientOcclusionFactor screenAO = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
    if (!HoAOUsesRealtime(_AOSource))
    {
        screenAO.directAmbientOcclusion = 1.0;
        screenAO.indirectAmbientOcclusion = 1.0;
    }
    half4 shadowMask = CalculateShadowMask(inputData);
#if defined(HO_CLOTH_SCREEN_SHADOW_PREVIEW)
    Light mainLight = HoShadowsMainLightWithoutShadow(inputData.positionWS);
    #if defined(_SCREEN_SPACE_OCCLUSION) && !defined(_SURFACE_TYPE_TRANSPARENT)
        if (IsLightingFeatureEnabled(DEBUGLIGHTINGFEATUREFLAGS_AMBIENT_OCCLUSION))
            mainLight.color *= screenAO.directAmbientOcclusion;
    #endif
#else
    Light mainLight = GetMainLight(inputData,shadowMask,screenAO);
#endif
    float visibility = ClothResolveMainVisibility(inputData,mainLight,shadowMask);
    mainLight.shadowAttenuation = visibility;
    MixRealtimeAndBakedGI(mainLight,inputData.normalWS,inputData.bakedGI);
    float3 ao = min(ClothAO(surface,inputData,input.uv),screenAO.indirectAmbientOcclusion.xxx);
    float3 aoDark = HoAODarkening(ao,_AODarkColor.rgb,_AODarkStrength,_UseAODarkening);
    float3 color = ClothIndirect(surface,inputData,ao);
    float3 direct = ClothDirectLight(surface,inputData,mainLight,visibility,ao,aoDark,input.uv,faceSign,false) * max(_MainLightStrength,0.0);
    int screenLayer = -1;
#if defined(HO_CLOTH_SCREEN_SHADOW_PREVIEW) && (defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX))
    bool receiveAdditional = _UseShadow > 0.5 && _ReceiveShadows > 0.5 && _HoRPShadowMode >= 1.5;
    #if defined(HO_CLOTH_LAYERED_SCREEN_SHADOW)
    screenLayer = receiveAdditional && HoShadowsHaveLayerAdditional() ? HoShadowsFindLayer(inputData.positionCS) : -1;
    #else
    screenLayer = HoShadowsAcceptAdditionalSurface(inputData.positionCS, receiveAdditional) ? 0 : -1;
    #endif
#endif
#if defined(_ADDITIONAL_LIGHTS)
    float3 additional = 0.0;
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex=0;lightIndex<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS);++lightIndex)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        additional += ClothAdditionalLight(lightIndex,surface,inputData,shadowMask,screenAO,aoDark,ao,input.uv,faceSign,false,screenLayer);
    }
    #endif
    uint lightsCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightsCount)
        additional += ClothAdditionalLight(lightIndex,surface,inputData,shadowMask,screenAO,aoDark,ao,input.uv,faceSign,false,screenLayer);
    LIGHT_LOOP_END
    direct += additional * max(_AdditionalLightIntensity,0.0);
#elif defined(_ADDITIONAL_LIGHTS_VERTEX)
    uint lightsCount = GetAdditionalLightsCount();
    for (uint lightIndex=0; lightIndex<lightsCount; ++lightIndex)
        direct += ClothAdditionalLight(lightIndex,surface,inputData,shadowMask,screenAO,aoDark,ao,input.uv,faceSign,true,screenLayer)
            * max(_AdditionalLightIntensity,0.0);
#endif
    color += direct;
    [branch] if (_UseMatCap > 0.5 && _MatCapStrength > 0.0)
    {
        float2 uv = TransformWorldToViewDir(surface.normalWS,true).xy*0.5+0.5;
        float4 matcap = SAMPLE_TEXTURE2D(_MatCapMap,sampler_LinearClamp,uv) * _MatCapColor;
        float weight = matcap.a * _MatCapStrength * saturate(SAMPLE_TEXTURE2D(_MatCapMask, sampler_MatCapMask, TRANSFORM_TEX(input.uv, _MatCapMask)).r);
        color = HoMatCapAddMultiply(color,matcap.rgb,weight,_MatCapBlend);
    }
    [branch] if (_UseRim > 0.5 && _RimStrength > 0.0)
    {
        float edge = 1.0-saturate(abs(dot(surface.normalWS,inputData.viewDirectionWS)));
        float width = max(_RimWidth,0.001);
        float feather = max(fwidth(edge),_RimSoftness*width);
        float shape = smoothstep(1.0-width-feather,1.0-width+feather,edge);
        float direction = lerp(1.0,saturate(dot(surface.normalWS,mainLight.direction)),saturate(_RimDirectionStrength));
        color += _RimColor.rgb * _RimStrength * shape * direction;
    }
    [branch] if (_UseRim > 0.5 && _UseLightRim > 0.5 && _LightRimStrength > 0.0)
        color += EvaluateClothHoRim(inputData.positionWS,surface.normalWS,inputData.viewDirectionWS,
            unity_RendererUserValue & 0xFFFFu) * _LightRimStrength;
    return color+surface.emission;
}

#endif
