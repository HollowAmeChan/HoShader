// Original 061736 draw 105, vs; HGRP/CharacterNPR_ShadowReceiver, ShadowReceiver.
// Original DXBC SHA-256 7846386A0F88303E21A4B2E751EE91DE07DD1D7A3438D076C9522DAB4DBB34EE.
// Direct serialized candidates retained; emitted names agree across every candidate.
// Arithmetic text reverses byte-for-byte to the original decompiler output.
cbuffer ER105V_RawCB0 : register(b0)
{
    float4 ER105V_CB0[45] : packoffset(c0);
};

cbuffer ER105V_RawCB1 : register(b1)
{
    float4 ER105V_CB1[20] : packoffset(c0);
};

cbuffer ER105V_RawCB2 : register(b2)
{
    float4 ER105V_CB2[4084] : packoffset(c0);
};


#define ER105V__WorldSpaceCameraPos_Internal (ER105V_CB0[44u])
#define ER105V__ScreenSize (ER105V_CB1[0u])
#define ER105V__CloudShadowParams0 (ER105V_CB1[93u])
#define ER105V__CloudShadowParams1 (ER105V_CB1[94u])
#define ER105V__CloudShadowParams2 (ER105V_CB1[95u])
#define ER105V__CloudShadowParams3 (ER105V_CB1[96u])
#define ER105V__CloudShadowFarParams0 (ER105V_CB1[97u])
#define ER105V__CloudShadowFarParams1 (ER105V_CB1[98u])
#define ER105V__VFXParams0 (ER105V_CB1[105u])
#define ER105V__TaaJitterStrength (ER105V_CB1[19u])

static float4 ER105V_gl_Position;
static int ER105V_gl_InstanceIndex;
static int ER105V_gl_BaseInstanceARB;

static float4 ER105V_POSITION;
static float3 ER105V_NORMAL;
static float3 ER105V_TEXCOORD;
static float3 ER105V_TEXCOORD_1;
static uint ER105V_TEXCOORD_2;

struct ER105V_Input
{
    float4 ER105V_POSITION : POSITION0;
    float3 ER105V_NORMAL : NORMAL0;
    uint ER105V_gl_InstanceIndex : SV_InstanceID;
};

struct ER105V_Output
{
    float4 ER105V_gl_Position : SV_Position;
    float3 ER105V_TEXCOORD : TEXCOORD1;
    float3 ER105V_TEXCOORD_1 : TEXCOORD2;
    uint ER105V_TEXCOORD_2 : TEXCOORD3;
};

void ER105V_Body()
{
    uint _41 = (uint(ER105V_gl_InstanceIndex) - uint(ER105V_gl_BaseInstanceARB)) << 4u;
    uint _47 = _41 + 1u;
    uint _69 = _41 + 2u;
    uint _81 = _41 + 3u;
    float _88 = mad(ER105V_CB2[_69].x, ER105V_POSITION.z, mad(ER105V_CB2[_41].x, ER105V_POSITION.x, ER105V_POSITION.y * ER105V_CB2[_47].x)) + ER105V_CB2[_81].x;
    float _89 = mad(ER105V_CB2[_69].y, ER105V_POSITION.z, mad(ER105V_CB2[_41].y, ER105V_POSITION.x, ER105V_POSITION.y * ER105V_CB2[_47].y)) + ER105V_CB2[_81].y;
    float _90 = mad(ER105V_CB2[_69].z, ER105V_POSITION.z, mad(ER105V_CB2[_41].z, ER105V_POSITION.x, ER105V_POSITION.y * ER105V_CB2[_47].z)) + ER105V_CB2[_81].z;
    float _101 = _88 + ((-0.0f) - ER105V__WorldSpaceCameraPos_Internal.x);
    float _102 = _89 + ((-0.0f) - ER105V__WorldSpaceCameraPos_Internal.y);
    float _103 = _90 + ((-0.0f) - ER105V__WorldSpaceCameraPos_Internal.z);
    ER105V_TEXCOORD.x = _88;
    ER105V_TEXCOORD.y = _89;
    ER105V_TEXCOORD.z = _90;
    float _151 = mad(ER105V_CB0[34u].w, _103, mad(ER105V_CB0[32u].w, _101, _102 * ER105V_CB0[33u].w)) + ER105V_CB0[35u].w;
    ER105V_gl_Position.x = mad((-0.0f) - (_151 * ER105V__TaaJitterStrength.z), 2.0f, mad(ER105V_CB0[34u].x, _103, mad(ER105V_CB0[32u].x, _101, _102 * ER105V_CB0[33u].x)) + ER105V_CB0[35u].x);
    ER105V_gl_Position.y = mad((-0.0f) - (_151 * ER105V__TaaJitterStrength.w), -2.0f, mad(ER105V_CB0[34u].y, _103, mad(ER105V_CB0[32u].y, _101, _102 * ER105V_CB0[33u].y)) + ER105V_CB0[35u].y);
    ER105V_gl_Position.z = mad(ER105V_CB0[34u].z, _103, mad(ER105V_CB0[32u].z, _101, _102 * ER105V_CB0[33u].z)) + ER105V_CB0[35u].z;
    ER105V_gl_Position.w = _151;
    float _174 = asfloat(asuint(ER105V_CB2[_41]).x);
    float _180 = asfloat(asuint(ER105V_CB2[_41 + 1u]).x);
    float _186 = asfloat(asuint(ER105V_CB2[_41 + 2u]).x);
    float _196 = asfloat(asuint(ER105V_CB2[_41]).y);
    float _202 = asfloat(asuint(ER105V_CB2[_41 + 1u]).y);
    float _208 = asfloat(asuint(ER105V_CB2[_41 + 2u]).y);
    float _217 = asfloat(asuint(ER105V_CB2[_41]).z);
    float _223 = asfloat(asuint(ER105V_CB2[_41 + 1u]).z);
    float _229 = asfloat(asuint(ER105V_CB2[_41 + 2u]).z);
    float _240 = (1.0f / dot(float3(_174, _180, _186), float3(_174, _180, _186))) * ER105V_NORMAL.x;
    float _241 = (1.0f / dot(float3(_196, _202, _208), float3(_196, _202, _208))) * ER105V_NORMAL.y;
    float _242 = (1.0f / dot(float3(_217, _223, _229), float3(_217, _223, _229))) * ER105V_NORMAL.z;
    uint _243 = _41 + 1u;
    uint _260 = _41 + 2u;
    float _266 = mad(ER105V_CB2[_260].x, _242, mad(ER105V_CB2[_41].x, _240, _241 * ER105V_CB2[_243].x));
    float _267 = mad(ER105V_CB2[_260].y, _242, mad(ER105V_CB2[_41].y, _240, _241 * ER105V_CB2[_243].y));
    float _268 = mad(ER105V_CB2[_260].z, _242, mad(ER105V_CB2[_41].z, _240, _241 * ER105V_CB2[_243].z));
    float _274 = rsqrt(max(dot(float3(_266, _267, _268), float3(_266, _267, _268)), 1.1754943508222875079687365372222e-38f));
    ER105V_TEXCOORD_1.x = _274 * _266;
    ER105V_TEXCOORD_1.y = _274 * _267;
    ER105V_TEXCOORD_1.z = _274 * _268;
    ER105V_TEXCOORD_2 = uint(ER105V_gl_InstanceIndex) - uint(ER105V_gl_BaseInstanceARB);
}

ER105V_Output ER105V_Vertex(ER105V_Input stage_input, uint baseInstance)
{
    ER105V_gl_InstanceIndex = int(stage_input.ER105V_gl_InstanceIndex);
    ER105V_gl_BaseInstanceARB = int(baseInstance);
    ER105V_POSITION = stage_input.ER105V_POSITION;
    ER105V_NORMAL = stage_input.ER105V_NORMAL;
    ER105V_Body();
    ER105V_Output stage_output;
    stage_output.ER105V_gl_Position = ER105V_gl_Position;
    stage_output.ER105V_TEXCOORD = ER105V_TEXCOORD;
    stage_output.ER105V_TEXCOORD_1 = ER105V_TEXCOORD_1;
    stage_output.ER105V_TEXCOORD_2 = ER105V_TEXCOORD_2;
    return stage_output;
}
