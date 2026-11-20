Shader "HoShader/WutheringWaves/URP/Environment/PreviewSky"
{
    Properties
    {
        _StarTex("Star texture", 2D) = "black" {}
        _StarMask("Star mask", 2D) = "white" {}
        _CloudTex("Cloud noise", 2D) = "gray" {}
        _NebulaTex("Nebula", 2D) = "black" {}
        _TrailTex("Flow texture", 2D) = "black" {}
        _TopColor("Top color", Color) = (0.008, 0.018, 0.055, 1)
        _BottomColor("Bottom fog", Color) = (0.12, 0.21, 0.32, 1)
        _NebulaColor("Nebula color", Color) = (0.35, 0.5, 1, 1)
        _StarColor("Star color", Color) = (0.35, 0.46, 1, 1)
        _VerticalGradient("Vertical gradient", Range(0.1, 4)) = 1.06
        _StarAlpha("Star alpha", Range(0, 2)) = 0.2
        _NebulaAlpha("Nebula alpha", Range(0, 2)) = 0.08
        _CloudStrength("Cloud strength", Range(0, 1)) = 0.2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Opaque" }
        Pass
        {
            Name "PreviewSky"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Front
            ZWrite Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_StarTex); SAMPLER(sampler_StarTex);
            TEXTURE2D(_StarMask); SAMPLER(sampler_StarMask);
            TEXTURE2D(_CloudTex); SAMPLER(sampler_CloudTex);
            TEXTURE2D(_NebulaTex); SAMPLER(sampler_NebulaTex);
            TEXTURE2D(_TrailTex); SAMPLER(sampler_TrailTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _StarTex_ST, _StarMask_ST, _CloudTex_ST, _NebulaTex_ST, _TrailTex_ST;
                half4 _TopColor, _BottomColor, _NebulaColor, _StarColor;
                half _VerticalGradient, _StarAlpha, _NebulaAlpha, _CloudStrength;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _StarTex);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.positionWS - GetCameraPositionWS());
                half height = saturate(direction.y * 0.5h + 0.5h);
                half horizon = pow(saturate(1.0h - height), 0.55h);
                half3 color = lerp(_BottomColor.rgb, _TopColor.rgb, pow(height, _VerticalGradient));
                float2 starUv = input.uv * float2(40, 15) + float2(-0.002, 0);
                float2 maskUv = input.uv * float2(16, 10) + float2(0.002, 0);
                half3 stars = pow(SAMPLE_TEXTURE2D(_StarTex, sampler_StarTex, starUv).rgb, 0.55h);
                half mask = SAMPLE_TEXTURE2D(_StarMask, sampler_StarMask, maskUv).r;
                half cloud = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, input.uv * float2(2, 1)).r;
                half3 nebula = pow(SAMPLE_TEXTURE2D(_NebulaTex, sampler_NebulaTex, input.uv * float2(1.1, .55) + .5).rgb, 0.55h);
                half flow = SAMPLE_TEXTURE2D(_TrailTex, sampler_TrailTex, input.uv * float2(0.2, 0.2)).r;
                color += stars * mask * _StarColor.rgb * (_StarAlpha * horizon);
                color += nebula * _NebulaColor.rgb * (_NebulaAlpha * (0.35h + 0.65h * cloud));
                color += flow * _NebulaColor.rgb * (_CloudStrength * 0.08h);
                color = lerp(color, color + _BottomColor.rgb * 0.5h, horizon * 0.35h);
                return half4(max(color, 0), 1);
            }
            ENDHLSL
        }
    }
}
