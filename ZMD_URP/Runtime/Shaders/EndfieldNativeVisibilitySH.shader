Shader "Hidden/HoShader/Endfield/NativeVisibilitySH"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "NativeDepthMinimum"
            Cull Off ZTest Always ZWrite On Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma vertex EndfieldVisibilityDepthVS
            #pragma fragment EndfieldVisibilityDepthPS
            #include "VisibilitySH/EndfieldVisibilityDepthVS.hlsl"
            #include "VisibilitySH/EndfieldVisibilityDepthPS.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "NativeCapsuleSH"
            // The calibrated reversed-Z D3D11 backend maps Less to native Greater.
            Cull Front ZTest Less ZWrite Off
            Blend One One, One One
            BlendOp Add, Add
            ColorMask RGBA
            Stencil
            {
                Ref 4 ReadMask 7 WriteMask 255
                Comp NotEqual
                Pass Keep Fail Keep ZFail Keep
            }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11
            #pragma multi_compile_instancing
            #pragma vertex EndfieldVisibilitySphereVS
            #pragma fragment EndfieldVisibilitySpherePS
            #include "VisibilitySH/EndfieldVisibilitySphereVS.hlsl"
            #include "VisibilitySH/EndfieldVisibilitySpherePS.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
