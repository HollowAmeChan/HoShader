// Adapted from Unity built-in skybox shader source, Copyright (c) 2016 Unity Technologies.
// MIT license, see Unity-Skybox-LICENSE.md.
#ifndef HO_ENVIRONMENT_SKYBOX_INCLUDED
#define HO_ENVIRONMENT_SKYBOX_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"

float4 GetEnvironmentSkyboxPosition(float3 positionOS, float rotation)
{
    float angle = rotation * PI / 180.0;
    float sine, cosine;
    sincos(angle, sine, cosine);
    float2x2 yaw = float2x2(cosine, -sine, sine, cosine);
    float3 rotated = float3(mul(yaw, positionOS.xz), positionOS.y).xzy;
    return TransformObjectToHClip(rotated);
}

half4 ShadeEnvironmentSkybox(half4 texel, half4 hdr, half3 tint, half exposure)
{
#if defined(UNITY_COLORSPACE_GAMMA)
    half alpha = hdr.w * (texel.a - 1.0h) + 1.0h;
    half3 sky = (hdr.x * alpha) * texel.rgb;
    half tintNormalization = 2.0h;
#else
    half3 sky = DecodeHDREnvironment(texel, hdr);
    half tintNormalization = 4.59479380h;
#endif
    sky = sky * tint * tintNormalization;
    return half4(sky * exposure, 1.0h);
}

#endif
