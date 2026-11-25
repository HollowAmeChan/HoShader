#ifndef HOSHADER_HAIR_SURFACE_BUFFER_INCLUDED
#define HOSHADER_HAIR_SURFACE_BUFFER_INCLUDED

#include "HairSurface.hlsl"

struct HairSurfaceBufferOutput
{
    float4 color : SV_Target0;
    float4 normal : SV_Target1;
    float4 material : SV_Target2;
    float4 reflection : SV_Target3;
    float4 classification : SV_Target4;
    float4 owner : SV_Target5;
    float4 emission : SV_Target6;
};

HairSurfaceBufferOutput HairSurfaceBufferFragment(
    HairSurfaceVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(1.5h - _SurfaceMode);

    half4 baseSample = SampleHairBase(input.uv);
    ClipHairAlpha(baseSample.a);
    HairSurfaceFrame surface = GetHairSurfaceFrame(input, IS_FRONT_VFACE(face, 1.0h, -1.0h));
    float2 shadingNormal = PackNormalOctQuadEncode(surface.normalWS) * 0.5 + 0.5;
    float2 meshNormal = PackNormalOctQuadEncode(surface.meshNormalWS) * 0.5 + 0.5;
    uint identity = unity_RendererUserValue & 0xFFFFu;
    float2 owner = float2(identity >> 8u, identity & 0xFFu) / 255.0;

    HairSurfaceBufferOutput output = (HairSurfaceBufferOutput)0;
    output.color = float4((float3)baseSample.rgb * _BaseColor.rgb, 1.0);
    output.normal = float4(shadingNormal, meshNormal);
    // Perceptual roughness, metallic, thickness, and mesh normal availability.
    output.material = float4(1.0, 0.0, 0.0, 1.0);
    output.owner = float4(owner, 0.0, 0.0);
    // A marks a surface writer even when the renderer has no registered owner.
    output.emission.a = 1.0;
    return output;
}

#endif
