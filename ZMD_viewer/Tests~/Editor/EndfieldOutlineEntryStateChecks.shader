Shader "Hidden/HoShader/Endfield/OutlineEntryStateProbe"
{
    Properties
    {
        _ProbeStencilRef("Bit reference", Float) = 1
        _ProbeStencilReadMask("Bit read mask", Float) = 1
        _ProbeValue("Bit weight", Float) = 1
    }
    SubShader
    {
        Pass
        {
            Name "ReadStencilBit"
            Cull Off ZWrite Off ZTest Always Blend One One ColorMask R
            Stencil { Ref [_ProbeStencilRef] ReadMask [_ProbeStencilReadMask] WriteMask 0 Comp Equal Pass Keep Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex VS
            #pragma fragment PS
            float _ProbeValue;
            float4 VS(uint id:SV_VertexID):SV_Position
            {
                float2 corner=float2((id<<1u)&2u,id&2u);
                return float4(corner*float2(2,-2)+float2(-1,1),0,1);
            }
            float PS():SV_Target {return _ProbeValue;}
            ENDHLSL
        }
        Pass
        {
            Name "ReadDepth"
            Cull Off ZWrite Off ZTest Always Blend Off ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex VS
            #pragma fragment PS
            Texture2D<float> _ObservedDepth;
            float4 VS(uint id:SV_VertexID):SV_Position
            {
                float2 corner=float2((id<<1u)&2u,id&2u);
                return float4(corner*float2(2,-2)+float2(-1,1),0,1);
            }
            float PS(float4 position:SV_Position):SV_Target
            {return _ObservedDepth.Load(int3(uint2(position.xy),0));}
            ENDHLSL
        }
    }
    Fallback Off
}
