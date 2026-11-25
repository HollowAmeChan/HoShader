Shader "Hidden/HoShader/SkinStencilProbe"
{
    Properties
    {
        _StencilRef("Reference",Float)=0
        _StencilReadMask("Read Mask",Float)=255
        _StencilComp("Comparison",Float)=3
        [HDR] _Color("Color",Color)=(0,1,0,1)
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Stencil { Ref [_StencilRef] ReadMask [_StencilReadMask] WriteMask 0 Comp [_StencilComp] Pass Keep Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Color;
            float4 Vertex(float4 positionOS:POSITION):SV_POSITION{return TransformObjectToHClip(positionOS.xyz);}
            float4 Fragment():SV_Target{return _Color;}
            ENDHLSL
        }
    }
}
