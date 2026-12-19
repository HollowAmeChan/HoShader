#ifndef HO_EXT_POST_SCENE_DEPTH_INPUTS_INCLUDED
#define HO_EXT_POST_SCENE_DEPTH_INPUTS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.hoshader.urp-extension/Runtime/Surfaces/GeometryBuffer/Shaders/HoGeometryBufferSampling.hlsl"

TEXTURE2D_X(_HoGeometryBufferNormalDepthTexture);
TEXTURE2D_X(_HoGeometryBufferOutlineNormalDepthTexture);
float _HoGeometryBufferValid;
// SP publishes these for each layer, together with its explicit texture read dependencies.
float _HoExtSPCameraDepthValid;
float _HoExtSPCameraNormalsValid;
float _HoExtSPOutlineDepthValid;

bool HoPostSceneHasVisualDepth()
{
    return _HoGeometryBufferValid > 0.5 || _HoExtSPCameraDepthValid > 0.5;
}

float HoPostSceneEyeDepth(float2 uv)
{
    float eyeDepth = _ProjectionParams.z;
    [branch] if (_HoGeometryBufferValid > 0.5)
    {
        half4 normalDepth = SAMPLE_TEXTURE2D_X_LOD(_HoGeometryBufferNormalDepthTexture, sampler_PointClamp, uv, 0.0);
        eyeDepth = HoExtGeometryBufferLinearDepthOrFar(normalDepth, _ProjectionParams.z);
    }
    else if (_HoExtSPCameraDepthValid > 0.5)
    {
        // Preserve URP's stereo transform and dynamic-resolution clamp. Variable-length
        // blur kernels must read the full-resolution depth level without screen derivatives.
        float2 depthUV = ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(uv), _CameraDepthTexture_TexelSize.xy);
        float depth = SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, depthUV, 0.0).r;
        eyeDepth = unity_OrthoParams.w > 0.5 ? LinearDepthToEyeDepth(depth) : LinearEyeDepth(depth, _ZBufferParams);
    }
    return eyeDepth;
}

// A decorative shell has visual depth, independently of physical geometry and object identity.
// Any nonzero outline coverage must keep that depth, including 1/4 and 1/2 MSAA edges.
// Never interpolate shell/background depths, and never turn missing outline data into a stale read.
float HoPostSceneVisualEyeDepth(float2 uv)
{
    float eyeDepth = 0.0;
    [branch] if (_HoGeometryBufferValid > 0.5 && _HoExtSPOutlineDepthValid > 0.5)
    {
        half4 outline = SAMPLE_TEXTURE2D_X_LOD(_HoGeometryBufferOutlineNormalDepthTexture, sampler_PointClamp, uv, 0.0);
        if (HoExtGeometryBufferOutlineCoverageAt(uv, outline) > 0.0001 &&
            HoExtGeometryBufferCoverage(outline) > 0.5)
            eyeDepth = outline.a;
    }
    if (eyeDepth <= 0.0)
        eyeDepth = HoPostSceneEyeDepth(uv);
    return eyeDepth;
}

#endif
