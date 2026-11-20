Shader "HoShader/WutheringWaves/URP/Environment/PreviewFloor"
{
    Properties
    {
        _FloorMap("Floor map", 2D) = "white" {}
        _UpperLightColor("Upper light", Color) = (0.93, 0.95, 1, 1)
        _BaseColor("Base color", Color) = (0.32, 0.46, 0.58, 1)
        _Intensity("Intensity", Range(0, 8)) = 2
        _Fade("Fade", Range(0, 2)) = 0.7
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry-10" "RenderType"="Opaque" }
        Pass
        {
            Name "PreviewFloor"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_FloorMap); SAMPLER(sampler_FloorMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _FloorMap_ST;
                half4 _UpperLightColor, _BaseColor;
                half _Intensity, _Fade;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _FloorMap);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half3 map = SAMPLE_TEXTURE2D(_FloorMap, sampler_FloorMap, input.uv).rgb;
                float distanceFromCenter = length(input.positionWS.xz);
                half fade = saturate(1 - distanceFromCenter * _Fade * 0.06h);
                half horizon = saturate(1 - distanceFromCenter * 0.02h);
                half3 color = lerp(_BaseColor.rgb * 0.7h, _UpperLightColor.rgb, saturate(map.r * 0.4h)) * (_Intensity * fade);
                color += _UpperLightColor.rgb * horizon * 0.24h;
                return half4(max(color, 0), 1);
            }
            ENDHLSL
        }
    }
}
