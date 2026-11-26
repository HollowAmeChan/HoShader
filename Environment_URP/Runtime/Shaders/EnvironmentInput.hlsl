#ifndef HO_ENVIRONMENT_INPUT_INCLUDED
#define HO_ENVIRONMENT_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    float4 _BumpMap_ST;
    float4 _EmissionMap_ST;
    float4 _PBRMap_ST;
    float4 _MetallicGlossMap_ST;
    float4 _ReflectanceTex_ST;
    float4 _SmoothnessTex_ST;
    float4 _AOMap_ST;
    float4 _OutlineWidthMask_ST;
    float4 _BacklightColorTex_ST;
    float4 _RimColorTex_ST;
    half4 _BaseColor;
    half4 _EmissionColor;
    half4 _OutlineColor;
    half4 _PlanarReflectionTint;
    half4 _BacklightColor;
    half4 _RimColor;
    half4 _RealtimeAOTint;
    half _BumpScale;
    half _FlipNormal;
    half _PBRInputMode;
    half _Metallic;
    half _Reflectance;
    half _Smoothness;
    half _AOStrength;
    half _ReceiveShadows;
    half _CastShadows;
    half _UseHoShadowCast;
    half _SpecularHighlights;
    half _EnvironmentReflections;
    half _ProbeReflections;
    half _EnvironmentReflectionStrength;
    half _EnvironmentDiffuseStrength;
    float _DiffuseLightLimit;
    float _ShadowResponseMode;
    float _ShadowResponseEnabled;
    float4 _ShadowResponseNormal;
    float4 _ShadowResponseReceive;
    float4 _ShadowResponseParams;
    float4 _ShadowResponseMaskParams;
    float4 _ShadowResponseAOParams;
    float4 _ShadowResponseColor1;
    float4 _ShadowResponseColor2;
    float4 _ShadowResponseColor3;
    float4 _ShadowResponseBorderColor;
    half _MainLightShadowStrength;
    half _AdditionalLightIntensity;
    half _AdditionalLightShadowStrength;
    half _UseRealtimeAO;
    half _RealtimeAOStrength;
    half _RealtimeAODiffuse;
    float _RealtimeAOContrast;
    float _RealtimeAOLevel;
    half _UsePlanarReflection;
    half _PlanarReflectionStrength;
    half _PlanarReflectionMinSmoothness;
    half _PlanarReflectionEdgeFade;
    float _PlanarReflectionFadeStart;
    float _PlanarReflectionFadeEnd;
    half _PlanarReflectionFlipY;
    half _UseBacklight;
    half _BacklightMainStrength;
    half _BacklightNormalStrength;
    half _BacklightBorder;
    half _BacklightBlur;
    float _BacklightDirectivity;
    half _BacklightViewStrength;
    half _BacklightReceiveShadow;
    half _BacklightBackfaceMask;
    half _UseRim;
    float _RimStrength;
    half _RimWidth;
    half _RimSoftness;
    half _RimMainStrength;
    half _RimNormalStrength;
    half _RimDirStrength;
    half _RimEnableLighting;
    half _RimShadowMask;
    half _RimBackfaceMask;
    half _OutlineEnabled;
    float _OutlineWidth;
    half _OutlineUseSmoothNormals;
    half _Surface;
    half _Blend;
    half _AlphaClip;
    half _Cutoff;
    half _SubpassCutoff;
    half _TransparentHoCoverage;
    half _AlphaToMask;
    half _Cull;
    half _ZWrite;
    half _SrcBlend;
    half _DstBlend;
    half _SrcBlendAlpha;
    half _DstBlendAlpha;
    half _QueueControl;
    half _QueueOffset;
CBUFFER_END

TEXTURE2D(_PBRMap); SAMPLER(sampler_PBRMap);
TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
TEXTURE2D(_ReflectanceTex); SAMPLER(sampler_ReflectanceTex);
TEXTURE2D(_SmoothnessTex); SAMPLER(sampler_SmoothnessTex);
TEXTURE2D(_AOMap); SAMPLER(sampler_AOMap);
TEXTURE2D(_ShadowRamp); SAMPLER(sampler_ShadowRamp);
float4 _ShadowRamp_TexelSize;
TEXTURE2D(_OutlineWidthMask); SAMPLER(sampler_OutlineWidthMask);

struct EnvironmentSurface
{
    SurfaceData material;
    half dielectricF0;
    half3 occlusion;
};

half EnvironmentCoverage(half baseAlpha, bool allowCoverage)
{
    half alpha = baseAlpha * _BaseColor.a;
#if defined(_ALPHATEST_ON)
    if (allowCoverage && _AlphaToMask > 0.5h)
        return AlphaDiscard(alpha, _Cutoff);

    if (IsAlphaDiscardEnabled())
        clip(alpha - _Cutoff);
#endif
    return alpha;
}

half EnvironmentSubpassAlpha(half baseAlpha, half4 baseColor, half cutoff)
{
    half alpha = baseAlpha * baseColor.a;
#if defined(_ALPHATEST_ON)
    half subpassCutoff = _Surface > 0.5h && _SubpassCutoff >= 0.0h ? _SubpassCutoff : cutoff;
    if (IsAlphaDiscardEnabled())
        clip(alpha - subpassCutoff);
#endif
    return alpha;
}

half3 SampleEnvironmentNormal(float2 uv)
{
    return SampleNormal(TRANSFORM_TEX(uv, _BumpMap), TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
}

half3 GetEnvironmentNormalWS(half3 normalWS, half4 tangentWS, half3 normalTS, half faceSign)
{
#if defined(_NORMALMAP)
    half3 bitangentWS = tangentWS.w * cross(normalWS, tangentWS.xyz);
    normalWS = TransformTangentToWorld(normalTS, half3x3(tangentWS.xyz, bitangentWS, normalWS));
#endif
    return NormalizeNormalPerPixel(normalWS) * (_FlipNormal > 0.5h ? faceSign : 1.0h);
}

float2 EncodeEnvironmentOwner(uint owner)
{
    return float2((owner >> 8u) & 0xFFu, owner & 0xFFu) / 255.0;
}

EnvironmentSurface SampleEnvironmentSurface(float2 uv, bool allowCoverage)
{
    EnvironmentSurface surface = (EnvironmentSurface)0;
    half4 baseSample = SampleAlbedoAlpha(TRANSFORM_TEX(uv, _BaseMap), TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap));
    surface.material.alpha = EnvironmentCoverage(baseSample.a, allowCoverage);
    surface.material.albedo = baseSample.rgb * _BaseColor.rgb;

    half metallic;
    half reflectanceWeight;
    half smoothness;
    half3 occlusion;
    [branch] if (_PBRInputMode >= 0.5h)
    {
        half4 packed = SAMPLE_TEXTURE2D(_PBRMap, sampler_PBRMap, TRANSFORM_TEX(uv, _PBRMap));
        metallic = packed.r;
        reflectanceWeight = packed.g;
        occlusion = packed.bbb;
        smoothness = packed.a;
    }
    else
    {
        metallic = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, TRANSFORM_TEX(uv, _MetallicGlossMap)).r;
        reflectanceWeight = SAMPLE_TEXTURE2D(_ReflectanceTex, sampler_ReflectanceTex, TRANSFORM_TEX(uv, _ReflectanceTex)).r;
        occlusion = SAMPLE_TEXTURE2D(_AOMap, sampler_AOMap, TRANSFORM_TEX(uv, _AOMap)).rgb;
        smoothness = SAMPLE_TEXTURE2D(_SmoothnessTex, sampler_SmoothnessTex, TRANSFORM_TEX(uv, _SmoothnessTex)).r;
    }

    surface.dielectricF0 = saturate(_Reflectance * reflectanceWeight);
    surface.material.metallic = saturate(_Metallic * metallic);
    surface.material.smoothness = saturate(_Smoothness * smoothness);
    surface.material.normalTS = SampleEnvironmentNormal(uv);
    surface.material.emission = SampleEmission(TRANSFORM_TEX(uv, _EmissionMap), _EmissionColor.rgb,
        TEXTURE2D_ARGS(_EmissionMap, sampler_EmissionMap));
    surface.occlusion = lerp(1.0h, saturate(occlusion), saturate(_AOStrength));

    // Color AO is applied in the indirect lighting stage. Keep native screen-space AO independent.
    surface.material.occlusion = 1.0h;
    return surface;
}

#endif
