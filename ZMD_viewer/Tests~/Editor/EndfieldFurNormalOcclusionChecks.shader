Shader "Hidden/HoShader/Endfield/Tests/FurNormalOcclusion"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldFurNormalOcclusion.hlsl"
            float4 _ProbeSample, _ProbeParams;
            float4 Vertex(uint vertex : SV_VertexID) : SV_Position
            { return GetFullScreenTriangleVertexPosition(vertex); }
            float4 Fragment(float4 position : SV_Position) : SV_Target
            {
                float z = EndfieldFurNormalZBeforeScale(_ProbeSample);
                float ao = EndfieldFurNormalOcclusion(z, _ProbeParams.x, _ProbeParams.y);
                return float4(z, ao, EndfieldFurWeatherOcclusion(ao, _ProbeParams.z), 1);
            }
            ENDHLSL
        }
    }
}
