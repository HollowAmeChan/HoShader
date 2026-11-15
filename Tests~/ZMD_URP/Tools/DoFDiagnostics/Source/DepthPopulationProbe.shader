Shader "Hidden/HoShader/Tests/NativeDoFDepthPopulationProbeV3"
{
    SubShader
    {
        HLSLINCLUDE
        #pragma target 5.0
        #pragma only_renderers d3d11
        Texture2D<float> _SourceDepth;
        struct Varyings { float4 position : SV_Position; };
        Varyings Vert(uint vertexID : SV_VertexID)
        {
            Varyings output;
            float2 clipCorner = float2((vertexID << 1u) & 2u, vertexID & 2u);
            output.position = float4(clipCorner * 2.0f - 1.0f, 0.0f, 1.0f);
            return output;
        }
        float FragDepth(Varyings input) : SV_Depth { return _SourceDepth.Load(int3(uint2(input.position.xy), 0)); }
        float FragConstant(Varyings input) : SV_Depth { return 0.375f; }
        float FragEcho(Varyings input) : SV_Target0 { return _SourceDepth.Load(int3(uint2(input.position.xy), 0)); }
        ENDHLSL
        Pass
        {
            Cull Off ZTest Always ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            ENDHLSL
        }
        Pass
        {
            Cull Off ZTest Always ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragConstant
            ENDHLSL
        }
        Pass
        {
            Cull Off ZTest Always ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragEcho
            ENDHLSL
        }
    }
}
