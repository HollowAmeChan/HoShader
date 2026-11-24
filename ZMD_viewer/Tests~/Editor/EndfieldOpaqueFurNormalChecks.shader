Shader "Hidden/HoShader/Endfield/Tests/OpaqueFurNormal"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "DirectProductionNormal"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            // Intentionally no _CHARACTER_FUR: this is the opaque Cloth path.
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldInput.hlsl"
            float4 _ProbeRawNormal, _ProbeRawTangent;
            float _ProbeFrontBackFactor;
            float4 Vertex(uint id:SV_VertexID):SV_Position {return GetFullScreenTriangleVertexPosition(id);}
            float4 Fragment(float4 position:SV_Position):SV_Target
            {
                EndfieldVaryings input=(EndfieldVaryings)0;
                input.normalWS=_ProbeRawNormal.xyz;input.tangentWS=_ProbeRawTangent;
                return float4(EndfieldNormalWS(input,float2(.2,.4),_ProbeFrontBackFactor),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "RawInterpolatedNormalAndFacing"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldVertex
            #pragma fragment Fragment
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldGeometry.hlsl"
            float4 Fragment(EndfieldVaryings input, FRONT_FACE_TYPE facing:FRONT_FACE_SEMANTIC):SV_Target
            {
                // Observe only the production VS interpolants and primitive
                // face. Do not evaluate its normal decode or TBN kernel.
                return float4(input.normalWS,IS_FRONT_VFACE(facing,1.0,2.0*_BackFaceNormalFlip-1.0));
            }
            ENDHLSL
        }
        Pass
        {
            Name "RawInterpolatedTangent"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldVertex
            #pragma fragment Fragment
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldGeometry.hlsl"
            float4 Fragment(EndfieldVaryings input):SV_Target {return input.tangentWS;}
            ENDHLSL
        }
        Pass
        {
            Name "ExistingUnityNormalEncodingControl"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldInput.hlsl"
            float4 _ProbeRawNormal, _ProbeRawTangent;
            float4 Vertex(uint id:SV_VertexID):SV_Position {return GetFullScreenTriangleVertexPosition(id);}
            float4 Fragment(float4 position:SV_Position):SV_Target
            {
                // Independent copy of the existing encoding0 branch. Do not
                // call EndfieldNormalWS/TS or its new native-Cloth selection.
                half4 raw=SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,float2(.2,.4));
                half3 normalTS=UnpackNormalScale(raw,_BumpScale);
                half3 n=NormalizeNormalPerPixel(_ProbeRawNormal.xyz);
                half3 t=SafeNormalize(_ProbeRawTangent.xyz);
                half3 b=cross(n,t)*_ProbeRawTangent.w;
                return float4(NormalizeNormalPerPixel(TransformTangentToWorld(normalTS,half3x3(t,b,n))),1);
            }
            ENDHLSL
        }
    }
}
