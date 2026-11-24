Shader "Hidden/HoShader/Endfield/Tests/OutlineFogRGBNoVolume"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_local_fragment _ ENDFIELD_OUTLINE_FOG_PRODUCTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(ENDFIELD_OUTLINE_FOG_PRODUCTION)
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineFogNoVolume.hlsl"
            #define EndfieldOutlineFogRGBNoVolumeCandidate EndfieldOutlineFogRGBNoVolume
            #define EndfieldOutlineFogRGBNoVolumeEvaluateCandidate EndfieldOutlineFogRGBNoVolumeEvaluate
            #define EndfieldOutlineFogRGBApplyCandidate EndfieldOutlineFogRGBApply
            #else
            #include "EndfieldOutlineFogRGBNoVolumeCandidate.hlsl"
            #endif
            float4 _Fog[17], _SourceRelativeCarrier, _SourceCamera, _SourceBackward, _ExposedRGB;
            float _Orthographic, _CP12W, _InputsReady, _ProbeMode;
            float4 Vertex(uint vertex:SV_VertexID):SV_Position
            {return GetFullScreenTriangleVertexPosition(vertex);}
            float4 Fragment(float4 position:SV_Position):SV_Target
            {
                EndfieldOutlineFogRGBNoVolumeCandidate fog;
                bool ready=EndfieldOutlineFogRGBNoVolumeEvaluateCandidate(_Fog,_SourceRelativeCarrier.xyz,
                    _SourceCamera.xyz,_SourceBackward.xyz,_Orthographic,_CP12W,_InputsReady>.5,fog);
                if(_ProbeMode<.5)return float4(fog.transmissionRGB,ready?1.0:0.0);
                if(_ProbeMode<1.5)return float4(fog.scatteringRGB,fog.heightTransmission);
                if(_ProbeMode<2.5)return float4(EndfieldOutlineFogRGBApplyCandidate(_ExposedRGB.xyz,fog),fog.sourceDistance);
                if(_ProbeMode<3.5)return float4(fog.analyticTransmissionRGB,0);
                if(_ProbeMode<4.5)return float4(fog.heightScatteringRGB,0);
                return float4(fog.sourceTowardCamera,1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
