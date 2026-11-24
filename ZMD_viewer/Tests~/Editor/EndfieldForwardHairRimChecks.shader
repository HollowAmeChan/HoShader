Shader "Hidden/HoShader/Endfield/Tests/ForwardHairRim"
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
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldForwardHairRim.hlsl"
            float4 _CarrierWS,_PaletteOriginWS,_LightDirectionWS,_RawDepthAndW,_ZBufferParameters;
            float4x4 _WorldToSource,_SourceToWorld;
            float _Mode;
            float4 Vertex(uint id:SV_VertexID):SV_Position
            { return GetFullScreenTriangleVertexPosition(id); }
            float4 Fragment(float4 position:SV_Position):SV_Target
            {
                if(_Mode<.5)
                {
                    float3 radial=EndfieldForwardHairRimSourceRadial(_CarrierWS.xyz,_PaletteOriginWS.xyz,
                        (float3x3)_WorldToSource,(float3x3)_SourceToWorld);
                    return float4(radial,EndfieldForwardHairRimEligibility(radial,_LightDirectionWS.xyz));
                }
                float raw=_RawDepthAndW.x,w=_RawDepthAndW.y;
                float gate=EndfieldForwardHairRimDepthGate(raw,_ZBufferParameters,w);
                // The second call is an explicitly wrong-operand diagnostic.
                // It is compared with the separately executed original slice,
                // never used as a production Forward or fragment-W claim.
                float wrong=EndfieldForwardHairRimDepthGate(raw,_ZBufferParameters,rcp(w));
                float sampledLinear=rcp(mad(_ZBufferParameters.z,raw,_ZBufferParameters.w));
                return float4(gate,wrong,sampledLinear,1.);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
