#ifndef HOSHADER_SKIN_INPUT_INCLUDED
#define HOSHADER_SKIN_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);
TEXTURE2D(_CoverageMap);
SAMPLER(sampler_CoverageMap);
TEXTURE2D(_SmoothnessMap);
SAMPLER(sampler_SmoothnessMap);
TEXTURE2D(_EmissionMap);
SAMPLER(sampler_EmissionMap);
TEXTURE2D(_BumpMap);
SAMPLER(sampler_BumpMap);
TEXTURE2D(_OcclusionMap);
SAMPLER(sampler_OcclusionMap);
TEXTURE2D(_RealtimeAOMask);
SAMPLER(sampler_RealtimeAOMask);
TEXTURE2D(_RampMap);
float4 _RampMap_TexelSize;
TEXTURE2D(_FaceSdfMap);
TEXTURE2D(_HoTesionStretchBaseColor);
SAMPLER(sampler_HoTesionStretchBaseColor);
TEXTURE2D(_HoTesionStretchNormal);
SAMPLER(sampler_HoTesionStretchNormal);
TEXTURE2D(_HoTesionCompressionBaseColor);
SAMPLER(sampler_HoTesionCompressionBaseColor);
TEXTURE2D(_HoTesionCompressionNormal);
SAMPLER(sampler_HoTesionCompressionNormal);
TEXTURE2D(_SSSThicknessMap);
SAMPLER(sampler_SSSThicknessMap);
TEXTURE2D(_HoSemanticMask);
SAMPLER(sampler_HoSemanticMask);
TEXTURE2D(_OutlineMask);
SAMPLER(sampler_OutlineMask);
TEXTURE2D(_OutlineColorMap);
SAMPLER(sampler_OutlineColorMap);
TEXTURE2D(_OutlineWidthMask);
TEXTURE2D(_OutlineZBiasMask);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    float4 _BaseColor;
    float _AlphaClip;
    float _Cutoff;
    float4 _SmoothnessMap_ST;
    float _SmoothnessMapScale;
    float _UseSmoothnessMap;
    float4 _EmissionMap_ST;
    float4 _EmissionColor;
    float _UseEmission;
    float _EmissionMainStrength;
    float4 _ShadowTint;
    float _BumpScale;
    float _OcclusionStrength;
    float _OcclusionSource;
    float _RealtimeAOStrength;
    float _RealtimeAOContrast;
    float _RealtimeAOLevel;
    float _Smoothness;
    float _SpecularStrength;
    float _DirectSpecularStrength;
    float _UseRamp;
    float _MainLightStrength;
    float _IndirectStrength;
    float _EnvironmentDiffuseStrength;
    float _EnvironmentReflectionStrength;
    float _ReceiveShadows;
    float _ReceiveCastShadows;
    float _UseFaceSdf;
    float _FaceGeometryBlend;
    float _Cull;
    float _UseHoCastShadows;
    float _HoTesionEnabled;
    float _HoTesionStrength;
    float4 _HoTesionMaps;
    float4 _HoTesionStretchBaseColor_ST;
    float4 _HoTesionStretchColor;
    float4 _HoTesionStretchRange;
    float _HoTesionStretchStrength;
    float _HoTesionStretchNormalScale;
    float4 _HoTesionCompressionBaseColor_ST;
    float4 _HoTesionCompressionColor;
    float4 _HoTesionCompressionRange;
    float _HoTesionCompressionStrength;
    float _HoTesionCompressionNormalScale;
    float _HoSSSProfileId;
    float _HoSurfaceThickness;
    float _HoSSSThicknessScale;
    float _HoSurfaceMaterialClassId;
    float _HoSurfaceCurvature;
    float _HoSurfaceTransmittanceHint;
    float _HoSemanticWeight;
    float4 _OutlineMask_ST;
    float4 _OutlineColor;
    float4 _OutlineColorMap_ST;
    float _OutlineEnabled;
    float _OutlineWidthMode;
    float _OutlineWidth;
    float _OutlineWidthMeters;
    float _OutlineDepthBias;
    float _OutlineBaseColorWeight;
    float _OutlineMaskStrength;
    float _OutlineNormalSource;
    float _OutlineFixWidth;
    float _OutlineVertexR2Width;
    float _OutlineDeleteMesh;
    float _OutlineZBias;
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
CBUFFER_END

// Coverage is independent of the base texture alpha, which may carry AO.
float SkinCoverage(float2 rawUV)
{
    return saturate(SAMPLE_TEXTURE2D(_CoverageMap, sampler_CoverageMap, TRANSFORM_TEX(rawUV,_BaseMap)).r * _BaseColor.a);
}
void SkinClipCoverage(float2 rawUV)
{
#if defined(_ALPHATEST_ON)
    clip(SkinCoverage(rawUV)-_Cutoff);
#endif
}
float3 SkinEmission(float2 rawUV,float3 albedo)
{
    if (_UseEmission < 0.5) return 0.0;
    float4 value=SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, TRANSFORM_TEX(rawUV,_EmissionMap))*_EmissionColor;
    return value.rgb*value.a*lerp(1.0,albedo,saturate(_EmissionMainStrength));
}

#endif
