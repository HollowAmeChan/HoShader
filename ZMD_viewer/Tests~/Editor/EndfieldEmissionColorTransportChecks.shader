Shader "Hidden/HoShader/Endfield/Tests/EmissionColorTransport"
{
    Properties
    {
        [HDR] _EmissionColor("Emission Color", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "RawEmissionColor"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex ProbeVertex
            #pragma fragment ProbeFragment
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldInput.hlsl"
            float4 ProbeVertex(uint id : SV_VertexID) : SV_Position
            {
                float2 corner = float2((id << 1) & 2, id & 2);
                return float4(corner * 2.0 - 1.0, 0.0, 1.0);
            }
            float4 ProbeFragment(float4 position : SV_Position) : SV_Target
            {
                return _EmissionColor;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
