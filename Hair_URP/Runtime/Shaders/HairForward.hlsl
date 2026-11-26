#include "HairLighting.hlsl"
#include "HairEffects.hlsl"
#include "HairHoRim.hlsl"
#include "HoShadowResponse.hlsl"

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

    float4 shadowCoord = 0.0;
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
    shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#endif

    Light mainLight = GetMainLight(shadowCoord);
    half3 baseColor = baseSample * _BaseColor.rgb;
    half3 mainDiffuse = baseColor * EvaluateHairDirectDiffuse(dot(surface.normalWS, mainLight.direction), mainLight);
    half3 ambient = SampleSH(surface.normalWS) * _EnvironmentStrength;
    [branch] if (_ShadowResponseMode > 0.5)
    {
        float rawAO = 1.0;
        [branch] if (_HoAOAvailable > 0.5)
            rawAO = SAMPLE_TEXTURE2D_X(_HoAOTexture, sampler_LinearClamp,
                UnityStereoTransformScreenSpaceTex(GetNormalizedScreenSpaceUV(input.positionCS))).r;
        float2 surfaceUV = TRANSFORM_TEX(input.uv, _BaseMap);
        float3 responseAO = HoShadowResponseAO(sampler_BaseMap, surfaceUV, _HoAOAvailable, rawAO);
        mainDiffuse = HoShadowResponseEvaluate(TEXTURE2D_ARGS(_ShadowRamp, sampler_ShadowRamp), _ShadowRamp_TexelSize,
            sampler_BaseMap, surfaceUV, baseColor, surface.meshNormalWS, surface.normalWS,
            mainLight.direction, mainLight.shadowAttenuation, responseAO, mainLight.color, ambient, faceSign)
            * (mainLight.distanceAttenuation * _MainLightStrength);
    }
    half3 additional = baseColor * EvaluateHairAdditionalLights(input, surface.normalWS);
    float3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
    half3 highlights = 0;
    [branch] if (_PrimaryHighlightStrength > 0.0h || _SecondaryHighlightStrength > 0.0h)
        highlights = EvaluateHairHighlights(surface, SampleHairPbr(input.uv), mainLight, viewDirection);
    half3 otherLighting = additional + baseColor * ambient + highlights;
    half3 color = _ShadowResponseMode > 0.5
        ? mainDiffuse + ApplyHairAO(otherLighting, input.uv, input.positionCS)
        : ApplyHairAO(mainDiffuse + otherLighting, input.uv, input.positionCS);
    color = ApplyHairMatCap(color, surface.normalWS);
    color += EvaluateHairRim(surface.meshNormalWS, viewDirection, mainLight.direction);
#if defined(_HO_HAIR_RIM_AVAILABLE)
    [branch] if (_HoRimStrength > 0.0h)
        color += EvaluateHairHoRim(input.positionWS, surface.meshNormalWS, viewDirection,
                                  unity_RendererUserValue & 0xFFFFu) * _HoRimStrength;
#endif
    return ApplyHairCardLine(color, input.uv);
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
