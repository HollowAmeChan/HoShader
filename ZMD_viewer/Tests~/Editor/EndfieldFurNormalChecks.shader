Shader "Hidden/HoShader/Endfield/Tests/FurNormal"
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
            #define _CHARACTER_FUR 1
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldInput.hlsl"
            float4 _ProbeRawNormal, _ProbeRawTangent;
            float _ProbeFrontBackFactor;
            float4 Vertex(uint id:SV_VertexID):SV_Position {return GetFullScreenTriangleVertexPosition(id);}
            float4 Fragment(float4 position:SV_Position):SV_Target
            {
                EndfieldVaryings input=(EndfieldVaryings)0;
                input.normalWS=_ProbeRawNormal.xyz;input.tangentWS=_ProbeRawTangent;
                return float4(EndfieldNormalWS(input,float2(.2,.4),_ProbeFrontBackFactor),1);
            }
            ENDHLSL
        }
    }
}
