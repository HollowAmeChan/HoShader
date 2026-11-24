Shader "Hidden/HoShader/Endfield/Tests/OutlinePrelightProduction"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlinePrelight.hlsl"
            Texture2D<float4> _ProbeBrowMap;
            float4 _ProbeBaseSample, _ProbeBaseColor, _ProbeTintColor, _ProbeParameters, _ProbeBrowUV;
            float _ProbeMode, _ProbeThreshold, _ProbeMipBias;
            float4 Vertex(uint vertex : SV_VertexID) : SV_Position
            { return GetFullScreenTriangleVertexPosition(vertex); }
            float4 Fragment(float4 position : SV_Position) : SV_Target
            {
                if (_ProbeMode > 1.5)
                {
                    float red = EndfieldOutlineBrowSample(_ProbeBrowMap,
                        sampler_LinearRepeat, _ProbeBrowUV.xy, _ProbeMipBias);
                    return float4(red, EndfieldOutlineBrowDelta(red, _ProbeThreshold),
                        EndfieldOutlineBrowSurvives(red, _ProbeThreshold) ? 1.0 : 0.0, 1.0);
                }
                float4 value = EndfieldOutlinePrelight(_ProbeBaseSample, _ProbeBaseColor,
                    _ProbeParameters.x, _ProbeParameters.y, _ProbeParameters.z, _ProbeTintColor);
                if (_ProbeMode > .5)
                    return float4(EndfieldOutlineFinalAlpha(value.a, _ProbeParameters.w), value.a, 0.0, 1.0);
                return value;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
