Shader "Hidden/HoLive/ProgramFrame"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "PROGRAM_FIT"
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Frame
            #pragma fragment Present
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Program);
            float4 _Framing;
            struct V
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            V Frame(uint vertex:SV_VertexID)
            {
                V o;
                o.pos = GetFullScreenTriangleVertexPosition(vertex);
                o.uv = GetFullScreenTriangleTexCoord(vertex);
                return o;
            }
            half4 Present(V i) : SV_Target
            {
                float2 uv = (i.uv - .5) * _Framing.xy + .5;
                if (any(uv < 0) || any(uv > 1)) return half4(0, 0, 0, 1);
                return half4(SAMPLE_TEXTURE2D_LOD(_Program, sampler_LinearClamp, uv, 0).rgb, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
