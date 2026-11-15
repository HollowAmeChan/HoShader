// Original event 54-vs arithmetic; reversible symbol and native semantic adaptation.
// Raw captured matrices only. Samplers are caller supplied; no live-state parity claim.
#ifndef ENDFIELD_NATIVE_MENU_FLOOR_54_VS_INCLUDED
#define ENDFIELD_NATIVE_MENU_FLOOR_54_VS_INCLUDED
// Original 061736 draw 54, vs; HGRP/Effect/VFXDistanceField, HGBuffer.
// Original DXBC SHA-256 DB743AFBE58FE13BFBD28BA7C6A67FC0516B81629DA671FCF5D15CB83C3F09A1.
// Direct serialized candidates retained; emitted names agree across every candidate.
// Arithmetic text reverses byte-for-byte to the original decompiler output.
cbuffer EFFV_RawCB0 : register(b0)
{
    float4 EFFV_CB0[82] : packoffset(c0);
};

cbuffer EFFV_RawCB1 : register(b1)
{
    float4 EFFV_CB1[20] : packoffset(c0);
};

cbuffer EFFV_RawCB2 : register(b2)
{
    float4 EFFV_CB2[4091] : packoffset(c0);
};


#define EFFV__GlobalMipBias (EFFV_CB1[26u].x)
#define EFFV__ExposureWithMiscParams (EFFV_CB1[27u])
#define EFFV__TaaJitterStrength (EFFV_CB1[19u])
#define EFFV__WorldSpaceCameraPos_Internal (EFFV_CB0[44u])
#define EFFV__PrevCamPosRWS_Internal (EFFV_CB0[81u])
#define EFFV__ScreenSize (EFFV_CB1[0u])

static float4 EFFV_gl_Position;
static int EFFV_gl_InstanceIndex;
static int EFFV_gl_BaseInstanceARB;

static float3 EFFV_POSITION;
static float4 EFFV_COLOR;
static float2 EFFV_TEXCOORD;
static float2 EFFV_TEXCOORD_1;
static float4 EFFV_TEXCOORD_4;
static float2 EFFV_TEXCOORD_2;
static float2 EFFV_TEXCOORD_1_1;
static float4 EFFV_TEXCOORD_2_1;
static float3 EFFV_TEXCOORD_3;
static float3 EFFV_TEXCOORD_4_1;
static uint EFFV_TEXCOORD_5;

struct EFFV_Input
{
    float3 EFFV_POSITION : POSITION0;
    float4 EFFV_COLOR : COLOR0;
    float2 EFFV_TEXCOORD : TEXCOORD0;
    float2 EFFV_TEXCOORD_1 : TEXCOORD1;
    float4 EFFV_TEXCOORD_4 : TEXCOORD4;
    uint EFFV_gl_InstanceIndex : SV_InstanceID;
};

struct EFFV_Output
{
    float4 EFFV_gl_Position : SV_Position;
    float2 EFFV_TEXCOORD_2 : TEXCOORD0;
    float2 EFFV_TEXCOORD_1_1 : TEXCOORD1;
    float4 EFFV_TEXCOORD_2_1 : TEXCOORD2;
    float3 EFFV_TEXCOORD_3 : TEXCOORD3;
    float3 EFFV_TEXCOORD_4_1 : TEXCOORD4;
    uint EFFV_TEXCOORD_5 : TEXCOORD5;
};

void EFFV_Body()
{
    uint _50 = (uint(EFFV_gl_InstanceIndex) - uint(EFFV_gl_BaseInstanceARB)) << 4u;
    uint _56 = _50 + 1u;
    uint _78 = _50 + 2u;
    uint _100 = _50 + 3u;
    float _110 = mad(EFFV_CB2[_78].x, EFFV_POSITION.z, mad(EFFV_CB2[_50].x, EFFV_POSITION.x, EFFV_POSITION.y * EFFV_CB2[_56].x)) + (((-0.0f) - EFFV__WorldSpaceCameraPos_Internal.x) + EFFV_CB2[_100].x);
    float _111 = mad(EFFV_CB2[_78].y, EFFV_POSITION.z, mad(EFFV_CB2[_50].y, EFFV_POSITION.x, EFFV_POSITION.y * EFFV_CB2[_56].y)) + (((-0.0f) - EFFV__WorldSpaceCameraPos_Internal.y) + EFFV_CB2[_100].y);
    float _112 = mad(EFFV_CB2[_78].z, EFFV_POSITION.z, mad(EFFV_CB2[_50].z, EFFV_POSITION.x, EFFV_POSITION.y * EFFV_CB2[_56].z)) + (((-0.0f) - EFFV__WorldSpaceCameraPos_Internal.z) + EFFV_CB2[_100].z);
    float _153 = mad(EFFV_CB0[34u].x, _112, mad(EFFV_CB0[32u].x, _110, _111 * EFFV_CB0[33u].x)) + EFFV_CB0[35u].x;
    float _154 = mad(EFFV_CB0[34u].y, _112, mad(EFFV_CB0[32u].y, _110, _111 * EFFV_CB0[33u].y)) + EFFV_CB0[35u].y;
    float _156 = mad(EFFV_CB0[34u].w, _112, mad(EFFV_CB0[32u].w, _110, _111 * EFFV_CB0[33u].w)) + EFFV_CB0[35u].w;
    EFFV_gl_Position.x = mad((-0.0f) - (_156 * EFFV__TaaJitterStrength.z), 2.0f, _153);
    EFFV_gl_Position.y = mad((-0.0f) - (_156 * EFFV__TaaJitterStrength.w), -2.0f, _154);
    EFFV_gl_Position.z = mad(EFFV_CB0[34u].z, _112, mad(EFFV_CB0[32u].z, _110, _111 * EFFV_CB0[33u].z)) + EFFV_CB0[35u].z;
    EFFV_gl_Position.w = _156;
    EFFV_TEXCOORD_3.x = _153;
    EFFV_TEXCOORD_3.y = _154;
    EFFV_TEXCOORD_3.z = _156;
    EFFV_TEXCOORD_2.x = EFFV_TEXCOORD.x;
    EFFV_TEXCOORD_2.y = EFFV_TEXCOORD.y;
    EFFV_TEXCOORD_1_1.x = EFFV_TEXCOORD_1.x;
    EFFV_TEXCOORD_1_1.y = EFFV_TEXCOORD_1.y;
    EFFV_TEXCOORD_2_1.x = EFFV_COLOR.x;
    EFFV_TEXCOORD_2_1.y = EFFV_COLOR.y;
    EFFV_TEXCOORD_2_1.z = EFFV_COLOR.z;
    EFFV_TEXCOORD_2_1.w = EFFV_COLOR.w;
    uint _202 = _50 + 10u;
    bool _209 = EFFV_CB2[_202].x < 1.0f;
    bool _211 = EFFV_CB2[_202].y < 1.0f;
    float _224 = _209 ? EFFV_POSITION.x : EFFV_TEXCOORD_4.x;
    float _225 = _209 ? EFFV_POSITION.y : EFFV_TEXCOORD_4.y;
    float _226 = _209 ? EFFV_POSITION.z : EFFV_TEXCOORD_4.z;
    uint _227 = _50 + 7u;
    uint _237 = _50 + 6u;
    uint _247 = _50 + 8u;
    uint _266 = _50 + 9u;
    float _306 = asfloat(_211 ? asuint(_111 + (EFFV__WorldSpaceCameraPos_Internal.y + ((-0.0f) - EFFV__PrevCamPosRWS_Internal.y))) : asuint(mad(EFFV_CB2[_247].y, _226, mad(EFFV_CB2[_237].y, _224, _225 * EFFV_CB2[_227].y)) + (((-0.0f) - EFFV__PrevCamPosRWS_Internal.y) + EFFV_CB2[_266].y)));
    float _308 = asfloat(_211 ? asuint(_112 + (EFFV__WorldSpaceCameraPos_Internal.z + ((-0.0f) - EFFV__PrevCamPosRWS_Internal.z))) : asuint(mad(EFFV_CB2[_247].z, _226, mad(EFFV_CB2[_237].z, _224, _225 * EFFV_CB2[_227].z)) + (((-0.0f) - EFFV__PrevCamPosRWS_Internal.z) + EFFV_CB2[_266].z)));
    float _324 = asfloat(_211 ? asuint(_110 + (EFFV__WorldSpaceCameraPos_Internal.x + ((-0.0f) - EFFV__PrevCamPosRWS_Internal.x))) : asuint(mad(EFFV_CB2[_247].x, _226, mad(EFFV_CB2[_237].x, _224, _225 * EFFV_CB2[_227].x)) + (((-0.0f) - EFFV__PrevCamPosRWS_Internal.x) + EFFV_CB2[_266].x)));
    EFFV_TEXCOORD_4_1.x = mad(EFFV_CB0[59u].x, _308, mad(EFFV_CB0[57u].x, _324, _306 * EFFV_CB0[58u].x)) + EFFV_CB0[60u].x;
    EFFV_TEXCOORD_4_1.y = mad(EFFV_CB0[59u].y, _308, mad(EFFV_CB0[57u].y, _324, _306 * EFFV_CB0[58u].y)) + EFFV_CB0[60u].y;
    EFFV_TEXCOORD_4_1.z = mad(EFFV_CB0[59u].w, _308, mad(EFFV_CB0[57u].w, _324, _306 * EFFV_CB0[58u].w)) + EFFV_CB0[60u].w;
    EFFV_TEXCOORD_5 = uint(EFFV_gl_InstanceIndex) - uint(EFFV_gl_BaseInstanceARB);
}

EFFV_Output EFFV_Vertex(EFFV_Input stage_input, uint baseInstance)
{
    EFFV_gl_InstanceIndex = int(stage_input.EFFV_gl_InstanceIndex);
    EFFV_gl_BaseInstanceARB = int(baseInstance);
    EFFV_POSITION = stage_input.EFFV_POSITION;
    EFFV_COLOR = stage_input.EFFV_COLOR;
    EFFV_TEXCOORD = stage_input.EFFV_TEXCOORD;
    EFFV_TEXCOORD_1 = stage_input.EFFV_TEXCOORD_1;
    EFFV_TEXCOORD_4 = stage_input.EFFV_TEXCOORD_4;
    EFFV_Body();
    EFFV_Output stage_output;
    stage_output.EFFV_gl_Position = EFFV_gl_Position;
    stage_output.EFFV_TEXCOORD_2 = EFFV_TEXCOORD_2;
    stage_output.EFFV_TEXCOORD_1_1 = EFFV_TEXCOORD_1_1;
    stage_output.EFFV_TEXCOORD_2_1 = EFFV_TEXCOORD_2_1;
    stage_output.EFFV_TEXCOORD_3 = EFFV_TEXCOORD_3;
    stage_output.EFFV_TEXCOORD_4_1 = EFFV_TEXCOORD_4_1;
    stage_output.EFFV_TEXCOORD_5 = EFFV_TEXCOORD_5;
    return stage_output;
}

#endif
