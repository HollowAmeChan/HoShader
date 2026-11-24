Shader "Hidden/HoShader/Endfield/Tests/ArdeliaCasterProjection"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZTest Always ZWrite Off Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _EndfieldCharacterAtlasGpuVP;
            float4 Vertex(uint id:SV_VertexID):SV_Position { return GetFullScreenTriangleVertexPosition(id); }
            float4 Fragment(float4 position:SV_Position):SV_Target
            {
                uint column=(uint)position.x;
                return float4(_EndfieldCharacterAtlasGpuVP[0][column],_EndfieldCharacterAtlasGpuVP[1][column],
                    _EndfieldCharacterAtlasGpuVP[2][column],_EndfieldCharacterAtlasGpuVP[3][column]);
            }
            ENDHLSL
        }
    }
}
