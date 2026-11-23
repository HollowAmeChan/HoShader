Shader "Hidden/HoShader/Endfield/Tests/FurDyeCandidate"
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
            #pragma multi_compile_local _ _CHARACTER_FUR_DYE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            // Copy this candidate beside this shader when staging the helper.
            #include "EndfieldFurDyeCandidate.hlsl"
            Texture2D<float4> _CandidateDyeTex;
            float4 _ProbeBase, _ProbeTint, _ProbeBaseUV, _ProbeBaseST, _ProbeDyeST, _ProbeUVScale;
            float _ProbeMode, _ProbeMipBias, _ProbeIntensity, _ProbeScreenUV;
            float4 Vertex(uint vertex : SV_VertexID) : SV_Position
            { return GetFullScreenTriangleVertexPosition(vertex); }
            float4 Fragment(float4 position : SV_Position) : SV_Target
            {
                float2 baseUV = _ProbeBaseUV.xy;
                if (_ProbeMode > 2.5)
                    return _CandidateDyeTex.Load(int3(uint2(baseUV),0));
                if (_ProbeScreenUV > .5) baseUV += position.xy * _ProbeUVScale.xy;
                if (_ProbeMode > 1.5)
                    return EndfieldCandidateFurDyeSample(_CandidateDyeTex, sampler_LinearRepeat,
                        baseUV, _ProbeBaseST, _ProbeDyeST, _ProbeMipBias);
                if (_ProbeMode > .5)
                    return float4(EndfieldCandidateFurDyeUV(baseUV, _ProbeBaseST, _ProbeDyeST),0,1);
                return EndfieldCandidateFurDyeApply(_CandidateDyeTex, sampler_LinearRepeat,
                    _ProbeBase, _ProbeTint.rgb, baseUV, _ProbeBaseST, _ProbeDyeST,
                    _ProbeMipBias, _ProbeIntensity);
            }
            ENDHLSL
        }
    }
}
