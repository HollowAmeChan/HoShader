Shader "Hidden/HoUrpExtension/VolumeLight/Local"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Local Volume"
            ZWrite Off ZTest Always Cull Off
            Blend One One, Zero One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment LocalVolume
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_local_fragment _ HO_VOLUME_BOUNDED_POINT HO_VOLUME_BOUNDED_SPOT HO_VOLUME_UNSHADOWED HO_VOLUME_BAKED HO_VOLUME_SPARSE HO_VOLUME_APERTURE
            #if defined(HO_VOLUME_SPARSE)
                #define HO_VOLUME_BAKED
            #endif
            #include "HoVolumeLightSolarCommon.hlsl"
            TEXTURE2D_SHADOW(_HoLocalShadow);
            #if defined(HO_VOLUME_BAKED)
            #include "../../Spatial/HoVisibility.hlsl"
            #endif
            TEXTURE2D_FLOAT(_HoShadowBounds);
            float4x4 _HoLocalShadowMatrices[6], _HoLocalWorldToLight;
            float4 _HoLocalPositionRange, _HoLocalDirectionType, _HoLocalColor, _HoLocalAttenuation, _HoLocalShape, _HoLocalShadowParams;
            float4 _HoLocalBeam; // sin² outer angle, inverse sin² range, cookie slot or -1, shadow bounds flag (aperture variant: radius in metres)

            #if defined(HO_VOLUME_BOUNDED_POINT) || defined(HO_VOLUME_BOUNDED_SPOT)
                #define HO_VOLUME_BOUNDED
            #endif

            bool LocalPoint()
            {
                #if defined(HO_VOLUME_BOUNDED_POINT)
                    return true;
                #elif defined(HO_VOLUME_BOUNDED_SPOT) || defined(HO_VOLUME_APERTURE)
                    return false;
                #else
                    return _HoLocalDirectionType.w > .5;
                #endif
            }

            float BeamAngularFalloff(float3 direction)
            {
                #if !defined(HO_VOLUME_BOUNDED) && !defined(HO_VOLUME_BAKED)
                if (_HoLocalBeam.x > 0)
                {
                    float3 lateral = cross(_HoLocalDirectionType.xyz, direction);
                    float weight = saturate((_HoLocalBeam.x - dot(lateral, lateral)) * _HoLocalBeam.y);
                    return weight * weight;
                }
                #endif
                return AngleAttenuation(_HoLocalDirectionType.xyz, direction, _HoLocalAttenuation.zw);
            }
            #if !defined(HO_VOLUME_BAKED)
            float LocalShadow(float3 p, float3 direction)
            {
                #if defined(HO_VOLUME_UNSHADOWED) || defined(HO_VOLUME_APERTURE)
                return 1;
                #else
                #if !defined(HO_VOLUME_BOUNDED)
                if (_HoLocalShadowParams.x <= 0) return 1;
                #endif
                uint face = LocalPoint() ? (uint)CubeMapFaceID(-direction) : 0u;
                float4 clipPosition = mul(_HoLocalShadowMatrices[face], float4(p, 1));
                float3 uv = clipPosition.xyz / clipPosition.w;
                float2 tile = LocalPoint() ? float2(1.0/3, .5) : 1;
                float2 minimum = LocalPoint() ? float2(face % 3u, face / 3u) * tile : 0;
                if (any(uv.xy < minimum) || any(uv.xy > minimum + tile) || uv.z <= 0 || uv.z >= 1) return 1;
                float visibility = 0;
                if (_HoLocalShadowParams.w > .5)
                {
                    #if UNITY_REVERSED_Z
                    #if !defined(HO_VOLUME_BOUNDED)
                    [branch] if (_HoLocalBeam.w > .5)
                    #endif
                    {
                        uint2 atlasSize = (uint2)round(rcp(_HoLocalShadowParams.yz));
                        uint2 tileIndex = min((uint2)(uv.xy * atlasSize), atlasSize - 1u) >> 2;
                        float2 limits = LOAD_TEXTURE2D(_HoShadowBounds, tileIndex).rg;
                        const float margin = 2.0 / 65535.0;
                        [branch] if (uv.z > limits.y + margin) return 1;
                        [branch] if (uv.z < limits.x - margin) return 1 - _HoLocalShadowParams.x;
                    }
                    #endif
                    [unroll] for (int y = -1; y <= 1; ++y) [unroll] for (int x = -1; x <= 1; ++x)
                    {
                        float2 sampleUV = clamp(uv.xy + float2(x, y) * _HoLocalShadowParams.yz, minimum + _HoLocalShadowParams.yz * .5, minimum + tile - _HoLocalShadowParams.yz * .5);
                        visibility += SAMPLE_TEXTURE2D_SHADOW(_HoLocalShadow, sampler_LinearClampCompare, float3(sampleUV, uv.z));
                    }
                    visibility /= 9;
                }
                else visibility = SAMPLE_TEXTURE2D_SHADOW(_HoLocalShadow, sampler_LinearClampCompare, uv);
                return lerp(1, visibility, _HoLocalShadowParams.x);
                #endif
            }
            #endif
            bool ClipLocalVolume(inout VolumeRay ray)
            {
                if (!VolumeInterval(ray)) return false;
                float3 delta = ray.origin - _HoLocalPositionRange.xyz;
                float b = dot(delta, ray.direction), c = dot(delta, delta) - _HoLocalPositionRange.w * _HoLocalPositionRange.w;
                float discriminant = b*b-c;
                if (discriminant <= 0) return false;
                ray.start = max(ray.start, -b-sqrt(discriminant)); ray.end = min(ray.end, -b+sqrt(discriminant));
                if (!LocalPoint())
                {
                    float3 o = mul(_HoLocalWorldToLight, float4(ray.origin, 1)).xyz;
                    float3 d = mul((float3x3)_HoLocalWorldToLight, ray.direction);
                    // Conservative cone frustum bounds; exact circular cone and the
                    // Light's inner/outer angles are evaluated at every sample.
                    const float3 planes[5] = {float3(0,0,-1),float3(1,0,0),float3(-1,0,0),float3(0,1,0),float3(0,-1,0)};
                    [unroll] for (int plane = 0; plane < 5; ++plane)
                    {
                        float3 n = planes[plane]; if (plane > 0) n.z = -_HoLocalShape.z;
                        float a = dot(n, o), slope = dot(n, d);
                        #if defined(HO_VOLUME_APERTURE)
                        // Expand only the four sides. Light-local z = 0 stays the exit plane.
                        if (plane > 0) a -= _HoLocalBeam.w;
                        #endif
                        if (abs(slope) < 1e-8) { if (a > 0) return false; }
                        else if (slope > 0) ray.end = min(ray.end, -a/slope); else ray.start = max(ray.start, -a/slope);
                    }
                }
                return ray.end > ray.start;
            }

            // The finite aperture has a different apex. Never apply this point-cone cutoff to it.
            #if defined(HO_VOLUME_BOUNDED_SPOT) || defined(HO_VOLUME_UNSHADOWED) || defined(HO_VOLUME_BAKED)
            // For a lit sample q (sample to light) and any unit vector n,
            // dot(axis, q) >= cos(outer) * length(q) >= cos(outer) * dot(n, q).
            // Choose n at the end of the ray. The last inequality is linear
            // along the ray, so it can exclude a tail without moving any samples.
            int SpotSampleLimit(VolumeRay ray, int count)
            {
                if (LocalPoint() || _HoLocalBeam.x > 0 || _HoLocalAttenuation.z <= 0) return count;
                float3 toStart = _HoLocalPositionRange.xyz - (ray.origin + ray.direction * ray.start);
                float3 toEnd = _HoLocalPositionRange.xyz - (ray.origin + ray.direction * ray.end);
                // Widen the cone for half-precision light coefficients and guard
                // against cancellation at large world coordinates.
                float outerCos = -_HoLocalAttenuation.w / _HoLocalAttenuation.z - .003;
                if (outerCos <= 0) return count;
                float3 plane = _HoLocalDirectionType.xyz - outerCos * toEnd * rsqrt(max(dot(toEnd, toEnd), 1e-5));
                float guard = 2e-5 * (1 + length(ray.origin) + length(_HoLocalPositionRange.xyz) + ray.end);
                float a = dot(plane, toStart) + guard;
                float b = dot(plane, toEnd) + guard;
                if (b >= 0) return count;
                if (a <= 0) return 0;
                return min(count, 1 + (int)ceil(count * (a / (a - b))));
            }
            #endif

            float3 IntegrateLocalVolume(VolumeRay ray, float2 positionCS)
            {
                int count = max(1, (int)_HoVolumeLightParams.z);
                float stepLength = (ray.end-ray.start)/count;
                #if defined(HO_VOLUME_BOUNDED_SPOT) || defined(HO_VOLUME_UNSHADOWED) || defined(HO_VOLUME_BAKED)
                // Keep the original step length, jitter and extinction before the lit interval.
                count = SpotSampleLimit(ray, count);
                if (count == 0) return 0;
                #endif
                float offset = .5;
                if (_HoLocalShape.w > .5) offset = LOAD_TEXTURE2D(_HoVolumeLightBlueNoise, (uint2)positionCS % 64).r * (255.0/256.0) + .5/256.0;
                bool interior = VolumeInsideCore(ray);
                #if defined(HO_VOLUME_BAKED)
                // The lattice transform is affine and both colours are uniform along the ray.
                // Cookie lights use the realtime variant because their colour varies by sample.
                float3 uvOrigin = (mul(_HoAtmosphereWorldToRegion, float4(ray.origin, 1)).xyz - _HoVisibilityOrigin) * _HoVisibilityInverseSize;
                float3 uvDirection = mul((float3x3)_HoAtmosphereWorldToRegion, ray.direction) * _HoVisibilityInverseSize;
                float integral = 0;
                #else
                float3 result = 0;
                #endif
                float transmission = 1;
                [loop] for (int step = 0; step < count; ++step)
                {
                    float t = ray.start + (step+offset)*stepLength;
                    float3 p = ray.origin + ray.direction * t;
                    HoAtmosphereMediumSample medium = HoAtmosphereSampleMedium(p, _HoAtmosphereMediumTime, interior);
                    float3 toLight = _HoLocalPositionRange.xyz-p;
                    float distanceSquared = max(dot(toLight, toLight), 1e-5);
                    #if defined(HO_VOLUME_APERTURE)
                    // Radius(z) = aperture + z*tan(halfAngle). Use the virtual apex for
                    // angular falloff and scattering, but the real lamp for range and energy.
                    float3 beamVector = toLight * _HoLocalShape.z + _HoLocalDirectionType.xyz * _HoLocalBeam.w;
                    float3 direction = beamVector * rsqrt(max(dot(beamVector, beamVector), 1e-20));
                    #else
                    float3 direction = toLight * rsqrt(distanceSquared);
                    #endif
                    float attenuation = DistanceAttenuation(distanceSquared, _HoLocalAttenuation.xy);
                    attenuation *= distanceSquared / max(distanceSquared, _HoLocalShape.x * _HoLocalShape.x);
                    if (_HoLocalDirectionType.w < .5) attenuation *= BeamAngularFalloff(direction);
                    attenuation *= saturate((_HoLocalPositionRange.w-sqrt(distanceSquared)) / max(.001, _HoLocalPositionRange.w*_HoLocalShape.y));
                    float opticalDepth = medium.activation * medium.density * stepLength;
                    float amount = opticalDepth;
                    if (_HoAtmosphereMediumOptics.y > .5)
                    {
                        float stepTransmission = exp(-opticalDepth);
                        amount = transmission * (1.0 - stepTransmission);
                        transmission *= stepTransmission;
                    }
                    if (amount <= 0 || attenuation <= 0) continue;
                    #if defined(HO_VOLUME_BAKED)
                    float3 uvw = uvOrigin + uvDirection * t;
                    float v = HoVisibilityAt(uvw);
                    float visibility = lerp(1, v, _HoLocalShadowParams.x);
                    #else
                    float visibility = LocalShadow(p, direction);
                    #endif
                    // Even a fully occluded sample attenuates light behind it.
                    [branch] if (visibility == 0) continue;
                    float phase = HoAtmospherePhase(dot(direction, ray.direction), _HoVolumeLightParams.w);
                    #if defined(HO_VOLUME_BAKED)
                    integral += amount * attenuation * visibility * phase;
                    #else
                    float3 scatter = amount * medium.tint * _HoAtmosphereMediumAlbedo.rgb * attenuation * visibility * phase;
                    #if defined(_LIGHT_COOKIES) && !defined(HO_VOLUME_APERTURE)
                        // Same atlas, perspective and color-channel selection as URP surface lighting.
                        UNITY_BRANCH if (_HoLocalBeam.z >= 0)
                            scatter *= SampleAdditionalLightCookie((int)_HoLocalBeam.z, p);
                    #endif
                    result += scatter;
                    #endif
                }
                #if defined(HO_VOLUME_BAKED)
                float3 result = integral * _HoAtmosphereMediumTint.rgb * _HoAtmosphereMediumAlbedo.rgb;
                #endif
                return max(0, result * _HoLocalColor.rgb * _HoLocalColor.w * _HoVolumeLightParams.x);
            }

            float4 LocalVolume(Varyings input) : SV_Target
            {
                VolumeRay ray = VolumeRayAt(input.texcoord, SampleSceneDepth(input.texcoord), UNITY_MATRIX_I_VP, _WorldSpaceCameraPos, unity_OrthoParams.w > .5);
                float3 scattering = 0;
                [branch] if (ClipLocalVolume(ray))
                    scattering = IntegrateLocalVolume(ray, input.positionCS.xy);
                return float4(scattering, 0);
            }
            ENDHLSL
        }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment DebugShadow
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            TEXTURE2D(_HoDebugShadow);
            float4 DebugShadow(Varyings input) : SV_Target
            {
                uint width, height; _HoDebugShadow.GetDimensions(width, height);
                float depth = LOAD_TEXTURE2D(_HoDebugShadow, min(uint2(input.texcoord*float2(width,height)), uint2(width-1,height-1))).r;
                return float4(depth,depth,depth,1);
            }
            ENDHLSL
        }
    }
}
