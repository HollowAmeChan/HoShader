Shader "Hidden/HoShader/Endfield/Tests/ClearCoatNdf"
{
    HLSLINCLUDE
    #pragma target 5.0
    #pragma only_renderers d3d11
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldClearCoatCore.hlsl"

    // Uploaded from the native oracle's frozen input CB bytes. No expected
    // result is calculated on the CPU or supplied to this shader.
    float _RawNoH;
    float _AlphaSquared;
    float _Smoothness;

    float4 Vertex(uint id : SV_VertexID) : SV_Position
    {
        return GetFullScreenTriangleVertexPosition(id);
    }

    float4 ProductionRaw(float4 position : SV_Position) : SV_Target
    {
        return float4(EndfieldClearCoatNdf(_RawNoH, _AlphaSquared),
            _RawNoH, _AlphaSquared, 1.0);
    }

    float4 ProductionSmoothness(float4 position : SV_Position) : SV_Target
    {
        precise float alpha = EndfieldClearCoatAlpha(_Smoothness);
        precise float alphaSquared = alpha * alpha;
        return float4(EndfieldClearCoatNdf(_RawNoH, alphaSquared),
            _RawNoH, alphaSquared, 1.0);
    }

    // The old implementation is a sensitivity diagnostic only. It cannot
    // establish an expected value or qualify the production function.
    float LegacyExpandedNdf(float rawNoH, float alphaSquared)
    {
        precise float normalHalf = clamp(rawNoH, -1.0, 1.0);
        precise float normalHalfSquared = normalHalf * normalHalf;
        precise float denominator = (1.0 - normalHalfSquared)
            + alphaSquared * normalHalfSquared;
        precise float denominatorSquared = denominator * denominator;
        return denominatorSquared == alphaSquared ? 1.0
            : alphaSquared / max(denominatorSquared, 1e-12);
    }

    float4 LegacyRaw(float4 position : SV_Position) : SV_Target
    {
        return float4(LegacyExpandedNdf(_RawNoH, _AlphaSquared),
            _RawNoH, _AlphaSquared, 1.0);
    }

    float4 LegacySmoothness(float4 position : SV_Position) : SV_Target
    {
        precise float alpha = EndfieldClearCoatAlpha(_Smoothness);
        precise float alphaSquared = alpha * alpha;
        return float4(LegacyExpandedNdf(_RawNoH, alphaSquared),
            _RawNoH, alphaSquared, 1.0);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            Name "ProductionRaw"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment ProductionRaw
            ENDHLSL
        }
        Pass
        {
            Name "ProductionSmoothness"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment ProductionSmoothness
            ENDHLSL
        }
        Pass
        {
            Name "LegacyRawDiagnostic"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment LegacyRaw
            ENDHLSL
        }
        Pass
        {
            Name "LegacySmoothnessDiagnostic"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment LegacySmoothness
            ENDHLSL
        }
    }
    Fallback Off
}
