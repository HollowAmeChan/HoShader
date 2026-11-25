#include "HairSurface.hlsl"

void HairDepthNormalsFragment(
    HairSurfaceVaryings input,
    FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC,
    out half4 normalOutput : SV_Target0
#if defined(_WRITE_RENDERING_LAYERS)
    , out uint renderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(1.5h - _SurfaceMode);
#if defined(_ALPHATEST_ON)
    ClipHairAlpha(SampleHairBase(input.uv).a);
#endif

    half3 normal = GetHairNormalWS(input, IS_FRONT_VFACE(face, 1.0h, -1.0h));
#if defined(_GBUFFER_NORMALS_OCT)
    float2 octNormal = PackNormalOctQuadEncode(normal) * 0.5 + 0.5;
    normalOutput = half4(PackFloat2To888(saturate(octNormal)), 0.0h);
#else
    normalOutput = half4(normal, 0.0h);
#endif
#if defined(_WRITE_RENDERING_LAYERS)
    renderingLayers = EncodeMeshRenderingLayer();
#endif
}
