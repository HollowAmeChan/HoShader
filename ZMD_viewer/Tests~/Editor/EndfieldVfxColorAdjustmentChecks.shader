Shader "Hidden/HoShader/Endfield/Tests/VfxColorAdjustment"
{
    HLSLINCLUDE
    #pragma target 5.0
    #pragma only_renderers d3d11
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldVfxColorAdjustment.hlsl"

    // Controlled native-oracle inputs, uploaded from frozen CB float32 bytes.
    float4 _InputColorAndNoV;
    float4 _Adjustment; // enable, brightness, saturation, contrast
    float4 _Rim; // width, intensity; zw unused
    float4 _AdjustmentBlend;
    float4 _AdjustmentRimColor;

    float4 Vertex(uint id : SV_VertexID) : SV_Position
    {
        return GetFullScreenTriangleVertexPosition(id);
    }

    float4 Production(float4 position : SV_Position) : SV_Target
    {
        // No reference formula, epsilon, saturate, finite replacement or
        // alternate enable/BlendAlpha branch belongs in this wrapper.
        return float4(EndfieldVfxColorAdjustment(_InputColorAndNoV.xyz,
            _InputColorAndNoV.w, _Adjustment, _Rim.xy,
            _AdjustmentBlend, _AdjustmentRimColor.xyz), 1.0);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            Name "Production"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Production
            ENDHLSL
        }
    }
    Fallback Off
}
