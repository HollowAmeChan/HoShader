Shader "HoShader/WutheringWaves/URP/Environment/PreviewMilkyWay"
{
    Properties
    {
        _MilkyWayTex("Milky Way", 2D) = "black" {}
        _MaskTex("Star mask", 2D) = "white" {}
        _NoiseTex("Cloud noise", 2D) = "gray" {}
        _Color("Color", Color) = (0.35, 0.46, 1, 1)
        _Brightness("Brightness", Range(0, 4)) = 0.54
        _Opacity("Opacity", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background+1" "RenderType"="Transparent" }
        Pass
        {
            Name "PreviewMilkyWay"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MilkyWayTex); SAMPLER(sampler_MilkyWayTex);
            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MilkyWayTex_ST, _MaskTex_ST, _NoiseTex_ST;
                half4 _Color;
                half _Brightness, _Opacity;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MilkyWayTex);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half3 milk = pow(SAMPLE_TEXTURE2D(_MilkyWayTex, sampler_MilkyWayTex, input.uv).rgb, 0.45h);
                half mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, input.uv * 2).r;
                half noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, input.uv).r;
                half alpha = saturate(dot(milk, half3(0.299, 0.587, 0.114)) * mask * (0.7h + 0.3h * noise));
                return half4(milk * _Color.rgb * _Brightness, alpha * _Opacity);
            }
            ENDHLSL
        }
    }
}
