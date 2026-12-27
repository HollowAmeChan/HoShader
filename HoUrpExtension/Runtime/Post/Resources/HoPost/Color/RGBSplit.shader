Shader "Hidden/HoUrpExtension/Post/Color/RGBSplit"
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

        Pass
        {
            Name "ColorLayer RGB Split"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragRGBSplit

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            #include "Packages/com.hoshader.urp-extension/Runtime/Post/ShaderLibrary/HoPostClock.hlsl"

            float _Intensity;
            float _Mode;
            float _Angle;
            float4 _LayerParams0;
            float4 _LayerParams1; // RGB directions, cadence
            float4 _LayerParams2; // seed, duty, angle jitter, pixel distance

            float2 ChannelUV(float2 uv, float angleDegrees, float distancePx)
            {
                float angle = radians(angleDegrees);
                return uv + float2(cos(angle), sin(angle)) * _BlitTexture_TexelSize.xy * distancePx;
            }

            float2 GetDirection()
            {
                float angle = _Angle;
                return float2(cos(angle), sin(angle));
            }

            half4 FragRGBSplit(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
                float intensity = saturate(_LayerParams0.y) * saturate(_Intensity) * 0.01;
                float screenRatio = _ScreenParams.x / max(_ScreenParams.y, 1.0);

                if (_Mode > 1.5)
                {
                    float tick = HoPostSeconds() * max(.1, _LayerParams1.w);
                    if (frac(tick) >= saturate(_LayerParams2.y)) return source;
                    float random = frac(sin(floor(tick) + _LayerParams2.x * 11.17) * 43758.5453);
                    float3 angle = _LayerParams1.xyz + (random * 2 - 1) * _LayerParams2.z;
                    float distancePx = _LayerParams2.w * saturate(_LayerParams0.y) * saturate(_Intensity);
                    if (distancePx <= 0) return source;
                    float2 uv = input.texcoord;
                    half r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, ChannelUV(uv, angle.r, distancePx)).r;
                    half g = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, ChannelUV(uv, angle.g, distancePx)).g;
                    half b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, ChannelUV(uv, angle.b, distancePx)).b;
                    return half4(r, g, b, source.a);
                }

                if (_Mode < 0.5)
                {
                    float2 direction = GetDirection();
                    float2 offset = float2(direction.x / screenRatio, direction.y) * intensity;
                    half red = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord + offset).r;
                    half blue = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord - offset).b;
                    return half4(red, source.g, blue, source.a);
                }

                float2 centered = input.texcoord - 0.5;
                centered.x /= screenRatio;
                float2 offset = centered * intensity * 2.0;
                half red = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord - offset).r;
                half blue = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord + offset).b;
                return half4(red, source.g, blue, source.a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
