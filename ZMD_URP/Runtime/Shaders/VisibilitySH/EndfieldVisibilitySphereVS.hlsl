// Mechanical VisibilitySH port. Original arithmetic is unchanged.
// See Documentation~/NativeVisibilitySH.md and mechanical-port-v1.json.
#if defined(SHADER_STAGE_VERTEX)
// Original 061736 event 69, vs. Shader HGRP/VisibilitySH, pass index 2.
// Exact original DXBC SHA-256 06F767D2F01041223289ECD37CAF67A5AD2C6D436FD1523F75C08BD1F90AEBF8; runtime FNV64 26d217f599809136.
// Symbols from direct original serialized descriptors/common fields.
// Numeric storage unchanged; arithmetic text reverses exactly to decompiler output.
cbuffer EndfieldVisibilityTransformVariables : register(b0)
{
    float4 CB0_m0[45] : packoffset(c0);
};

cbuffer EndfieldVisibilityShaderVariablesGlobal : register(b1)
{
    float4 CB1_m0[20] : packoffset(c0);
};

cbuffer EndfieldVisibilitySHConstData : register(b2)
{
    float4 CB2_m0[5] : packoffset(c0);
};

cbuffer EndfieldVisibilityCapsuleData : register(b3)
{
    float4 CB3_m0[385] : packoffset(c0);
};


#define _WorldSpaceCameraPos_Internal (CB0_m0[44u])
#define _GStarParams (CB2_m0[1u])
#define _SphereParams (CB2_m0[4u])
#define _TaaJitterStrength (CB1_m0[19u])

static float4 gl_Position;
static int gl_InstanceIndex;
static int gl_BaseInstanceARB;
// Observed native draw uses base vertex 0 and base instance 0.

static float3 POSITION;
static float3 TEXCOORD;
static float3 TEXCOORD_1;
static uint TEXCOORD_2;

struct SPIRV_Cross_Input
{
    float3 POSITION : POSITION0;
    uint gl_InstanceIndex : SV_InstanceID;
};

struct SPIRV_Cross_Output
{
    float3 TEXCOORD : TEXCOORD0;
    float3 TEXCOORD_1 : TEXCOORD1;
    uint TEXCOORD_2 : TEXCOORD2;
    float4 gl_Position : SV_Position;
};

void vert_main()
{
    uint _44 = (uint(gl_InstanceIndex) - uint(gl_BaseInstanceARB)) * 3u;
    uint _46 = _44 + 1u;
    uint _55 = _44 + 2u;
    uint _72 = _44 + 2u;
    float _101 = mad(POSITION.x * CB3_m0[_72].w, _SphereParams.y, (CB3_m0[_46].x + CB3_m0[_55].x) * 0.5f) + ((-0.0f) - _WorldSpaceCameraPos_Internal.x);
    float _102 = mad(POSITION.y * CB3_m0[_72].w, _SphereParams.y, (CB3_m0[_46].y + CB3_m0[_55].y) * 0.5f) + ((-0.0f) - _WorldSpaceCameraPos_Internal.y);
    float _103 = mad(POSITION.z * CB3_m0[_72].w, _SphereParams.y, (CB3_m0[_46].z + CB3_m0[_55].z) * 0.5f) + ((-0.0f) - _WorldSpaceCameraPos_Internal.z);
    float _147 = mad(CB0_m0[34u].w, _103, mad(CB0_m0[32u].w, _101, _102 * CB0_m0[33u].w)) + CB0_m0[35u].w;
    gl_Position.x = mad((-0.0f) - (_147 * _TaaJitterStrength.z), 2.0f, mad(CB0_m0[34u].x, _103, mad(CB0_m0[32u].x, _101, _102 * CB0_m0[33u].x)) + CB0_m0[35u].x);
    gl_Position.y = mad((-0.0f) - (_147 * _TaaJitterStrength.w), -2.0f, mad(CB0_m0[34u].y, _103, mad(CB0_m0[32u].y, _101, _102 * CB0_m0[33u].y)) + CB0_m0[35u].y);
    gl_Position.z = mad(CB0_m0[34u].z, _103, mad(CB0_m0[32u].z, _101, _102 * CB0_m0[33u].z)) + CB0_m0[35u].z;
    gl_Position.w = _147;
    TEXCOORD.x = 0.0f;
    TEXCOORD.y = 0.0f;
    TEXCOORD.z = 0.0f;
    TEXCOORD_1.x = 0.0f;
    TEXCOORD_1.y = 0.0f;
    TEXCOORD_1.z = 0.0f;
    TEXCOORD_2 = uint(gl_InstanceIndex) - uint(gl_BaseInstanceARB);
}

SPIRV_Cross_Output EndfieldVisibilitySphereVS(SPIRV_Cross_Input stage_input)
{
    gl_InstanceIndex = int(stage_input.gl_InstanceIndex);
    gl_BaseInstanceARB = 0;
    POSITION = stage_input.POSITION;
    vert_main();
    SPIRV_Cross_Output stage_output;
    stage_output.gl_Position = gl_Position;
    stage_output.TEXCOORD = TEXCOORD;
    stage_output.TEXCOORD_1 = TEXCOORD_1;
    stage_output.TEXCOORD_2 = TEXCOORD_2;
    return stage_output;
}

#endif // SHADER_STAGE_VERTEX
