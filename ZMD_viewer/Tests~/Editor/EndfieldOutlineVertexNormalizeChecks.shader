Shader "Hidden/HoShader/Endfield/Tests/OutlineVertexNormalizeProduction"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "OriginalVertexNTNormalize"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineGeometry.hlsl"
            float4 _ProbeRawVector;
            struct Varyings
            {
                float4 position : SV_Position;
                nointerpolation float3 normalized : TEXCOORD0;
            };
            Varyings Vertex(uint vertex : SV_VertexID)
            {
                Varyings output;
                output.position = GetFullScreenTriangleVertexPosition(vertex);
                output.normalized = EndfieldOutlineNativeVertexNormalize(_ProbeRawVector.xyz);
                return output;
            }
            float4 Fragment(Varyings input) : SV_Target
            {
                return float4(input.normalized, 1);
            }
            ENDHLSL
        }
    }
}
