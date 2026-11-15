// Original 061736 draw 105, ps; HGRP/CharacterNPR_ShadowReceiver, ShadowReceiver.
// Original DXBC SHA-256 5AEBA88D729049446AA358D48A6B66D5A69F033F03BC433043D937B03A76697D.
// Direct serialized candidates retained; emitted names agree across every candidate.
// Role-shadow control flow restored mechanically from original DXBC.
// Role and SH precision preserve the original operation order; strict same-input
// native LE/GE zero/live gates are recorded by the candidate delivery.
cbuffer ER105P_RawCB0 : register(b0)
{
    float4 ER105P_CB0[45] : packoffset(c0);
};

cbuffer ER105P_RawCB1 : register(b1)
{
    float4 ER105P_CB1[106] : packoffset(c0);
};

cbuffer ER105P_RawCB2 : register(b2)
{
    float4 ER105P_CB2[6] : packoffset(c0);
};

cbuffer ER105P_RawCB3 : register(b3)
{
    float4 ER105P_CB3[1] : packoffset(c0);
};

cbuffer ER105P_RawCB4 : register(b4)
{
    float4 ER105P_CB4[395] : packoffset(c0);
};

cbuffer ER105P_RawCB5 : register(b5)
{
    float4 ER105P_CB5[4] : packoffset(c0);
};

cbuffer ER105P_RawCB6 : register(b6)
{
    float4 ER105P_CB6[4] : packoffset(c0);
};

Texture2D<float4> _CSMShadowmapTex : register(t0);
Texture2D<float4> _CharacterShadowmapTex : register(t1);
Texture2D<float4> _CloudShadowTex : register(t2);
Texture2D<float4> _ASMShadowmapTex : register(t3);
Texture2D<float4> _ABLutTex : register(t4);
Texture2D<float4> _VisibilitySHRT : register(t5);

#define ER105P__WorldSpaceCameraPos_Internal (ER105P_CB0[44u])
#define ER105P__ScreenSize (ER105P_CB1[0u])
#define ER105P__CloudShadowParams0 (ER105P_CB1[93u])
#define ER105P__CloudShadowParams1 (ER105P_CB1[94u])
#define ER105P__CloudShadowParams2 (ER105P_CB1[95u])
#define ER105P__CloudShadowParams3 (ER105P_CB1[96u])
#define ER105P__CloudShadowFarParams0 (ER105P_CB1[97u])
#define ER105P__CloudShadowFarParams1 (ER105P_CB1[98u])
#define ER105P__VFXParams0 (ER105P_CB1[105u])
#define ER105P__TaaJitterStrength (ER105P_CB1[19u])
#define ER105P__DirectionalLightDirection (ER105P_CB3[0u])
#define ER105P__CSMShadowTexelSize (ER105P_CB4[32u])
#define ER105P__DirectionalShadowParams (ER105P_CB4[34u])
#define ER105P__DirectionalShadowParams2 (ER105P_CB4[35u])
#define ER105P__CSMRhodesParams (ER105P_CB4[36u])
#define ER105P__CharacterShadowTexelSize (ER105P_CB4[233u])
#define ER105P__CharacterShadowParams (ER105P_CB4[234u])
#define ER105P__ASMParams (ER105P_CB4[264u])
#define ER105P__ASMParams2 (ER105P_CB4[265u])
#define ER105P__ASMShadowTexelSize (ER105P_CB4[266u])
#define ER105P__ABParams (ER105P_CB5[2u])
#define ER105P__FHatParams (ER105P_CB5[3u])
#define ER105P__CircleFade (ER105P_CB6[0u].x)
#define ER105P__CircleFadeDistance (ER105P_CB6[0u].y)
#define ER105P__CircleFadeSmoothness (ER105P_CB6[0u].z)
#define ER105P__DisableCharacterSelfShadow (ER105P_CB6[0u].w)
#define ER105P__DisableSceneShadow (ER105P_CB6[1u].x)
#define ER105P__ShadowColor (ER105P_CB6[2u])
#define ER105P__CapsuleAoColor (ER105P_CB6[3u])

static float4 ER105P_gl_FragCoord;
static float3 ER105P_TEXCOORD;
static float3 ER105P_TEXCOORD_1;
static uint ER105P_TEXCOORD_2;
static float4 ER105P_SV_Target;

struct ER105P_Input
{
    float4 ER105P_gl_FragCoord : SV_Position;
    float3 ER105P_TEXCOORD : TEXCOORD1;
    float3 ER105P_TEXCOORD_1 : TEXCOORD2;
    uint ER105P_TEXCOORD_2 : TEXCOORD3;
};

struct ER105P_Output
{
    float4 ER105P_SV_Target : SV_Target0;
};

uint ER105P_spvPackHalf2x16(float2 value)
{
    uint2 Packed = f32tof16(value);
    return Packed.x | (Packed.y << 16);
}

float2 ER105P_spvUnpackHalf2x16(uint value)
{
    return f16tof32(uint2(value & 0xffff, value >> 16));
}

void ER105P_Body()
{
    // Mechanical original105 DXBC role-shadow loop. The historical decompile
    // lost three PCF taps, the minimum accumulation, and both loop carry values.
    // Registers retain the captured vector grouping and sample accumulation order.
    float _89 = 1.0f;
    float roleCount = min(15.0f, ER105P_CB4[234].z);
    for (uint roleIndex = 0u; !((float)(int)roleIndex >= roleCount); ++roleIndex)
    {
        if ((asuint(ER105P_CB2[5]).z & asuint(ER105P_CB4[roleIndex + 188]).w) != 0u)
        {
            precise float4 r1, r2, r3, r4, r5, r6, r7;
            float incidence = 1.0f - min(max(dot(ER105P_TEXCOORD_1,ER105P_CB4[roleIndex + 203].xyz),0.0f),0.89999997615814208984375f);
            uint matrixBase = roleIndex << 2u;
            r1.yz = incidence * ER105P_CB4[roleIndex + 188].xy;
            r2.xyz = mad(-ER105P_CB4[roleIndex + 203].xyz,r1.y,ER105P_TEXCOORD);
            r1.yzw = mad(ER105P_TEXCOORD_1,r1.z,r2.xyz);
            r2.xyz = r1.z * ER105P_CB4[matrixBase + 129].xyz;
            r2.xyz = mad(ER105P_CB4[matrixBase + 128].xyz,r1.y,r2.xyz);
            r1.yzw = mad(ER105P_CB4[matrixBase + 130].xyz,r1.w,r2.xyz);
            r1.xyz = r1.yzw + ER105P_CB4[matrixBase + 131].xyz;
            float compareDepth = max(r1.z,0.00999999977648258209228515625f);
            if ((0.0f >= r1.x) || (0.0f >= r1.y) || (r1.x >= 1.0f) || (r1.y >= 1.0f) || (compareDepth >= 1.0f)) continue;
            r1.xy = mad(r1.xy,ER105P_CB4[roleIndex + 218].zw,ER105P_CB4[roleIndex + 218].xy);
            r1.zw = floor(mad(r1.xy,ER105P_CB4[233].zw,0.5f));
            r1.xy = mad(r1.xy,ER105P_CB4[233].zw,-r1.zw);
            r2 = r1.xxyy + float4(0.5f,1.0f,0.5f,1.0f);
            r3 = r2.xxzz * r2.xxzz;
            r2.xz = -r1.xy + 1.0f;
            r4.xy = min(r1.xy,0.0f);
            r4.zw = max(r1.xy,0.0f);
            r5.xy = r2.xz * 0.1599999964237213134765625f;
            r4.zw = mad(-r4.zw,r4.zw,r2.yw);
            r4.zw += 1.0f;
            r6.xy = r4.zw * 0.1599999964237213134765625f;
            r3.xz *= 0.07999999821186065673828125f;
            r1.xy = mad(r3.yw,0.5f,-r1.xy);
            r7.xy = r1.xy * 0.1599999964237213134765625f;
            r1.xy = mad(-r4.xy,r4.xy,r2.xz);
            r1.xy += 1.0f;
            r4.xy = r1.xy * 0.1599999964237213134765625f;
            r1.xy = r2.yw * 0.1599999964237213134765625f;
            r7.z = r4.x; r7.w = r1.x;
            r5.z = r6.x; r5.w = r3.x;
            r2 = r5.zwxz + r7.zwxz;
            r4.z = r7.y; r4.w = r1.y;
            r6.z = r5.y; r6.w = r3.z;
            r3.xyz = r4.zyw + r6.zyw;
            r4.xyz = r5.xzw / r2.zwy;
            r4.xyz += float3(-2.5f,-0.5f,1.5f);
            r4.xyz *= ER105P_CB4[233].x;
            r5.xyz = r6.zyw / r3.xyz;
            r5.xyz += float3(-2.5f,-0.5f,1.5f);
            r5.xyw = r5.xyz * ER105P_CB4[233].y;
            r6 = r2.zwyz * r3.xxxy;
            r4.w = r5.x;
            r7 = mad(r1.zwzw,ER105P_CB4[233].xyxy,r4.xwyw);
            float tap0 = _CharacterShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler,r7.xy,compareDepth);
            float tap1 = _CharacterShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler,r7.zw,compareDepth);
            precise float filtered = mad(r6.x,tap0,tap1*r6.y);
            r3.xw = mad(r1.zw,ER105P_CB4[233].xy,r4.zw);
            float tap2 = _CharacterShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler,r3.xw,compareDepth);
            filtered = mad(r6.z,tap2,filtered);
            r5.z = r4.x;
            r7 = mad(r1.zwzw,ER105P_CB4[233].xyxy,r5.zyzw);
            float tap3 = _CharacterShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler,r7.xy,compareDepth);
            filtered = mad(r6.w,tap3,filtered);
            r6 = r2 * r3.yyzz;
            r5.xz = r4.yz;
            r4 = mad(r1.zwzw,ER105P_CB4[233].xyxy,r5.xyzy);
            float tap4 = _CharacterShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler,r4.xy,compareDepth);
            filtered = mad(r6.x,tap4,filtered);
            float tap5 = _CharacterShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler,r4.zw,compareDepth);
            filtered = mad(r6.y,tap5,filtered);
            float tap6 = _CharacterShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler,r7.zw,compareDepth);
            filtered = mad(r6.z,tap6,filtered);
            r4 = mad(r1.zwzw,ER105P_CB4[233].xyxy,r5.xwzw);
            float tap7 = _CharacterShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler,r4.xy,compareDepth);
            filtered = mad(r6.w,tap7,filtered);
            float lastWeight = r2.y * r3.z;
            float tap8 = _CharacterShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler,r4.zw,compareDepth);
            filtered = mad(lastWeight,tap8,filtered);
            _89 = min(filtered,_89);
        }
    }
    float _307;
    if (ER105P__DirectionalShadowParams2.w < 0.9900000095367431640625f)
    {
        uint _119 = uint(int(ER105P__DirectionalShadowParams2.x));
        bool _120 = _119 == 2u;
        uint4 _125 = asuint(ER105P_CB4[20u]);
        uint4 _132 = asuint(ER105P__WorldSpaceCameraPos_Internal);
        float _153 = ((-0.0f) - asfloat(_120 ? _125.x : _132.x)) + ER105P_TEXCOORD.x;
        float _154 = ((-0.0f) - asfloat(_120 ? _125.y : _132.y)) + ER105P_TEXCOORD.y;
        float _155 = ((-0.0f) - asfloat(_120 ? _125.z : _132.z)) + ER105P_TEXCOORD.z;
        float _176 = max(clamp((((-0.0f) - dot(float3(_153, _154, _155), float3(_153, _154, _155))) + ER105P__DirectionalShadowParams.w) * ER105P__DirectionalShadowParams.z, 0.0f, 1.0f), ER105P__CSMRhodesParams.x);
        float _987;
        float _989;
        if (0.0f < _176)
        {
            float _988;
            float _990;
            if (int(0u) < int(_119))
            {
                float _654 = ER105P_TEXCOORD.x + ((-0.0f) - ER105P_CB4[20u].x);
                float _655 = ER105P_TEXCOORD.y + ((-0.0f) - ER105P_CB4[20u].y);
                float _656 = ER105P_TEXCOORD.z + ((-0.0f) - ER105P_CB4[20u].z);
                float _672 = ER105P_TEXCOORD.x + ((-0.0f) - ER105P_CB4[21u].x);
                float _673 = ER105P_TEXCOORD.y + ((-0.0f) - ER105P_CB4[21u].y);
                float _674 = ER105P_TEXCOORD.z + ((-0.0f) - ER105P_CB4[21u].z);
                float _690 = ER105P_TEXCOORD.x + ((-0.0f) - ER105P_CB4[22u].x);
                float _691 = ER105P_TEXCOORD.y + ((-0.0f) - ER105P_CB4[22u].y);
                float _692 = ER105P_TEXCOORD.z + ((-0.0f) - ER105P_CB4[22u].z);
                float _708 = ER105P_TEXCOORD.x + ((-0.0f) - ER105P_CB4[23u].x);
                float _709 = ER105P_TEXCOORD.y + ((-0.0f) - ER105P_CB4[23u].y);
                float _710 = ER105P_TEXCOORD.z + ((-0.0f) - ER105P_CB4[23u].z);
                bool _726 = dot(float3(_654, _655, _656), float3(_654, _655, _656)) < ER105P_CB4[20u].w;
                bool _731 = dot(float3(_672, _673, _674), float3(_672, _673, _674)) < ER105P_CB4[21u].w;
                bool _736 = dot(float3(_690, _691, _692), float3(_690, _691, _692)) < ER105P_CB4[22u].w;
                float _777 = max(min(max(((-0.0f) - dot(float4(asfloat((_726 ? 4294967295u : 0u) & 1065353216u), max(asfloat((_731 ? 4294967295u : 0u) & 1065353216u) + asfloat(_726 ? 3212836864u : 2147483648u), 0.0f), max(asfloat((_736 ? 4294967295u : 0u) & 1065353216u) + asfloat(_731 ? 3212836864u : 2147483648u), 0.0f), max(asfloat(((dot(float3(_708, _709, _710), float3(_708, _709, _710)) < ER105P_CB4[23u].w) ? 4294967295u : 0u) & 1065353216u) + asfloat(_736 ? 3212836864u : 2147483648u), 0.0f)), float4(4.0f, 3.0f, 2.0f, 1.0f))) + 4.0f, 0.0f), 3.0f), ER105P__DirectionalShadowParams.y);
                uint _779 = uint(_777) << 2u;
                uint _782 = _779 + 1u;
                uint _801 = _779 + 2u;
                uint _812 = _779 + 3u;
                float _818 = mad(ER105P_CB4[_801].x, ER105P_TEXCOORD.z, mad(ER105P_CB4[_779].x, ER105P_TEXCOORD.x, ER105P_TEXCOORD.y * ER105P_CB4[_782].x)) + ER105P_CB4[_812].x;
                float _819 = mad(ER105P_CB4[_801].y, ER105P_TEXCOORD.z, mad(ER105P_CB4[_779].y, ER105P_TEXCOORD.x, ER105P_TEXCOORD.y * ER105P_CB4[_782].y)) + ER105P_CB4[_812].y;
                float _820 = mad(ER105P_CB4[_801].z, ER105P_TEXCOORD.z, mad(ER105P_CB4[_779].z, ER105P_TEXCOORD.x, ER105P_TEXCOORD.y * ER105P_CB4[_782].z)) + ER105P_CB4[_812].z;
                uint _844 = ((((0.0f >= _820) ? 4294967295u : 0u) | ((_820 >= 1.0f) ? 4294967295u : 0u)) | ((((0.0f >= _819) ? 4294967295u : 0u) | ((_819 >= 1.0f) ? 4294967295u : 0u)) | (((0.0f >= _818) ? 4294967295u : 0u) | ((_818 >= 1.0f) ? 4294967295u : 0u)))) | ((2139095040u < (asuint(_820) & 2147483647u)) ? 4294967295u : 0u);
                uint _846 = uint(int(_777));
                uint _847 = _846 + 28u;
                uint _853 = _846 + 28u;
                float _858 = mad(_818, ER105P_CB4[_847].z, ER105P_CB4[_853].x);
                float _859 = mad(_819, ER105P_CB4[_847].w, ER105P_CB4[_853].y);
                float _867 = floor(mad(_858, ER105P__CSMShadowTexelSize.z, 0.5f));
                float _868 = floor(mad(_859, ER105P__CSMShadowTexelSize.w, 0.5f));
                float _875 = mad(_858, ER105P__CSMShadowTexelSize.z, (-0.0f) - _867);
                float _876 = mad(_859, ER105P__CSMShadowTexelSize.w, (-0.0f) - _868);
                float _877 = _875 + 0.5f;
                float _879 = _876 + 0.5f;
                float _881 = _877 * _877;
                float _882 = _879 * _879;
                float _883 = min(_875, 0.0f);
                float _884 = min(_876, 0.0f);
                float _885 = max(_875, 0.0f);
                float _886 = max(_876, 0.0f);
                float _903 = mad(_881, 0.5f, (-0.0f) - _875) * 0.44444000720977783203125f;
                float _905 = mad((-0.0f) - _883, _883, ((-0.0f) - _875) + 1.0f) * 0.44444000720977783203125f;
                float _906 = mad((-0.0f) - _885, _885, _875 + 1.0f) * 0.44444000720977783203125f;
                float _907 = _881 * 0.222220003604888916015625f;
                float _909 = mad(_882, 0.5f, (-0.0f) - _876) * 0.44444000720977783203125f;
                float _910 = mad((-0.0f) - _884, _884, ((-0.0f) - _876) + 1.0f) * 0.44444000720977783203125f;
                float _911 = mad((-0.0f) - _886, _886, _876 + 1.0f) * 0.44444000720977783203125f;
                float _912 = _882 * 0.222220003604888916015625f;
                float _915 = _905 + _903;
                float _916 = _907 + _906;
                float _918 = _910 + _909;
                float _920 = _912 + _911;
                float _929 = ((_905 / _915) + (-1.5f)) * ER105P__CSMShadowTexelSize.x;
                float _930 = ((_907 / _916) + 0.5f) * ER105P__CSMShadowTexelSize.x;
                float _938 = ((_910 / _918) + (-1.5f)) * ER105P__CSMShadowTexelSize.y;
                float _939 = ((_912 / _920) + 0.5f) * ER105P__CSMShadowTexelSize.y;
                float _984 = asfloat((_844 != 0u) ? 1065353216u : asuint(mad(_916 * _920, _CSMShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler, float2(mad(_867, ER105P__CSMShadowTexelSize.x, _930), mad(_868, ER105P__CSMShadowTexelSize.y, _939)), _820).xxxx.x, mad(_915 * (_912 + _911), _CSMShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler, float2(mad(_867, ER105P__CSMShadowTexelSize.x, _929), mad(_868, ER105P__CSMShadowTexelSize.y, _939)), _820).xxxx.x, mad((_905 + _903) * (_910 + _909), _CSMShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler, float2(mad(_867, ER105P__CSMShadowTexelSize.x, _929), mad(_868, ER105P__CSMShadowTexelSize.y, _938)), _820).xxxx.x, _CSMShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler, float2(mad(_867, ER105P__CSMShadowTexelSize.x, _930), mad(_868, ER105P__CSMShadowTexelSize.y, _938)), _820).xxxx.x * ((_907 + _906) * _918))))));
                _988 = _984;
                _990 = asfloat(_844);
            }
            else
            {
                _988 = asfloat(1065353216u);
                _990 = asfloat(0u);
            }
            _987 = _988;
            _989 = _990;
        }
        else
        {
            _987 = asfloat(1065353216u);
            _989 = asfloat(0u);
        }
        float _1181;
        float _1183;
        if ((((0.5f < ER105P__CSMRhodesParams.x) ? 4294967295u : 0u) | ((_176 < 1.0f) ? 4294967295u : 0u)) != 0u)
        {
            float _1025 = ((-0.0f) - min(max(dot(float3(ER105P_TEXCOORD_1.x, ER105P_TEXCOORD_1.y, ER105P_TEXCOORD_1.z), float3(ER105P__DirectionalLightDirection.xyz)), 0.0f), 0.89999997615814208984375f)) + 1.0f;
            float _1031 = _1025 * ER105P__ASMParams.x;
            float _1032 = _1025 * ER105P__ASMParams.y;
            float _1056 = mad(ER105P_TEXCOORD_1.x, _1032, mad((-0.0f) - ER105P__DirectionalLightDirection.x, _1031, ER105P_TEXCOORD.x));
            float _1057 = mad(ER105P_TEXCOORD_1.y, _1032, mad((-0.0f) - ER105P__DirectionalLightDirection.y, _1031, ER105P_TEXCOORD.y));
            float _1058 = mad(ER105P_TEXCOORD_1.z, _1032, mad((-0.0f) - ER105P__DirectionalLightDirection.z, _1031, ER105P_TEXCOORD.z));
            float _1085 = mad(ER105P_CB4[262u].x, _1058, mad(ER105P_CB4[260u].x, _1056, _1057 * ER105P_CB4[261u].x)) + ER105P_CB4[263u].x;
            float _1086 = mad(ER105P_CB4[262u].y, _1058, mad(ER105P_CB4[260u].y, _1056, _1057 * ER105P_CB4[261u].y)) + ER105P_CB4[263u].y;
            float _1184;
            if (((((0.0f < _1086) ? 4294967295u : 0u) & ((0.0f < _1085) ? 4294967295u : 0u)) & (((_1086 < 1.0f) ? 4294967295u : 0u) & ((_1085 < 1.0f) ? 4294967295u : 0u))) != 0u)
            {
                uint _1167 = min(uint((_1085 + floor(_1086 * ER105P__ASMParams2.z)) * ER105P__ASMParams2.y), 127u);
                float2 _1177 = ER105P_spvUnpackHalf2x16(65535u & asuint(ER105P_CB4[_1167 + 267u]).x);
                float _1178 = _1177.x;
                float _1343;
                if (_1178 >= 0.0f)
                {
                    float _1272 = asfloat(1065353216u);
                    float _1273 = dot(float4(asfloat(asuint(ER105P_CB4[256u]).x), asfloat(asuint(ER105P_CB4[257u]).x), asfloat(asuint(ER105P_CB4[258u]).x), asfloat(asuint(ER105P_CB4[_1167 + 267u]).y)), float4(_1056, _1057, _1058, _1272));
                    float _1297 = dot(float4(asfloat(asuint(ER105P_CB4[256u]).y), asfloat(asuint(ER105P_CB4[257u]).y), asfloat(asuint(ER105P_CB4[258u]).y), asfloat(asuint(ER105P_CB4[_1167 + 267u]).z)), float4(_1056, _1057, _1058, _1272));
                    float _1321 = dot(float4(asfloat(asuint(ER105P_CB4[256u]).z), asfloat(asuint(ER105P_CB4[257u]).z), asfloat(asuint(ER105P_CB4[258u]).z), asfloat(asuint(ER105P_CB4[_1167 + 267u]).w)), float4(_1056, _1057, _1058, _1272));
                    float _1658;
                    if (((((_1321 < 1.0f) ? 4294967295u : 0u) & (((_1297 < 1.0f) ? 4294967295u : 0u) & ((_1273 < 1.0f) ? 4294967295u : 0u))) & (((0.0f < _1321) ? 4294967295u : 0u) & (((0.0f < _1297) ? 4294967295u : 0u) & ((0.0f < _1273) ? 4294967295u : 0u)))) != 0u)
                    {
                        float _1537 = mad(_1273, ER105P__ASMParams.z, _1178);
                        float _1538 = mad(_1297, ER105P__ASMParams.w, ER105P_spvUnpackHalf2x16(asuint(ER105P_CB4[_1167 + 267u]).x >> 16u).x);
                        float _1546 = floor(mad(_1537, ER105P__ASMShadowTexelSize.z, 0.5f));
                        float _1547 = floor(mad(_1538, ER105P__ASMShadowTexelSize.w, 0.5f));
                        float _1554 = mad(_1537, ER105P__ASMShadowTexelSize.z, (-0.0f) - _1546);
                        float _1555 = mad(_1538, ER105P__ASMShadowTexelSize.w, (-0.0f) - _1547);
                        float _1556 = _1554 + 0.5f;
                        float _1558 = _1555 + 0.5f;
                        float _1560 = _1556 * _1556;
                        float _1561 = _1558 * _1558;
                        float _1562 = min(_1554, 0.0f);
                        float _1563 = min(_1555, 0.0f);
                        float _1564 = max(_1554, 0.0f);
                        float _1565 = max(_1555, 0.0f);
                        float _1582 = mad(_1560, 0.5f, (-0.0f) - _1554) * 0.44444000720977783203125f;
                        float _1583 = mad((-0.0f) - _1562, _1562, ((-0.0f) - _1554) + 1.0f) * 0.44444000720977783203125f;
                        float _1584 = mad((-0.0f) - _1564, _1564, _1554 + 1.0f) * 0.44444000720977783203125f;
                        float _1585 = _1560 * 0.222220003604888916015625f;
                        float _1586 = mad(_1561, 0.5f, (-0.0f) - _1555) * 0.44444000720977783203125f;
                        float _1587 = mad((-0.0f) - _1563, _1563, ((-0.0f) - _1555) + 1.0f) * 0.44444000720977783203125f;
                        float _1588 = mad((-0.0f) - _1565, _1565, _1555 + 1.0f) * 0.44444000720977783203125f;
                        float _1589 = _1561 * 0.222220003604888916015625f;
                        float _1592 = _1583 + _1582;
                        float _1593 = _1585 + _1584;
                        float _1595 = _1587 + _1586;
                        float _1597 = _1589 + _1588;
                        float _1605 = ((_1583 / _1592) + (-1.5f)) * ER105P__ASMShadowTexelSize.x;
                        float _1606 = ((_1585 / _1593) + 0.5f) * ER105P__ASMShadowTexelSize.x;
                        float _1614 = ((_1587 / _1595) + (-1.5f)) * ER105P__ASMShadowTexelSize.y;
                        float _1615 = ((_1589 / _1597) + 0.5f) * ER105P__ASMShadowTexelSize.y;
                        _1658 = mad(_1593 * _1597, _ASMShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler, float2(mad(_1546, ER105P__ASMShadowTexelSize.x, _1606), mad(_1547, ER105P__ASMShadowTexelSize.y, _1615)), _1321).xxxx.x, mad(_1592 * (_1589 + _1588), _ASMShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler, float2(mad(_1546, ER105P__ASMShadowTexelSize.x, _1605), mad(_1547, ER105P__ASMShadowTexelSize.y, _1615)), _1321).xxxx.x, mad((_1583 + _1582) * (_1587 + _1586), _ASMShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler, float2(mad(_1546, ER105P__ASMShadowTexelSize.x, _1605), mad(_1547, ER105P__ASMShadowTexelSize.y, _1614)), _1321).xxxx.x, _ASMShadowmapTex.SampleCmpLevelZero(ER105_linear_clamp_compare_sampler, float2(mad(_1546, ER105P__ASMShadowTexelSize.x, _1606), mad(_1547, ER105P__ASMShadowTexelSize.y, _1614)), _1321).xxxx.x * ((_1585 + _1584) * _1595))));
                    }
                    else
                    {
                        _1658 = asfloat(1065353216u);
                    }
                    _1343 = _1658;
                }
                else
                {
                    _1343 = asfloat(1065353216u);
                }
                _1184 = _1343;
            }
            else
            {
                _1184 = asfloat(1065353216u);
            }
            _1181 = asfloat((asuint(_989) != 0u) ? asuint(_1184) : asuint(_987));
            _1183 = _1184;
        }
        else
        {
            _1181 = _987;
            _1183 = asfloat(1065353216u);
        }
        float _1187 = mad(_176, ((-0.0f) - _1183) + _1181, _1183);
        float _1194 = mad(ER105P__CSMRhodesParams.x, ((-0.0f) - _1187) + min(_1181, _1183), _1187);
        float _1502;
        if (0.001000000047497451305389404296875f < _1194)
        {
            float _1364 = ER105P_TEXCOORD.x + ((-0.0f) - ER105P__CloudShadowParams0.x);
            float _1365 = ER105P_TEXCOORD.y + ((-0.0f) - ER105P__CloudShadowParams0.y);
            float _1366 = ER105P_TEXCOORD.z + ((-0.0f) - ER105P__CloudShadowParams0.z);
            float _1372 = mad(ER105P__CloudShadowParams3.x, _1365, _1364);
            float _1373 = mad(ER105P__CloudShadowParams3.z, _1365, _1366);
            float _1389 = ER105P__CloudShadowParams2.x * ER105P__VFXParams0.w;
            float _1390 = ER105P__CloudShadowParams2.y * ER105P__VFXParams0.w;
            float _1407 = ER105P_TEXCOORD.y + ((-0.0f) - ER105P__CloudShadowFarParams0.y);
            float _1412 = (_1372 * ER105P__CloudShadowParams1.z) * ER105P__CloudShadowParams2.w;
            float _1413 = (_1373 * ER105P__CloudShadowParams1.z) * ER105P__CloudShadowParams2.w;
            float4 _1452 = _CloudShadowTex.SampleLevel(ER105_linear_repeat_sampler, float2(mad(ER105P__CloudShadowFarParams0.w, mad(mad(ER105P__CloudShadowParams3.x, _1407, ER105P_TEXCOORD.x + ((-0.0f) - ER105P__CloudShadowFarParams0.x)), ER105P__CloudShadowFarParams1.x, (-0.0f) - _1412), _1412) + mad(ER105P__CloudShadowFarParams0.w, mad(ER105P__CloudShadowFarParams1.y, ER105P__VFXParams0.w, (-0.0f) - _1389), _1389), mad(ER105P__CloudShadowFarParams0.w, mad(mad(ER105P__CloudShadowParams3.z, _1407, ER105P_TEXCOORD.z + ((-0.0f) - ER105P__CloudShadowFarParams0.z)), ER105P__CloudShadowFarParams1.x, (-0.0f) - _1413), _1413) + mad(ER105P__CloudShadowFarParams0.w, mad(ER105P__CloudShadowFarParams1.z, ER105P__VFXParams0.w, (-0.0f) - _1390), _1390)), 0.0f);
            float _1454 = _1452.x;
            float4 _1461 = _CloudShadowTex.SampleLevel(ER105_linear_repeat_sampler, float2(mad(_1372, ER105P__CloudShadowParams1.z, _1389), mad(_1373, ER105P__CloudShadowParams1.z, _1390)), 0.0f);
            float _1463 = _1461.x;
            float _1489 = clamp((1.0f / (((-0.0f) - ER105P__CloudShadowParams1.x) + ER105P__CloudShadowParams1.y)) * (sqrt(dot(float2(_1364, _1366), float2(_1364, _1366))) + ((-0.0f) - ER105P__CloudShadowParams1.x)), 0.0f, 1.0f);
            _1502 = mad(ER105P__CloudShadowParams2.z, mad((_1489 * _1489) * mad(_1489, -2.0f, 3.0f), ((-0.0f) - _1463) + mad(ER105P__CloudShadowFarParams0.w, ((-0.0f) - _1454) + _1452.y, _1454), _1463) + (-1.0f), 1.0f) * _1194;
        }
        else
        {
            _1502 = _1194;
        }
        _307 = mad(ER105P__DirectionalShadowParams2.w, ((-0.0f) - _1502) + ER105P__DirectionalShadowParams2.z, _1502);
    }
    else
    {
        _307 = asfloat(asuint(ER105P__DirectionalShadowParams2).z);
    }
    float _315 = mad(ER105P__DirectionalShadowParams.x, _89 + (-1.0f), 1.0f);
    float _325 = mad(ER105P__DirectionalShadowParams.x, _307 + (-1.0f), 1.0f);
    float _340 = clamp(((-0.0f) - min(mad(ER105P__DisableSceneShadow, ((-0.0f) - _325) + 1.0f, _325), mad(ER105P__DisableCharacterSelfShadow, ((-0.0f) - _315) + 1.0f, _315))) + 0.949999988079071044921875f, 0.0f, 1.0f) * ER105P__ShadowColor.w;
    float _352 = ER105P__CircleFadeSmoothness + ER105P__CircleFadeDistance;
    float _368 = ER105P_TEXCOORD.x + ((-0.0f) - ER105P_CB2[3u].x);
    float _369 = ER105P_TEXCOORD.y + ((-0.0f) - ER105P_CB2[3u].y);
    float _370 = ER105P_TEXCOORD.z + ((-0.0f) - ER105P_CB2[3u].z);
    float _384 = clamp((1.0f / (((-0.0f) - _352) + ER105P__CircleFadeDistance)) * (((-0.0f) - _352) + sqrt(dot(float3(_368, _369, _370), float3(_368, _369, _370)))), 0.0f, 1.0f);
    float _394 = asfloat((0.5f < ER105P__CircleFade) ? asuint(((_384 * _384) * mad(_384, -2.0f, 3.0f)) * _340) : asuint(_340));
    float4 _407 = _VisibilitySHRT.SampleLevel(ER105_linear_clamp_sampler, float2(ER105P_gl_FragCoord.x * ER105P__ScreenSize.z, ER105P_gl_FragCoord.y * ER105P__ScreenSize.w), 0.0f);
    float _410 = _407.x;
    float _411 = _407.y;
    float _412 = _407.z;
    float _413 = _407.w;
    float _1108;
    float _1110;
    if (((((9.9999997473787516355514526367188e-05f < abs(_413)) ? 4294967295u : 0u) | ((9.9999997473787516355514526367188e-05f < abs(_411)) ? 4294967295u : 0u)) | (((9.9999997473787516355514526367188e-05f < abs(_412)) ? 4294967295u : 0u) | ((9.9999997473787516355514526367188e-05f < abs(_410)) ? 4294967295u : 0u))) != 0u)
    {
        float _1003 = sqrt(dot(float3(_411, _412, _413), float3(_411, _412, _413)));
        float _1100;
        float _1104;
        _1100 = asfloat(0u);
        _1104 = asfloat(1065353216u);
        for (float _1102 = _1003; !(4.599999904632568359375f >= _1102); _1100 = asfloat(asuint(_1100) + 1u), _1102 *= 0.5f, _1104 *= 0.5f)
        {
        }
        float _1198 = _1104 * _411;
        float _1199 = _1104 * _412;
        float _1200 = _1104 * _413;
        float4 _1219 = _ABLutTex.SampleLevel(ER105_linear_clamp_sampler, float2(mad(mad(sqrt(dot(float3(_1198, _1199, _1200), float3(_1198, _1199, _1200))), ER105P__FHatParams.x, ER105P__FHatParams.y), 255.0f, 0.5f) * 0.00390625f, asfloat(1056964608u)), 0.0f);
        float _1232 = mad(_1219.y, ER105P__ABParams.y, ER105P__ABParams.w);
        float _1240 = exp2((_1104 * _410) * 0.4069767296314239501953125f);
        float _1243 = _1240 * (_1232 * _1199);
        float _1244 = _1240 * (_1232 * _1200);
        float _1245 = asfloat(0u);
        precise float _1511;
        float _1513;
        _1511 = _1240 * (mad(_1219.x, ER105P__ABParams.x, ER105P__ABParams.z) * 3.5449078083038330078125f);
        _1513 = _1240 * (_1232 * _1198);
        float _1661;
        float _1662;
        float _1663;
        float _1664;
        float2 _1668;
        float2 _1670;
        float2 _1672;
        for (float _1515 = _1243, _1517 = _1244, _1519 = _1245; !(asuint(_1519) >= asuint(_1100)); _1661 = _1511 * 0.282094776630401611328125f, _1662 = _1513 * 0.282094776630401611328125f, _1663 = _1515 * 0.282094776630401611328125f, _1664 = _1517 * 0.282094776630401611328125f, _1668 = float2(_1511, _1513), _1670 = float2(_1511, _1515), _1672 = float2(_1511, _1517), _1511 = dot(float4(_1661, _1662, _1663, _1664), float4(_1511, _1513, _1515, _1517)), _1513 = dot(float2(_1662, _1661), _1668), _1515 = dot(float2(_1663, _1661), _1670), _1517 = dot(float2(_1664, _1661), _1672), _1519 = asfloat(asuint(_1519) + 1u))
        {
        }
        _1108 = _1513 * (-0.32573497295379638671875f);
        _1110 = _1511 * 0.282094776630401611328125f;
    }
    else
    {
        _1108 = asfloat(0u);
        _1110 = asfloat(1065353216u);
    }
    float _1120 = mad(_394, (-1.0f) + ER105P__ShadowColor.x, 1.0f);
    float _1121 = mad(_394, (-1.0f) + ER105P__ShadowColor.y, 1.0f);
    float _1122 = mad(_394, (-1.0f) + ER105P__ShadowColor.z, 1.0f);
    float _1135 = ((-0.0f) - min(dot(max(dot(float2(_1108, _1110), 1.0f.xx), 0.0f).xxx, float3(0.21267290413379669189453125f, 0.715152204036712646484375f, 0.072175003588199615478515625f)), 1.0f)) + 1.0f;
    ER105P_SV_Target.x = mad(_1135, ((-0.0f) - _1120) + ER105P__CapsuleAoColor.x, _1120);
    ER105P_SV_Target.y = mad(_1135, ((-0.0f) - _1121) + ER105P__CapsuleAoColor.y, _1121);
    ER105P_SV_Target.z = mad(_1135, ((-0.0f) - _1122) + ER105P__CapsuleAoColor.z, _1122);
    ER105P_SV_Target.w = 1.0f;
}

ER105P_Output ER105P_Fragment(ER105P_Input stage_input)
{
    ER105P_gl_FragCoord = stage_input.ER105P_gl_FragCoord;
    ER105P_gl_FragCoord.w = 1.0 / ER105P_gl_FragCoord.w;
    ER105P_TEXCOORD = stage_input.ER105P_TEXCOORD;
    ER105P_TEXCOORD_1 = stage_input.ER105P_TEXCOORD_1;
    ER105P_TEXCOORD_2 = stage_input.ER105P_TEXCOORD_2;
    ER105P_Body();
    ER105P_Output stage_output;
    stage_output.ER105P_SV_Target = ER105P_SV_Target;
    return stage_output;
}
