#ifndef HOSHADER_CLOTH_OIT_SHADOW_RECEIVER_INCLUDED
#define HOSHADER_CLOTH_OIT_SHADOW_RECEIVER_INCLUDED

#include "ClothSurface.hlsl"
#include "ClothWeightedOITCoverage.hlsl"

TEXTURE2D_FLOAT(_HoShadowReceiverOpaqueDepth);
Texture2D<uint2> _HoShadowReceiverPreviousLayer;
int _HoShadowReceiverPeel;

float ClothOITReceiverEyeDepth(float deviceDepth)
{
    return unity_OrthoParams.w > 0.5 ? LinearDepthToEyeDepth(deviceDepth) : LinearEyeDepth(deviceDepth, _ZBufferParams);
}

uint2 ClothOITShadowReceiverFragment(ClothVaryings input) : SV_Target
{
#if !defined(HO_URP_SCREEN_SHADOW_ABI) || HO_URP_SCREEN_SHADOW_ABI != 1
    clip(-1.0);
    return uint2(0u, 0u);
#else
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(ClothUsesOIT() ? 1.0 : -1.0);
    float coverage = ClothAlpha(input.uv, ClothSampleBase(input.uv).a);
    ClothClipOITCoverage(coverage);
    uint owner = unity_RendererUserValue & 65535u;
    clip((float)owner - 256.0);

    int2 pixel = (int2)input.positionCS.xy;
    float deviceDepth = input.positionCS.z;
    float opaqueDepth = LOAD_TEXTURE2D(_HoShadowReceiverOpaqueDepth, pixel).r;
    // The visible OIT accumulation pass accepts equal opaque depth with LEqual.
    #if UNITY_REVERSED_Z
        clip(deviceDepth - opaqueDepth);
    #else
        clip(opaqueDepth - deviceDepth);
    #endif

    UNITY_BRANCH if (_HoShadowReceiverPeel != 0)
    {
        uint2 previous = LOAD_TEXTURE2D(_HoShadowReceiverPreviousLayer, pixel);
        clip((float)(previous.y & 65535u) - 256.0);
        float eyeDepth = ClothOITReceiverEyeDepth(deviceDepth);
        float previousDepth = ClothOITReceiverEyeDepth(asfloat(previous.x));
        clip(eyeDepth - previousDepth - max(0.001, abs(previousDepth) * 0.00001));
    }

    uint packedCoverage = (uint)round(saturate(coverage) * 65535.0);
    return uint2(asuint(deviceDepth), owner | (packedCoverage << 16u));
#endif
}

#endif
