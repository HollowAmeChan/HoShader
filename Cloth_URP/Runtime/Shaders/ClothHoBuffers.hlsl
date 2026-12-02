#ifndef HOSHADER_CLOTH_HO_BUFFERS_INCLUDED
#define HOSHADER_CLOTH_HO_BUFFERS_INCLUDED
#include "ClothSurface.hlsl"

void ClothGeometryCoverage(float alpha)
{
    if (ClothIsTransparent())
    {
        clip(_TransparentHoCoverage-0.5);
        clip(alpha-0.001);
    }
}
struct ClothDepthNormalsOutput
{
    float4 normal : SV_Target0;
#if defined(_WRITE_RENDERING_LAYERS)
    uint renderingLayers : SV_Target1;
#endif
};
ClothDepthNormalsOutput ClothDepthNormalsFragment(ClothVaryings input,FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(1.5-_SurfaceMode);
    ClothSurface surface = ClothEvaluateSurface(input,IS_FRONT_VFACE(face,1.0,-1.0));
    ClothDepthNormalsOutput output = (ClothDepthNormalsOutput)0;
#if defined(_GBUFFER_NORMALS_OCT)
    float2 octNormal = PackNormalOctQuadEncode(surface.normalWS);
    output.normal = float4(PackFloat2To888(saturate(octNormal*0.5+0.5)),0.0);
#else
    output.normal = float4(surface.normalWS,0.0);
#endif
#if defined(_WRITE_RENDERING_LAYERS)
    output.renderingLayers = EncodeMeshRenderingLayer();
#endif
    return output;
}
float4 ClothGeometryFragment(ClothVaryings input,FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    ClothSurface surface = ClothEvaluateSurface(input,IS_FRONT_VFACE(face,1.0,-1.0));
    ClothGeometryCoverage(surface.alpha);
    return float4(HoBufferNormalRGBEncode(surface.normalWS),-TransformWorldToView(input.positionWS).z);
}

struct ClothSurfaceBufferOutput
{
    float4 color : SV_Target0;
    float4 normal : SV_Target1;
    float4 material : SV_Target2;
    float4 reflection : SV_Target3;
    float4 classification : SV_Target4;
#if defined(CLOTH_HO_UNIFIED)
    float4 emission : SV_Target5;
    float4 geometry : SV_Target6;
#else
    float4 owner : SV_Target5;
    float4 emission : SV_Target6;
#endif
};
ClothSurfaceBufferOutput ClothSurfaceBufferFragment(ClothVaryings input,FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(1.5-_SurfaceMode);
    ClothSurface surface = ClothEvaluateSurface(input,IS_FRONT_VFACE(face,1.0,-1.0));
    ClothSurfaceBufferOutput output = (ClothSurfaceBufferOutput)0;
    output.color = float4(surface.albedo,1.0);
    output.normal = float4(HoBufferNormalOctEncode(surface.normalWS),
        HoBufferNormalOctEncode(surface.geometricNormalWS));
    output.material = float4(surface.perceptualRoughness,surface.metallic,0.0,1.0);
    // Cloth publishes dielectric F0 in Reflection.r.
    output.reflection.r = surface.dielectricF0;
#if defined(CLOTH_HO_UNIFIED)
    // Preserve legacy UNorm reflectance and snapshot opaque depth before geometry overlays.
    output.reflection = float4(round(saturate(output.reflection.r) * 255.0) / 255.0, ClothOwnerBytes(unity_RendererUserValue & 0xFFFFu), input.positionCS.z);
    output.geometry = float4(HoBufferNormalRGBEncode(surface.normalWS), -TransformWorldToView(input.positionWS).z);
#else
    output.owner.rg = ClothOwnerBytes(unity_RendererUserValue & 0xFFFFu);
#endif
    output.emission = float4(surface.emission,1.0);
    return output;
}
#endif
