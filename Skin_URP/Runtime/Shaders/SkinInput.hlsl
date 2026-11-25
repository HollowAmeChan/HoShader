#ifndef HOSHADER_SKIN_INPUT_INCLUDED
#define HOSHADER_SKIN_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap);
SAMPLER(sampler_BumpMap);
TEXTURE2D(_OcclusionMap);
SAMPLER(sampler_OcclusionMap);
TEXTURE2D(_RampMap);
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

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    float4 _BaseColor;
    float4 _ShadowTint;
    float _BumpScale;
    float _OcclusionStrength;
    float _OcclusionSource;
    float _Smoothness;
    float _SpecularStrength;
    float _UseRamp;
    float _MainLightStrength;
    float _IndirectStrength;
    float _ReceiveShadows;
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
CBUFFER_END

#endif
