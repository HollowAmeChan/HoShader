Shader "Hidden/HoShader/Endfield/Tests/NativeRimDepthStageChecks"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Name "ActualProductionStageVertexCutpoints"
            Cull Off ZTest Always ZWrite Off Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeRimDepth.hlsl"
            float4 _ProbeSourcePosition;
            struct Varyings
            {
                float4 positionCS:SV_Position;
                nointerpolation float3 relative:TEXCOORD0;
                nointerpolation float4 projected:TEXCOORD1;
                nointerpolation float4 actualStageVertex:TEXCOORD2;
            };
            Varyings Vertex(uint id:SV_VertexID)
            {
                Varyings o;
                // An independent full-screen primitive transports the real
                // StageVertex output, including rejected/behind-camera clips.
                o.positionCS=GetFullScreenTriangleVertexPosition(id);
                o.relative=EndfieldRimDepthStageRelativePosition(_ProbeSourcePosition.xyz,
                    _EndfieldRimDepthSourceObjectToWorld,_EndfieldRimDepthSourceCameraOrigin.xyz);
                o.projected=EndfieldRimDepthProject(o.relative,_EndfieldRimDepthStageRelativeVP);
                o.actualStageVertex=EndfieldRimDepthStageVertex(_ProbeSourcePosition.xyz);
                return o;
            }
            struct Output
            {
                float4 relative:SV_Target0;
                float4 projected:SV_Target1;
                float4 actualStageVertex:SV_Target2;
            };
            Output Fragment(Varyings input)
            {
                Output o;
                o.relative=float4(input.relative,0);
                o.projected=input.projected;
                o.actualStageVertex=input.actualStageVertex;
                return o;
            }
            ENDHLSL
        }
    }
}
