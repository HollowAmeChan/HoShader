Shader "Hidden/HoShader/Endfield/Tests/FurNoise"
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
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldFurNoise.hlsl"
            float4 _ProbeFlowLayerDirection;
            float4 _ProbeTT, _ProbeLayerNL, _ProbeLight, _ProbeCamera;
            Texture2D<float4> _ProbeNoiseTex;
            float4 _ProbeSampleUV;
            float _ProbeNoiseStrength, _ProbeMode;
            float4 Vertex(uint vertex : SV_VertexID) : SV_Position
            { return GetFullScreenTriangleVertexPosition(vertex); }
            float4 Fragment(float4 position : SV_Position) : SV_Target
            {
                if (_ProbeMode > 2.5)
                    return _ProbeNoiseTex.SampleBias(sampler_LinearRepeat,_ProbeSampleUV.xy,0);
                if (_ProbeMode > 1.5)
                    return float4(EndfieldFurNoiseCameraLightGate(_ProbeLight.xyz, _ProbeCamera.xyz),0,0,1);
                if (_ProbeMode > .5)
                {
                    float tt = EndfieldFurNoiseTT(_ProbeTT.x,_ProbeTT.y,_ProbeTT.z,_ProbeTT.w);
                    return float4(tt,clamp(mad(tt,_ProbeLayerNL.x,_ProbeLayerNL.y),-1.0,1.0),0,1);
                }
                // Uniform PS inputs prevent a constant VS layer from folding
                // the source sincos/frac operation during shader compilation.
                float layer = _ProbeFlowLayerDirection.z;
                float2 flow = EndfieldFurNoiseFlow(_ProbeFlowLayerDirection.xy,
                    layer, _ProbeFlowLayerDirection.w, _ProbeNoiseStrength);
                return float4(flow, EndfieldFurNoiseJitter(layer, _ProbeNoiseStrength), layer);
            }
            ENDHLSL
        }
    }
}
