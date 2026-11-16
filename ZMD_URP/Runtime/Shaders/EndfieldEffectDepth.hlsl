#ifndef HOSHADER_ENDFIELD_EFFECT_DEPTH_INCLUDED
#define HOSHADER_ENDFIELD_EFFECT_DEPTH_INCLUDED

// Exact D3D11 VFXBaseV2 source contracts:
// native2296/2302/2323 Softblend; native2167 Fresnel.
// The caller already includes URP Core.hlsl. The supported renderer contract is
// a full-viewport, non-XR, non-MSAA D3D11 Game camera with a live resolved depth.
#if defined(_ENDFIELD_EFFECT_SOFT)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#endif

// Pixel coordinates are the raster SV_POSITION coordinates, before any
// GetNormalizedScreenSpaceUV/_ScaleBiasRt transform. ComputeWorldSpacePosition
// applies the D3D top-origin -> Y-up clip-space flip itself. The device depth is
// already the D3D11 [0,1] depth expected by the GPU inverse-view-projection.
float3 EndfieldEffectSourceWorldPosition(float2 pixelCoordinates, float deviceDepth)
{
    float2 viewportUV = pixelCoordinates * rcp(GetScaledScreenParams().xy);
    return ComputeWorldSpacePosition(viewportUV, deviceDepth, UNITY_MATRIX_I_VP);
}

#if defined(_ENDFIELD_EFFECT_SOFT)
float EndfieldEffectSourceSoftFactor(float4 positionCS, float softBias, float softDistance)
{
    float2 sampleUV = positionCS.xy * rcp(GetScaledScreenParams().xy);
    // The source samples at the pixel center, but reconstructs scene world
    // position from integer/floor pixel coordinates. Do not add 0.5 here.
    // URP SampleSceneDepth keeps point-clamp semantics and applies RTHandle
    // storage scaling to the read, independently from viewport reconstruction.
    float sceneDeviceDepth = SampleSceneDepth(sampleUV);
    float3 fragmentWS = EndfieldEffectSourceWorldPosition(positionCS.xy, positionCS.z);
    float3 sceneWS = EndfieldEffectSourceWorldPosition(float2(uint2(positionCS.xy)), sceneDeviceDepth);
    float fragmentViewZ = abs(TransformWorldToView(fragmentWS).z);
    float sceneViewZ = abs(TransformWorldToView(sceneWS).z);
    // Preserve the source division and signed bias exactly. Contract validation
    // must reject non-finite authored inputs; no hidden epsilon changes them.
    return saturate((sceneViewZ - fragmentViewZ + softBias) / softDistance);
}
#endif

#if defined(_ENDFIELD_EFFECT_FRESNEL)
float EndfieldEffectSourceFresnel(float4 positionCS, float3 interpolatedNormalWS,
    float fresnelBias, float fresnelPower, float fresnelFlip)
{
    float3 worldPosition = EndfieldEffectSourceWorldPosition(positionCS.xy, positionCS.z);
    float3 viewDirection = unity_OrthoParams.w == 0
        ? GetCameraPositionWS() - worldPosition
        : GetWorldToViewMatrix()[2].xyz;
    viewDirection *= rsqrt(max(dot(viewDirection, viewDirection), 1e-8));
    // Original VS normalizes world normal once. Native PS consumes the
    // interpolated normal without a second normalization.
    float sourcePower = exp2(log2(saturate(dot(viewDirection, interpolatedNormalWS) + fresnelBias)) * fresnelPower);
    return lerp(1 - sourcePower, sourcePower, fresnelFlip);
}
#endif

#endif
