Shader "Hidden/HoShader/Endfield/Tests/SurfacePreGBNormal"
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
            #pragma multi_compile_local_fragment _ ENDFIELD_SURFACE_PREGB_NORMAL_PRODUCTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(ENDFIELD_SURFACE_PREGB_NORMAL_PRODUCTION)
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldSurfacePreGBNormal.hlsl"
            #define EndfieldSurfacePreGBNormalCandidate EndfieldSurfacePreGBNormal
            #define EndfieldSurfacePreGBSampleNCandidate EndfieldSurfacePreGBSampleN
            #define EndfieldSurfacePreGBNormalEvaluateCandidate EndfieldSurfacePreGBNormalEvaluate
            #else
            #include "EndfieldSurfacePreGBNormalCandidate.hlsl"
            #endif
            Texture2D<float4> _ProbeN;
            float4 _ProbeRawNormal,_ProbeRawTangent,_ProbeUV;
            float _ProbeScale,_ProbeFrontFace,_ProbeBackFlip,_ProbeBias,_ProbePhase,_ProbeNormalMode,_ProbeMetadataA;
            float4 Vertex(uint id:SV_VertexID):SV_Position
            {return GetFullScreenTriangleVertexPosition(id);}
            float4 Fragment(float4 position:SV_Position):SV_Target
            {
                uint mode=(uint)_ProbeNormalMode;
                float4 sampled=0.0;
                if(mode==3u)sampled=EndfieldSurfacePreGBSampleNCandidate(_ProbeN,sampler_LinearRepeat,_ProbeUV.xy,_ProbeBias);
                EndfieldSurfacePreGBNormalCandidate value;
                bool valid=EndfieldSurfacePreGBNormalEvaluateCandidate(mode,_ProbeRawNormal.xyz,_ProbeRawTangent,
                    sampled,_ProbeScale,_ProbeFrontFace>.5,_ProbeBackFlip,_ProbeMetadataA,value);
                if(_ProbePhase<.5)return float4(value.tangentNormal,valid?1.0:0.0);
                if(_ProbePhase<1.5)return float4(value.rawCombined,valid?1.0:0.0);
                if(_ProbePhase<2.5)return float4(value.signedMapped,value.sourceFacingFactor);
                if(_ProbePhase<3.5)return float4(value.normalizedMaterial,valid?1.0:0.0);
                return value.encodedMetadata;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
