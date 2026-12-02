#include "EnvironmentDepthNormals.hlsl"

struct EnvironmentSurfaceBufferOutput
{
    float4 color : SV_Target0;
    float4 normal : SV_Target1;
    float4 material : SV_Target2;
    float4 reflection : SV_Target3;
    float4 classification : SV_Target4;
#if defined(HO_GEOMETRY_SURFACE_UNIFIED)
    float4 emission : SV_Target5;
    float4 geometry : SV_Target6;
#else
    float4 owner : SV_Target5;
    float4 emission : SV_Target6;
#endif
};

EnvironmentSurfaceBufferOutput EnvironmentSurfaceBufferFragment(EnvironmentDepthNormalsVaryings input,
    FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(0.5h - _Surface);
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(input.positionCS);
#endif

    EnvironmentSurface surface = SampleEnvironmentSurface(input.uv, false);
    half faceSign = IS_FRONT_VFACE(face, 1.0h, -1.0h);
    half4 tangentWS = 0.0h;
#if defined(_NORMALMAP)
    tangentWS = input.tangentWS;
#endif
    float3 shadingNormalWS = GetEnvironmentNormalWS(input.normalWS, tangentWS, surface.material.normalTS, faceSign);
    float3 meshNormalWS = NormalizeNormalPerPixel(input.normalWS) * (_FlipNormal > 0.5h ? faceSign : 1.0h);
    float2 shadingNormal = HoBufferNormalOctEncode(shadingNormalWS);
    float2 meshNormal = HoBufferNormalOctEncode(meshNormalWS);

    EnvironmentSurfaceBufferOutput output = (EnvironmentSurfaceBufferOutput)0;
    output.color = float4(surface.material.albedo, 1.0);
    output.normal = float4(shadingNormal, meshNormal);
    output.material = float4(1.0 - surface.material.smoothness, surface.material.metallic, 0.0, 1.0);
    // Forward owns Environment's planar reflection. The fullscreen composite weight stays zero.
    output.reflection.r = surface.dielectricF0;
#if defined(HO_GEOMETRY_SURFACE_UNIFIED)
    output.reflection.r = round(saturate(output.reflection.r) * 255.0) / 255.0;
    output.reflection.gb = EncodeEnvironmentOwner(unity_RendererUserValue);
    output.reflection.a = input.positionCS.z;
    output.geometry = float4(HoBufferNormalRGBEncode(shadingNormalWS), -TransformWorldToView(input.positionWS).z);
#else
    output.owner.rg = EncodeEnvironmentOwner(unity_RendererUserValue);
#endif
    output.emission = float4(surface.material.emission, 1.0);
    return output;
}
