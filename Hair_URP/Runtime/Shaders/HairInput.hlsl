#ifndef HOSHADER_HAIR_INPUT_INCLUDED
#define HOSHADER_HAIR_INPUT_INCLUDED
#include "../../ShaderLibrary/AO/HoAmbientOcclusion.hlsl"
#include "../../ShaderLibrary/MatCap/HoMatCap.hlsl"
#include "../../ShaderLibrary/Outline/HoOutline.hlsl"
#include "../../ShaderLibrary/HoPass/Encoding/HoBufferEncoding.hlsl"

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);

TEXTURE2D(_MatCapMask); SAMPLER(sampler_MatCapMask);

CBUFFER_START(UnityPerMaterial)
    float4 _MatCapMask_ST;
    float4 _BaseMap_ST;
    float4 _BumpMap_ST;
    float4 _HairFlowMap_ST;
    float4 _HairShiftMap_ST;
    float4 _HairPrimaryMask_ST;
    float4 _HairSecondaryMask_ST;
    float4 _HairPackedMap_ST;
    float4 _AOMap_ST;
    float4 _CardLineMap_ST;
    half4 _BaseColor;
    half4 _PrimaryHighlightColor;
    half4 _SecondaryHighlightColor;
    half _BumpScale;
    half _FlipNormal;
    #include "../../ShaderLibrary/Shadow/HoThreeBandShadowParameters.hlsl"
    half _MainLightStrength;
    half _AdditionalLightStrength;
    half _ReceiveShadowStrength;
    half _EnvironmentStrength;
    half _UseEnvironmentLighting;
    half _UseSpecular;
    half _UseMatCap;
    half _UseRim;
    half _OutlineEnabled;
    half _UseAODarkening;
    half _UseLightRim;
    half _AOInput;
    half4 _AODarkColor;
    half _AODarkStrength;
    half4 _MatCapColor;
    half _MatCapStrength;
    half _MatCapBlend;
    half4 _RimColor;
    half _RimStrength;
    half _RimWidth;
    half _RimSoftness;
    half _RimDirectionStrength;
    half _HoRimStrength;
    half _HairInputMode;
    half _HairFlowStrength;
    half _HairShiftStrength;
    half _StrandAxis;
    half _SpecularNormalStrength;
    half _PrimaryHighlightStrength;
    float _PrimaryHighlightWidth;
    half _PrimaryHighlightShift;
    half _SecondaryHighlightStrength;
    float _SecondaryHighlightWidth;
    half _SecondaryHighlightShift;
    half _HoSemanticWeight;
    half4 _OutlineColor;
    float4 _OutlineColorMap_ST;
    float4 _OutlineCoverageMap_ST;
    float _UseOutlineCoverageMap;
    float _OutlineCutoff;
    float _OutlineWidth;
    float _OutlineWidthMode;
    float _OutlineFixWidth;
    float _OutlineVertexR2Width;
    float _OutlineDeleteMesh;
    float _OutlineZBias;
    float _OutlineDepthBias;
    half _OutlineMaskStrength;
    half _OutlineBaseColorWeight;
    half _OutlineUseSmoothNormals;
    half _AlphaClip;
    half _Cutoff;
    half _Cull;
    half _SurfaceMode;
    half _Opacity;
    half _TransparentShadows;
    half _TransparentHoCoverage;
    half _UseHoOIT;
    float _HoOITMaterialQueue;
    half4 _CardLineColor;
    half _CardLineStrength;
    half _SrcBlend;
    half _DstBlend;
    half _DepthWrite;
    float _StencilRef;
    float _StencilReadMask;
    float _StencilWriteMask;
    float _StencilComp;
    float _StencilPass;
    float _StencilFail;
    float _StencilZFail;
    float _OutlineStencilRef;
    float _OutlineStencilReadMask;
    float _OutlineStencilWriteMask;
    float _OutlineStencilComp;
    float _OutlineStencilPass;
    float _OutlineStencilFail;
    float _OutlineStencilZFail;
    float _AdditionalLightSaturation;
    float _AdditionalLightSpecular;
    float _AdditionalLightLimit;
CBUFFER_END

TEXTURE2D(_ShadowStrengthMask);
TEXTURE2D(_ShadowReceiveMask);
TEXTURE2D(_ShadowColorTex);
TEXTURE2D(_Shadow2ndColorTex);
TEXTURE2D(_Shadow3rdColorTex);

half4 SampleHairBase(float2 uv)
{
    return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(uv, _BaseMap));
}

void ClipHairAlpha(half alpha)
{
#if defined(_ALPHATEST_ON)
    clip(alpha - _Cutoff);
#endif
}

bool HairIsTransparent()
{
    return _SurfaceMode > 1.5h;
}

half HairOpacity(half baseAlpha)
{
    return saturate(baseAlpha * _Opacity);
}

void ClipHairHoFrontCoverage(float2 uv)
{
    [branch] if (HairIsTransparent())
    {
        clip(_TransparentHoCoverage - 0.5h);
        clip(HairOpacity(SampleHairBase(uv).a) - max(_Cutoff, 0.001h));
    }
#if defined(_ALPHATEST_ON)
    else
        ClipHairAlpha(SampleHairBase(uv).a);
#endif
}

#endif
