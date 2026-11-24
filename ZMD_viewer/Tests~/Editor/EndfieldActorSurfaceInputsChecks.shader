Shader "Hidden/HoShader/Endfield/Tests/ActorSurfaceInputs"
{
    Properties
    {
        _ProbeTexture("Mip sentinels", 2D) = "white" {}
        _ProbeScale("Implicit UV derivative", Float) = 1
        _ProbeNative("Native surface", Float) = 1
        _ProbeForeign("Foreign renderer property", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldInput.hlsl"
            TEXTURE2D(_ProbeTexture); SAMPLER(sampler_ProbeTexture);
            float _ProbeScale, _ProbeNative, _ProbeForeign;
            float4 Vertex(float3 position : POSITION) : SV_Position { return float4(position, 1); }
            float4 Fragment(float4 position : SV_Position) : SV_Target
            {
                float2 uv = position.xy * _ProbeScale;
                float sampled = EndfieldSampleSurfaceTexture2D(TEXTURE2D_ARGS(_ProbeTexture, sampler_ProbeTexture), uv, _ProbeNative).r;
                float fixedLod = PLATFORM_SAMPLE_TEXTURE2D_LOD(_ProbeTexture, sampler_LinearRepeat, uv, 0).r;
                return float4(EndfieldNativeSamplingBias(_ProbeNative), sampled, fixedLod, _ProbeForeign);
            }
            ENDHLSL
        }
    }
}
