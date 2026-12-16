#include "HairLighting.hlsl"
#include "HairEffects.hlsl"
#include "HairHoRim.hlsl"

float _HoOITActive;
float _HoOITWeight;
float _HoOITAlphaClipThreshold;
float4 _HoOITQueueRange;

bool UsesHairOIT()
{
    return HairIsTransparent() && _UseHoOIT > 0.5h && _HoOITActive > 0.5
        && _HoOITMaterialQueue > 2500.0 && _HoOITMaterialQueue >= _HoOITQueueRange.x
        && _HoOITMaterialQueue <= _HoOITQueueRange.y;
}

HairSurfaceVaryings HairForwardVertex(HairSurfaceAttributes input)
{
    HairSurfaceVaryings output = HairSurfaceVertex(input);
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    output.vertexLights = VertexLighting(output.positionWS, output.normalWS);
#endif
    return output;
}

half3 ShadeHair(HairSurfaceVaryings input, half3 baseSample, half faceSign)
{
    HairSurfaceFrame surface = GetHairSurfaceFrame(input, faceSign);

#if defined(HO_HAIR_SCREEN_SHADOW_RECEIVER)
    Light mainLight = HoShadowsMainLightWithoutShadow(input.positionWS);
    UNITY_BRANCH if (_UseShadow > 0.5 && _ReceiveShadowStrength > 0.0h)
    {
        #if defined(HO_HAIR_LAYERED_SCREEN_SHADOW)
        HoShadowsMainSample source = HoShadowsLoadLayerMain(input.positionCS);
        mainLight.shadowAttenuation = HoShadowsMixCharacterMain(source,
            HoShadowsMixBakedMain(source, input.positionWS, unity_ProbesOcclusion));
        #else
        mainLight.shadowAttenuation = HoShadowsResolveOpaqueMain(input.positionCS, input.positionWS,
            unity_ProbesOcclusion, true, _HoRPShadowMode >= 1.5h);
        #endif
    }
#else
    float4 shadowCoord = 0.0;
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
    shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
    #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    #endif

    Light mainLight = GetMainLight(shadowCoord, input.positionWS, unity_ProbesOcclusion);
#endif
    half3 baseColor = baseSample * _BaseColor.rgb;
    half3 ambient = 0;
    [branch] if (_UseEnvironmentLighting > 0.5h && _EnvironmentStrength > 0.0h)
        ambient = SampleSH(surface.normalWS) * _EnvironmentStrength;
    float aoVisibility = HairAOVisibility(input.uv,input.positionCS);
    half3 mainDiffuse = EvaluateHairDirectDiffuse(surface,mainLight,baseColor,aoVisibility,input.uv,faceSign,ambient)
        * _MainLightStrength;
    float3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
    half3 highlights = 0;
    half additionalSpecular = 0;
    HairPbrData pbr = (HairPbrData)0;
    [branch] if (_UseSpecular > 0.5h && (_PrimaryHighlightStrength > 0.0h || _SecondaryHighlightStrength > 0.0h))
    {
        // The two lobes use the same strand and masks for every light. Sample them once.
        pbr = SampleHairPbr(input.uv);
        highlights = EvaluateHairHighlights(surface, pbr, mainLight, viewDirection, _MainLightStrength);
        additionalSpecular = _AdditionalLightSpecular;
    }
    half3 additional = EvaluateHairAdditionalLights(input,surface,baseColor,aoVisibility,ambient,faceSign,
        pbr,viewDirection,additionalSpecular);
    half3 otherLighting = additional + baseColor * ambient + highlights;
    half3 color = ApplyHairAO(mainDiffuse + otherLighting,aoVisibility);
    color = ApplyHairMatCap(color, surface.normalWS, input.uv);
    color += EvaluateHairRim(surface.meshNormalWS, viewDirection, mainLight.direction);
#if defined(_HO_HAIR_RIM_AVAILABLE)
    [branch] if (_UseRim > 0.5h && _UseLightRim > 0.5h && _HoRimStrength > 0.0h)
        color += EvaluateHairHoRim(input.positionWS, surface.meshNormalWS, viewDirection,
                                  unity_RendererUserValue & 0xFFFFu) * _HoRimStrength;
#endif
    return MixFog(ApplyHairCardLine(color, input.uv), InitializeInputDataFog(float4(input.positionWS, 1.0), 0.0));
}

half4 HairForwardFragment(HairSurfaceVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(UsesHairOIT() ? -1.0h : 1.0h);

    half4 baseSample = SampleHairBase(input.uv);
    ClipHairAlpha(baseSample.a);
    half alpha = HairIsTransparent() ? HairOpacity(baseSample.a) : 1.0h;
    return half4(ShadeHair(input, baseSample.rgb, IS_FRONT_VFACE(face, 1.0h, -1.0h)), alpha);
}

struct HairWeightedOutput
{
    float4 accumulation : SV_Target0;
    float4 revealage : SV_Target1;
};

HairWeightedOutput HairWeightedFragment(HairSurfaceVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(UsesHairOIT() ? 1.0h : -1.0h);

    half4 baseSample = SampleHairBase(input.uv);
    float alpha = HairOpacity(baseSample.a);
    clip(alpha - _HoOITAlphaClipThreshold);
    half3 color = ShadeHair(input, baseSample.rgb, IS_FRONT_VFACE(face, 1.0h, -1.0h));
    float eyeDepth = -TransformWorldToView(input.positionWS).z;
    float nearToFar = saturate((_ProjectionParams.z - eyeDepth) /
                               max(_ProjectionParams.z - _ProjectionParams.y, 1e-4));
    float depthWeight = max(0.01, nearToFar * nearToFar);
    float weight = max(1e-3, alpha * _HoOITWeight * depthWeight);

    HairWeightedOutput output;
    output.accumulation = float4(color, 1.0) * (alpha * weight);
    output.revealage = float4(alpha, 0.0, 0.0, 0.0);
    return output;
}
