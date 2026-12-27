Shader "Hidden/HoUrpExtension/Characters/Lighting"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "HoCharacter Lighting"
            Cull Off ZWrite Off ZTest Always
            Blend One One
            ColorMask RGB

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.hoshader.urp-extension/Runtime/Surfaces/Queries/Shaders/HoACQuery.hlsl"
            #include "Packages/com.hoshader.urp-extension/Runtime/Surfaces/GeometryBuffer/Shaders/HoGeometryBufferSampling.hlsl"

            // HoCharacterLightingFrame packs the complete light contribution into each ramp.
            #define HO_CHARACTER_RAMP_SAMPLES 32u
            StructuredBuffer<float4> _HoCharacterLights;

            float3 ActorLight(uint first, float3 normalWS, uint identity)
            {
                float4 options = _HoCharacterLights[first + 1u];
                uint selection = (uint)options.x;
                [branch] if (selection != 0u && !HoAC_IdentityInSelection(identity, selection)) return 0;
                float4 light = _HoCharacterLights[first];
                float t = saturate(lerp(1.0, dot(normalWS, light.xyz) * 0.5 + 0.5, light.w));
                float x = t * (HO_CHARACTER_RAMP_SAMPLES - 1u);
                uint left = min((uint)x, HO_CHARACTER_RAMP_SAMPLES - 2u);
                float fraction = x - left;
                if (options.y > 0.5) fraction = step(0.5, fraction);
                return lerp(_HoCharacterLights[first + 2u + left].rgb,
                            _HoCharacterLights[first + 3u + left].rgb, fraction);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float4 id0, id1, coverage;
                HoAC_LoadIdentityPool(uv, id0, id1, coverage);
                [branch] if (!any(coverage > 0)) return 0;

                half4 nd = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0);
                float3 normalWS = HoExtGeometryBufferWorldNormalOrZero(nd);
                [branch] if (!(dot(normalWS, normalWS) > 0.5)) return 0;

                float3 total = 0;
                [unroll] for (uint layer = 0u; layer < 4u; ++layer)
                {
                    uint identity;
                    float weight;
                    HoAC_IdentityLayer(id0, id1, coverage, layer, identity, weight);
                    if (identity == 0u || weight <= 0.0) continue;
                    uint2 range = (uint2)_HoCharacterLights[HoAC_SurfaceScope(identity)].xy;
                    float3 sum = 0;
                    [loop] for (uint i = range.x; i < range.y; i += 2u + HO_CHARACTER_RAMP_SAMPLES)
                        sum += ActorLight(i, normalWS, identity);
                    // Identity weights already include partial pixel coverage.
                    total += sum * weight;
                }
                return float4(min(total, 65504.0), 0);
            }
            ENDHLSL
        }
    }
}
