#ifndef HOSHADER_ENDFIELD_NATIVE_SAMPLING_INCLUDED
#define HOSHADER_ENDFIELD_NATIVE_SAMPLING_INCLUDED

// Independent source-global transport. Never publish into URP _GlobalMipBias:
// it belongs to URP render scaling/TAA and may differ in the same camera.
// x=explicit native override enabled, y=source ShaderVariablesGlobal mip bias.
float4 _EndfieldNativeMipBias;
// Independent actor surface input. It may be known before the lighting
// profile and is not owned/cleared by the illumination publisher.
float4 _EndfieldActorSurfaceSampling;
// Captured actor-profile override, transported by renderer/index MPBs. Keeping
// this separate lets a disabled actor override fall through to the camera API.
float4 _EndfieldNativeSurfaceSampling;

float EndfieldNativeSamplingBias(float nativeSurface)
{
    if (nativeSurface > 0.5)
    {
        if (_EndfieldActorSurfaceSampling.x > 0.5) return _EndfieldActorSurfaceSampling.y;
        if (_EndfieldNativeSurfaceSampling.x > 0.5) return _EndfieldNativeSurfaceSampling.y;
        if (_EndfieldNativeMipBias.x > 0.5) return _EndfieldNativeMipBias.y;
    }
    return _GlobalMipBias.x;
}

// Bypass URP's SAMPLE_TEXTURE2D_BIAS wrapper, which would add its global bias
// again. SampleBias keeps the original implicit pixel-quad derivatives.
#define ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(textureName, samplerName, coord2) \
    PLATFORM_SAMPLE_TEXTURE2D_BIAS(textureName, samplerName, coord2, EndfieldNativeSamplingBias(1.0))

// Source surface samplers are explicit MinMagLinearMipPoint/Repeat, independent
// of texture import settings or QualitySettings' forced anisotropic filtering.
// Compatibility materials retain the caller's texture-owned sampler and URP bias.
float4 EndfieldSampleSurfaceTexture2D(TEXTURE2D_PARAM(textureName, samplerName), float2 coord2, float nativeSurface)
{
    if (nativeSurface > 0.5)
        return PLATFORM_SAMPLE_TEXTURE2D_BIAS(textureName, sampler_LinearRepeat, coord2, EndfieldNativeSamplingBias(1.0));
    return PLATFORM_SAMPLE_TEXTURE2D_BIAS(textureName, samplerName, coord2, _GlobalMipBias.x);
}
#define ENDFIELD_SAMPLE_SURFACE_TEXTURE2D(textureName, samplerName, coord2, nativeSurface) \
    EndfieldSampleSurfaceTexture2D(TEXTURE2D_ARGS(textureName, samplerName), coord2, nativeSurface)

// Original Hair/HairT LineMap is Sample, not SampleBias or SampleLevel(0).
// Preserve implicit derivatives while ignoring BOTH native and URP mip bias.
#define ENDFIELD_SAMPLE_NATIVE_UNBIASED_TEXTURE2D(textureName, samplerName, coord2) \
    PLATFORM_SAMPLE_TEXTURE2D(textureName, samplerName, coord2)

#endif
