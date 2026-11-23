Shader "Hidden/HoShader/Endfield/Tests/OverlayDepthProbe"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "CopyActualMainDepth"
            Cull Off ZWrite Off ZTest Always Blend Off ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            Texture2D<float> _EndfieldOverlayProbeDepth;
            float4 Vertex(uint vertex : SV_VertexID) : SV_Position
            {
                return GetFullScreenTriangleVertexPosition(vertex);
            }
            float Fragment(float4 position : SV_Position) : SV_Target
            {
                return _EndfieldOverlayProbeDepth.Load(int3(uint2(position.xy), 0));
            }
            ENDHLSL
        }
    }
}
