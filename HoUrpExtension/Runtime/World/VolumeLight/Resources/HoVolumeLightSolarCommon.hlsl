#ifndef HO_VOLUME_LIGHT_SOLAR_COMMON
#define HO_VOLUME_LIGHT_SOLAR_COMMON
// Air samples always use the light-space atlas, including SCREEN variants.
#define _SURFACE_TYPE_TRANSPARENT 1
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
#include "../../Atmosphere/Shaders/HoAtmosphereMedium.hlsl"

float4 _HoVolumeLightParams; // intensity, complete working distance, steps, anisotropy
float4 _HoVolumeLightShadow; // cascades, valid atlas, optional bounded atlas width and height
#if defined(HO_SOLAR_SHADOW_BOUNDS)
TEXTURE2D_FLOAT(_HoShadowBounds);
#endif
float4 _HoVolumeLightSampling; // jitter enabled, temporal sequence, width, height
int _HoVolumeLightDebug;
TEXTURE2D(_HoVolumeLightBlueNoise);

float VolumeShadow(float3 p, bool firstCascade = false)
{
    #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    if (_HoVolumeLightShadow.y < .5 || _HoVolumeLightDebug == 2) return 1;
    float fade = GetMainLightShadowFade(p);
    half cascade = 0;
    [branch] if (!firstCascade && _HoVolumeLightShadow.x > .5)
        cascade = ComputeCascadeIndex(p);
    // The directional atlas already stores projected coordinates, so w is the identity divisor.
    float4 coord = float4(mul(_MainLightWorldToShadow[cascade], float4(p, 1)).xyz, 1);
    #if defined(HO_SOLAR_SHADOW_BOUNDS) && UNITY_REVERSED_Z
    // Uniform regions have the exact same result for every tap. Ambiguous
    // samples still use the complete URP filter, strength and cascade fade.
    [branch] if (_HoVolumeLightShadow.z > 0 && all(_HoVolumeLightShadow.zw == _MainLightShadowmapSize.zw)
        && all(coord.xy >= 0) && all(coord.xy < 1))
    {
        uint2 tile = (uint2)(coord.xy * _HoVolumeLightShadow.zw) >> 2;
        float2 limits = LOAD_TEXTURE2D(_HoShadowBounds, tile).rg;
        const float margin = 2.0 / 65535.0;
        [branch] if (coord.z > limits.y + margin || BEYOND_SHADOW_FAR(coord) || fade >= 1) return 1;
        [branch] if (coord.z < limits.x - margin) return lerp(1 - GetMainLightShadowParams().x, 1, fade);
    }
    #endif
    return lerp(MainLightRealtimeShadow(coord), 1, fade);
    #else
    return 1;
    #endif
}
float VolumeDeviceDepth(float raw)
{
    #if UNITY_REVERSED_Z
    return raw;
    #else
    return lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
    #endif
}
struct VolumeRay { float3 origin, direction; float start, end; };
VolumeRay VolumeRayAt(float2 uv, float rawDepth, float4x4 inverseVP, float3 cameraPosition, bool ortho)
{
    #if UNITY_REVERSED_Z
    float nearDepth = 1, farDepth = 0;
    #else
    float nearDepth = UNITY_NEAR_CLIP_VALUE, farDepth = 1;
    #endif
    float3 nearWS = ComputeWorldSpacePosition(uv, nearDepth, inverseVP);
    float3 farWS = ComputeWorldSpacePosition(uv, farDepth, inverseVP);
    VolumeRay ray;
    ray.origin = ortho ? nearWS : cameraPosition;
    ray.direction = normalize(farWS - ray.origin);
    float3 surfaceWS = ComputeWorldSpacePosition(uv, VolumeDeviceDepth(rawDepth), inverseVP);
    ray.start = max(0, dot(nearWS - ray.origin, ray.direction));
    ray.end = min(_HoVolumeLightParams.y, max(0, dot(surfaceWS - ray.origin, ray.direction)));
    return ray;
}
bool VolumeInterval(inout VolumeRay ray)
{
    #if !defined(HO_VOLUME_LIGHT_LEGACY_INTERVAL)
    // Clip integration only. The light view and upstream casters stay intact.
    float3 o = mul(_HoAtmosphereWorldToRegion, float4(ray.origin, 1)).xyz;
    float3 d = mul((float3x3)_HoAtmosphereWorldToRegion, ray.direction);
    [unroll] for (int axis = 0; axis < 3; ++axis)
    {
        float extent = _HoAtmosphereMediumHalfSize[axis];
        if (abs(d[axis]) < 1e-8)
        {
            if (abs(o[axis]) > extent) return false;
        }
        else
        {
            float a = (-extent - o[axis]) / d[axis], b = (extent - o[axis]) / d[axis];
            ray.start = max(ray.start, min(a, b)); ray.end = min(ray.end, max(a, b));
        }
    }
    #endif
    return ray.end > ray.start;
}
// The full-density part of the transformed box is convex. When both
// ends lie strictly inside, only the noise varies along this segment.
bool VolumeInsideCore(VolumeRay ray)
{
    float3 a = mul(_HoAtmosphereWorldToRegion, float4(ray.origin + ray.direction * ray.start, 1)).xyz;
    float3 b = mul(_HoAtmosphereWorldToRegion, float4(ray.origin + ray.direction * ray.end, 1)).xyz;
    float3 gap = _HoAtmosphereMediumHalfSize.xyz - max(abs(a), abs(b));
    float3 scale = float3(length(_HoAtmosphereWorldToRegion[0].xyz),
                         length(_HoAtmosphereWorldToRegion[1].xyz),
                         length(_HoAtmosphereWorldToRegion[2].xyz));
    // Keep borderline samples on the original path, even far from the origin.
    float guard = 1e-5 * (1 + length(ray.origin) + ray.end);
    return _HoAtmosphereMediumDensity.w >= .5 &&
        all(gap > max(scale, 1e-8) * (_HoAtmosphereMediumHalfSize.w + guard));
}
bool InsideSplit(float3 a, float3 b, float3 centre, float radiusSquared, float3 guard)
{
    a = abs(a - centre) + guard;
    b = abs(b - centre) + guard;
    return max(dot(a, a), dot(b, b)) < radiusSquared * .999;
}

// A sphere is convex. If both ends are safely inside all four spheres,
// URP's cascade weights are constant (1, 0, 0, 0) along the entire ray.
bool FirstCascadeOnly(VolumeRay ray)
{
    #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    float3 a = ray.origin + ray.direction * ray.start;
    float3 b = ray.origin + ray.direction * ray.end;
    // Cover the subtraction error of endpoints far from the world origin.
    float3 guard = 2e-6 * (1 + abs(ray.origin) + abs(ray.direction) * ray.end);
    return InsideSplit(a, b, _CascadeShadowSplitSpheres0.xyz, _CascadeShadowSplitSphereRadii.x, guard)
        && InsideSplit(a, b, _CascadeShadowSplitSpheres1.xyz, _CascadeShadowSplitSphereRadii.y, guard)
        && InsideSplit(a, b, _CascadeShadowSplitSpheres2.xyz, _CascadeShadowSplitSphereRadii.z, guard)
        && InsideSplit(a, b, _CascadeShadowSplitSpheres3.xyz, _CascadeShadowSplitSphereRadii.w, guard);
    #else
    return false;
    #endif
}

float4 VolumeIntegrate(Varyings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    VolumeRay ray = VolumeRayAt(input.texcoord, SampleSceneDepth(input.texcoord), UNITY_MATRIX_I_VP, _WorldSpaceCameraPos, unity_OrthoParams.w > .5);
    if (!VolumeInterval(ray)) return 0;
    #if defined(HO_VOLUME_LIGHT_REFERENCE_STEPS)
    int count = HO_VOLUME_LIGHT_REFERENCE_STEPS;
    #else
    int count = (int)_HoVolumeLightParams.z;
    #endif
    float stepLength = (ray.end - ray.start) / count;
    float offset = .5;
    if (_HoVolumeLightSampling.x > .5)
    {
        uint2 pixel = (uint2)input.positionCS.xy;
        float noise = LOAD_TEXTURE2D(_HoVolumeLightBlueNoise, pixel % 64).r * (255.0 / 256.0) + (.5 / 256.0);
        offset = frac(noise + _HoVolumeLightSampling.y * .61803398875);
    }
    Light sun = GetMainLight();
    float phase = HoAtmospherePhase(dot(sun.direction, ray.direction), _HoVolumeLightParams.w);
    bool interior = VolumeInsideCore(ray);
    bool firstCascade = FirstCascadeOnly(ray);
    float3 result = 0;
    float transmission = 1;
    [loop] for (int step = 0; step < count; ++step)
    {
        float3 p = ray.origin + ray.direction * (ray.start + (step + offset) * stepLength);
        HoAtmosphereMediumSample medium = HoAtmosphereSampleMedium(p, _HoAtmosphereMediumTime, interior);
        if (medium.activation <= 0) continue;
        float opticalDepth = medium.activation * medium.density * stepLength;
        float amount = opticalDepth;
        if (_HoAtmosphereMediumOptics.y > .5)
        {
            float stepTransmission = exp(-opticalDepth);
            amount = transmission * (opticalDepth < .001 ? opticalDepth * (1 - .5 * opticalDepth) : 1 - stepTransmission);
            transmission *= stepTransmission;
        }
        result += amount * medium.tint * _HoAtmosphereMediumAlbedo.rgb * VolumeShadow(p, firstCascade);
    }
    // Geometric scattering interval centre, not the opaque surface behind the fog.
    return float4(max(0, result * sun.color * phase * _HoVolumeLightParams.x), (ray.start + ray.end) * .5);
}
float4 VolumeForward(Varyings input) : SV_Target { return float4(VolumeIntegrate(input).rgb, 0); }
#endif
