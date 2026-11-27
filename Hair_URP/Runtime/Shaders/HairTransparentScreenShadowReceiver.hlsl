#ifndef HOSHADER_HAIR_TRANSPARENT_SCREEN_SHADOW_RECEIVER_INCLUDED
#define HOSHADER_HAIR_TRANSPARENT_SCREEN_SHADOW_RECEIVER_INCLUDED

#include "HairSurface.hlsl"

TEXTURE2D_FLOAT(_HoShadowReceiverOpaqueDepth);
Texture2D<uint2> _HoShadowReceiverPreviousLayer;
int _HoShadowReceiverPeel;

float HairReceiverEyeDepth(float deviceDepth)
{
    return unity_OrthoParams.w > 0.5 ? LinearDepthToEyeDepth(deviceDepth) : LinearEyeDepth(deviceDepth, _ZBufferParams);
}

uint2 HairTransparentScreenShadowReceiverFragment(HairSurfaceVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
#if !defined(HO_URP_SCREEN_SHADOW_ABI) || HO_URP_SCREEN_SHADOW_ABI != 1 \
    || (!defined(_HAIR_TRANSPARENT_SCREEN_SHADOW_SURFACE) && !defined(_HAIR_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE))
    clip(-1.0);
#endif
    uint owner = unity_RendererUserValue & 65535u;
    owner = owner < 256u ? 0u : owner;
    float alpha = HairOpacity(SampleHairBase(input.uv).a);
    bool eligible = _SurfaceMode >= 1.5h && _UseHoOIT <= 0.5h
        && alpha > 0.0 && _StencilComp == 8.0;
#if defined(HO_EARLY_TRANSPARENT_SHADOW_RECEIVER)
    eligible = eligible && _DepthWrite == 0.0h;
#endif
    clip(eligible ? 1.0 : -1.0);

    int2 pixel = (int2)input.positionCS.xy;
    float deviceDepth = input.positionCS.z;
    float eyeDepth = HairReceiverEyeDepth(deviceDepth);
    float opaqueDepth = LOAD_TEXTURE2D(_HoShadowReceiverOpaqueDepth, pixel).r;
    if (opaqueDepth != UNITY_RAW_FAR_CLIP_VALUE)
        clip(HairReceiverEyeDepth(opaqueDepth) - eyeDepth - max(0.001, abs(eyeDepth) * 0.00001));

    if (_HoShadowReceiverPeel != 0)
    {
        uint2 previous = _HoShadowReceiverPreviousLayer.Load(int3(pixel, 0));
        clip((float)(previous.y >> 16u) - 1.0);
        float previousDepth = HairReceiverEyeDepth(asfloat(previous.x));
        clip(eyeDepth - previousDepth - max(0.001, abs(previousDepth) * 0.00001));
    }

    uint packedCoverage = max(1u, (uint)round(saturate(alpha) * 65535.0));
    return uint2(asuint(deviceDepth), owner | (packedCoverage << 16u));
}

#endif
