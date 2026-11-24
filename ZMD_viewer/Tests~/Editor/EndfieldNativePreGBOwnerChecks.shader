Shader "Hidden/HoShader/Endfield/Tests/NativePreGBOwnerChecks"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline"}
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativePreGBOwner.hlsl"
        uint _ProbeOwnerBits;
        Texture2D<float4> _ProbeOwnerTexture;
        float4 Vertex(uint id:SV_VertexID):SV_Position{return GetFullScreenTriangleVertexPosition(id);}
        ENDHLSL
        Pass
        {
            Name "ActualProductionOwnerEncode"
            Cull Off ZTest Always ZWrite Off Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Encode
            float4 Encode():SV_Target{return EndfieldNativePreGBOwnerEncode(_ProbeOwnerBits);}
            ENDHLSL
        }
        Pass
        {
            Name "IndependentNativeOwnerLoad"
            Cull Off ZTest Always ZWrite Off Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Load
            struct Output{float4 rgba:SV_Target0;float4 integerCodes:SV_Target1;};
            Output Load()
            {
                Output o;
                // Typed UNorm SRV decode is observed independently of the
                // encoder. Integer code ranges are exactly float-representable.
                o.rgba=_ProbeOwnerTexture.Load(int3(0,0,0));
                o.integerCodes=(uint4)mad(o.rgba,float4(1023,1023,1023,3),0.5);
                return o;
            }
            ENDHLSL
        }
    }
}
