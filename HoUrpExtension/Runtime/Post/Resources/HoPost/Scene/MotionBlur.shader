Shader "Hidden/HoUrpExtension/Post/Scene/MotionBlur"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Cull Off ZWrite Off ZTest Always

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.hoshader.urp-extension/Runtime/Surfaces/Queries/Shaders/HoACQuery.hlsl"

        TEXTURE2D_X(_HoMotionVectors);
        TEXTURE2D_X_FLOAT(_HoMotionDepth);
        TEXTURE2D_X(_HoMotionData);
        TEXTURE2D_X(_HoMotionNeighbours);
        float4 _HoMotionSize;       // dimensions of this pass's input and their reciprocals
        float4 _HoMotionExposure;   // shutter fraction * output step / pose interval, max length, threshold, face protection
        float4 _HoMotionFilter;     // taps, relative depth tolerance, intensity, neighbour radius
        uint _HoMotionFaceQuery;   // union of registered Face and Eye tag bits

        float FaceAt(float2 uv)
        {
            float total = 0;
            // Eyes can write an identity without a selection lane. Count each owner
            // once even when it carries both tags at a partially covered edge.
            [branch] if (_HoMotionFaceQuery != 0u)
            {
                float4 id0, id1, coverage;
                HoAC_LoadIdentityPool(uv, id0, id1, coverage);
                [unroll] for (uint i = 0u; i < 4u; i++)
                {
                    uint owner;
                    float weight;
                    HoAC_IdentityLayer(id0, id1, coverage, i, owner, weight);
                    if (owner != 0u && weight > 0)
                    {
                        uint tags = HoAC_SurfaceSemanticBits(owner);
                        total += (tags & _HoMotionFaceQuery) != 0u ? weight : 0;
                    }
                }
            }
            return saturate(total);
        }

        float2 Displacement(float2 uv)
        {
            float2 v = SAMPLE_TEXTURE2D_X_LOD(_HoMotionVectors, sampler_PointClamp, uv, 0).xy;
            return all(isfinite(v)) ? v * _HoMotionSize.xy : 0;
        }

        float4 Exposure(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            float protection = FaceAt(uv) * _HoMotionExposure.w;
            float2 v = Displacement(uv) * _HoMotionExposure.x;
            float speed = length(v);
            // xy is the signed radius of a centered shutter, in output pixels.
            float span = min(speed, _HoMotionExposure.y) * (1 - protection);
            float radius = span > _HoMotionExposure.z ? span * 0.5 : 0;
            v *= radius / max(1e-5, speed);
            float raw = SAMPLE_TEXTURE2D_X_LOD(_HoMotionDepth, sampler_PointClamp, uv, 0).r;
            float depth = unity_OrthoParams.w > 0.5 ? LinearDepthToEyeDepth(raw) : LinearEyeDepth(raw, _ZBufferParams);
            return float4(v, clamp(depth, 0.0001, 65504), protection);
        }

        float4 PreviewVelocity(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 v = Displacement(input.texcoord);
            float speed = length(v);
            if (speed < .01) return float4(0, 0, 0, 1);
            float hue = atan2(-v.y, v.x) * (0.5 / PI);
            float3 rgb = saturate(abs(frac(hue + float3(0, 2.0/3.0, 1.0/3.0)) * 6 - 3) - 1);
            return float4(rgb * (speed / (speed + 8)), 1);
        }

        float4 PreviewFace(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            return float4(FaceAt(input.texcoord).xxx, 1);
        }

        float2 Faster(float2 best, int2 pixel)
        {
            float2 v = LOAD_TEXTURE2D_X(_BlitTexture, pixel).xy;
            return dot(v,v) > dot(best,best) ? v : best;
        }

        // Two four-by-four reductions cover a 16 pixel tile, including partial edge tiles.
        float2 TileMax(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            int2 origin = int2(input.positionCS.xy) * 4;
            float2 v = 0;
            [unroll] for (int y = 0; y < 4; y++)
                [unroll] for (int x = 0; x < 4; x++)
                    v = Faster(v, min(origin + int2(x,y), int2(_HoMotionSize.xy) - 1));
            return v;
        }

        float2 NeighbourMax(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            int2 p = int2(input.positionCS.xy);
            int r = int(_HoMotionFilter.w);
            float2 v = 0;
            [loop] for (int y = -r; y <= r; y++)
                [loop] for (int x = -r; x <= r; x++)
                    v = Faster(v, clamp(p + int2(x,y), 0, int2(_HoMotionSize.xy) - 1));
            return v;
        }

        // Could the surface at the tap cover the center during this shutter?
        // Keep the test directional: a fast vertical strand must not smear sideways.
        float Reach(float2 v, float2 offset)
        {
            float h = clamp(dot(offset, v) / max(dot(v,v), .0001), -1, 1);
            float2 miss = offset - h * v;
            return saturate(1 - dot(miss, miss) * .5);
        }

        float4 Blur(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            int2 pixel = int2(input.positionCS.xy);
            float2 uv = input.texcoord;
            float4 source = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0);
            float2 vmax = LOAD_TEXTURE2D_X(_HoMotionNeighbours, pixel >> 4).xy;
            float top = dot(vmax, vmax);
            [branch] if (top == 0) return source;
            float4 current = LOAD_TEXTURE2D_X(_HoMotionData, pixel);
            [branch] if (current.w >= 1) return source;
            float own = dot(current.xy, current.xy);

            // Reserve symmetric samples for the faster path only at velocity edges.
            // A distant fast tile should not dilute the center's own exposure.
            int count = int(_HoMotionFilter.x);
            int extra = top > 1.44 * own ? 2 * int(count * (1.0 / 6.0)) : 0;
            int local = own > 0 ? count - extra : 0;
            float2 step = 2.0 / max(float2(local, count - local), 1);
            float normalizer = local > 0 ? local : count;
            float3 change = 0;
            [loop] for (int i = 0; i < count; i++)
            {
                bool foreign = i >= local;
                float t = foreign ? (i - local + .5) * step.y : (i + .5) * step.x;
                float2 offset = (foreign ? vmax : current.xy) * (t - 1);
                float2 tapUV = uv + offset * _HoMotionSize.zw;
                float4 tap = SAMPLE_TEXTURE2D_X_LOD(_HoMotionData, sampler_PointClamp, tapUV, 0);
                // A stationary tap cannot move onto another pixel. Reject it before
                // a linear color fetch could mix in background across a silhouette.
                if (foreign && dot(tap.xy, tap.xy) <= own) continue;
                float delta = (tap.z - current.z) / max(.0001, min(tap.z, current.z) * _HoMotionFilter.y);
                float cover = Reach(tap.xy, offset) * saturate(1 - delta);
                float reveal = foreign ? 0 : saturate(1 + delta);
                // Inside the face the slider already shortened the shutter. Attenuate
                // only across its boundary or when a faster neighbour crosses it.
                float guard = foreign ? max(tap.w, current.w) : saturate(tap.w - current.w);
                float weight = max(cover, reveal) * (1 - guard);
                float3 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, tapUV, 0).rgb;
                change += (color - source.rgb) * weight;
                if (foreign && local > 0) normalizer += weight;
            }
            float strength = _HoMotionFilter.z / normalizer;
            return float4(source.rgb + change * strength, source.a);
        }
        ENDHLSL
        Pass
        {
            Name "Exposure"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Exposure
            ENDHLSL
        }
        Pass
        {
            Name "PreviewVelocity"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment PreviewVelocity
            ENDHLSL
        }
        Pass
        {
            Name "PreviewFace"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment PreviewFace
            ENDHLSL
        }
        Pass
        {
            Name "TileMax"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment TileMax
            ENDHLSL
        }
        Pass
        {
            Name "NeighbourMax"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment NeighbourMax
            ENDHLSL
        }
        Pass
        {
            Name "Blur"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Blur
            ENDHLSL
        }
    }
}
