Shader "Hidden/HoShader/Endfield/Tests/HairPreGBNormal"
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
            #pragma multi_compile_local_fragment _ ENDFIELD_HAIR_PREGB_NORMAL_PRODUCTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(ENDFIELD_HAIR_PREGB_NORMAL_PRODUCTION)
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldHairPreGBNormal.hlsl"
            #define EndfieldHairPreGBNormalCandidate EndfieldHairPreGBNormal
            #define EndfieldHairPreGBSampleHNCandidate EndfieldHairPreGBSampleHN
            #define EndfieldHairPreGBNormalEvaluateCandidate EndfieldHairPreGBNormalEvaluate
            #else
            #include "EndfieldHairPreGBNormalCandidate.hlsl"
            #endif
            Texture2D<float4> _ProbeHN;
            float4 _ProbeRawNormal,_ProbeRawTangent,_ProbeUV;
            float _ProbeScale,_ProbeFrontFace,_ProbeBackFlip,_ProbeBias,_ProbeMode;
            float4 Vertex(uint id:SV_VertexID):SV_Position
            {return GetFullScreenTriangleVertexPosition(id);}
            float4 Fragment(float4 position:SV_Position):SV_Target
            {
                float2 hn=EndfieldHairPreGBSampleHNCandidate(_ProbeHN,sampler_LinearRepeat,_ProbeUV.xy,_ProbeBias);
                EndfieldHairPreGBNormalCandidate value;
                bool valid=EndfieldHairPreGBNormalEvaluateCandidate(_ProbeRawNormal.xyz,_ProbeRawTangent,
                    hn,_ProbeScale,_ProbeFrontFace>.5,_ProbeBackFlip,value);
                if(_ProbeMode<.5)return float4(value.tangentNormal,valid?1.0:0.0);
                if(_ProbeMode<1.5)return float4(value.rawCombined,valid?1.0:0.0);
                if(_ProbeMode<2.5)return float4(value.signedMapped,value.sourceFacingFactor);
                if(_ProbeMode<3.5)return float4(value.normalizedMaterial,valid?1.0:0.0);
                return value.encodedMetadata;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
