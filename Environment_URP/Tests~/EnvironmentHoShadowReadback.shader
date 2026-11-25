Shader "Hidden/HoShader/Environment Ho Shadow Readback"
{
    Properties
    {
        _SourceIndex("Source Index", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #define HO_SHADOW_CAST_CAPACITY_HIGH 1
            #define HO_SHADOW_CAST_MIN_ATTENUATION 0.0
            #include "Packages/com.hoshader.environment-urp/Runtime/Shaders/HoShadowReceiver/HoShadowCastSampling.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _SourceIndex;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vertex(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.positionWS = TransformObjectToWorld(positionOS.xyz);
                return output;
            }

            float4 Fragment(Varyings input) : SV_Target
            {
                uint index = (uint)_SourceIndex;
                float visibility;
                bool covered = HoShadowCastTryGetAdditionalLightAttenuation(index, input.positionWS, visibility);
                #if defined(ADDITIONAL_LIGHT_CALCULATE_SHADOWS)
                float nativeKeyword = 1;
                #else
                float nativeKeyword = 0;
                #endif
                float4 entry = _HoShadowCastAdditionalLightMap[index];
                return float4(visibility, covered ? 1 : 0, nativeKeyword, entry.x + 2 * entry.y);
            }
            ENDHLSL
        }
    }
}
