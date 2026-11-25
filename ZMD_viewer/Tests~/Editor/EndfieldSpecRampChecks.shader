Shader "Hidden/HoShader/Endfield/Tests/SpecRamp"
{
    HLSLINCLUDE
    #pragma target 5.0
    #pragma only_renderers d3d11
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldSpecRamp.hlsl"

    float4 _F0, _SampledRS;
    // Source cb13[2].xyz and original cb6[1].x, then cb13[3].xy.
    float4 _Shape0; // NDF density, alpha, saturated NoV, unclamped mode.
    float4 _Shape1; // Roughness, metallic, zero, zero.

    float4 Vertex(uint id : SV_VertexID) : SV_Position
    {
        return GetFullScreenTriangleVertexPosition(id);
    }

    float4 UVProduction(float4 position : SV_Position) : SV_Target
    {
        float2 uv = EndfieldClothSpecRampQuery(_Shape0.x, _Shape0.y,
            _Shape1.x, _Shape1.y, _Shape0.z, _Shape0.w);
        precise float viewSquared = _Shape0.z * _Shape0.z;
        precise float nonMetal = 1.0 - _Shape1.y;
        return float4(uv, viewSquared, nonMetal);
    }

    float4 EnvironmentF0Production(float4 position : SV_Position) : SV_Target
    {
        return float4(EndfieldClothSpecRampEnvironmentF0(_F0.xyz, _SampledRS.xyz, _Shape0.w), 1.0);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            Name "UVProduction"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment UVProduction
            ENDHLSL
        }
        Pass
        {
            Name "EnvironmentF0Production"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment EnvironmentF0Production
            ENDHLSL
        }
    }
    Fallback Off
}
