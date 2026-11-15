Shader "Hidden/HoShader/Tests/EndfieldNativeDoFInputDepthUpload"
{
    SubShader
    {
        Pass
        {
            Cull Off
            ZTest Always
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex Vert
            #pragma fragment Frag
            Texture2D<float> _SourceDepth;
            struct Varyings { float4 position : SV_Position; };
            Varyings Vert(uint vertexID : SV_VertexID)
            {
                Varyings output;
                float2 clipCorner = float2((vertexID << 1u) & 2u, vertexID & 2u);
                output.position = float4(clipCorner * 2.0f - 1.0f, 0.0f, 1.0f);
                return output;
            }
            float Frag(Varyings input) : SV_Depth
            {
                return _SourceDepth.Load(int3(uint2(input.position.xy), 0));
            }
            ENDHLSL
        }
    }
}
