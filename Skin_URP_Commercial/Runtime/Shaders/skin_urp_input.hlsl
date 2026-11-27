#ifndef HOSHADER_SKIN_URP_INPUT_INCLUDED
#define HOSHADER_SKIN_URP_INPUT_INCLUDED
#include "../../ShaderLibrary/AO/HoAmbientOcclusion.hlsl"
#include "../../ShaderLibrary/Specular/HoSpecular.hlsl"

// HoShader Skin URP —— 材质输入契约。
//
// 这里只放纹理声明、UnityPerMaterial 常量缓冲和与阶段无关的采样工具，
// 不定义任何 Attributes/Varyings。
// 这样 Meta Pass 可以直接引用本文件，同时又引入 URP 自己的
// UniversalMetaPass.hlsl（它同样定义了名为 Attributes/Varyings 的结构）。

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
TEXTURE2D(_NormalMap);    SAMPLER(sampler_NormalMap);
TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);
TEXTURE2D(_SmoothnessMap); SAMPLER(sampler_SmoothnessMap);
TEXTURE2D(_OilMap); SAMPLER(sampler_OilMap);
TEXTURE2D(_RimMask); SAMPLER(sampler_RimMask);
TEXTURE2D(_RimShadeMask); SAMPLER(sampler_RimShadeMask);
TEXTURE2D(_ShadowCurveLUT);
TEXTURE2D(_SkinResponseLUT);

TEXTURE2D(_ShadowStrengthMask);
TEXTURE2D(_ShadowReceiveMask);
TEXTURE2D(_ShadowColorTex);
TEXTURE2D(_Shadow2ndColorTex);
TEXTURE2D(_Shadow3rdColorTex);

// SRP Batcher 要求所有材质属性都声明在 UnityPerMaterial 中，
// 且声明顺序与内容在全部 Pass 中必须完全一致。
// 非纹理属性一个都不能漏，否则 SRP Batcher 会判定该 Shader 不兼容。
CBUFFER_START(UnityPerMaterial)
    float _EnvironmentCubeMode;
    float _HasEnvironmentCube;
    float4 _EnvironmentCubeColor;
    float4 _EnvironmentCube_HDR;
    float _AOSource;
    float _UseEnvironmentLighting;
    float _EnvironmentDiffuseStrength;
    float _EnvironmentReflectionStrength;
    half _UseSpecular;
    float4 _BaseMap_ST;
    half4  _BaseColor;
    half   _AlphaClip;
    half   _Cutoff;
    half   _NormalScale;
    half   _OcclusionStrength;
    half   _Smoothness;
    half   _OilWeight;
    half   _OilSharpness;
    half   _SpecularStrength;
    half   _SpecularAA;
    float4 _ShadowCurveLutSize;
    float4 _SkinResponseLutSize;
    half   _HasShadowCurveLUT;
    half   _HasSkinResponseLUT;
    half   _SkinResponseManualSRGB;
    half   _ShadowPaletteCustom;
    half   _ReceiveShadows;
    half   _AOToShadowStrength;
    half   _SSAOToShadowStrength;
    half   _SkinResponseWeight;
    half   _DiffuseNormalStrength;
    half   _SkinDebugMode;
    half   _EnableRim;
    half4  _RimColor;
    half   _RimPower;
    half   _RimIntensity;
    half   _RimBorder;
    half   _RimBlur;
    half   _RimNormalStrength;
    half   _RimLighting;
    half   _RimDirectionStrength;
    half   _RimDirectionRange;
    half   _RimShadowInfluence;
    half   _RimAlbedoMix;
    half4  _RimBackColor;
    half   _RimBackIntensity;
    half   _RimBackBorder;
    half   _RimBackBlur;
    half   _RimBackRange;
    half   _RimThicknessInfluence;
    half   _EnableRimShade;
    half4  _RimShadeColor;
    half   _RimShadeIntensity;
    half   _RimShadePower;
    half   _RimShadeBorder;
    half   _RimShadeBlur;
    half   _RimShadeNormalStrength;
    half   _RimShadeThicknessInfluence;
    float _ShadowMode;
    #include "../../ShaderLibrary/Shadow/HoThreeBandShadowParameters.hlsl"
CBUFFER_END

half4 SampleAlbedoAlpha(float2 uv)
{
    return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
}

void ApplyAlphaClip(half alpha)
{
#if defined(_ALPHATEST_ON)
    clip(alpha - _Cutoff);
#endif
}

#endif
