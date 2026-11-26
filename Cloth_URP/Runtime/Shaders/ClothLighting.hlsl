#ifndef HOSHADER_CLOTH_LIGHTING_INCLUDED
#define HOSHADER_CLOTH_LIGHTING_INCLUDED

#include "ClothSurface.hlsl"
#include "ClothHoRim.hlsl"
#include "../../ShaderLibrary/Shadow/HoThreeBandShadow.hlsl"
// Global reception gates the provider once; each diffuse band then applies its own receive weight.
#define HO_SHADOW_CAST_CAPACITY_HIGH 1
#define HO_SHADOW_CAST_MIN_ATTENUATION 0.0
#define HO_SHADOW_CAST_MIN_RECEIVER_ATTENUATION 0.0
#include "../../ShaderLibrary/Shadow/Receiver/HoShadowCastSampling.hlsl"
#include "../../ShaderLibrary/Shadow/Receiver/HoCharacterShadowSampling.hlsl"

TEXTURE2D_X(_HoAOTexture);
float _HoAOAvailable;
TEXTURE2D(_LILPBRPlanarReflectionTexture);
float4 _LILPBRPlanarReflectionParams;

float3 ClothAO(ClothSurface surface,InputData data,float2 rawUV)
{
    float3 visibility = 1.0;
    if (_AOSource > 0.5 && (_AOSource < 1.5 || _AOSource > 2.5))
        visibility = surface.bakedAO;
    [branch] if (_AOSource > 1.5 && _HoAOAvailable > 0.5)
    {
        float realAO = SAMPLE_TEXTURE2D_X(_HoAOTexture,sampler_LinearClamp,
            UnityStereoTransformScreenSpaceTex(data.normalizedScreenSpaceUV)).r;
        float weight = saturate(_RealtimeAOStrength) * SAMPLE_TEXTURE2D(_RealtimeAOMask,
            sampler_RealtimeAOMask, TRANSFORM_TEX(rawUV,_BaseMap)).r;
        visibility = min(visibility,lerp(1.0,saturate(realAO),saturate(weight)));
    }
    return visibility;
}

float ClothResolveMainVisibility(InputData data,Light light)
{
    float sceneVisibility = light.shadowAttenuation;
    float hoVisibility = sceneVisibility;
    bool useHo = false;
#if defined(_CLOTH_HO_SHADOWS)
    useHo = true;
#endif
    if (useHo)
        hoVisibility = HoCSResolveMainCast(data.positionWS,sceneVisibility) * HoShadowCastMainAttenuation(data.positionWS);
    if (_ReceiveShadows < 0.5) return 1.0;
    float nativeVisibility = sceneVisibility;
#if defined(_CLOTH_HO_SHADOWS)
    nativeVisibility = hoVisibility;
#endif
    return lerp(1.0,saturate(nativeVisibility),saturate(_MainLightShadowStrength));
}

float3 ClothDirectLight(ClothSurface surface,InputData data,Light light,float visibility,
    float3 aoVisibility,float3 aoDark,float2 rawUV,float faceSign,bool diffuseOnly)
{
#if defined(_LIGHT_LAYERS)
    if (!IsMatchingLightLayer(light.layerMask,GetMeshRenderingLayer())) return 0.0;
#endif
    float nl = saturate(dot(surface.normalWS,light.direction));
    float3 diffuse = surface.albedo * surface.diffuseWeight * nl * max(light.color,0.0) * saturate(visibility);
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
    AmbientOcclusionFactor ao,float3 aoDark,float3 aoVisibility,float2 rawUV,float faceSign,bool diffuseOnly)
{
    Light light = GetAdditionalLight(index,data,shadowMask,ao);
    float visibility = light.shadowAttenuation;
#if defined(_CLOTH_HO_SHADOWS)
    #if USE_CLUSTER_LIGHT_LOOP
    uint sourceIndex = index;
    #else
    uint sourceIndex = (uint)GetPerObjectLightIndex(index);
    #endif
    float hoVisibility;
    if (HoShadowCastTryGetAdditionalLightAttenuation(sourceIndex,data.positionWS,hoVisibility))
    {
        float baked = 1.0;
        #if defined(CALCULATE_BAKED_SHADOWS)
            #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
        half4 channels = _AdditionalLightsBuffer[sourceIndex].occlusionProbeChannels;
            #else
        half4 channels = _AdditionalLightsOcclusionProbes[sourceIndex];
            #endif
        baked = BakedShadow(shadowMask,channels,GetAdditionalLightShadowParams(sourceIndex));
        #endif
        visibility = MixRealtimeAndBakedShadows(hoVisibility,baked,GetAdditionalLightShadowFade(data.positionWS));
    }
#endif
    visibility = _ReceiveShadows > 0.5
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
            radiance += GlossyEnvironmentReflection(reflect(-data.viewDirectionWS,surface.normalWS),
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
    half4 shadowMask = CalculateShadowMask(inputData);
    Light mainLight = GetMainLight(inputData,shadowMask,screenAO);
    float visibility = ClothResolveMainVisibility(inputData,mainLight);
    mainLight.shadowAttenuation = visibility;
    MixRealtimeAndBakedGI(mainLight,inputData.normalWS,inputData.bakedGI);
    float3 ao = min(ClothAO(surface,inputData,input.uv),screenAO.indirectAmbientOcclusion.xxx);
    float3 aoDark = _UseAODarkening > 0.5 ? lerp(1.0,_AODarkColor.rgb,(1.0-ao)*saturate(_AODarkStrength)) : 1.0;
    float3 color = ClothIndirect(surface,inputData,ao);
    float3 direct = ClothDirectLight(surface,inputData,mainLight,visibility,ao,aoDark,input.uv,faceSign,false) * max(_MainLightStrength,0.0);
#if defined(_ADDITIONAL_LIGHTS)
    float3 additional = 0.0;
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex=0;lightIndex<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS);++lightIndex)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        additional += ClothAdditionalLight(lightIndex,surface,inputData,shadowMask,screenAO,aoDark,ao,input.uv,faceSign,false);
    }
    #endif
    uint lightsCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightsCount)
        additional += ClothAdditionalLight(lightIndex,surface,inputData,shadowMask,screenAO,aoDark,ao,input.uv,faceSign,false);
    LIGHT_LOOP_END
    direct += additional * max(_AdditionalLightIntensity,0.0);
#elif defined(_ADDITIONAL_LIGHTS_VERTEX)
    if (_UseShadow > 0.5)
    {
        uint lightsCount = GetAdditionalLightsCount();
        for (uint lightIndex=0; lightIndex<lightsCount; ++lightIndex)
            direct += ClothAdditionalLight(lightIndex,surface,inputData,shadowMask,screenAO,aoDark,ao,input.uv,faceSign,true)
                * max(_AdditionalLightIntensity,0.0);
    }
    else
        direct += inputData.vertexLighting * surface.albedo * surface.diffuseWeight * max(_AdditionalLightIntensity,0.0) * aoDark;
#endif
    color += direct;
    [branch] if (_UseMatCap > 0.5 && _MatCapStrength > 0.0)
    {
        float2 uv = TransformWorldToViewDir(surface.normalWS,true).xy*0.5+0.5;
        float4 matcap = SAMPLE_TEXTURE2D(_MatCapMap,sampler_LinearClamp,uv) * _MatCapColor;
        float weight = matcap.a * _MatCapStrength * saturate(SAMPLE_TEXTURE2D(_MatCapMask, sampler_MatCapMask, TRANSFORM_TEX(input.uv, _MatCapMask)).r);
        color = _MatCapBlend < 0.5 ? color+matcap.rgb*weight : color*lerp(1.0,matcap.rgb,saturate(weight));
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
    [branch] if (_UseLightRim > 0.5 && _LightRimStrength > 0.0)
        color += EvaluateClothHoRim(inputData.positionWS,surface.normalWS,inputData.viewDirectionWS,
            unity_RendererUserValue & 0xFFFFu) * _LightRimStrength;
    return color+surface.emission;
}

#endif
