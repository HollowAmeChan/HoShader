Shader "Hidden/HoUrpExtension/Post/Color/ToonMap"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "ColorLayer ToonMap"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragToonMap

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/ACES.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Intensity;
            float4 _LayerParams0; // 0 passthrough, 1 Neutral, 2 ACES, 3 adjustable
            float4 _LayerParams1; // black, toe end, shoulder start, toe exponent
            float4 _LayerParams2; // shoulder exponent

            float3 AdjustableCurve(float3 color)
            {
                color = max(0, color - max(0, _LayerParams1.x));
                float x = max(color.r, max(color.g, color.b));
                float shoulder = clamp(_LayerParams1.z, .1, .95);
                float toe = clamp(_LayerParams1.y, 0, shoulder);
                // Join both ends to the linear segment at slope 1 and keep RGB ratios.
                if (x < toe && x > 0)
                {
                    float power = clamp(_LayerParams1.w, 1, 4);
                    float t = pow(x / toe, power);
                    return color * ((toe * power * t / (1 + (power - 1) * t)) / x);
                }
                if (x > shoulder)
                {
                    float power = clamp(_LayerParams2.x, .25, 4);
                    float t = (x - shoulder) / ((1 - shoulder) * power);
                    float mapped = 1 - (1 - shoulder) * pow(1 + t, -power);
                    return color * (mapped / x);
                }
                return color;
            }

            float3 ApplyColorLayerToonMap(float3 color, float mode)
            {
                color = max(color, 0.0);

                if (mode < 0.5)
                {
                    return color;
                }

                if (mode < 1.5)
                {
                    return saturate(NeutralTonemap(color));
                }

                if (mode == 3) return AdjustableCurve(color);
                return saturate(AcesTonemap(unity_to_ACES(color)));
            }

            half4 FragToonMap(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
                float amount = saturate(_Intensity);
                if (amount <= 0.0001)
                {
                    return source;
                }

                float mode = floor(_LayerParams0.x + 0.5);
                float3 mapped = ApplyColorLayerToonMap(source.rgb, mode);
                return half4(lerp(source.rgb, mapped, amount), source.a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
