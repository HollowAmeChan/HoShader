Shader "Hidden/HoShader/Endfield/Tests/FurSamplingProbe"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #define _CHARACTER_FUR 1
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldInput.hlsl"
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldFur.hlsl"
            float4 _ProbeScales, _ProbeFixedUV;
            float _ProbeFixed;
            float4 Vertex(uint vertex : SV_VertexID) : SV_Position
            { return GetFullScreenTriangleVertexPosition(vertex); }
            float4 Fragment(float4 position : SV_Position) : SV_Target
            {
                float2 dirUV = _ProbeFixed > .5 ? _ProbeFixedUV.xy : position.xy * _ProbeScales.x;
                float2 noiseUV = _ProbeFixed > .5 ? _ProbeFixedUV.xy : position.xy * _ProbeScales.y;
                float4 direction = EndfieldSampleFurDirection(dirUV);
                float4 noise = EndfieldSampleFurNoise(noiseUV);
                return float4(direction.rg, noise.rg);
            }
            ENDHLSL
        }
    }
}
