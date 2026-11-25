#ifndef HOSHADER_CLOTH_META_INCLUDED
#define HOSHADER_CLOTH_META_INCLUDED
#include "ClothSurface.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
struct ClothMetaAttributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 uv1 : TEXCOORD1;
    float2 uv2 : TEXCOORD2;
#if defined(_HO_GD_TENSION)
    uint vertexId : SV_VertexID;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
ClothVaryings ClothMetaVertex(ClothMetaAttributes input)
{
    UNITY_SETUP_INSTANCE_ID(input);
    ClothAttributes attributes = (ClothAttributes)0;
    attributes.positionOS = input.positionOS;
    attributes.normalOS = input.normalOS;
    attributes.tangentOS = input.tangentOS;
    attributes.uv = input.uv;
    attributes.lightmapUV = input.uv1;
#if defined(_HO_GD_TENSION)
    attributes.vertexId = input.vertexId;
#endif
    UNITY_TRANSFER_INSTANCE_ID(input,attributes);
    ClothVaryings output = ClothVertex(attributes);
    output.positionCS = UnityMetaVertexPosition(input.positionOS,input.uv1,input.uv2);
    return output;
}
float4 ClothMetaFragment(ClothVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    clip(1.5-_SurfaceMode);
    ClothSurface surface = ClothEvaluateSurface(input,1.0);
    MetaInput meta = (MetaInput)0;
    meta.Albedo = surface.albedo*surface.diffuseWeight+surface.f0*surface.roughness*0.5;
    meta.Emission = surface.emission;
    return MetaFragment(meta);
}
#endif
