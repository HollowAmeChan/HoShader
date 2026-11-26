Shader "Hidden/HoShader/Shadow Response Probe"
{
    Properties
    {
        _BaseMap("Base Map", 2D) = "white" {}
        _ShadowRamp("Ramp", 2D) = "white" {}
        _ShadowResponseEnabled("Enabled", Float) = 1
        _ShadowResponseNormal("Normal", Vector) = (1,1,1,0)
        _ShadowResponseReceive("Receive", Vector) = (1,1,1,0)
        _ShadowResponseParams("Strength Main Env Backface", Vector) = (1,0,0,0)
        _ShadowResponseMaskParams("Mask FlatBorder FlatBlur AO", Vector) = (0,1,1,1)
        _ShadowResponseAOParams("AO Source Weight Level Contrast", Vector) = (3,1,0,1)
        _ShadowResponseColor1("Color 1", Color) = (0.82,0.76,0.85,1)
        _ShadowResponseColor2("Color 2", Color) = (0.68,0.66,0.79,0)
        _ShadowResponseColor3("Color 3", Color) = (0.5,0.5,0.5,0)
        _ShadowResponseBorderColor("Border Color", Color) = (1,0.1,0,1)
        _ShadowResponseStrengthMask("Strength Mask", 2D) = "white" {}
        _ShadowResponseReceiveMask("Receive Mask", 2D) = "white" {}
        _ShadowResponseColorTex1("Color Map 1", 2D) = "black" {}
        _ShadowResponseColorTex2("Color Map 2", 2D) = "black" {}
        _ShadowResponseColorTex3("Color Map 3", 2D) = "black" {}
        _ShadowResponseAOMap("AO Map", 2D) = "white" {}
        _ShadowResponseAOMask("AO Mask", 2D) = "white" {}
    }
    SubShader
    {
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.hoshader.cloth-urp/Runtime/Shaders/ClothInput.hlsl"
            #include "Packages/com.hoshader.cloth-urp/Runtime/Shaders/HoShadowResponse.hlsl"
            float4 _ProbeAlbedo, _ProbeOriginal, _ProbeNormal, _ProbeLight, _ProbeColor, _ProbeGI, _ProbeFaceAO;
            float4 Vertex(uint vertexID : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(vertexID);
            }
            float4 Fragment() : SV_Target
            {
                float3 ao = HoShadowResponseAO(sampler_BaseMap,float2(0.5,0.5),_ProbeFaceAO.y,_ProbeFaceAO.z);
                if (_ProbeFaceAO.w > 0.5) return float4(ao,1);
                return float4(HoShadowResponseEvaluate(TEXTURE2D_ARGS(_ShadowRamp,sampler_LinearClamp),
                    _ShadowRamp_TexelSize,sampler_BaseMap,float2(0.5,0.5),
                    _ProbeAlbedo.rgb*SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,float2(0.5,0.5)).rgb,
                    _ProbeOriginal.xyz,_ProbeNormal.xyz,_ProbeLight.xyz,_ProbeLight.w,ao,
                    _ProbeColor.rgb,_ProbeGI.rgb,_ProbeFaceAO.x),1);
            }
            ENDHLSL
        }
    }
}
