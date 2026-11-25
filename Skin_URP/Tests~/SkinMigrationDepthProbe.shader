Shader "Hidden/HoShader/SkinMigrationDepthProbe"
{
    SubShader
    {
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D_FLOAT(_HoSkinDepthProbeTexture);
            float4 Vertex(uint id : SV_VertexID) : SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }
            float4 Fragment(float4 positionCS : SV_POSITION) : SV_Target
            {
                return float4(LOAD_TEXTURE2D(_HoSkinDepthProbeTexture, int2(positionCS.xy)).rrr, 1);
            }
            ENDHLSL
        }
    }
}
