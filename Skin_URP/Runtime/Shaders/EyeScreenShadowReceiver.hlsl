#ifndef HOSHADER_EYE_SCREEN_SHADOW_RECEIVER_INCLUDED
#define HOSHADER_EYE_SCREEN_SHADOW_RECEIVER_INCLUDED

#include "EyeDepth.hlsl"

TEXTURE2D_FLOAT(_HoShadowReceiverOpaqueDepth);
Texture2D<uint2> _HoShadowReceiverPreviousLayer;
int _HoShadowReceiverPeel;

float EyeReceiverEyeDepth(float deviceDepth)
{
    return unity_OrthoParams.w > 0.5 ? LinearDepthToEyeDepth(deviceDepth) : LinearEyeDepth(deviceDepth, _ZBufferParams);
}

float EyeReceiverDepthTolerance(float eyeDepth)
{
    return max(0.001, abs(eyeDepth) * 0.00001);
}

uint2 EyeScreenShadowReceiverFragment(EyeDepthVaryings input) : SV_Target
{
#if !defined(_HO_SHADOWS_SCREEN_PREVIEW)
    discard;
    return 0u;
#else
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(_SurfaceMode - 1.5);
    float coverage = EyeDisplayAlpha(input.uv, false);
    uint owner = unity_RendererUserValue & 65535u;
    clip((float)owner - 256.0);

    int2 pixel = (int2)input.positionCS.xy;
    float eyeDepth = EyeReceiverEyeDepth(input.positionCS.z);
    float opaqueDepth = LOAD_TEXTURE2D(_HoShadowReceiverOpaqueDepth, pixel).r;
    if (opaqueDepth != UNITY_RAW_FAR_CLIP_VALUE)
        clip(EyeReceiverEyeDepth(opaqueDepth) - eyeDepth - EyeReceiverDepthTolerance(eyeDepth));

    UNITY_BRANCH if (_HoShadowReceiverPeel != 0)
    {
        uint2 previous = LOAD_TEXTURE2D(_HoShadowReceiverPreviousLayer, pixel);
        clip((float)(previous.y & 65535u) - 256.0);
        float previousDepth = EyeReceiverEyeDepth(asfloat(previous.x));
        clip(eyeDepth - previousDepth - EyeReceiverDepthTolerance(previousDepth));
    }

    uint packedCoverage = (uint)round(saturate(coverage) * 65535.0);
    return uint2(asuint(input.positionCS.z), owner | (packedCoverage << 16u));
#endif
}

#endif
