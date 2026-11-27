#ifndef HOSHADER_CLOTH_TRANSPARENT_SHADOW_RECEIVER_INCLUDED
#define HOSHADER_CLOTH_TRANSPARENT_SHADOW_RECEIVER_INCLUDED

#include "ClothSurface.hlsl"

TEXTURE2D_FLOAT(_HoShadowReceiverOpaqueDepth);
Texture2D<uint2> _HoShadowReceiverPreviousLayer;
int _HoShadowReceiverPeel;

float ClothTransparentReceiverEyeDepth(float deviceDepth)
{
    return unity_OrthoParams.w > 0.5 ? LinearDepthToEyeDepth(deviceDepth) : LinearEyeDepth(deviceDepth, _ZBufferParams);
}

uint2 ClothTransparentShadowReceiverFragment(ClothVaryings input) : SV_Target
{
#if !defined(HO_URP_SCREEN_SHADOW_ABI) || HO_URP_SCREEN_SHADOW_ABI != 1 \
    || (!defined(_CLOTH_TRANSPARENT_SCREEN_SHADOW_SURFACE) && !defined(_CLOTH_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE))
    clip(-1.0);
    return uint2(0u, 0u);
#else
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    bool eligible = ClothIsTransparent() && _UseHoOIT <= 0.5 && _StencilComp == 8.0;
#if defined(HO_EARLY_TRANSPARENT_SHADOW_RECEIVER)
    eligible = eligible && _ZWrite == 0.0;
#endif
    clip(eligible ? 1.0 : -1.0);

    float coverage = ClothAlpha(input.uv, ClothSampleBase(input.uv).a);
    ClothClipAlpha(coverage);
    clip(coverage > 0.0 ? 1.0 : -1.0);
    uint owner = unity_RendererUserValue & 65535u;
    owner = owner < 256u ? 0u : owner;

    int2 pixel = (int2)input.positionCS.xy;
    float deviceDepth = input.positionCS.z;
    float opaqueDepth = LOAD_TEXTURE2D(_HoShadowReceiverOpaqueDepth, pixel).r;
    // Match the Forward pass's LEqual test against the opaque depth.
#if UNITY_REVERSED_Z
    clip(deviceDepth - opaqueDepth);
#else
    clip(opaqueDepth - deviceDepth);
#endif
    UNITY_BRANCH if (_HoShadowReceiverPeel != 0)
    {
        uint2 previous = LOAD_TEXTURE2D(_HoShadowReceiverPreviousLayer, pixel);
        clip((float)(previous.y >> 16u) - 1.0);
        float eyeDepth = ClothTransparentReceiverEyeDepth(deviceDepth);
        float previousDepth = ClothTransparentReceiverEyeDepth(asfloat(previous.x));
        clip(eyeDepth - previousDepth - max(0.001, abs(previousDepth) * 0.00001));
    }

    uint packedCoverage = max(1u, (uint)round(saturate(coverage) * 65535.0));
    return uint2(asuint(deviceDepth), owner | (packedCoverage << 16u));
#endif
}

#endif
