Shader "Hidden/HoShader/Endfield/Tests/OutlinePositionW"
{
    SubShader
    {
        Pass
        {
            Cull Off ZTest Always ZWrite Off Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _ClipW;
            struct Varyings { float4 positionCS:SV_Position;float originalClipW:TEXCOORD0; };
            Varyings Vertex(uint id:SV_VertexID)
            {
                Varyings o;float4 clipTriangle=GetFullScreenTriangleVertexPosition(id);float w=_ClipW[id];
                o.positionCS=float4(clipTriangle.xy*w,.5*w,w);o.originalClipW=w;return o;
            }
            float4 Fragment(Varyings i):SV_Target
            {return float4(i.positionCS.w,i.originalClipW,rcp(i.originalClipW),rcp(i.positionCS.w));}
            ENDHLSL
        }
    }
}
