Shader "Hidden/HoShader/Endfield/Tests/NativeRimTint"
{
    HLSLINCLUDE
    #pragma target 5.0
    #pragma only_renderers d3d11
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeRimTint.hlsl"

    float4 _Prelight;
    float _Metallic, _Strength, _Midpoint;

    float4 Vertex(uint id : SV_VertexID) : SV_Position
    {
        return GetFullScreenTriangleVertexPosition(id);
    }

    float4 FirstProduction(float4 position : SV_Position) : SV_Target
    {
        float energy = EndfieldNativeRimTintEnergy(_Metallic);
        float3 offset = EndfieldNativeRimTintOffset(_Prelight.xyz, energy, _Midpoint);
        return float4(offset, energy);
    }

    float4 FinalProduction(float4 position : SV_Position) : SV_Target
    {
        float energy = EndfieldNativeRimTintEnergy(_Metallic);
        float3 offset = EndfieldNativeRimTintOffset(_Prelight.xyz, energy, _Midpoint);
        float3 tint = EndfieldNativeRimTintApply(offset, _Strength, _Midpoint);
        return float4(tint, energy);
    }

    // Explicit arithmetic negative control only. Both intermediates are precise
    // so a driver must preserve the MUL rounding before the separate subtraction.
    // This is not a claim about the current output of the old complete shader.
    float3 RoundedProductMinusMidpoint(float3 prelight, float energy, float midpoint)
    {
        precise float3 roundedProduct = prelight * energy;
        precise float3 roundedOffset = roundedProduct - midpoint;
        return roundedOffset;
    }

    float4 FirstRoundedControl(float4 position : SV_Position) : SV_Target
    {
        float energy = EndfieldNativeRimTintEnergy(_Metallic);
        float3 offset = RoundedProductMinusMidpoint(_Prelight.xyz, energy, _Midpoint);
        return float4(offset, energy);
    }

    float4 FinalRoundedControl(float4 position : SV_Position) : SV_Target
    {
        float energy = EndfieldNativeRimTintEnergy(_Metallic);
        float3 offset = RoundedProductMinusMidpoint(_Prelight.xyz, energy, _Midpoint);
        float3 tint = EndfieldNativeRimTintApply(offset, _Strength, _Midpoint);
        return float4(tint, energy);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            Name "FirstProduction"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment FirstProduction
            ENDHLSL
        }
        Pass
        {
            Name "FinalProduction"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment FinalProduction
            ENDHLSL
        }
        Pass
        {
            Name "FirstRoundedControl"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment FirstRoundedControl
            ENDHLSL
        }
        Pass
        {
            Name "FinalRoundedControl"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment FinalRoundedControl
            ENDHLSL
        }
    }
    Fallback Off
}
