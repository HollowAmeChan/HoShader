// Original draw86 PS arithmetic; explicit caller-supplied varying and raw-CB contract.
// Controlled sampler aliases are defined by the integrating pass. No original sampler-state claim.
// Original 061736 draw 86, ps; HGRP/Effect/VFXBaseV2, ForwardOnly.
// Original DXBC SHA-256 F8849E812223C15F5099686A703E37929432A9C621DCB89538FEC81FE3E7271E.
// Direct serialized candidates retained; emitted names agree across every candidate.
// Arithmetic text reverses byte-for-byte to the original decompiler output.
cbuffer EndfieldWallViewCB : register(b0)
{
    float4 EFW_View[28] : packoffset(c0);
};

cbuffer EndfieldWallGlobalCB : register(b1)
{
    float4 EFW_Global[110] : packoffset(c0);
};

cbuffer EndfieldWallDrawCB : register(b2)
{
    float4 EFW_Draw[4085] : packoffset(c0);
};

cbuffer EndfieldWallMaterialCB : register(b3)
{
    float4 EFW_Material[29] : packoffset(c0);
};

Texture2D<float4> _MainTex : register(t0);
Texture2D<float4> _InkWashDistortNoiseTex : register(t1);

#define EFW_WorldSpaceCameraPos_Internal (EFW_View[44u])
#define EFW_PrevCamPosRWS_Internal (EFW_View[81u])
#define EFW_ScreenSize (EFW_Global[0u])
#define EFW_VFXParams0 (EFW_Global[105u])
#define EFW_GlobalMipBias (EFW_Global[26u].x)
#define EFW_ExposureWithMiscParams (EFW_Global[27u])
#define EFW_VFXParams1 (EFW_Global[106u])
#define EFW_InkWashGlobalParams (EFW_Global[109u])
#define EFW_TaaJitterStrength (EFW_Global[19u])
#define EFW_SurfaceType (EFW_Material[0u].x)
#define EFW_BlendMode (EFW_Material[0u].y)
#define EFW_Responsive (EFW_Material[0u].z)
#define EFW_EnableTransparentMV (EFW_Material[0u].w)
#define EFW_DisableVertColor (EFW_Material[1u].y)
#define EFW_TintColorIntensity (EFW_Material[1u].z)
#define EFW_TintColorAlpha (EFW_Material[1u].w)
#define EFW_ExpThreshold (EFW_Material[2u].y)
#define EFW_ExpIntensity (EFW_Material[2u].z)
#define EFW_IsSceneEffect (EFW_Material[2u].w)
#define EFW_IgnorePostExposure (EFW_Material[3u].x)
#define EFW_TintColor (EFW_Material[4u])
#define EFW_UseMainTexAsAlpha (EFW_Material[5u].y)
#define EFW_MainTexMipmapBias (EFW_Material[5u].z)
#define EFW_MainTex_ST (EFW_Material[9u])
#define EFW_MainTexUVWeights (EFW_Material[8u])
#define EFW_MainTexUVRotateMat (EFW_Material[7u])
#define EFW_MainTexUVSpeed (EFW_Material[6u])
#define EFW_InParticle (EFW_Material[1u].x)
#define EFW_VertCameraOffset (EFW_Material[3u].y)
#define EFW_Time (EFW_Global[20u])
#define EFW_RenderTransparentAfterDOF (EFW_Material[18u].y)
#define EFW_SyncDisturbWithInkWash (EFW_Material[18u].x)
#define EFW_DissolveUseWeight (EFW_Material[17u].w)
#define EFW_DissolveEmissiveEdge (EFW_Material[17u].z)
#define EFW_DisableParticleInstanceColor (EFW_Material[3u].z)
#define EFW_DissolveEdgeSharp (EFW_Material[17u].x)
#define EFW_DissolveScheduleOffset (EFW_Material[17u].y)
#define EFW_InkWashDistortNoiseTex_ST (EFW_Material[28u])
#define EFW_DissolveEmissiveColor (EFW_Material[21u])
#define EFW_PaintOnVFX (EFW_Material[19u].w)
#define EFW_perObjOpacity (EFW_Material[19u].z)
#define EFW_OnlyShowAfterInkWash (EFW_Material[19u].y)
#define EFW_InkWashDistortSpeed (EFW_Material[18u].w)
#define EFW_InkWashDistortIntensity (EFW_Material[18u].z)
#define EFW_UseNearCameraFade (EFW_Material[11u].x)
#define EFW_NearCameraFadeDistanceStart (EFW_Material[11u].y)
#define EFW_NearCameraFadeDistanceEnd (EFW_Material[11u].z)
#define EFW_NearCameraFadeDistanceStart2 (EFW_Material[11u].w)
#define EFW_NearCameraFadeDistanceEnd2 (EFW_Material[12u].x)
#define EFW_UseWeightTex (EFW_Material[13u].z)
#define EFW_UseMask (EFW_Material[13u].w)
#define EFW_UseDissolve (EFW_Material[14u].y)
#define EFW_WeightTexIntensity (EFW_Material[16u].w)

static float4 gl_FragCoord;
static float4 TEXCOORD;
static float4 TEXCOORD_1;
static float4 TEXCOORD_2;
static float3 TEXCOORD_3;
static float3 TEXCOORD_4;
static uint TEXCOORD_5;
static float4 SV_Target;
static float4 SV_Target_1;

struct EFW_Input
{
    float4 TEXCOORD : TEXCOORD0;
    float4 TEXCOORD_1 : TEXCOORD1;
    float4 TEXCOORD_2 : TEXCOORD2;
    float3 TEXCOORD_3 : TEXCOORD3;
    float3 TEXCOORD_4 : TEXCOORD4;
    nointerpolation uint TEXCOORD_5 : TEXCOORD5;
    float4 gl_FragCoord : SV_Position;
};

struct EFW_Output
{
    float4 SV_Target : SV_Target0;
    float4 SV_Target_1 : SV_Target1;
};

void EFW_FragmentBody()
{
    float _66 = gl_FragCoord.x * EFW_ScreenSize.z;
    float _67 = gl_FragCoord.y * EFW_ScreenSize.w;
    float _69 = mad(_66, 2.0f, -1.0f);
    float _73 = (-0.0f) - mad(_67, 2.0f, -1.0f);
    float _121 = mad(EFW_View[26u].w, gl_FragCoord.z, mad(EFW_View[24u].w, _69, _73 * EFW_View[25u].w)) + EFW_View[27u].w;
    uint _152 = (0.0f != EFW_SyncDisturbWithInkWash) ? 4294967295u : 0u;
    uint _154 = (0.0f != EFW_RenderTransparentAfterDOF) ? 4294967295u : 0u;
    uint _156 = _154 & _152;
    float _161;
    float _162;
    if (_156 == 0u)
    {
        _161 = asfloat(1065353216u);
        _162 = asfloat(0u);
    }
    else
    {
        _161 = asfloat(_154);
        _162 = asfloat(_152);
    }
    float _182;
    float _184;
    if (_156 != 0u)
    {
        float _169 = clamp(EFW_InkWashGlobalParams.y, 0.0f, 1.0f);
        float _178 = ((((-0.0f) - _169) + 1.0f) * (_169 * 4.0f)) * EFW_InkWashDistortIntensity;
        bool _179 = 9.9999999747524270787835121154785e-07f >= _178;
        float _685;
        float _686;
        if (_179)
        {
            _685 = asfloat(1065353216u);
            _686 = asfloat(0u);
        }
        else
        {
            _685 = _161;
            _686 = _162;
        }
        float _183;
        float _185;
        if ((_179 ? 4294967295u : 0u) == 0u)
        {
            float _722 = dot(ddy_coarse(TEXCOORD.w).xx, (((_InkWashDistortNoiseTex.SampleLevel(EFW_NoiseSampler, float2(mad(_66, EFW_InkWashDistortNoiseTex_ST.x, EFW_InkWashDistortNoiseTex_ST.z), mad(EFW_Time.y, EFW_InkWashDistortSpeed, mad(_67, EFW_InkWashDistortNoiseTex_ST.y, EFW_InkWashDistortNoiseTex_ST.w))), 0.0f).x + TEXCOORD.w) + (-1.0f)) * (_178 * EFW_ScreenSize.y)).xx);
            float _727 = _722 + TEXCOORD.w;
            _183 = asfloat(((1.0f >= _727) ? 4294967295u : 0u) & 1065353216u) * asfloat(((_727 >= 0.0f) ? 4294967295u : 0u) & 1065353216u);
            _185 = _722;
        }
        else
        {
            _183 = _685;
            _185 = _686;
        }
        _182 = _183;
        _184 = _185;
    }
    else
    {
        _182 = _161;
        _184 = _162;
    }
    bool _192 = 0.0f != EFW_DisableVertColor;
    float4 _237 = _MainTex.SampleBias(EFW_MainSampler, float2(TEXCOORD.x, _184 + TEXCOORD.y), trunc(EFW_MainTexMipmapBias) + EFW_GlobalMipBias);
    float _240 = _237.x;
    float _241 = _237.y;
    float _242 = _237.z;
    float _243 = _237.w;
    float _244 = asfloat(1065353216u);
    float _271 = 1.0f + ((-0.0f) - EFW_UseMask);
    float _273 = _271 * ((((_192 ? 1.0f : TEXCOORD_2.x) * EFW_TintColor.x) * EFW_TintColorIntensity) * mad(EFW_UseMainTexAsAlpha, ((-0.0f) - _240) + _244, _240));
    float _274 = _271 * ((((_192 ? 1.0f : TEXCOORD_2.y) * EFW_TintColor.y) * EFW_TintColorIntensity) * mad(EFW_UseMainTexAsAlpha, ((-0.0f) - _241) + _244, _241));
    float _275 = _271 * ((((_192 ? 1.0f : TEXCOORD_2.z) * EFW_TintColor.z) * EFW_TintColorIntensity) * mad(EFW_UseMainTexAsAlpha, ((-0.0f) - _242) + _244, _242));
    float _276 = _271 * ((((_192 ? 1.0f : TEXCOORD_2.w) * EFW_TintColor.w) * EFW_TintColorAlpha) * mad(EFW_UseMainTexAsAlpha, ((-0.0f) - _243) + _240, _243));
    bool _290 = 0.0f != EFW_UseDissolve;
    float _309 = mad(mad(1.0f + ((-0.0f) - EFW_UseWeightTex), EFW_WeightTexIntensity * EFW_DissolveUseWeight, mad((-0.0f) - EFW_WeightTexIntensity, EFW_DissolveUseWeight, 1.0f)), mad(TEXCOORD.z + EFW_DissolveScheduleOffset, 2.019999980926513671875f, -0.0099999904632568359375f), -1.0f);
    float _324 = clamp((_309 + EFW_DissolveEmissiveEdge) * EFW_DissolveEdgeSharp, 0.0f, 1.0f);
    float _354 = asfloat(_290 ? asuint(mad(_324, mad(_324 * EFW_DissolveEmissiveColor.x, EFW_TintColorIntensity, (-0.0f) - _273), _273)) : asuint(_273));
    float _356 = asfloat(_290 ? asuint(mad(_324, mad(_324 * EFW_DissolveEmissiveColor.y, EFW_TintColorIntensity, (-0.0f) - _274), _274)) : asuint(_274));
    float _358 = asfloat(_290 ? asuint(mad(_324, mad(_324 * EFW_DissolveEmissiveColor.z, EFW_TintColorIntensity, (-0.0f) - _275), _275)) : asuint(_275));
    float _366 = (-0.0f) - EFW_ExpThreshold;
    float _390 = mad(EFW_ExposureWithMiscParams.y, EFW_IgnorePostExposure, 1.0f + ((-0.0f) - EFW_IgnorePostExposure));
    float _413 = frac(frac(dot(float2(gl_FragCoord.x, gl_FragCoord.y), float2(0.067110560834407806396484375f, 0.005837149918079376220703125f))) * 52.98291778564453125f);
    float _419 = abs(mad(EFW_View[2u].z, (mad(EFW_View[26u].z, gl_FragCoord.z, mad(EFW_View[24u].z, _69, _73 * EFW_View[25u].z)) + EFW_View[27u].z) / _121, mad(EFW_View[0u].z, (mad(EFW_View[26u].x, gl_FragCoord.z, mad(EFW_View[24u].x, _69, _73 * EFW_View[25u].x)) + EFW_View[27u].x) / _121, ((mad(EFW_View[26u].y, gl_FragCoord.z, mad(EFW_View[24u].y, _69, _73 * EFW_View[25u].y)) + EFW_View[27u].y) / _121) * EFW_View[1u].z)) + EFW_View[3u].z);
    uint _456 = TEXCOORD_5 << 4u;
    float _485 = 1.0f + ((-0.0f) - EFW_BlendMode);
    float _490 = _182 * min(max(_390 * mad(max(_354 + _366, 0.0f), EFW_ExpIntensity, _354), 0.0f), 1000.0f);
    float _491 = _182 * min(max(_390 * mad(max(_356 + _366, 0.0f), EFW_ExpIntensity, _356), 0.0f), 1000.0f);
    float _492 = _182 * min(max(_390 * mad(max(_358 + _366, 0.0f), EFW_ExpIntensity, _358), 0.0f), 1000.0f);
    float _493 = _182 * (asfloat((0.0f < (((-0.0f) - ((EFW_Draw[_456 + 4u].x >= 0.0f) ? _413 : ((-0.0f) - _413))) + EFW_Draw[_456 + 4u].x)) ? 1065353216u : asuint(1.0f + ((-0.0f) - EFW_SurfaceType))) * ((1.0f + ((-0.0f) - EFW_Draw[_456 + 4u].y)) * clamp(asfloat((0.0f != EFW_UseNearCameraFade) ? asuint(clamp((_419 + ((-0.0f) - EFW_NearCameraFadeDistanceStart)) / (((-0.0f) - EFW_NearCameraFadeDistanceStart) + EFW_NearCameraFadeDistanceEnd), 0.0f, 1.0f) * clamp((_419 + ((-0.0f) - EFW_NearCameraFadeDistanceStart2)) / (((-0.0f) - EFW_NearCameraFadeDistanceStart2) + EFW_NearCameraFadeDistanceEnd2), 0.0f, 1.0f)) : 1065353216u) * asfloat(_290 ? asuint(clamp(((-0.0f) - _309) * EFW_DissolveEdgeSharp, 0.0f, 1.0f) * _276) : asuint(_276)), 0.0f, 1.0f)));
    float _503 = mad(EFW_OnlyShowAfterInkWash, (-1.0f) + EFW_InkWashGlobalParams.x, 1.0f) * _493;
    float _515 = asfloat((EFW_PaintOnVFX < 0.5f) ? 1065353216u : asuint(EFW_Material[19u]).z);
    float _516 = _515 * _503;
    uint _528 = (0.5f < clamp((((-0.0f) - EFW_SurfaceType) + EFW_EnableTransparentMV) + 1.0f, 0.0f, 1.0f)) ? 4294967295u : 0u;
    float _531 = max(TEXCOORD_3.z, 9.9999999392252902907785028219223e-09f);
    float _541 = max(TEXCOORD_4.z, 9.9999999392252902907785028219223e-09f);
    float _550 = ((-0.0f) - (TEXCOORD_4.x / _541)) + (TEXCOORD_3.x / _531);
    float _551 = ((-0.0f) - (TEXCOORD_4.y / _541)) + (TEXCOORD_3.y / _531);
    float _561 = (-0.0f) - _551;
    bool _589 = 2.0f == EFW_BlendMode;
    float _594 = mad((-0.0f) - _503, _515, 1.0f);
    float _605 = asfloat(_589 ? asuint(mad(_490, _516, _594)) : asuint(_516 * _490));
    float _607 = asfloat(_589 ? asuint(mad(_491, _516, _594)) : asuint(_516 * _491));
    float _609 = asfloat(_589 ? asuint(mad(_492, _516, _594)) : asuint(_516 * _492));
    SV_Target.w = max(_485, 0.0f) * _516;
    float _614 = dot(float3(_605, _607, _609), float3(0.21267290413379669189453125f, 0.715152204036712646484375f, 0.072175003588199615478515625f));
    float _620 = (-0.0f) - _614;
    float _643 = 1.0f + ((-0.0f) - EFW_IsSceneEffect);
    SV_Target.x = mad(mad(EFW_VFXParams1.w, _620 + _605, _614) * EFW_VFXParams1.x, EFW_IsSceneEffect, _643 * _605);
    SV_Target.y = mad(mad(EFW_VFXParams1.w, _620 + _607, _614) * EFW_VFXParams1.y, EFW_IsSceneEffect, _643 * _607);
    SV_Target.z = mad(mad(EFW_VFXParams1.w, _620 + _609, _614) * EFW_VFXParams1.z, EFW_IsSceneEffect, _643 * _609);
    SV_Target_1.x = min(asfloat(_528 & asuint(mad(float(int((0u - ((0.0f < _550) ? 4294967295u : 0u)) + ((_550 < 0.0f) ? 4294967295u : 0u))) * sqrt(sqrt(abs(_550 * 0.5f))), 0.5f, 0.5f))), 1.0f);
    SV_Target_1.y = min(asfloat(_528 & asuint(mad(float(int((0u - ((0.0f < _561) ? 4294967295u : 0u)) + ((_561 < 0.0f) ? 4294967295u : 0u))) * sqrt(sqrt(abs(_551 * (-0.5f)))), 0.5f, 0.5f))), 1.0f);
    SV_Target_1.w = asfloat(((0.5f < clamp(max(_485 * _516, _516 * dot(float3(_490, _491, _492), float3(0.21267290413379669189453125f, 0.715152204036712646484375f, 0.072175003588199615478515625f))) * 10.0f, 0.0f, 1.0f)) ? 4294967295u : 0u) & 1065353216u) * (EFW_SurfaceType * EFW_Responsive);
    SV_Target_1.z = 1.0f;
}

EFW_Output EFW_Fragment(EFW_Input stage_input)
{
    gl_FragCoord = stage_input.gl_FragCoord;
    gl_FragCoord.w = 1.0 / gl_FragCoord.w;
    TEXCOORD = stage_input.TEXCOORD;
    TEXCOORD_1 = stage_input.TEXCOORD_1;
    TEXCOORD_2 = stage_input.TEXCOORD_2;
    TEXCOORD_3 = stage_input.TEXCOORD_3;
    TEXCOORD_4 = stage_input.TEXCOORD_4;
    TEXCOORD_5 = stage_input.TEXCOORD_5;
    EFW_FragmentBody();
    EFW_Output stage_output;
    stage_output.SV_Target = SV_Target;
    stage_output.SV_Target_1 = SV_Target_1;
    return stage_output;
}
