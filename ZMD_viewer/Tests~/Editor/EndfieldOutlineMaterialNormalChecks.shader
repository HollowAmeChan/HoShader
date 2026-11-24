Shader "Hidden/HoShader/Endfield/Tests/OutlineMaterialNormalChecks"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Cull Off ZTest Always ZWrite Off Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineMaterialNormal.hlsl"
            float4 _ProbeCarrier,_ProbeEncodedRGBA;
            float _ProbeCheckWrapper;
            struct Output
            {
                float4 clipAndValid:SV_Target0;
                float4 uvAndAdapterPixel:SV_Target1;
                float4 decoded:SV_Target2;
                float4 wrapper:SV_Target3;
                float4 sourceFtouPixel:SV_Target4;
            };
            float4 Vertex(uint id:SV_VertexID):SV_Position{return GetFullScreenTriangleVertexPosition(id);}
            Output Fragment(float4 p:SV_Position)
            {
                Output o=(Output)0;
                float3 clip=EndfieldOutlineMaterialNormalClipXYW(_ProbeCarrier.xyz,_EndfieldOutlineMaterialNormalRasterVP);
                float2 uv;uint2 pixel;
                bool valid=EndfieldOutlineMaterialNormalCoordinates(_ProbeCarrier.xyz,_EndfieldOutlineMaterialNormalRasterVP,
                    _EndfieldOutlineMaterialNormalScreen,_EndfieldOutlineMaterialNormalJitterUV.xy,uv,pixel);
                float3 decoded;bool decodedValid=EndfieldOutlineMaterialNormalDecodeXZY(_ProbeEncodedRGBA.rg,decoded);
                o.clipAndValid=float4(clip,valid?1:0);o.uvAndAdapterPixel=float4(uv,pixel);
                o.decoded=float4(decoded,decodedValid?1:0);
                // An actual ftou cutpoint, independent of the adapter guard.
                uint2 originalUint=(uint2)(uv*_EndfieldOutlineMaterialNormalScreen.xy);
                o.sourceFtouPixel=float4(originalUint,0,0);
                if(_ProbeCheckWrapper>.5)
                {
                    float3 n;bool loaded=EndfieldOutlineTryMaterialNormal(_ProbeCarrier.xyz,n);
                    o.wrapper=float4(n,loaded?1:0);
                }
                return o;
            }
            ENDHLSL
        }
    }
}
