#ifndef HOSHADER_ENDFIELD_TRANSPARENT_DEPTH_INCLUDED
#define HOSHADER_ENDFIELD_TRANSPARENT_DEPTH_INCLUDED
#include "EndfieldGeometry.hlsl"

// Set only by the explicit late-depth feature; never changes forward opacity.
float _EndfieldTransparentDepthAlphaThreshold;

void EndfieldTransparentPostDepthClip(EndfieldVaryings input)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    // Match the existing cloth forward alpha query, including source mip bias
    // and sampler. An inactive source AlphaClip must not enable its cutoff.
    half alpha = ENDFIELD_SAMPLE_SURFACE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv,
        EndfieldNativeSurfaceSamplingEnabled()).a * _BaseColor.a;
    if (_AlphaClip > .5h) clip(alpha - _Cutoff);
    // A single post-process depth layer cannot represent the full translucent
    // color stack. Only its coverage is adapted; discard zero-contribution texels.
    clip(alpha - max(_EndfieldTransparentDepthAlphaThreshold, 0.00001));
}

half4 EndfieldTransparentPostDepthFragment(EndfieldVaryings input) : SV_Target
{
    EndfieldTransparentPostDepthClip(input);
    return 0;
}

float EndfieldTransparentPostDepthColorFragment(EndfieldVaryings input) : SV_Target
{
    EndfieldTransparentPostDepthClip(input);
    // Fragment SV_Position.z is hardware raw depth; never use interpolated
    // clip z/w here or truncate this value to half precision.
    return input.positionCS.z;
}
#endif
