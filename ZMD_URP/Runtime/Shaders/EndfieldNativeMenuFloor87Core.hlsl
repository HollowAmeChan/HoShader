// Original event 87-ps arithmetic; reversible symbol and native semantic adaptation.
// Raw captured matrices only. Samplers are caller supplied; no live-state parity claim.
#ifndef ENDFIELD_NATIVE_MENU_FLOOR_87_PS_INCLUDED
#define ENDFIELD_NATIVE_MENU_FLOOR_87_PS_INCLUDED
// Original 061736 draw 87, ps; HGRP/Effect/VFXDistanceField, ForwardOnly.
// Original DXBC SHA-256 088CECC8554D97202E56F504277A643A790F0089C315ADA560C6DFB3C118D4C0.
// Direct serialized candidates retained; emitted names agree across every candidate.
// Arithmetic text reverses byte-for-byte to the original decompiler output.
cbuffer EFF87_RawCB0 : register(b0)
{
    float4 EFF87_CB0[45] : packoffset(c0);
};

cbuffer EFF87_RawCB1 : register(b1)
{
    float4 EFF87_CB1[88] : packoffset(c0);
};

cbuffer EFF87_RawCB2 : register(b2)
{
    float4 EFF87_CB2[7] : packoffset(c0);
};

Texture2D<float4> _EndfieldFloorSDF : register(t0);
Texture2D<float4> _EndfieldFloorBase : register(t1);
Texture3D<float4> _EndfieldFloorScattering : register(t2);

#define EFF87__WorldSpaceCameraPos_Internal (EFF87_CB0[44u])
#define EFF87__PrevCamPosRWS_Internal (EFF87_CB0[81u])
#define EFF87__ScreenSize (EFF87_CB1[0u])
#define EFF87_unity_OrthoParams (EFF87_CB1[4u])
#define EFF87__GlobalMipBias (EFF87_CB1[26u].x)
#define EFF87__FrameCount (EFF87_CB1[26u].w)
#define EFF87__ExposureWithMiscParams (EFF87_CB1[27u])
#define EFF87__AtmosphereFogParams0 (EFF87_CB1[71u])
#define EFF87__AtmosphereFogParams1 (EFF87_CB1[72u])
#define EFF87__AtmosphereFogParams2 (EFF87_CB1[73u])
#define EFF87__AtmosphereFogParams3 (EFF87_CB1[74u])
#define EFF87__AtmosphereFogParams4 (EFF87_CB1[75u])
#define EFF87__AtmosphereFogParams5 (EFF87_CB1[76u])
#define EFF87__ExponentialFogParams0 (EFF87_CB1[77u])
#define EFF87__ExponentialFogParams1 (EFF87_CB1[78u])
#define EFF87__ExponentialFogParams2 (EFF87_CB1[79u])
#define EFF87__ExponentialFogParams3 (EFF87_CB1[80u])
#define EFF87__ExponentialFogParams4 (EFF87_CB1[81u])
#define EFF87__ExponentialFogParams5 (EFF87_CB1[82u])
#define EFF87__VolumetricFogParams0 (EFF87_CB1[83u])
#define EFF87__VolumetricFogParams1 (EFF87_CB1[84u])
#define EFF87__VolumetricFogParams2 (EFF87_CB1[85u])
#define EFF87__VolumetricFogParams3 (EFF87_CB1[86u])
#define EFF87__VolumetricFogParams4 (EFF87_CB1[87u])
#define EFF87__TaaJitterStrength (EFF87_CB1[19u])
#define EFF87__IgnorePostExposure (EFF87_CB2[0u].y)
#define EFF87__TintColorIntensity (EFF87_CB2[0u].z)
#define EFF87__TintColorAlpha (EFF87_CB2[1u].y)
#define EFF87__Responsive (EFF87_CB2[1u].z)
#define EFF87__SurfaceType (EFF87_CB2[1u].w)
#define EFF87__EnableTransparentMV (EFF87_CB2[2u].z)
#define EFF87__TintColor (EFF87_CB2[3u])
#define EFF87__BaseTex_ST (EFF87_CB2[6u])
#define EFF87__SDFSwitchEnd (EFF87_CB2[2u].y)
#define EFF87__BlendSDFTex_ST (EFF87_CB2[5u])
#define EFF87__BlendTint (EFF87_CB2[4u])
#define EFF87__SDFSwitchStart (EFF87_CB2[2u].x)

static float4 EFF87_gl_FragCoord;
static float2 EFF87_TEXCOORD;
static float2 EFF87_TEXCOORD_1;
static float4 EFF87_TEXCOORD_2;
static float3 EFF87_TEXCOORD_3;
static float3 EFF87_TEXCOORD_4;
static uint EFF87_TEXCOORD_5;
static float4 EFF87_SV_Target;
static float4 EFF87_SV_Target_1;

struct EFF87_Input
{
    float4 EFF87_gl_FragCoord : SV_Position;
    float2 EFF87_TEXCOORD : TEXCOORD0;
    float2 EFF87_TEXCOORD_1 : TEXCOORD1;
    float4 EFF87_TEXCOORD_2 : TEXCOORD2;
    float3 EFF87_TEXCOORD_3 : TEXCOORD3;
    float3 EFF87_TEXCOORD_4 : TEXCOORD4;
    uint EFF87_TEXCOORD_5 : TEXCOORD5;
};

struct EFF87_Output
{
    float4 EFF87_SV_Target : SV_Target0;
    float4 EFF87_SV_Target_1 : SV_Target1;
};

void EFF87_Body()
{
    float _72 = mad(EFF87_gl_FragCoord.x * EFF87__ScreenSize.z, 2.0f, -1.0f);
    float _76 = (-0.0f) - mad(EFF87_gl_FragCoord.y * EFF87__ScreenSize.w, 2.0f, -1.0f);
    float _124 = mad(EFF87_CB0[26u].w, EFF87_gl_FragCoord.z, mad(EFF87_CB0[24u].w, _72, _76 * EFF87_CB0[25u].w)) + EFF87_CB0[27u].w;
    float _125 = (mad(EFF87_CB0[26u].x, EFF87_gl_FragCoord.z, mad(EFF87_CB0[24u].x, _72, _76 * EFF87_CB0[25u].x)) + EFF87_CB0[27u].x) / _124;
    float _126 = (mad(EFF87_CB0[26u].y, EFF87_gl_FragCoord.z, mad(EFF87_CB0[24u].y, _72, _76 * EFF87_CB0[25u].y)) + EFF87_CB0[27u].y) / _124;
    float _127 = (mad(EFF87_CB0[26u].z, EFF87_gl_FragCoord.z, mad(EFF87_CB0[24u].z, _72, _76 * EFF87_CB0[25u].z)) + EFF87_CB0[27u].z) / _124;
    float _144 = mad(EFF87_CB0[2u].z, _127, mad(EFF87_CB0[0u].z, _125, _126 * EFF87_CB0[1u].z)) + EFF87_CB0[3u].z;
    bool _150 = 0.0f == EFF87_unity_OrthoParams.w;
    uint4 _167 = asuint(EFF87_CB0[0u]);
    uint _168 = _167.z;
    uint4 _172 = asuint(EFF87_CB0[1u]);
    uint _173 = _172.z;
    uint4 _177 = asuint(EFF87_CB0[2u]);
    uint _178 = _177.z;
    float _184 = asfloat(_150 ? asuint(((-0.0f) - _125) + EFF87__WorldSpaceCameraPos_Internal.x) : _168);
    float _186 = asfloat(_150 ? asuint(((-0.0f) - _126) + EFF87__WorldSpaceCameraPos_Internal.y) : _173);
    float _188 = asfloat(_150 ? asuint(((-0.0f) - _127) + EFF87__WorldSpaceCameraPos_Internal.z) : _178);
    float _189 = dot(float3(_184, _186, _188), float3(_184, _186, _188));
    float _194 = rsqrt(max(_189, 9.9999999392252902907785028219223e-09f));
    float _195 = _194 * _184;
    float _196 = _194 * _186;
    float _197 = _194 * _188;
    float _198 = _194 * _189;
    float4 _219 = _EndfieldFloorBase.SampleBias(EFF_BaseSampler, float2(mad(EFF87_TEXCOORD.x, EFF87__BaseTex_ST.x, EFF87__BaseTex_ST.z), mad(EFF87_TEXCOORD.y, EFF87__BaseTex_ST.y, EFF87__BaseTex_ST.w)), EFF87__GlobalMipBias);
    float _234 = _219.w * EFF87__TintColor.w;
    float _248 = mad(EFF87__IgnorePostExposure, (-1.0f) + EFF87__ExposureWithMiscParams.y, 1.0f);
    float _256 = _234 * EFF87__TintColorAlpha;
    float4 _276 = _EndfieldFloorSDF.SampleBias(EFF_SDFSampler, float2(mad(EFF87_TEXCOORD.x, EFF87__BlendSDFTex_ST.x, EFF87__BlendSDFTex_ST.z), mad(EFF87_TEXCOORD.y, EFF87__BlendSDFTex_ST.y, EFF87__BlendSDFTex_ST.w)), EFF87__GlobalMipBias);
    float _279 = _276.w;
    float _281 = ((-0.0f) - _276.x) + 0.5f;
    float _283 = ddx_coarse(_281);
    float _284 = ddy_coarse(_281);
    float _311 = clamp(((-0.0f) - mad(clamp((abs(_144) + ((-0.0f) - EFF87__SDFSwitchStart)) / (((-0.0f) - EFF87__SDFSwitchStart) + EFF87__SDFSwitchEnd), 0.0f, 1.0f), ((-0.0f) - _281) + (_281 / sqrt(dot(float2(_283, _284), float2(_283, _284)))), _281)) + 0.5f, 0.0f, 1.0f);
    float _328 = clamp(mad(_234, EFF87__TintColorAlpha, _279) * EFF87__BlendTint.w, 0.0f, 1.0f);
    float _332 = mad(_328 * (_311 * EFF87__BlendTint.x), _279, _248 * ((_219.x * EFF87__TintColor.x) * EFF87__TintColorIntensity));
    float _333 = mad(_328 * (_311 * EFF87__BlendTint.y), _279, _248 * ((_219.y * EFF87__TintColor.y) * EFF87__TintColorIntensity));
    float _334 = mad(_328 * (_311 * EFF87__BlendTint.z), _279, _248 * ((_219.z * EFF87__TintColor.z) * EFF87__TintColorIntensity));
    float _337 = max(EFF87_TEXCOORD_3.z, 9.9999999392252902907785028219223e-09f);
    float _346 = max(EFF87_TEXCOORD_4.z, 9.9999999392252902907785028219223e-09f);
    float _355 = ((-0.0f) - (EFF87_TEXCOORD_4.x / _346)) + (EFF87_TEXCOORD_3.x / _337);
    float _356 = ((-0.0f) - (EFF87_TEXCOORD_4.y / _346)) + (EFF87_TEXCOORD_3.y / _337);
    float _366 = max(mad(_126, EFF87__AtmosphereFogParams3.w, EFF87__AtmosphereFogParams4.w), 0.00999999977648258209228515625f);
    float _398 = (((((-0.0f) - exp2(_366 * (-1.44269502162933349609375f))) + 1.0f) / _366) * exp2(mad(_126, EFF87__AtmosphereFogParams3.w, EFF87__AtmosphereFogParams5.w) * 1.44269502162933349609375f)) * ((-0.0f) - max(mad(_198, EFF87__AtmosphereFogParams1.w, (-0.0f) - EFF87__AtmosphereFogParams0.w), 0.0f));
    float _411 = exp2((_398 * EFF87__AtmosphereFogParams2.x) * 1.44269502162933349609375f);
    float _412 = exp2((_398 * EFF87__AtmosphereFogParams2.y) * 1.44269502162933349609375f);
    float _413 = exp2((_398 * EFF87__AtmosphereFogParams2.z) * 1.44269502162933349609375f);
    float _422 = dot(float3((-0.0f) - _195, (-0.0f) - _196, (-0.0f) - _197), float3(EFF87__AtmosphereFogParams1.xyz));
    float _439 = mad(EFF87__AtmosphereFogParams2.w, EFF87__AtmosphereFogParams2.w, 1.0f) + ((-0.0f) - dot(_422.xx, EFF87__AtmosphereFogParams2.w.xx));
    float _894;
    float _895;
    float _896;
    float _897;
    if (0.0f < EFF87__VolumetricFogParams0.z)
    {
        uint _449 = uint(EFF87_gl_FragCoord.x);
        uint _450 = uint(EFF87_gl_FragCoord.y);
        uint _461 = (_450 * 1664525u) + 1013904223u;
        uint _463 = ((7u & asuint(EFF87_CB1[26u]).w) * 1664525u) + 1013904223u;
        uint _465 = (_461 * _463) + ((_449 * 1664525u) + 1013904223u);
        uint _467 = (_463 * _465) + _461;
        uint _469 = (_465 * _467) + _463;
        uint _471 = (_467 * _469) + _465;
        float _478 = dot(float3((-0.0f) - _195, (-0.0f) - _196, (-0.0f) - _197), float3((-0.0f) - asfloat(_168), (-0.0f) - asfloat(_173), (-0.0f) - asfloat(_178)));
        float _485 = _126 + ((-0.0f) - EFF87__WorldSpaceCameraPos_Internal.y);
        float _497 = asfloat(asuint(1.0f / _478) & ((5.9604644775390625e-08f < _478) ? 4294967295u : 0u)) * EFF87__VolumetricFogParams0.w;
        float _498 = 1.0f / _198;
        float _499 = _498 * _497;
        float _503 = mad(_499, _485, EFF87__WorldSpaceCameraPos_Internal.y);
        float _505 = mad((-0.0f) - _499, _485, _485);
        float _507 = mad((-0.0f) - _497, _498, 1.0f);
        float _514 = max(_505 * EFF87__ExponentialFogParams0.z, -127.0f);
        float _521 = max(_505 * EFF87__ExponentialFogParams3.x, -127.0f);
        float _583 = mad(exp2((-0.0f) - max((_503 + ((-0.0f) - EFF87__ExponentialFogParams0.x)) * EFF87__ExponentialFogParams0.z, -127.0f)) * EFF87__ExponentialFogParams0.y, asfloat((5.9604644775390625e-08f < abs(_514)) ? asuint((((-0.0f) - exp2((-0.0f) - _514)) + 1.0f) / _514) : asuint(mad((-0.0f) - _514, 0.2402265071868896484375f, 0.693147182464599609375f))), asfloat((5.9604644775390625e-08f < abs(_521)) ? asuint((((-0.0f) - exp2((-0.0f) - _521)) + 1.0f) / _521) : asuint(mad((-0.0f) - _521, 0.2402265071868896484375f, 0.693147182464599609375f))) * (exp2((-0.0f) - max((_503 + ((-0.0f) - EFF87__ExponentialFogParams3.z)) * EFF87__ExponentialFogParams3.x, -127.0f)) * EFF87__ExponentialFogParams3.y));
        float _595 = clamp(mad(_198, EFF87__ExponentialFogParams1.w, EFF87__ExponentialFogParams1.z), 0.0f, 1.0f);
        float _608 = min(_595 + (clamp(mad(_198, EFF87__ExponentialFogParams1.y, EFF87__ExponentialFogParams1.x), 0.0f, 1.0f) + max(min(exp2((-0.0f) - ((_198 * _507) * _583)), 1.0f), EFF87__ExponentialFogParams2.w)), 1.0f);
        float4 _654 = _EndfieldFloorScattering.SampleLevel(EFF_FogSampler, float3(mad(mad(float(_471 >> 16u), 3.05180437862873077392578125e-05f, -1.0f), EFF87__VolumetricFogParams4.w, float(_449)) * EFF87__VolumetricFogParams2.x, mad(mad(float(((_469 * _471) + _467) >> 16u), 3.05180437862873077392578125e-05f, -1.0f), EFF87__VolumetricFogParams4.w, float(_450)) * EFF87__VolumetricFogParams2.y, (log2(mad(abs(_144), EFF87__VolumetricFogParams1.x, EFF87__VolumetricFogParams1.y)) * EFF87__VolumetricFogParams1.z) / EFF87__VolumetricFogParams0.z), 0.0f);
        float _669 = clamp((abs(_144) + ((-0.0f) - EFF87__VolumetricFogParams3.z)) * 1000000.0f, 0.0f, 1.0f);
        float _677 = mad(_669, _654.w + (-1.0f), 1.0f);
        float _679 = ((-0.0f) - _608) + 1.0f;
        float _696 = exp2(log2(clamp(dot(float3(_195, _196, _197), float3(EFF87__ExponentialFogParams4.xyz)), 0.0f, 1.0f)) * EFF87__ExponentialFogParams5.w);
        float _716 = ((-0.0f) - min(exp2((-0.0f) - (max(mad(_507, _198, (-0.0f) - EFF87__ExponentialFogParams4.w), 0.0f) * _583)), 1.0f)) + 1.0f;
        float _721 = ((-0.0f) - _595) + 1.0f;
        _894 = _608 * _677;
        _895 = mad(mad(EFF87__ExponentialFogParams2.x, _679, _721 * (_716 * (_696 * EFF87__ExponentialFogParams5.x))), _677, mad(_669, _654.x + (-0.0f), 0.0f));
        _896 = mad(mad(EFF87__ExponentialFogParams2.y, _679, _721 * (_716 * (_696 * EFF87__ExponentialFogParams5.y))), _677, mad(_669, _654.y + (-0.0f), 0.0f));
        _897 = mad(mad(EFF87__ExponentialFogParams2.z, _679, _721 * (_716 * (_696 * EFF87__ExponentialFogParams5.z))), _677, mad(_669, _654.z + (-0.0f), 0.0f));
    }
    else
    {
        float _741 = _126 + ((-0.0f) - EFF87__WorldSpaceCameraPos_Internal.y);
        float _750 = max(_741 * EFF87__ExponentialFogParams3.x, -127.0f);
        float _763 = max(_741 * EFF87__ExponentialFogParams0.z, -127.0f);
        float _817 = mad(exp2((-0.0f) - max((EFF87__WorldSpaceCameraPos_Internal.y + ((-0.0f) - EFF87__ExponentialFogParams0.x)) * EFF87__ExponentialFogParams0.z, -127.0f)) * EFF87__ExponentialFogParams0.y, asfloat((5.9604644775390625e-08f < abs(_763)) ? asuint((((-0.0f) - exp2((-0.0f) - _763)) + 1.0f) / _763) : asuint(mad((-0.0f) - _763, 0.2402265071868896484375f, 0.693147182464599609375f))), asfloat((5.9604644775390625e-08f < abs(_750)) ? asuint((((-0.0f) - exp2((-0.0f) - _750)) + 1.0f) / _750) : asuint(mad((-0.0f) - _750, 0.2402265071868896484375f, 0.693147182464599609375f))) * (exp2((-0.0f) - max((EFF87__WorldSpaceCameraPos_Internal.y + ((-0.0f) - EFF87__ExponentialFogParams3.z)) * EFF87__ExponentialFogParams3.x, -127.0f)) * EFF87__ExponentialFogParams3.y));
        float _828 = clamp(mad(_198, EFF87__ExponentialFogParams1.w, EFF87__ExponentialFogParams1.z), 0.0f, 1.0f);
        float _840 = min(_828 + (clamp(mad(_198, EFF87__ExponentialFogParams1.y, EFF87__ExponentialFogParams1.x), 0.0f, 1.0f) + max(min(exp2((-0.0f) - (_198 * _817)), 1.0f), EFF87__ExponentialFogParams2.w)), 1.0f);
        float _842 = ((-0.0f) - _840) + 1.0f;
        float _857 = exp2(log2(clamp(dot(float3(_195, _196, _197), float3(EFF87__ExponentialFogParams4.xyz)), 0.0f, 1.0f)) * EFF87__ExponentialFogParams5.w);
        float _877 = ((-0.0f) - min(exp2((-0.0f) - (max(mad(_189, _194, (-0.0f) - EFF87__ExponentialFogParams4.w), 0.0f) * _817)), 1.0f)) + 1.0f;
        float _882 = ((-0.0f) - _828) + 1.0f;
        _894 = _840;
        _895 = mad(EFF87__ExponentialFogParams2.x, _842, (_877 * (_857 * EFF87__ExponentialFogParams5.x)) * _882);
        _896 = mad(EFF87__ExponentialFogParams2.y, _842, (_877 * (_857 * EFF87__ExponentialFogParams5.y)) * _882);
        _897 = mad(EFF87__ExponentialFogParams2.z, _842, (_877 * (_857 * EFF87__ExponentialFogParams5.z)) * _882);
    }
    float _902 = mad(_422, _422, 1.0f) * 0.0596831031143665313720703125f;
    float _931 = mad((-0.0f) - EFF87__AtmosphereFogParams2.w, EFF87__AtmosphereFogParams2.w, 1.0f) / max(sqrt(_439) * (_439 * 12.56637096405029296875f), 0.001000000047497451305389404296875f);
    EFF87_SV_Target.x = mad(_332, _894 * _411, mad((clamp(mad(EFF87__AtmosphereFogParams4.x, _931, mad(EFF87__AtmosphereFogParams3.x, _902, EFF87__AtmosphereFogParams5.x)), 0.0f, 1.0f) * 255.0f) * (((-0.0f) - _411) + 1.0f), _894, _895));
    EFF87_SV_Target.y = mad(_333, _894 * _412, mad((clamp(mad(EFF87__AtmosphereFogParams4.y, _931, mad(EFF87__AtmosphereFogParams3.y, _902, EFF87__AtmosphereFogParams5.y)), 0.0f, 1.0f) * 255.0f) * (((-0.0f) - _412) + 1.0f), _894, _896));
    EFF87_SV_Target.z = mad(_334, _894 * _413, mad((clamp(mad(EFF87__AtmosphereFogParams4.z, _931, mad(EFF87__AtmosphereFogParams3.z, _902, EFF87__AtmosphereFogParams5.z)), 0.0f, 1.0f) * 255.0f) * (((-0.0f) - _413) + 1.0f), _894, _897));
    float _975 = (-0.0f) - _356;
    float _1003 = clamp((1.0f + EFF87__EnableTransparentMV) + ((-0.0f) - EFF87__SurfaceType), 0.0f, 1.0f);
    EFF87_SV_Target_1.x = min(_1003 * mad(float(int((0u - ((0.0f < _355) ? 4294967295u : 0u)) + ((_355 < 0.0f) ? 4294967295u : 0u))) * sqrt(sqrt(abs(_355 * 0.5f))), 0.5f, 0.5f), 1.0f);
    EFF87_SV_Target_1.y = min(_1003 * mad(float(int((0u - ((0.0f < _975) ? 4294967295u : 0u)) + ((_975 < 0.0f) ? 4294967295u : 0u))) * sqrt(sqrt(abs(_356 * (-0.5f)))), 0.5f, 0.5f), 1.0f);
    EFF87_SV_Target_1.w = asfloat(((0.5f < clamp(max(_256, _256 * dot(float3(_332, _333, _334), float3(0.21267290413379669189453125f, 0.715152204036712646484375f, 0.072175003588199615478515625f))) * 10.0f, 0.0f, 1.0f)) ? 4294967295u : 0u) & 1065353216u) * (EFF87__SurfaceType * EFF87__Responsive);
    EFF87_SV_Target.w = _256;
    EFF87_SV_Target_1.z = 1.0f;
}

EFF87_Output EFF87_Fragment(EFF87_Input stage_input)
{
    EFF87_gl_FragCoord = stage_input.EFF87_gl_FragCoord;
    EFF87_gl_FragCoord.w = 1.0 / EFF87_gl_FragCoord.w;
    EFF87_TEXCOORD = stage_input.EFF87_TEXCOORD;
    EFF87_TEXCOORD_1 = stage_input.EFF87_TEXCOORD_1;
    EFF87_TEXCOORD_2 = stage_input.EFF87_TEXCOORD_2;
    EFF87_TEXCOORD_3 = stage_input.EFF87_TEXCOORD_3;
    EFF87_TEXCOORD_4 = stage_input.EFF87_TEXCOORD_4;
    EFF87_TEXCOORD_5 = stage_input.EFF87_TEXCOORD_5;
    EFF87_Body();
    EFF87_Output stage_output;
    stage_output.EFF87_SV_Target = EFF87_SV_Target;
    stage_output.EFF87_SV_Target_1 = EFF87_SV_Target_1;
    return stage_output;
}

#endif
