// Captured event86 rigid mesh adapter. Explicitly reconstruct the observed IA values.
// Source UV0 feeds TEXCOORD0/1/4; captured stride-zero defaults are not mesh attributes.
#ifndef ENDFIELD_NATIVE_MENU_WALL_MESH_VERTEX_INCLUDED
#define ENDFIELD_NATIVE_MENU_WALL_MESH_VERTEX_INCLUDED
#include "EndfieldNativeMenuWallVertex.hlsl"

struct EFWV_MeshAttributes
{
    float3 position : POSITION0;
    float2 uv : TEXCOORD0;
};

EFWV_Output EFWV_MeshVertex(EFWV_MeshAttributes mesh)
{
    EFWV_Input input;
    input.EFWV_POSITION = mesh.position;
    input.EFWV_COLOR = float4(1, 1, 1, 1);
    input.EFWV_TEXCOORD = float4(mesh.uv, 0, 1);
    input.EFWV_TEXCOORD_1 = float4(mesh.uv, 0, 1);
    input.EFWV_TEXCOORD_4 = float4(mesh.uv, 0, 1);
    input.EFWV_BLENDWEIGHTS = float4(1, 0, 0, 0);
    input.EFWV_BLENDINDICES = uint4(0, 0, 0, 0);
    input.EFWV_gl_InstanceIndex = 0;
    return EFWV_Vertex(input, 0);
}
#endif
