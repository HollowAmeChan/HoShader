Shader "Hidden/HoShader/Endfield/NativeRoleShadowResolve"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ControlledRawMath"
            Cull Off ZWrite Off ZTest Always Blend Off ColorMask RG
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldRoleResolveVS
            #pragma fragment EndfieldRoleResolvePS
            #include "EndfieldNativeRoleShadowResolve.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "NativeRoleReceivers"
            Cull Off ZWrite Off ZTest Always Blend Off ColorMask RG
            Stencil
            {
                Ref 4 ReadMask 7 WriteMask 255
                Comp Equal
                Pass Keep Fail Keep ZFail Keep
            }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldRoleResolveVS
            #pragma fragment EndfieldRoleResolvePS
            #include "EndfieldNativeRoleShadowResolve.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
