Shader "Hidden/HoUrpExtension/Post/Color/SoftDiffusion"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        ZWrite Off
        ZTest Always
        Cull Off
        Pass
        {
            Name "Contrast Limited Diffusion"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Intensity;
            float4 _LayerParams0; // radius, contrast, power, mix
            float4 _LayerParams1; // shadow protection
            static const float2 offsets[12] =
            {
                float2(.33, 0), float2(-.33, 0), float2(0, .33), float2(0, -.33),
                float2(.5, .5), float2(.5, -.5), float2(-.5, .5), float2(-.5, -.5),
                float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1)
            };

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float4 source = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
                float amount = saturate(_Intensity) * saturate(_LayerParams0.w);
                if (_LayerParams1.x > 0)
                    amount *= smoothstep(0, _LayerParams1.x, dot(source.rgb, float3(.2126, .7152, .0722)));
                if (amount <= 0 || _LayerParams0.x <= 0 || _LayerParams0.y <= 0) return source;
                float2 span = _LayerParams0.x * _BlitTexture_TexelSize.xy;
                float3 result = 0;
                float weight = 1;
                // Compare every channel. Equal-luminance saturated colors can still be a sharp border.
                float ceiling = max(1, max(source.r, max(source.g, source.b)));
                float scale = rcp(max(.00001, ceiling * _LayerParams0.y));
                [unroll] for (int i = 0; i < 12; ++i)
                {
                    float3 delta = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv + offsets[i] * span, 0).rgb - source.rgb;
                    float3 distance = abs(delta);
                    float difference = max(distance.r, max(distance.g, distance.b));
                    float w = pow(saturate(1 - difference * scale), clamp(_LayerParams0.z, .25, 8));
                    w *= i < 4 ? .8 : i < 8 ? .5 : .25;
                    result += delta * w;
                    weight += w;
                }
                return float4(source.rgb + result * (amount / weight), source.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
