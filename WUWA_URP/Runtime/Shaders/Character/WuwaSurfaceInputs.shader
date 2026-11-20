Shader "HoShader/WutheringWaves/URP/Diagnostics/SurfaceInputs"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Color / 原始底色", 2D) = "white" {}
        _TypeMask("Type Mask / 原始类型遮罩", 2D) = "white" {}
        _PackedNormal("Packed Normal / 原始打包法线", 2D) = "bump" {}
        _RegionMap("Region / 原始区域索引", 2D) = "black" {}
        [IntRange] _ViewMode("Input View 0-10 / 输入检查", Range(0,10)) = 0
        _NativeNormalStrength("Native Normal Strength / 原始法线强度", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull / 剔除", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "SurfaceInputs"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Includes/WuwaSurfaceDecode.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_TypeMask); SAMPLER(sampler_TypeMask);
            TEXTURE2D(_PackedNormal); SAMPLER(sampler_PackedNormal);
            TEXTURE2D(_RegionMap); SAMPLER(sampler_RegionMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _ViewMode;
                float _Cull;
                float _NativeNormalStrength;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
                float2 uv3 : TEXCOORD3;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float4 uv01 : TEXCOORD0;
                float4 uv23 : TEXCOORD1;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv01 = float4(TRANSFORM_TEX(input.uv0, _BaseMap), input.uv1);
                output.uv23 = float4(input.uv2, input.uv3);
                return output;
            }
            float4 Frag(Varyings input) : SV_Target
            {
                // Diagnostic consumers only. No assertion about the original lighting or channel meanings.
                if (_ViewMode < 0.5) return float4(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv01.xy).rgb, 1);
                if (_ViewMode < 1.5) return float4(SAMPLE_TEXTURE2D(_TypeMask, sampler_TypeMask, input.uv01.xy).rgb, 1);
                if (_ViewMode < 2.5) return float4(SAMPLE_TEXTURE2D(_PackedNormal, sampler_PackedNormal, input.uv01.xy).rgb, 1);
                if (_ViewMode < 3.5) return float4(SAMPLE_TEXTURE2D(_RegionMap, sampler_RegionMap, input.uv01.xy).rrr, 1);
                if (_ViewMode < 4.5) return float4(input.color.rgb, 1);
                if (_ViewMode > 9.5)
                {
                    float region = SAMPLE_TEXTURE2D_LOD(_RegionMap, sampler_RegionMap, input.uv01.xy, 0).r;
                    float selector = SAMPLE_TEXTURE2D_LOD(_TypeMask, sampler_TypeMask, input.uv01.xy, 0).a;
                    return float4((float)WuwaDecodeBodyRegionID(region, selector) / 15.0, 0, 0, 1);
                }
                if (_ViewMode > 8.5)
                {
                    float2 packed = SAMPLE_TEXTURE2D(_PackedNormal, sampler_PackedNormal, input.uv01.xy).xy;
                    return float4(WuwaDecodeBodyTangentNormal(packed, _NativeNormalStrength) * 0.5 + 0.5, 1);
                }
                float2 uv = _ViewMode < 5.5 ? input.uv01.xy : (_ViewMode < 6.5 ? input.uv01.zw : (_ViewMode < 7.5 ? input.uv23.xy : input.uv23.zw));
                return float4(frac(uv), 0, 1);
            }
            ENDHLSL
        }
    }
}
