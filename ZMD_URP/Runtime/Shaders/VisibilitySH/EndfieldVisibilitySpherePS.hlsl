// Mechanical VisibilitySH port. Original arithmetic is unchanged.
// See Documentation~/NativeVisibilitySH.md and mechanical-port-v1.json.
#if defined(SHADER_STAGE_FRAGMENT)
// Original 061736 event 69, ps. Shader HGRP/VisibilitySH, pass index 2.
// Exact original DXBC SHA-256 3A14D4AE76E2A6AA984CD865826CD18F395824C9D06A04C4372222E48FDEF90A; runtime FNV64 6c443529dfeb66c7.
// Symbols from direct original serialized descriptors/common fields.
// Numeric storage unchanged; arithmetic text reverses exactly to decompiler output.
cbuffer EndfieldVisibilityTransformVariables : register(b0)
{
    float4 CB0_m0[28] : packoffset(c0);
};

cbuffer EndfieldVisibilitySHConstData : register(b1)
{
    float4 CB1_m0[5] : packoffset(c0);
};

cbuffer EndfieldVisibilityCapsuleData : register(b2)
{
    float4 CB2_m0[385] : packoffset(c0);
};

Texture2D<float4> _CameraDepthTexture : register(t0);
Texture2D<float4> _LogSHLutTex : register(t1);
Texture2D<float4> _GBufferTexture1 : register(t2);
SamplerState s_point_clamp_sampler : register(s0);
SamplerState s_linear_clamp_sampler : register(s1);

#define _WorldSpaceCameraPos_Internal (CB0_m0[44u])
#define _GStarParams (CB1_m0[1u])
#define _SphereParams (CB1_m0[4u])

static float4 gl_FragCoord;
static float3 TEXCOORD;
static float3 TEXCOORD_1;
static uint TEXCOORD_2;
static float4 SV_Target;

struct SPIRV_Cross_Input
{
    float3 TEXCOORD : TEXCOORD0;
    float3 TEXCOORD_1 : TEXCOORD1;
    nointerpolation uint TEXCOORD_2 : TEXCOORD2;
    float4 gl_FragCoord : SV_Position;
};

struct SPIRV_Cross_Output
{
    float4 SV_Target : SV_Target0;
};

void frag_main()
{
    float _60 = gl_FragCoord.x * _SphereParams.z;
    float _61 = gl_FragCoord.y * _SphereParams.w;
    float _63 = mad(_60, 2.0f, -1.0f);
    float4 _70 = _CameraDepthTexture.SampleLevel(s_point_clamp_sampler, float2(_60, _61), 0.0f);
    float _73 = _70.x;
    float _74 = (-0.0f) - mad(_61, 2.0f, -1.0f);
    precise float _119 = mad(CB0_m0[26u].w, _73, mad(CB0_m0[24u].w, _63, _74 * CB0_m0[25u].w)) + CB0_m0[27u].w;
    precise float _120 = (mad(CB0_m0[26u].x, _73, mad(CB0_m0[24u].x, _63, _74 * CB0_m0[25u].x)) + CB0_m0[27u].x) / _119;
    precise float _121 = (mad(CB0_m0[26u].y, _73, mad(CB0_m0[24u].y, _63, _74 * CB0_m0[25u].y)) + CB0_m0[27u].y) / _119;
    precise float _122 = (mad(CB0_m0[26u].z, _73, mad(CB0_m0[24u].z, _63, _74 * CB0_m0[25u].z)) + CB0_m0[27u].z) / _119;
    uint _129 = TEXCOORD_2 * 3u;
    float _136 = (0.5f * _SphereParams.y) * CB2_m0[_129 + 2u].w;
    uint _137 = _129 + 1u;
    uint _143 = _129 + 2u;
    float _155 = mad(CB2_m0[_137].x + CB2_m0[_143].x, 0.5f, (-0.0f) - _120);
    float _156 = mad(CB2_m0[_137].y + CB2_m0[_143].y, 0.5f, (-0.0f) - _121);
    float _157 = mad(CB2_m0[_137].z + CB2_m0[_143].z, 0.5f, (-0.0f) - _122);
    float _161 = sqrt(dot(float3(_155, _156, _157), float3(_155, _156, _157)));
    if (_136 >= _161)
    {
        float4 _165 = _GBufferTexture1.SampleLevel(s_linear_clamp_sampler, float2(_60, _61), 0.0f);
        float _169 = mad(_165.x, 2.0f, -1.0f);
        float _170 = mad(_165.y, 2.0f, -1.0f);
        float _178 = ((-0.0f) - dot(1.0f.xx, float2(abs(_169), abs(_170)))) + 1.0f;
        bool _179 = _178 < 0.0f;
        float _201 = asfloat(_179 ? asuint(asfloat((_169 >= 0.0f) ? 1065353216u : 3212836864u) * (((-0.0f) - abs(_170)) + 1.0f)) : asuint(_169));
        float _203 = asfloat(_179 ? asuint(asfloat((_170 >= 0.0f) ? 1065353216u : 3212836864u) * (((-0.0f) - abs(_169)) + 1.0f)) : asuint(_170));
        float _207 = rsqrt(dot(float3(_201, _178, _203), float3(_201, _178, _203)));
        float _208 = _207 * _201;
        float _209 = _207 * _178;
        float _210 = _207 * _203;
        float _214 = 1.2000000476837158203125f * _SphereParams.x;
        float _220 = _214 * CB2_m0[_129 + 1u].w;
        uint _228 = min(uint(ceil(CB2_m0[_129 + 2u].w / _220)), 8u);
        float _239 = mad(_214, CB2_m0[_129 + 1u].w, (-0.0f) - CB2_m0[_129 + 1u].w);
        uint _240 = _129 + 3u;
        uint _246 = _129 + 1u;
        float _252 = mad(CB2_m0[_240].x, _239, CB2_m0[_246].x);
        float _253 = mad(CB2_m0[_240].y, _239, CB2_m0[_246].y);
        float _254 = mad(CB2_m0[_240].z, _239, CB2_m0[_246].z);
        float _259 = 9.9999997473787516355514526367188e-06f + CB2_m0[_129 + 1u].w;
        float _261 = asfloat(1056964608u);
        float _274;
        float _276;
        float _278;
        float _280;
        _274 = asfloat(0u);
        _276 = asfloat(0u);
        _278 = asfloat(0u);
        _280 = asfloat(0u);
        float _378;
        float _380;
        float _382;
        float _384;
        uint _386;
        uint _272 = 1u;
        float _282 = _252;
        float _284 = _253;
        float _286 = _254;
        for (; !(_272 >= _228); _386 = _129 + 3u, _272++, _274 += _378, _276 += _380, _278 += _382, _280 += _384, _282 = mad(CB2_m0[_386].x, _220, _282), _284 = mad(CB2_m0[_386].y, _220, _284), _286 = mad(CB2_m0[_386].z, _220, _286))
        {
            float _314 = ((-0.0f) - _120) + _282;
            float _315 = ((-0.0f) - _121) + _284;
            float _316 = ((-0.0f) - _122) + _286;
            float _320 = sqrt(dot(float3(_314, _315, _316), float3(_314, _315, _316)));
            float _321 = dot(float3(_314, _315, _316), float3(_208, _209, _210));
            float _328 = _321 + CB2_m0[_129 + 1u].w;
            bool _329 = 0.0f >= _321;
            float frontier_phi_11_pred;
            float frontier_phi_11_pred_1;
            float frontier_phi_11_pred_2;
            float frontier_phi_11_pred_3;
            if ((((_329 ? 4294967295u : 0u) & ((_320 < _259) ? 4294967295u : 0u)) | ((0.0f >= _328) ? 4294967295u : 0u)) == 0u)
            {
                float _421;
                float _423;
                float _424;
                float _425;
                float _426;
                if (CB2_m0[_129 + 1u].w >= abs(_321))
                {
                    float _352 = mad((-0.0f) - _208, _321, _282);
                    float _353 = mad((-0.0f) - _209, _321, _284);
                    float _354 = mad((-0.0f) - _210, _321, _286);
                    uint _355 = _129 + 1u;
                    float _368 = mad(_352 + mad(_208, CB2_m0[_355].w, _282), 0.5f, (-0.0f) - _120);
                    float _369 = mad(_353 + mad(_209, CB2_m0[_355].w, _284), 0.5f, (-0.0f) - _121);
                    float _370 = mad(_354 + mad(_210, CB2_m0[_355].w, _286), 0.5f, (-0.0f) - _122);
                    float _465;
                    if (_329)
                    {
                        float _405 = sqrt(mad(CB2_m0[_129 + 1u].w, CB2_m0[_129 + 1u].w, (-0.0f) - (abs(_321) * abs(_321))));
                        float _409 = _120 + ((-0.0f) - _352);
                        float _410 = _121 + ((-0.0f) - _353);
                        float _411 = _122 + ((-0.0f) - _354);
                        _465 = min((((-0.0f) - _405) + sqrt(dot(float3(_409, _410, _411), float3(_409, _410, _411)))) / _405, 1.0f);
                    }
                    else
                    {
                        _465 = asfloat(1065353216u);
                    }
                    _421 = sqrt(dot(float3(_368, _369, _370), float3(_368, _369, _370)));
                    _423 = _368;
                    _424 = _369;
                    _425 = _370;
                    _426 = (_328 * _465) * 0.5f;
                }
                else
                {
                    _421 = _320;
                    _423 = _314;
                    _424 = _315;
                    _425 = _316;
                    _426 = asfloat(asuint(CB2_m0[_129 + 1u]).w);
                }
                float _431 = rsqrt(dot(float3(_423, _424, _425), float3(_423, _424, _425)));
                float4 _445 = _LogSHLutTex.SampleLevel(s_linear_clamp_sampler, float2(mad(sqrt(mad(_421, _421, (-0.0f) - (_426 * _426))) / _421, 255.0f, 0.5f) * 0.00390625f, _261), 0.0f);
                float _458 = mad(_445.w, _GStarParams.y, _GStarParams.w);
                frontier_phi_11_pred = mad(_445.z, _GStarParams.x, _GStarParams.z) * 0.2820948064327239990234375f;
                frontier_phi_11_pred_1 = ((_431 * _424) * _458) * (-0.4886024892330169677734375f);
                frontier_phi_11_pred_2 = ((_431 * _425) * _458) * 0.4886024892330169677734375f;
                frontier_phi_11_pred_3 = ((_431 * _423) * _458) * (-0.4886024892330169677734375f);
            }
            else
            {
                frontier_phi_11_pred = asfloat(0u);
                frontier_phi_11_pred_1 = asfloat(0u);
                frontier_phi_11_pred_2 = asfloat(0u);
                frontier_phi_11_pred_3 = asfloat(0u);
            }
            _378 = frontier_phi_11_pred;
            _380 = frontier_phi_11_pred_1;
            _382 = frontier_phi_11_pred_2;
            _384 = frontier_phi_11_pred_3;
        }
        float _302 = (((-0.0f) - max((clamp(_161 / _136, 0.0f, 1.0f) + (-0.300000011920928955078125f)) * 1.4285714626312255859375f, 0.0f)) + 1.0f) * CB2_m0[_129 + 3u].w;
        SV_Target.x = _302 * _274;
        SV_Target.y = _302 * _276;
        SV_Target.z = _302 * _278;
        SV_Target.w = _302 * _280;
    }
    else
    {
        SV_Target.x = 0.0f;
        SV_Target.y = 0.0f;
        SV_Target.z = 0.0f;
        SV_Target.w = 0.0f;
    }
}

[earlydepthstencil]
SPIRV_Cross_Output EndfieldVisibilitySpherePS(SPIRV_Cross_Input stage_input)
{
    gl_FragCoord = stage_input.gl_FragCoord;
    gl_FragCoord.w = 1.0 / gl_FragCoord.w;
    TEXCOORD = stage_input.TEXCOORD;
    TEXCOORD_1 = stage_input.TEXCOORD_1;
    TEXCOORD_2 = stage_input.TEXCOORD_2;
    frag_main();
    SPIRV_Cross_Output stage_output;
    stage_output.SV_Target = SV_Target;
    return stage_output;
}

#endif // SHADER_STAGE_FRAGMENT
