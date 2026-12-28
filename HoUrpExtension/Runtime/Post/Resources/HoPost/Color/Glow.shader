Shader "Hidden/HoUrpExtension/Post/Color/Glow"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
        }

        ZWrite Off
        ZTest Always
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        float _Intensity;
        float4 _LayerColor;
        float4 _LayerParams0; // x threshold, y soft knee, z radius, w type
        float4 _LayerParams1; // x intensity, y saturation, z contrast, w opacity
        float4 _LayerParams2; // xy star axes and angle, z diffusion stops (CPU)
        float4 _LayerParams3; // enhanced star, length in pixels (CPU), attenuation in stops, dispersion
        float _Radius;
        float _Angle;
        TEXTURE2D_X(_OriginalTex);
        SAMPLER(sampler_OriginalTex);
        TEXTURE2D_X(_BloomTex);
        SAMPLER(sampler_BloomTex);

        float LuminanceMax(float3 color)
        {
            return max(color.r, max(color.g, color.b));
        }

        half3 ApplySoftThreshold(half3 color)
        {
            float threshold = max(_LayerParams0.x, 0.0);
            float knee = max(threshold * saturate(_LayerParams0.y), 0.0001);
            float brightness = LuminanceMax((float3)color);
            float soft = saturate((brightness - threshold + knee) / (2.0 * knee));
            soft = soft * soft * knee;
            float contribution = max(brightness - threshold, soft) / max(brightness, 0.0001);
            return color * (half)saturate(contribution);
        }

        half3 ApplyBloomLook(half3 bloom)
        {
            half luma = dot(bloom, half3(0.2126, 0.7152, 0.0722));
            bloom = lerp(luma.xxx, bloom, 1.0 + (half)_LayerParams1.y);
            bloom = (bloom - 0.5) * (1.0 + (half)_LayerParams1.z) + 0.5;
            return max(bloom, half3(0.0, 0.0, 0.0)) * (half3)_LayerColor.rgb;
        }

        half4 FragPrefilter(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
            return half4(ApplySoftThreshold(source.rgb), source.a);
        }

        half4 FragBlur(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 texel = _BlitTexture_TexelSize.xy * max(_Radius, 0.0001);
            float2 uv = input.texcoord;
            half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv) * 0.227027;
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(texel.x * 1.384615, 0.0)) * 0.158108;
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - float2(texel.x * 1.384615, 0.0)) * 0.158108;
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(0.0, texel.y * 1.384615)) * 0.158108;
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - float2(0.0, texel.y * 1.384615)) * 0.158108;
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + texel * float2(2.230769, 2.230769)) * 0.035135;
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + texel * float2(-2.230769, 2.230769)) * 0.035135;
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + texel * float2(2.230769, -2.230769)) * 0.035135;
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - texel * float2(2.230769, 2.230769)) * 0.035135;
            return color;
        }

        half3 SampleDirection(float2 uv, float angleDegrees, float radius)
        {
            float angle = radians(angleDegrees);
            float2 direction = float2(cos(angle), sin(angle));
            float2 texel = _BlitTexture_TexelSize.xy * direction * radius;
            half3 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb * 0.22;
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + texel * 1.5).rgb * 0.18;
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - texel * 1.5).rgb * 0.18;
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + texel * 3.5).rgb * 0.12;
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - texel * 3.5).rgb * 0.12;
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + texel * 6.0).rgb * 0.09;
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - texel * 6.0).rgb * 0.09;
            return color;
        }

        #if defined(HO_POST_STAR_PROFILE)
        float3 StarPair(float2 uv, float2 offset)
        {
            return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv - offset, 0).rgb
                 + SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv + offset, 0).rgb;
        }

        float3 StarProfile(float2 uv, int axes)
        {
            // Reuse the center once. Every axis and every channel integrates to the
            // same energy in a constant field, even at maximum dispersion.
            float3 center = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
            if (_Radius <= 0) return center;
            const int taps = 8;
            float decay = exp2(-clamp(_LayerParams3.z, 0, 12) / taps);
            float dispersion = .3 * saturate(_LayerParams3.w);
            float3 total = center * axes;
            float energy = axes;
            [loop] for (int i = 0; i < axes; ++i)
            {
                float angle = radians(_LayerParams2.y + (180.0 / axes) * i);
                float2 stepUv = _BlitTexture_TexelSize.xy * float2(cos(angle), sin(angle)) * (_Radius / taps);
                float weight = 1;
                [loop] for (int j = 1; j <= taps; ++j)
                {
                    float2 d = stepUv * j;
                    float3 pair = StarPair(uv, d);
                    [branch] if (dispersion > 0)
                    {
                        pair.r = StarPair(uv, d * (1 + dispersion)).r;
                        pair.b = StarPair(uv, d * (1 - dispersion)).b;
                    }
                    weight *= decay;
                    total += weight * pair;
                    energy += 2 * weight;
                }
            }
            return total / energy;
        }
        #endif

        half4 FragDirectional(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            int mode = (int)round(_LayerParams0.w);
            int count = mode == 2 ? (int)clamp(round(_LayerParams2.x), 1.0, 6.0) : 1;
            #if defined(HO_POST_STAR_PROFILE)
            return half4(StarProfile(uv, count), 1.0);
            #else
            half3 bloom = half3(0.0, 0.0, 0.0);

            [unroll]
            for (int i = 0; i < 6; i++)
            {
                if (i < count)
                {
                    float angle = mode == 2 ? (_LayerParams2.y + (180.0 / count) * i) : _Angle;
                    bloom += SampleDirection(uv, angle, max(_Radius, 1.0));
                }
            }

            bloom /= max((float)count, 1.0);
            return half4(bloom, 1.0);
            #endif
        }

        float3 DownsampleBox(float2 uv)
        {
            float2 d = _BlitTexture_TexelSize.xy * _Radius;
            float3 a = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv + d, 0).rgb;
            a += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv - d, 0).rgb;
            d.x = -d.x;
            a += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv + d, 0).rgb;
            a += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv - d, 0).rgb;
            return max(0, a * .25);
        }
        half4 PyramidExtract(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float3 c = min(DownsampleBox(input.texcoord), 65504.0);
            if (_LayerParams0.y > 0) c = ApplySoftThreshold(c);
            else
            {
                float peak = LuminanceMax(c);
                c *= max(0, peak - _LayerParams0.x) / max(peak, .0001);
            }
            return half4(c, 1);
        }
        half4 PyramidReduce(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            return half4(min(65504.0, DownsampleBox(input.texcoord)), 1);
        }
        half4 PyramidAdd(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float3 high = SAMPLE_TEXTURE2D_X_LOD(_BloomTex, sampler_LinearClamp, input.texcoord, 0).rgb;
            return half4(min(65504.0, high + DownsampleBox(input.texcoord)), 1);
        }

        half4 FragComposite(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half4 source = SAMPLE_TEXTURE2D_X(_OriginalTex, sampler_OriginalTex, input.texcoord);
            half3 bloom = SAMPLE_TEXTURE2D_X(_BloomTex, sampler_BloomTex, input.texcoord).rgb;
            bloom = ApplyBloomLook(bloom);

            half amount = saturate(_Intensity) * saturate(_LayerParams1.w) * max((half)_LayerParams1.x, 0.0);
            half3 color = source.rgb + bloom * amount;
            return half4(max(color, half3(0.0, 0.0, 0.0)), source.a);
        }
        ENDHLSL

        Pass
        {
            Name "ColorLayer Glow Prefilter"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragPrefilter
            ENDHLSL
        }

        Pass
        {
            Name "ColorLayer Glow Blur"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBlur
            ENDHLSL
        }

        Pass
        {
            Name "ColorLayer Glow Directional"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDirectional
            #pragma target 4.5
            #pragma multi_compile_local_fragment _ HO_POST_STAR_PROFILE
            ENDHLSL
        }

        Pass
        {
            Name "ColorLayer Glow Composite"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragComposite
            ENDHLSL
        }
        Pass
        {
            Name "Ho Glow Extract"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment PyramidExtract
            ENDHLSL
        }
        Pass
        {
            Name "Ho Glow Reduce"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment PyramidReduce
            ENDHLSL
        }
        Pass
        {
            Name "Ho Glow Add"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment PyramidAdd
            ENDHLSL
        }
    }

    Fallback Off
}
