// Original event 54-ps arithmetic; reversible symbol and native semantic adaptation.
// Raw captured matrices only. Samplers are caller supplied; no live-state parity claim.
#ifndef ENDFIELD_NATIVE_MENU_FLOOR_54_PS_INCLUDED
#define ENDFIELD_NATIVE_MENU_FLOOR_54_PS_INCLUDED
// Original 061736 draw 54, ps; HGRP/Effect/VFXDistanceField, HGBuffer.
// Original DXBC SHA-256 20B7CAF186A6CFA565F2B6BFDD7505E25CA8960D0C4EA7370AD0BF1C2CAD9154.
// Direct serialized candidates retained; emitted names agree across every candidate.
// Motion uses the original float2 operation grouping; scalar decompiler output
// changes packed 10-bit motion values after recompilation. Other math is unchanged.
cbuffer EFF54_RawCB0 : register(b0)
{
    float4 EFF54_CB0[28] : packoffset(c0);
};

cbuffer EFF54_RawCB1 : register(b1)
{
    float4 EFF54_CB1[28] : packoffset(c0);
};

cbuffer EFF54_RawCB2 : register(b2)
{
    float4 EFF54_CB2[7] : packoffset(c0);
};

Texture2D<float4> _EndfieldFloorSDF : register(t0);
Texture2D<float4> _EndfieldFloorBase : register(t1);

#define EFF54__GlobalMipBias (EFF54_CB1[26u].x)
#define EFF54__ExposureWithMiscParams (EFF54_CB1[27u])
#define EFF54__TaaJitterStrength (EFF54_CB1[19u])
#define EFF54__IgnorePostExposure (EFF54_CB2[0u].y)
#define EFF54__TintColorIntensity (EFF54_CB2[0u].z)
#define EFF54__TintColorAlpha (EFF54_CB2[1u].y)
#define EFF54__Responsive (EFF54_CB2[1u].z)
#define EFF54__SurfaceType (EFF54_CB2[1u].w)
#define EFF54__EnableTransparentMV (EFF54_CB2[2u].z)
#define EFF54__TintColor (EFF54_CB2[3u])
#define EFF54__BaseTex_ST (EFF54_CB2[6u])
#define EFF54__WorldSpaceCameraPos_Internal (EFF54_CB0[44u])
#define EFF54__PrevCamPosRWS_Internal (EFF54_CB0[81u])
#define EFF54__ScreenSize (EFF54_CB1[0u])
#define EFF54__SDFSwitchEnd (EFF54_CB2[2u].y)
#define EFF54__BlendSDFTex_ST (EFF54_CB2[5u])
#define EFF54__BlendTint (EFF54_CB2[4u])
#define EFF54__SDFSwitchStart (EFF54_CB2[2u].x)

static float4 EFF54_gl_FragCoord;
static float2 EFF54_TEXCOORD;
static float2 EFF54_TEXCOORD_1;
static float4 EFF54_TEXCOORD_2;
static float3 EFF54_TEXCOORD_3;
static float3 EFF54_TEXCOORD_4;
static uint EFF54_TEXCOORD_5;
static float4 EFF54_SV_Target;
static float4 EFF54_SV_Target_1;
static float4 EFF54_SV_Target_2;
static float4 EFF54_SV_Target_3;
static float4 EFF54_SV_Target_4;

struct EFF54_Input
{
    float4 EFF54_gl_FragCoord : SV_Position;
    float2 EFF54_TEXCOORD : TEXCOORD0;
    float2 EFF54_TEXCOORD_1 : TEXCOORD1;
    float4 EFF54_TEXCOORD_2 : TEXCOORD2;
    float3 EFF54_TEXCOORD_3 : TEXCOORD3;
    float3 EFF54_TEXCOORD_4 : TEXCOORD4;
    uint EFF54_TEXCOORD_5 : TEXCOORD5;
};

struct EFF54_Output
{
    float4 EFF54_SV_Target : SV_Target0;
    float4 EFF54_SV_Target_1 : SV_Target1;
    float4 EFF54_SV_Target_2 : SV_Target2;
    float4 EFF54_SV_Target_3 : SV_Target3;
    float4 EFF54_SV_Target_4 : SV_Target4;
};

void EFF54_Body()
{
    EFF54_SV_Target.x = 0.0f;
    EFF54_SV_Target.y = 0.0f;
    EFF54_SV_Target.z = 0.0f;
    EFF54_SV_Target.w = 0.5f;
    float _77 = mad(EFF54_gl_FragCoord.x * EFF54__ScreenSize.z, 2.0f, -1.0f);
    float _81 = (-0.0f) - mad(EFF54_gl_FragCoord.y * EFF54__ScreenSize.w, 2.0f, -1.0f);
    float _128 = mad(EFF54_CB0[26u].w, EFF54_gl_FragCoord.z, mad(EFF54_CB0[24u].w, _77, _81 * EFF54_CB0[25u].w)) + EFF54_CB0[27u].w;
    float _164 = clamp((abs(mad(EFF54_CB0[2u].z, (mad(EFF54_CB0[26u].z, EFF54_gl_FragCoord.z, mad(EFF54_CB0[24u].z, _77, _81 * EFF54_CB0[25u].z)) + EFF54_CB0[27u].z) / _128, mad(EFF54_CB0[0u].z, (mad(EFF54_CB0[26u].x, EFF54_gl_FragCoord.z, mad(EFF54_CB0[24u].x, _77, _81 * EFF54_CB0[25u].x)) + EFF54_CB0[27u].x) / _128, ((mad(EFF54_CB0[26u].y, EFF54_gl_FragCoord.z, mad(EFF54_CB0[24u].y, _77, _81 * EFF54_CB0[25u].y)) + EFF54_CB0[27u].y) / _128) * EFF54_CB0[1u].z)) + EFF54_CB0[3u].z) + ((-0.0f) - EFF54__SDFSwitchStart)) / (((-0.0f) - EFF54__SDFSwitchStart) + EFF54__SDFSwitchEnd), 0.0f, 1.0f);
    float4 _185 = _EndfieldFloorSDF.SampleBias(EFF_SDFSampler, float2(mad(EFF54_TEXCOORD.x, EFF54__BlendSDFTex_ST.x, EFF54__BlendSDFTex_ST.z), mad(EFF54_TEXCOORD.y, EFF54__BlendSDFTex_ST.y, EFF54__BlendSDFTex_ST.w)), EFF54__GlobalMipBias);
    float _188 = _185.w;
    float _190 = ((-0.0f) - _185.x) + 0.5f;
    float _191 = ddx_coarse(_190);
    float _192 = ddy_coarse(_190);
    float _203 = clamp(((-0.0f) - mad(_164, ((-0.0f) - _190) + (_190 / sqrt(dot(float2(_191, _192), float2(_191, _192)))), _190)) + 0.5f, 0.0f, 1.0f);
    float4 _232 = _EndfieldFloorBase.SampleBias(EFF_BaseSampler, float2(mad(EFF54_TEXCOORD.x, EFF54__BaseTex_ST.x, EFF54__BaseTex_ST.z), mad(EFF54_TEXCOORD.y, EFF54__BaseTex_ST.y, EFF54__BaseTex_ST.w)), EFF54__GlobalMipBias);
    float _247 = _232.w * EFF54__TintColor.w;
    float _256 = clamp(mad(_247, EFF54__TintColorAlpha, _188) * EFF54__BlendTint.w, 0.0f, 1.0f);
    float _269 = _247 * EFF54__TintColorAlpha;
    float _277 = mad(EFF54__IgnorePostExposure, (-1.0f) + EFF54__ExposureWithMiscParams.y, 1.0f);
    EFF54_SV_Target_1.w = asfloat(((0.5f < clamp(max(_269, _269 * dot(float3(mad((_203 * EFF54__BlendTint.x) * _256, _188, ((_232.x * EFF54__TintColor.x) * EFF54__TintColorIntensity) * _277), mad((_203 * EFF54__BlendTint.y) * _256, _188, ((_232.y * EFF54__TintColor.y) * EFF54__TintColorIntensity) * _277), mad((_203 * EFF54__BlendTint.z) * _256, _188, ((_232.z * EFF54__TintColor.z) * EFF54__TintColorIntensity) * _277)), float3(0.21267290413379669189453125f, 0.715152204036712646484375f, 0.072175003588199615478515625f))) * 10.0f, 0.0f, 1.0f)) ? 4294967295u : 0u) & 1065353216u) * (EFF54__SurfaceType * EFF54__Responsive);
    float2 originalCurrentNdc = EFF54_TEXCOORD_3.xy / max(EFF54_TEXCOORD_3.z, 9.9999999392252902907785028219223e-09f);
    float2 originalPreviousNdc = EFF54_TEXCOORD_4.xy / max(EFF54_TEXCOORD_4.z, 9.9999999392252902907785028219223e-09f);
    float2 originalDelta = originalCurrentNdc - originalPreviousNdc;
    float2 originalSignedDelta = float2(originalDelta.x, -originalDelta.y);
    uint2 originalPositiveMask = originalSignedDelta > 0.0f ? 4294967295u : 0u;
    uint2 originalNegativeMask = originalSignedDelta < 0.0f ? 4294967295u : 0u;
    float2 originalSign = float2(asint((0u - originalPositiveMask) + originalNegativeMask));
    float2 originalMagnitude = sqrt(sqrt(abs(originalDelta * float2(0.5f,-0.5f))));
    float2 originalEncoded = mad(originalSign * originalMagnitude,0.5f,0.5f);
    float originalEnabled = saturate((1.0f + EFF54__EnableTransparentMV) - EFF54__SurfaceType);
    EFF54_SV_Target_1.xy = originalEnabled * originalEncoded;
    EFF54_SV_Target_1.z = 1.0f;
    EFF54_SV_Target_2.x = 0.0f;
    EFF54_SV_Target_2.y = 1.0f;
    EFF54_SV_Target_2.z = 0.0f;
    EFF54_SV_Target_2.w = 0.0f;
    EFF54_SV_Target_3.x = 0.5f;
    EFF54_SV_Target_3.y = 0.5f;
    EFF54_SV_Target_3.z = 1.0f;
    EFF54_SV_Target_3.w = 0.0f;
    EFF54_SV_Target_4.x = EFF54__TintColor.x;
    EFF54_SV_Target_4.y = EFF54__TintColor.y;
    EFF54_SV_Target_4.z = EFF54__TintColor.z;
    EFF54_SV_Target_4.w = 0.0f;
}

EFF54_Output EFF54_Fragment(EFF54_Input stage_input)
{
    EFF54_gl_FragCoord = stage_input.EFF54_gl_FragCoord;
    EFF54_gl_FragCoord.w = 1.0 / EFF54_gl_FragCoord.w;
    EFF54_TEXCOORD = stage_input.EFF54_TEXCOORD;
    EFF54_TEXCOORD_1 = stage_input.EFF54_TEXCOORD_1;
    EFF54_TEXCOORD_2 = stage_input.EFF54_TEXCOORD_2;
    EFF54_TEXCOORD_3 = stage_input.EFF54_TEXCOORD_3;
    EFF54_TEXCOORD_4 = stage_input.EFF54_TEXCOORD_4;
    EFF54_TEXCOORD_5 = stage_input.EFF54_TEXCOORD_5;
    EFF54_Body();
    EFF54_Output stage_output;
    stage_output.EFF54_SV_Target = EFF54_SV_Target;
    stage_output.EFF54_SV_Target_1 = EFF54_SV_Target_1;
    stage_output.EFF54_SV_Target_2 = EFF54_SV_Target_2;
    stage_output.EFF54_SV_Target_3 = EFF54_SV_Target_3;
    stage_output.EFF54_SV_Target_4 = EFF54_SV_Target_4;
    return stage_output;
}

#endif
