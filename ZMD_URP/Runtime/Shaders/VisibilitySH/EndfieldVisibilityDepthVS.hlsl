// Mechanical VisibilitySH port. Original arithmetic is unchanged.
// See Documentation~/NativeVisibilitySH.md and mechanical-port-v1.json.
#if defined(SHADER_STAGE_VERTEX)
// Original 061736 event 68, vs. Shader HGRP/VisibilitySH, pass index 0.
// Exact original DXBC SHA-256 51C3C79975DAEA42913CBAD2AF387DEEBEDD45A823768EEF8C1FA816F6591C37; runtime FNV64 6c04588ef885d36b.
// Symbols from direct original serialized descriptors/common fields.
// Numeric storage unchanged; arithmetic text reverses exactly to decompiler output.


static float4 gl_Position;
static int gl_VertexIndex;
static int gl_BaseVertexARB;
// Observed native draw uses base vertex 0 and base instance 0.

static float2 TEXCOORD;

struct SPIRV_Cross_Input
{
    uint gl_VertexIndex : SV_VertexID;
};

struct SPIRV_Cross_Output
{
    float2 TEXCOORD : TEXCOORD0;
    float4 gl_Position : SV_Position;
};

uint spvBitfieldInsert(uint Base, uint Insert, uint Offset, uint Count)
{
    uint Mask = Count == 32 ? 0xffffffff : (((1u << Count) - 1) << (Offset & 31));
    return (Base & ~Mask) | ((Insert << Offset) & Mask);
}

uint2 spvBitfieldInsert(uint2 Base, uint2 Insert, uint Offset, uint Count)
{
    uint Mask = Count == 32 ? 0xffffffff : (((1u << Count) - 1) << (Offset & 31));
    return (Base & ~Mask) | ((Insert << Offset) & Mask);
}

uint3 spvBitfieldInsert(uint3 Base, uint3 Insert, uint Offset, uint Count)
{
    uint Mask = Count == 32 ? 0xffffffff : (((1u << Count) - 1) << (Offset & 31));
    return (Base & ~Mask) | ((Insert << Offset) & Mask);
}

uint4 spvBitfieldInsert(uint4 Base, uint4 Insert, uint Offset, uint Count)
{
    uint Mask = Count == 32 ? 0xffffffff : (((1u << Count) - 1) << (Offset & 31));
    return (Base & ~Mask) | ((Insert << Offset) & Mask);
}

void vert_main()
{
    uint _22 = 1u & 31u;
    float _34 = float(spvBitfieldInsert(0u, uint(gl_VertexIndex) - uint(gl_BaseVertexARB), _22, min((1u & 31u), (32u - _22))));
    float _35 = float((uint(gl_VertexIndex) - uint(gl_BaseVertexARB)) & 2u);
    gl_Position.x = mad(_34, 2.0f, -1.0f);
    gl_Position.y = mad(_35, 2.0f, -1.0f);
    TEXCOORD.x = _34;
    TEXCOORD.y = ((-0.0f) - _35) + 1.0f;
    gl_Position.z = 1.0f;
    gl_Position.w = 1.0f;
}

SPIRV_Cross_Output EndfieldVisibilityDepthVS(SPIRV_Cross_Input stage_input)
{
    gl_VertexIndex = int(stage_input.gl_VertexIndex);
    gl_BaseVertexARB = 0;
    vert_main();
    SPIRV_Cross_Output stage_output;
    stage_output.gl_Position = gl_Position;
    stage_output.TEXCOORD = TEXCOORD;
    return stage_output;
}

#endif // SHADER_STAGE_VERTEX
