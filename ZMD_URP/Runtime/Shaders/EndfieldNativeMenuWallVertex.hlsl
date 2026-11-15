// Original event86 VS arithmetic. Exact raw-CB and explicit base-instance contract.
// Captured camera-relative / TAA projection only; no free-camera or live-skin validation.
#ifndef ENDFIELD_NATIVE_MENU_WALL_VERTEX_INCLUDED
#define ENDFIELD_NATIVE_MENU_WALL_VERTEX_INCLUDED
// Original 061736 draw 86, vs; HGRP/Effect/VFXBaseV2, ForwardOnly.
// Original DXBC SHA-256 0BC5F2D341EF5019247EFCE481BDB94DA87BB65DA736E204A1D41016A33A4F7A.
// Direct serialized candidates retained; emitted names agree across every candidate.
// Arithmetic text reverses byte-for-byte to the original decompiler output.
cbuffer EndfieldWallVertexObjectCB : register(b0)
{
    float4 EFWV_CB0[2] : packoffset(c0);
};

cbuffer EndfieldWallVertexViewCB : register(b1)
{
    float4 EFWV_CB1[82] : packoffset(c0);
};

cbuffer EndfieldWallVertexGlobalCB : register(b2)
{
    float4 EFWV_CB2[110] : packoffset(c0);
};

cbuffer EndfieldWallVertexDrawCB : register(b3)
{
    float4 EFWV_CB3[4095] : packoffset(c0);
};

cbuffer EndfieldWallVertexMaterialCB : register(b4)
{
    float4 EFWV_CB4[19] : packoffset(c0);
};

Buffer<uint4> _VertexSkinMatrices : register(t0);

#define EFWV_WorldSpaceCameraPos_Internal (EFWV_CB1[44u])
#define EFWV_PrevCamPosRWS_Internal (EFWV_CB1[81u])
#define EFWV_ScreenSize (EFWV_CB2[0u])
#define EFWV_VFXParams0 (EFWV_CB2[105u])
#define EFWV_GlobalMipBias (EFWV_CB2[26u].x)
#define EFWV_ExposureWithMiscParams (EFWV_CB2[27u])
#define EFWV_VFXParams1 (EFWV_CB2[106u])
#define EFWV_InkWashGlobalParams (EFWV_CB2[109u])
#define EFWV_TaaJitterStrength (EFWV_CB2[19u])
#define EFWV_SurfaceType (EFWV_CB4[0u].x)
#define EFWV_BlendMode (EFWV_CB4[0u].y)
#define EFWV_Responsive (EFWV_CB4[0u].z)
#define EFWV_EnableTransparentMV (EFWV_CB4[0u].w)
#define EFWV_DisableVertColor (EFWV_CB4[1u].y)
#define EFWV_TintColorIntensity (EFWV_CB4[1u].z)
#define EFWV_TintColorAlpha (EFWV_CB4[1u].w)
#define EFWV_ExpThreshold (EFWV_CB4[2u].y)
#define EFWV_ExpIntensity (EFWV_CB4[2u].z)
#define EFWV_IsSceneEffect (EFWV_CB4[2u].w)
#define EFWV_IgnorePostExposure (EFWV_CB4[3u].x)
#define EFWV_TintColor (EFWV_CB4[4u])
#define EFWV_UseMainTexAsAlpha (EFWV_CB4[5u].y)
#define EFWV_MainTexMipmapBias (EFWV_CB4[5u].z)
#define EFWV_MainTex_ST (EFWV_CB4[9u])
#define EFWV_MainTexUVWeights (EFWV_CB4[8u])
#define EFWV_MainTexUVRotateMat (EFWV_CB4[7u])
#define EFWV_MainTexUVSpeed (EFWV_CB4[6u])
#define EFWV_InParticle (EFWV_CB4[1u].x)
#define EFWV_VertCameraOffset (EFWV_CB4[3u].y)
#define EFWV_DisableAnimateVert (EFWV_CB0[1u].x)
#define EFWV_Time (EFWV_CB2[20u])
#define EFWV_RenderTransparentAfterDOF (EFWV_CB4[18u].y)
#define EFWV_SyncDisturbWithInkWash (EFWV_CB4[18u].x)
#define EFWV_DissolveUseWeight (EFWV_CB4[17u].w)
#define EFWV_DissolveEmissiveEdge (EFWV_CB4[17u].z)
#define EFWV_DisableParticleInstanceColor (EFWV_CB4[3u].z)
#define EFWV_DissolveEdgeSharp (EFWV_CB4[17u].x)
#define EFWV_DissolveScheduleOffset (EFWV_CB4[17u].y)
#define EFWV_InkWashDistortNoiseTex_ST (EFWV_CB4[28u])
#define EFWV_DissolveEmissiveColor (EFWV_CB4[21u])
#define EFWV_PaintOnVFX (EFWV_CB4[19u].w)
#define EFWV_perObjOpacity (EFWV_CB4[19u].z)
#define EFWV_OnlyShowAfterInkWash (EFWV_CB4[19u].y)
#define EFWV_InkWashDistortSpeed (EFWV_CB4[18u].w)
#define EFWV_InkWashDistortIntensity (EFWV_CB4[18u].z)
#define EFWV_UseNearCameraFade (EFWV_CB4[11u].x)
#define EFWV_NearCameraFadeDistanceStart (EFWV_CB4[11u].y)
#define EFWV_NearCameraFadeDistanceEnd (EFWV_CB4[11u].z)
#define EFWV_NearCameraFadeDistanceStart2 (EFWV_CB4[11u].w)
#define EFWV_NearCameraFadeDistanceEnd2 (EFWV_CB4[12u].x)
#define EFWV_UseWeightTex (EFWV_CB4[13u].z)
#define EFWV_UseMask (EFWV_CB4[13u].w)
#define EFWV_UseDissolve (EFWV_CB4[14u].y)
#define EFWV_WeightTexIntensity (EFWV_CB4[16u].w)

static precise float4 EFWV_gl_Position;
static int EFWV_gl_InstanceIndex;
static int EFWV_gl_BaseInstanceARB;

static precise float3 EFWV_POSITION;
static precise float4 EFWV_COLOR;
static precise float4 EFWV_TEXCOORD;
static precise float4 EFWV_TEXCOORD_1;
static precise float4 EFWV_TEXCOORD_4;
static precise float4 EFWV_BLENDWEIGHTS;
static uint4 EFWV_BLENDINDICES;
static precise float4 EFWV_TEXCOORD_2;
static precise float4 EFWV_TEXCOORD_1_1;
static precise float4 EFWV_TEXCOORD_2_1;
static precise float3 EFWV_TEXCOORD_3;
static precise float3 EFWV_TEXCOORD_4_1;
static uint EFWV_TEXCOORD_5;

struct EFWV_Input
{
    float3 EFWV_POSITION : POSITION0;
    float4 EFWV_COLOR : COLOR0;
    float4 EFWV_TEXCOORD : TEXCOORD0;
    float4 EFWV_TEXCOORD_1 : TEXCOORD1;
    float4 EFWV_TEXCOORD_4 : TEXCOORD4;
    float4 EFWV_BLENDWEIGHTS : BLENDWEIGHTS0;
    uint4 EFWV_BLENDINDICES : BLENDINDICES0;
    uint EFWV_gl_InstanceIndex : SV_InstanceID;
};

struct EFWV_Output
{
    float4 EFWV_TEXCOORD_2 : TEXCOORD0;
    float4 EFWV_TEXCOORD_1_1 : TEXCOORD1;
    float4 EFWV_TEXCOORD_2_1 : TEXCOORD2;
    float3 EFWV_TEXCOORD_3 : TEXCOORD3;
    float3 EFWV_TEXCOORD_4_1 : TEXCOORD4;
    uint EFWV_TEXCOORD_5 : TEXCOORD5;
    float4 EFWV_gl_Position : SV_Position;
};

void EFWV_VertexBody()
{
    bool _68 = 0.0f != EFWV_DisableParticleInstanceColor;
    uint _74 = (uint(EFWV_gl_InstanceIndex) - uint(EFWV_gl_BaseInstanceARB)) << 4u;
    uint _76 = _74 + 13u;
    uint4 _111 = asuint(EFWV_CB3[_74 + 4u]);
    uint _112 = _111.w;
    uint _115 = 4294967247u & _112;
    precise float _652;
    uint _654;
    precise float _656;
    precise float _658;
    precise float _660;
    precise float _662;
    if ((((_115 == 0u) ? 4294967295u : 0u) | (((32u & _112) == 0u) ? 4294967295u : 0u)) == 0u)
    {
        uint4 _128 = asuint(EFWV_CB3[_74 + 5u]);
        uint _131 = 3u + _128.x;
        uint _132 = 3u + _128.y;
        uint _142 = (EFWV_BLENDINDICES.x * 3u) + _131;
        uint _144 = (EFWV_BLENDINDICES.y * 3u) + _131;
        uint _146 = (EFWV_BLENDINDICES.z * 3u) + _131;
        uint _148 = (EFWV_BLENDINDICES.w * 3u) + _131;
        uint _158 = (EFWV_BLENDINDICES.x * 3u) + _132;
        uint _160 = (EFWV_BLENDINDICES.y * 3u) + _132;
        uint _162 = (EFWV_BLENDINDICES.z * 3u) + _132;
        uint _164 = (EFWV_BLENDINDICES.w * 3u) + _132;
        precise float _1043;
        precise float _1044;
        precise float _1045;
        precise float _1046;
        precise float _1047;
        precise float _1048;
        precise float _1049;
        precise float _1050;
        precise float _1051;
        precise float _1052;
        precise float _1053;
        precise float _1054;
        precise float _1055;
        precise float _1056;
        precise float _1057;
        precise float _1058;
        precise float _1059;
        precise float _1060;
        precise float _1061;
        precise float _1062;
        precise float _1063;
        precise float _1064;
        precise float _1065;
        precise float _1066;
        if (_115 >= 2u)
        {
            uint _186 = (_158 * 4u) + 8u;
            uint4 _198 = uint4(_VertexSkinMatrices.Load(_186).x, _VertexSkinMatrices.Load(_186 + 1u).x, _VertexSkinMatrices.Load(_186 + 2u).x, _VertexSkinMatrices.Load(_186 + 3u).x);
            uint _210 = (_160 * 4u) + 8u;
            uint4 _222 = uint4(_VertexSkinMatrices.Load(_210).x, _VertexSkinMatrices.Load(_210 + 1u).x, _VertexSkinMatrices.Load(_210 + 2u).x, _VertexSkinMatrices.Load(_210 + 3u).x);
            uint _245 = (_158 * 4u) + 4u;
            uint4 _257 = uint4(_VertexSkinMatrices.Load(_245).x, _VertexSkinMatrices.Load(_245 + 1u).x, _VertexSkinMatrices.Load(_245 + 2u).x, _VertexSkinMatrices.Load(_245 + 3u).x);
            uint _267 = (_160 * 4u) + 4u;
            uint4 _279 = uint4(_VertexSkinMatrices.Load(_267).x, _VertexSkinMatrices.Load(_267 + 1u).x, _VertexSkinMatrices.Load(_267 + 2u).x, _VertexSkinMatrices.Load(_267 + 3u).x);
            uint _300 = _158 * 4u;
            uint4 _312 = uint4(_VertexSkinMatrices.Load(_300).x, _VertexSkinMatrices.Load(_300 + 1u).x, _VertexSkinMatrices.Load(_300 + 2u).x, _VertexSkinMatrices.Load(_300 + 3u).x);
            uint _321 = _160 * 4u;
            uint4 _333 = uint4(_VertexSkinMatrices.Load(_321).x, _VertexSkinMatrices.Load(_321 + 1u).x, _VertexSkinMatrices.Load(_321 + 2u).x, _VertexSkinMatrices.Load(_321 + 3u).x);
            uint _355 = (_142 * 4u) + 8u;
            uint4 _367 = uint4(_VertexSkinMatrices.Load(_355).x, _VertexSkinMatrices.Load(_355 + 1u).x, _VertexSkinMatrices.Load(_355 + 2u).x, _VertexSkinMatrices.Load(_355 + 3u).x);
            uint _379 = (_144 * 4u) + 8u;
            uint4 _391 = uint4(_VertexSkinMatrices.Load(_379).x, _VertexSkinMatrices.Load(_379 + 1u).x, _VertexSkinMatrices.Load(_379 + 2u).x, _VertexSkinMatrices.Load(_379 + 3u).x);
            uint _413 = (_142 * 4u) + 4u;
            uint4 _425 = uint4(_VertexSkinMatrices.Load(_413).x, _VertexSkinMatrices.Load(_413 + 1u).x, _VertexSkinMatrices.Load(_413 + 2u).x, _VertexSkinMatrices.Load(_413 + 3u).x);
            uint _435 = (_144 * 4u) + 4u;
            uint4 _447 = uint4(_VertexSkinMatrices.Load(_435).x, _VertexSkinMatrices.Load(_435 + 1u).x, _VertexSkinMatrices.Load(_435 + 2u).x, _VertexSkinMatrices.Load(_435 + 3u).x);
            uint _468 = _142 * 4u;
            uint4 _480 = uint4(_VertexSkinMatrices.Load(_468).x, _VertexSkinMatrices.Load(_468 + 1u).x, _VertexSkinMatrices.Load(_468 + 2u).x, _VertexSkinMatrices.Load(_468 + 3u).x);
            uint _489 = _144 * 4u;
            uint4 _501 = uint4(_VertexSkinMatrices.Load(_489).x, _VertexSkinMatrices.Load(_489 + 1u).x, _VertexSkinMatrices.Load(_489 + 2u).x, _VertexSkinMatrices.Load(_489 + 3u).x);
            _1043 = mad(asfloat(_198.x), EFWV_BLENDWEIGHTS.x, asfloat(_222.x) * EFWV_BLENDWEIGHTS.y);
            _1044 = mad(asfloat(_198.y), EFWV_BLENDWEIGHTS.x, asfloat(_222.y) * EFWV_BLENDWEIGHTS.y);
            _1045 = mad(asfloat(_198.z), EFWV_BLENDWEIGHTS.x, asfloat(_222.z) * EFWV_BLENDWEIGHTS.y);
            _1046 = mad(asfloat(_198.w), EFWV_BLENDWEIGHTS.x, asfloat(_222.w) * EFWV_BLENDWEIGHTS.y);
            _1047 = mad(asfloat(_257.x), EFWV_BLENDWEIGHTS.x, asfloat(_279.x) * EFWV_BLENDWEIGHTS.y);
            _1048 = mad(asfloat(_257.y), EFWV_BLENDWEIGHTS.x, asfloat(_279.y) * EFWV_BLENDWEIGHTS.y);
            _1049 = mad(asfloat(_312.x), EFWV_BLENDWEIGHTS.x, asfloat(_333.x) * EFWV_BLENDWEIGHTS.y);
            _1050 = mad(asfloat(_312.y), EFWV_BLENDWEIGHTS.x, asfloat(_333.y) * EFWV_BLENDWEIGHTS.y);
            _1051 = mad(asfloat(_312.z), EFWV_BLENDWEIGHTS.x, asfloat(_333.z) * EFWV_BLENDWEIGHTS.y);
            _1052 = mad(asfloat(_312.w), EFWV_BLENDWEIGHTS.x, asfloat(_333.w) * EFWV_BLENDWEIGHTS.y);
            _1053 = mad(asfloat(_257.z), EFWV_BLENDWEIGHTS.x, asfloat(_279.z) * EFWV_BLENDWEIGHTS.y);
            _1054 = mad(asfloat(_257.w), EFWV_BLENDWEIGHTS.x, asfloat(_279.w) * EFWV_BLENDWEIGHTS.y);
            _1055 = mad(asfloat(_367.x), EFWV_BLENDWEIGHTS.x, asfloat(_391.x) * EFWV_BLENDWEIGHTS.y);
            _1056 = mad(asfloat(_367.y), EFWV_BLENDWEIGHTS.x, asfloat(_391.y) * EFWV_BLENDWEIGHTS.y);
            _1057 = mad(asfloat(_367.z), EFWV_BLENDWEIGHTS.x, asfloat(_391.z) * EFWV_BLENDWEIGHTS.y);
            _1058 = mad(asfloat(_367.w), EFWV_BLENDWEIGHTS.x, asfloat(_391.w) * EFWV_BLENDWEIGHTS.y);
            _1059 = mad(asfloat(_425.x), EFWV_BLENDWEIGHTS.x, asfloat(_447.x) * EFWV_BLENDWEIGHTS.y);
            _1060 = mad(asfloat(_425.y), EFWV_BLENDWEIGHTS.x, asfloat(_447.y) * EFWV_BLENDWEIGHTS.y);
            _1061 = mad(asfloat(_480.x), EFWV_BLENDWEIGHTS.x, asfloat(_501.x) * EFWV_BLENDWEIGHTS.y);
            _1062 = mad(asfloat(_480.y), EFWV_BLENDWEIGHTS.x, asfloat(_501.y) * EFWV_BLENDWEIGHTS.y);
            _1063 = mad(asfloat(_480.z), EFWV_BLENDWEIGHTS.x, asfloat(_501.z) * EFWV_BLENDWEIGHTS.y);
            _1064 = mad(asfloat(_480.w), EFWV_BLENDWEIGHTS.x, asfloat(_501.w) * EFWV_BLENDWEIGHTS.y);
            _1065 = mad(asfloat(_425.z), EFWV_BLENDWEIGHTS.x, asfloat(_447.z) * EFWV_BLENDWEIGHTS.y);
            _1066 = mad(asfloat(_425.w), EFWV_BLENDWEIGHTS.x, asfloat(_447.w) * EFWV_BLENDWEIGHTS.y);
        }
        else
        {
            uint _523 = (_158 * 4u) + 8u;
            uint4 _535 = uint4(_VertexSkinMatrices.Load(_523).x, _VertexSkinMatrices.Load(_523 + 1u).x, _VertexSkinMatrices.Load(_523 + 2u).x, _VertexSkinMatrices.Load(_523 + 3u).x);
            uint _545 = (_158 * 4u) + 4u;
            uint4 _557 = uint4(_VertexSkinMatrices.Load(_545).x, _VertexSkinMatrices.Load(_545 + 1u).x, _VertexSkinMatrices.Load(_545 + 2u).x, _VertexSkinMatrices.Load(_545 + 3u).x);
            uint _566 = _158 * 4u;
            uint4 _578 = uint4(_VertexSkinMatrices.Load(_566).x, _VertexSkinMatrices.Load(_566 + 1u).x, _VertexSkinMatrices.Load(_566 + 2u).x, _VertexSkinMatrices.Load(_566 + 3u).x);
            uint _588 = (_142 * 4u) + 8u;
            uint4 _600 = uint4(_VertexSkinMatrices.Load(_588).x, _VertexSkinMatrices.Load(_588 + 1u).x, _VertexSkinMatrices.Load(_588 + 2u).x, _VertexSkinMatrices.Load(_588 + 3u).x);
            uint _610 = (_142 * 4u) + 4u;
            uint4 _622 = uint4(_VertexSkinMatrices.Load(_610).x, _VertexSkinMatrices.Load(_610 + 1u).x, _VertexSkinMatrices.Load(_610 + 2u).x, _VertexSkinMatrices.Load(_610 + 3u).x);
            uint _631 = _142 * 4u;
            uint4 _643 = uint4(_VertexSkinMatrices.Load(_631).x, _VertexSkinMatrices.Load(_631 + 1u).x, _VertexSkinMatrices.Load(_631 + 2u).x, _VertexSkinMatrices.Load(_631 + 3u).x);
            _1043 = asfloat(_535.x);
            _1044 = asfloat(_535.y);
            _1045 = asfloat(_535.z);
            _1046 = asfloat(_535.w);
            _1047 = asfloat(_557.x);
            _1048 = asfloat(_557.y);
            _1049 = asfloat(_578.x);
            _1050 = asfloat(_578.y);
            _1051 = asfloat(_578.z);
            _1052 = asfloat(_578.w);
            _1053 = asfloat(_557.z);
            _1054 = asfloat(_557.w);
            _1055 = asfloat(_600.x);
            _1056 = asfloat(_600.y);
            _1057 = asfloat(_600.z);
            _1058 = asfloat(_600.w);
            _1059 = asfloat(_622.x);
            _1060 = asfloat(_622.y);
            _1061 = asfloat(_643.x);
            _1062 = asfloat(_643.y);
            _1063 = asfloat(_643.z);
            _1064 = asfloat(_643.w);
            _1065 = asfloat(_622.z);
            _1066 = asfloat(_622.w);
        }
        precise float _1447;
        precise float _1448;
        precise float _1449;
        precise float _1450;
        precise float _1451;
        precise float _1452;
        precise float _1453;
        precise float _1454;
        precise float _1455;
        precise float _1456;
        precise float _1457;
        precise float _1458;
        precise float _1459;
        precise float _1460;
        precise float _1461;
        precise float _1462;
        precise float _1463;
        precise float _1464;
        precise float _1465;
        precise float _1466;
        precise float _1467;
        precise float _1468;
        precise float _1469;
        precise float _1470;
        if (_115 >= 4u)
        {
            uint _1088 = (_162 * 4u) + 8u;
            uint4 _1100 = uint4(_VertexSkinMatrices.Load(_1088).x, _VertexSkinMatrices.Load(_1088 + 1u).x, _VertexSkinMatrices.Load(_1088 + 2u).x, _VertexSkinMatrices.Load(_1088 + 3u).x);
            uint _1110 = (_164 * 4u) + 8u;
            uint4 _1122 = uint4(_VertexSkinMatrices.Load(_1110).x, _VertexSkinMatrices.Load(_1110 + 1u).x, _VertexSkinMatrices.Load(_1110 + 2u).x, _VertexSkinMatrices.Load(_1110 + 3u).x);
            uint _1148 = (_162 * 4u) + 4u;
            uint4 _1160 = uint4(_VertexSkinMatrices.Load(_1148).x, _VertexSkinMatrices.Load(_1148 + 1u).x, _VertexSkinMatrices.Load(_1148 + 2u).x, _VertexSkinMatrices.Load(_1148 + 3u).x);
            uint _1170 = (_164 * 4u) + 4u;
            uint4 _1182 = uint4(_VertexSkinMatrices.Load(_1170).x, _VertexSkinMatrices.Load(_1170 + 1u).x, _VertexSkinMatrices.Load(_1170 + 2u).x, _VertexSkinMatrices.Load(_1170 + 3u).x);
            uint _1207 = _162 * 4u;
            uint4 _1219 = uint4(_VertexSkinMatrices.Load(_1207).x, _VertexSkinMatrices.Load(_1207 + 1u).x, _VertexSkinMatrices.Load(_1207 + 2u).x, _VertexSkinMatrices.Load(_1207 + 3u).x);
            uint _1228 = _164 * 4u;
            uint4 _1240 = uint4(_VertexSkinMatrices.Load(_1228).x, _VertexSkinMatrices.Load(_1228 + 1u).x, _VertexSkinMatrices.Load(_1228 + 2u).x, _VertexSkinMatrices.Load(_1228 + 3u).x);
            uint _1270 = (_146 * 4u) + 8u;
            uint4 _1282 = uint4(_VertexSkinMatrices.Load(_1270).x, _VertexSkinMatrices.Load(_1270 + 1u).x, _VertexSkinMatrices.Load(_1270 + 2u).x, _VertexSkinMatrices.Load(_1270 + 3u).x);
            uint _1292 = (_148 * 4u) + 8u;
            uint4 _1304 = uint4(_VertexSkinMatrices.Load(_1292).x, _VertexSkinMatrices.Load(_1292 + 1u).x, _VertexSkinMatrices.Load(_1292 + 2u).x, _VertexSkinMatrices.Load(_1292 + 3u).x);
            uint _1330 = (_146 * 4u) + 4u;
            uint4 _1342 = uint4(_VertexSkinMatrices.Load(_1330).x, _VertexSkinMatrices.Load(_1330 + 1u).x, _VertexSkinMatrices.Load(_1330 + 2u).x, _VertexSkinMatrices.Load(_1330 + 3u).x);
            uint _1352 = (_148 * 4u) + 4u;
            uint4 _1364 = uint4(_VertexSkinMatrices.Load(_1352).x, _VertexSkinMatrices.Load(_1352 + 1u).x, _VertexSkinMatrices.Load(_1352 + 2u).x, _VertexSkinMatrices.Load(_1352 + 3u).x);
            uint _1389 = _146 * 4u;
            uint4 _1401 = uint4(_VertexSkinMatrices.Load(_1389).x, _VertexSkinMatrices.Load(_1389 + 1u).x, _VertexSkinMatrices.Load(_1389 + 2u).x, _VertexSkinMatrices.Load(_1389 + 3u).x);
            uint _1410 = _148 * 4u;
            uint4 _1422 = uint4(_VertexSkinMatrices.Load(_1410).x, _VertexSkinMatrices.Load(_1410 + 1u).x, _VertexSkinMatrices.Load(_1410 + 2u).x, _VertexSkinMatrices.Load(_1410 + 3u).x);
            _1447 = _1043 + mad(asfloat(_1100.x), EFWV_BLENDWEIGHTS.z, asfloat(_1122.x) * EFWV_BLENDWEIGHTS.w);
            _1448 = _1044 + mad(asfloat(_1100.y), EFWV_BLENDWEIGHTS.z, asfloat(_1122.y) * EFWV_BLENDWEIGHTS.w);
            _1449 = _1045 + mad(asfloat(_1100.z), EFWV_BLENDWEIGHTS.z, asfloat(_1122.z) * EFWV_BLENDWEIGHTS.w);
            _1450 = _1046 + mad(asfloat(_1100.w), EFWV_BLENDWEIGHTS.z, asfloat(_1122.w) * EFWV_BLENDWEIGHTS.w);
            _1451 = mad(asfloat(_1160.x), EFWV_BLENDWEIGHTS.z, asfloat(_1182.x) * EFWV_BLENDWEIGHTS.w) + _1047;
            _1452 = mad(asfloat(_1160.y), EFWV_BLENDWEIGHTS.z, asfloat(_1182.y) * EFWV_BLENDWEIGHTS.w) + _1048;
            _1453 = mad(asfloat(_1219.x), EFWV_BLENDWEIGHTS.z, asfloat(_1240.x) * EFWV_BLENDWEIGHTS.w) + _1049;
            _1454 = mad(asfloat(_1219.y), EFWV_BLENDWEIGHTS.z, asfloat(_1240.y) * EFWV_BLENDWEIGHTS.w) + _1050;
            _1455 = mad(asfloat(_1219.z), EFWV_BLENDWEIGHTS.z, asfloat(_1240.z) * EFWV_BLENDWEIGHTS.w) + _1051;
            _1456 = mad(asfloat(_1219.w), EFWV_BLENDWEIGHTS.z, asfloat(_1240.w) * EFWV_BLENDWEIGHTS.w) + _1052;
            _1457 = mad(asfloat(_1160.z), EFWV_BLENDWEIGHTS.z, asfloat(_1182.z) * EFWV_BLENDWEIGHTS.w) + _1053;
            _1458 = mad(asfloat(_1160.w), EFWV_BLENDWEIGHTS.z, asfloat(_1182.w) * EFWV_BLENDWEIGHTS.w) + _1054;
            _1459 = mad(asfloat(_1282.x), EFWV_BLENDWEIGHTS.z, asfloat(_1304.x) * EFWV_BLENDWEIGHTS.w) + _1055;
            _1460 = mad(asfloat(_1282.y), EFWV_BLENDWEIGHTS.z, asfloat(_1304.y) * EFWV_BLENDWEIGHTS.w) + _1056;
            _1461 = mad(asfloat(_1282.z), EFWV_BLENDWEIGHTS.z, asfloat(_1304.z) * EFWV_BLENDWEIGHTS.w) + _1057;
            _1462 = mad(asfloat(_1282.w), EFWV_BLENDWEIGHTS.z, asfloat(_1304.w) * EFWV_BLENDWEIGHTS.w) + _1058;
            _1463 = mad(asfloat(_1342.x), EFWV_BLENDWEIGHTS.z, asfloat(_1364.x) * EFWV_BLENDWEIGHTS.w) + _1059;
            _1464 = mad(asfloat(_1342.y), EFWV_BLENDWEIGHTS.z, asfloat(_1364.y) * EFWV_BLENDWEIGHTS.w) + _1060;
            _1465 = mad(asfloat(_1401.x), EFWV_BLENDWEIGHTS.z, asfloat(_1422.x) * EFWV_BLENDWEIGHTS.w) + _1061;
            _1466 = mad(asfloat(_1401.y), EFWV_BLENDWEIGHTS.z, asfloat(_1422.y) * EFWV_BLENDWEIGHTS.w) + _1062;
            _1467 = mad(asfloat(_1401.z), EFWV_BLENDWEIGHTS.z, asfloat(_1422.z) * EFWV_BLENDWEIGHTS.w) + _1063;
            _1468 = mad(asfloat(_1401.w), EFWV_BLENDWEIGHTS.z, asfloat(_1422.w) * EFWV_BLENDWEIGHTS.w) + _1064;
            _1469 = mad(asfloat(_1342.z), EFWV_BLENDWEIGHTS.z, asfloat(_1364.z) * EFWV_BLENDWEIGHTS.w) + _1065;
            _1470 = mad(asfloat(_1342.w), EFWV_BLENDWEIGHTS.z, asfloat(_1364.w) * EFWV_BLENDWEIGHTS.w) + _1066;
        }
        else
        {
            _1447 = _1043;
            _1448 = _1044;
            _1449 = _1045;
            _1450 = _1046;
            _1451 = _1047;
            _1452 = _1048;
            _1453 = _1049;
            _1454 = _1050;
            _1455 = _1051;
            _1456 = _1052;
            _1457 = _1053;
            _1458 = _1054;
            _1459 = _1055;
            _1460 = _1056;
            _1461 = _1057;
            _1462 = _1058;
            _1463 = _1059;
            _1464 = _1060;
            _1465 = _1061;
            _1466 = _1062;
            _1467 = _1063;
            _1468 = _1064;
            _1469 = _1065;
            _1470 = _1066;
        }
        precise float _1477 = asfloat(1065353216u);
        _652 = dot(float4(_1465, _1466, _1467, _1468), float4(EFWV_POSITION.x, EFWV_POSITION.y, EFWV_POSITION.z, _1477));
        _654 = asuint(dot(float4(_1463, _1464, _1469, _1470), float4(EFWV_POSITION.x, EFWV_POSITION.y, EFWV_POSITION.z, _1477)));
        _656 = dot(float4(_1459, _1460, _1461, _1462), float4(EFWV_POSITION.x, EFWV_POSITION.y, EFWV_POSITION.z, _1477));
        _658 = dot(float4(_1453, _1454, _1455, _1456), float4(EFWV_POSITION.x, EFWV_POSITION.y, EFWV_POSITION.z, _1477));
        _660 = dot(float4(_1451, _1452, _1457, _1458), float4(EFWV_POSITION.x, EFWV_POSITION.y, EFWV_POSITION.z, _1477));
        _662 = dot(float4(_1447, _1448, _1449, _1450), float4(EFWV_POSITION.x, EFWV_POSITION.y, EFWV_POSITION.z, _1477));
    }
    else
    {
        _652 = EFWV_POSITION.x;
        _654 = asuint(EFWV_POSITION.y);
        _656 = EFWV_POSITION.z;
        _658 = EFWV_TEXCOORD_4.x;
        _660 = EFWV_TEXCOORD_4.y;
        _662 = EFWV_TEXCOORD_4.z;
    }
    precise float _664 = asfloat(_654);
    uint _665 = _74 + 1u;
    uint _682 = _74 + 2u;
    precise float _688 = mad(EFWV_CB3[_682].x, _656, mad(EFWV_CB3[_74].x, _652, _664 * EFWV_CB3[_665].x));
    precise float _689 = mad(EFWV_CB3[_682].y, _656, mad(EFWV_CB3[_74].y, _652, _664 * EFWV_CB3[_665].y));
    precise float _690 = mad(EFWV_CB3[_682].z, _656, mad(EFWV_CB3[_74].z, _652, _664 * EFWV_CB3[_665].z));
    uint _691 = _74 + 3u;
    precise float _709 = ((-0.0f) - (_688 + EFWV_CB3[_691].x)) + EFWV_WorldSpaceCameraPos_Internal.x;
    precise float _710 = ((-0.0f) - (_689 + EFWV_CB3[_691].y)) + EFWV_WorldSpaceCameraPos_Internal.y;
    precise float _711 = ((-0.0f) - (_690 + EFWV_CB3[_691].z)) + EFWV_WorldSpaceCameraPos_Internal.z;
    precise float _715 = sqrt(dot(float3(_709, _710, _711), float3(_709, _710, _711)));
    precise float _726 = min(max(_715 + (-1.0f), 0.0f), EFWV_VertCameraOffset) + 0.001000000047497451305389404296875f;
    precise float _728 = _726 * (_709 / _715);
    precise float _729 = _726 * (_710 / _715);
    precise float _730 = _726 * (_711 / _715);
    precise float _735 = 1.0f + ((-0.0f) - EFWV_DisableAnimateVert);
    uint _744 = _74 + 3u;
    precise float _756 = mad(_728, _735, _688 + (((-0.0f) - EFWV_WorldSpaceCameraPos_Internal.x) + EFWV_CB3[_744].x));
    precise float _757 = mad(_729, _735, _689 + (((-0.0f) - EFWV_WorldSpaceCameraPos_Internal.y) + EFWV_CB3[_744].y));
    precise float _758 = mad(_730, _735, _690 + (((-0.0f) - EFWV_WorldSpaceCameraPos_Internal.z) + EFWV_CB3[_744].z));
    precise float _798 = mad(EFWV_CB1[34u].x, _758, mad(EFWV_CB1[32u].x, _756, _757 * EFWV_CB1[33u].x)) + EFWV_CB1[35u].x;
    precise float _799 = mad(EFWV_CB1[34u].y, _758, mad(EFWV_CB1[32u].y, _756, _757 * EFWV_CB1[33u].y)) + EFWV_CB1[35u].y;
    precise float _801 = mad(EFWV_CB1[34u].w, _758, mad(EFWV_CB1[32u].w, _756, _757 * EFWV_CB1[33u].w)) + EFWV_CB1[35u].w;
    precise float _810 = mad((-0.0f) - (_801 * EFWV_TaaJitterStrength.w), -2.0f, _799);
    uint _814 = _74 + 10u;
    bool _820 = EFWV_CB3[_814].x < 1.0f;
    bool _821 = EFWV_CB3[_814].y < 1.0f;
    precise float _846 = asfloat(_820 ? asuint(_652) : asuint(_658));
    precise float _851 = asfloat(_820 ? asuint(_656) : asuint(_662));
    precise float _852 = asfloat(_820 ? _654 : asuint(_660));
    uint _853 = _74 + 7u;
    uint _863 = _74 + 6u;
    uint _873 = _74 + 8u;
    uint _890 = _74 + 9u;
    precise float _915 = EFWV_TEXCOORD_1.x * EFWV_InParticle;
    precise float _985 = mad(EFWV_VFXParams0.w, 1.0f + ((-0.0f) - EFWV_CB3[_74 + 14u].x), EFWV_CB3[_74 + 14u].y);
    precise float _1505;
    precise float _1506;
    if ((((0.0f != EFWV_RenderTransparentAfterDOF) ? 4294967295u : 0u) & ((0.0f != EFWV_SyncDisturbWithInkWash) ? 4294967295u : 0u)) != 0u)
    {
        precise float _1071 = clamp(EFWV_InkWashGlobalParams.y, 0.0f, 1.0f);
        precise float _1080 = ((((-0.0f) - _1071) + 1.0f) * (_1071 * 4.0f)) * EFWV_InkWashDistortIntensity;
        precise float _1502;
        if (9.9999999747524270787835121154785e-07f < _1080)
        {
            _1502 = ((-0.0f) - dot((_1080 * _801).xx, mad(EFWV_TEXCOORD.y, 2.0f, -1.0f).xx)) + _810;
        }
        else
        {
            _1502 = _810;
        }
        _1505 = _1502;
        _1506 = EFWV_TEXCOORD.y;
    }
    else
    {
        _1505 = _810;
        _1506 = EFWV_TEXCOORD_1.w * EFWV_InParticle;
    }
    EFWV_TEXCOORD_2_1.x = _68 ? EFWV_COLOR.x : ((1.0f + ((-0.0f) - EFWV_CB3[_76].x)) * EFWV_COLOR.x);
    EFWV_TEXCOORD_2_1.y = _68 ? EFWV_COLOR.y : ((1.0f + ((-0.0f) - EFWV_CB3[_76].y)) * EFWV_COLOR.y);
    EFWV_TEXCOORD_2_1.z = _68 ? EFWV_COLOR.z : ((1.0f + ((-0.0f) - EFWV_CB3[_76].z)) * EFWV_COLOR.z);
    EFWV_TEXCOORD_2_1.w = _68 ? EFWV_COLOR.w : ((1.0f + ((-0.0f) - EFWV_CB3[_76].w)) * EFWV_COLOR.w);
    precise float _1531 = asfloat(_821 ? asuint(_756 + (EFWV_WorldSpaceCameraPos_Internal.x + ((-0.0f) - EFWV_PrevCamPosRWS_Internal.x))) : asuint(mad(_728, _735, mad(EFWV_CB3[_873].x, _851, mad(EFWV_CB3[_863].x, _846, _852 * EFWV_CB3[_853].x)) + (((-0.0f) - EFWV_PrevCamPosRWS_Internal.x) + EFWV_CB3[_890].x))));
    precise float _1533 = asfloat(_821 ? asuint(_757 + (EFWV_WorldSpaceCameraPos_Internal.y + ((-0.0f) - EFWV_PrevCamPosRWS_Internal.y))) : asuint(mad(_729, _735, mad(EFWV_CB3[_873].y, _851, mad(EFWV_CB3[_863].y, _846, _852 * EFWV_CB3[_853].y)) + (((-0.0f) - EFWV_PrevCamPosRWS_Internal.y) + EFWV_CB3[_890].y))));
    precise float _1535 = asfloat(_821 ? asuint(_758 + (EFWV_WorldSpaceCameraPos_Internal.z + ((-0.0f) - EFWV_PrevCamPosRWS_Internal.z))) : asuint(mad(_730, _735, mad(EFWV_CB3[_873].z, _851, mad(EFWV_CB3[_863].z, _846, _852 * EFWV_CB3[_853].z)) + (((-0.0f) - EFWV_PrevCamPosRWS_Internal.z) + EFWV_CB3[_890].z))));
    EFWV_TEXCOORD_4_1.x = mad(EFWV_CB1[59u].x, _1535, mad(EFWV_CB1[57u].x, _1531, _1533 * EFWV_CB1[58u].x)) + EFWV_CB1[60u].x;
    EFWV_TEXCOORD_4_1.y = mad(EFWV_CB1[59u].y, _1535, mad(EFWV_CB1[57u].y, _1531, _1533 * EFWV_CB1[58u].y)) + EFWV_CB1[60u].y;
    EFWV_TEXCOORD_4_1.z = mad(EFWV_CB1[59u].w, _1535, mad(EFWV_CB1[57u].w, _1531, _1533 * EFWV_CB1[58u].w)) + EFWV_CB1[60u].w;
    EFWV_gl_Position.x = mad((-0.0f) - (_801 * EFWV_TaaJitterStrength.z), 2.0f, _798);
    EFWV_gl_Position.y = _1505;
    EFWV_gl_Position.z = mad(EFWV_CB1[34u].z, _758, mad(EFWV_CB1[32u].z, _756, _757 * EFWV_CB1[33u].z)) + EFWV_CB1[35u].z;
    EFWV_gl_Position.w = _801;
    EFWV_TEXCOORD_2.x = mad((((mad(EFWV_MainTexUVSpeed.w, _915, mad(EFWV_MainTexUVSpeed.y, _985, mad(EFWV_TEXCOORD.y, EFWV_MainTexUVWeights.x, (mad(EFWV_TEXCOORD.w, EFWV_InParticle, (-0.0f) - (EFWV_TEXCOORD_1.y * EFWV_InParticle)) + EFWV_TEXCOORD_1.y) * EFWV_MainTexUVWeights.y))) + (-0.5f)) * EFWV_MainTexUVRotateMat.z) + ((mad(EFWV_MainTexUVSpeed.z, _915, mad(EFWV_MainTexUVSpeed.x, _985, mad(EFWV_TEXCOORD.x, EFWV_MainTexUVWeights.x, (mad(EFWV_TEXCOORD.z, EFWV_InParticle, (-0.0f) - (EFWV_TEXCOORD_1.x * EFWV_InParticle)) + EFWV_TEXCOORD_1.x) * EFWV_MainTexUVWeights.y))) + (-0.5f)) * EFWV_MainTexUVRotateMat.x)) + 0.5f, EFWV_MainTex_ST.x, EFWV_MainTex_ST.z);
    EFWV_TEXCOORD_2.y = mad((((mad(EFWV_MainTexUVSpeed.w, _915, mad(EFWV_MainTexUVSpeed.y, _985, mad(EFWV_TEXCOORD.y, EFWV_MainTexUVWeights.x, (mad(EFWV_TEXCOORD.w, EFWV_InParticle, (-0.0f) - (EFWV_TEXCOORD_1.y * EFWV_InParticle)) + EFWV_TEXCOORD_1.y) * EFWV_MainTexUVWeights.y))) + (-0.5f)) * EFWV_MainTexUVRotateMat.w) + ((mad(EFWV_MainTexUVSpeed.z, _915, mad(EFWV_MainTexUVSpeed.x, _985, mad(EFWV_TEXCOORD.x, EFWV_MainTexUVWeights.x, (mad(EFWV_TEXCOORD.z, EFWV_InParticle, (-0.0f) - (EFWV_TEXCOORD_1.x * EFWV_InParticle)) + EFWV_TEXCOORD_1.x) * EFWV_MainTexUVWeights.y))) + (-0.5f)) * EFWV_MainTexUVRotateMat.y)) + 0.5f, EFWV_MainTex_ST.y, EFWV_MainTex_ST.w);
    EFWV_TEXCOORD_2.z = EFWV_TEXCOORD_1.z * EFWV_InParticle;
    EFWV_TEXCOORD_2.w = _1506;
    EFWV_TEXCOORD_1_1.x = EFWV_TEXCOORD_1.x;
    EFWV_TEXCOORD_1_1.y = EFWV_TEXCOORD_1.y;
    EFWV_TEXCOORD_1_1.z = EFWV_TEXCOORD_1.z;
    EFWV_TEXCOORD_1_1.w = EFWV_TEXCOORD_1.w;
    EFWV_TEXCOORD_3.x = _798;
    EFWV_TEXCOORD_3.y = _799;
    EFWV_TEXCOORD_3.z = _801;
    EFWV_TEXCOORD_5 = uint(EFWV_gl_InstanceIndex) - uint(EFWV_gl_BaseInstanceARB);
}

EFWV_Output EFWV_Vertex(EFWV_Input stage_input, uint baseInstance)
{
    EFWV_gl_InstanceIndex = int(stage_input.EFWV_gl_InstanceIndex);
    EFWV_gl_BaseInstanceARB = int(baseInstance);
    EFWV_POSITION = stage_input.EFWV_POSITION;
    EFWV_COLOR = stage_input.EFWV_COLOR;
    EFWV_TEXCOORD = stage_input.EFWV_TEXCOORD;
    EFWV_TEXCOORD_1 = stage_input.EFWV_TEXCOORD_1;
    EFWV_TEXCOORD_4 = stage_input.EFWV_TEXCOORD_4;
    EFWV_BLENDWEIGHTS = stage_input.EFWV_BLENDWEIGHTS;
    EFWV_BLENDINDICES = stage_input.EFWV_BLENDINDICES;
    EFWV_VertexBody();
    EFWV_Output stage_output;
    stage_output.EFWV_gl_Position = EFWV_gl_Position;
    stage_output.EFWV_TEXCOORD_2 = EFWV_TEXCOORD_2;
    stage_output.EFWV_TEXCOORD_1_1 = EFWV_TEXCOORD_1_1;
    stage_output.EFWV_TEXCOORD_2_1 = EFWV_TEXCOORD_2_1;
    stage_output.EFWV_TEXCOORD_3 = EFWV_TEXCOORD_3;
    stage_output.EFWV_TEXCOORD_4_1 = EFWV_TEXCOORD_4_1;
    stage_output.EFWV_TEXCOORD_5 = EFWV_TEXCOORD_5;
    return stage_output;
}

#endif
