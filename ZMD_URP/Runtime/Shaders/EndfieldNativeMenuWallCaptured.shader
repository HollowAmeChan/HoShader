Shader "Hidden/HoShader/Endfield/NativeMenuWallCaptured" {
    Properties {
        [NoScaleOffset] _MainTex("Explicit wall texture",2D)="white"{}
        [NoScaleOffset] _InkWashDistortNoiseTex("Explicit noise texture",2D)="black"{}
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" }
        // These are explicit isolated study states; original live raster/blend/depth is unverified.
        Pass {
            Name "CapturedRigidClamp"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFWC_Vertex
            #pragma fragment EFWC_Fragment
            #include "EndfieldNativeMenuWallCapturedProgram.hlsl"
            ENDHLSL
        }
        Pass {
            Name "CapturedRigidRepeat"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #define EFWC_MAIN_REPEAT 1
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFWC_Vertex
            #pragma fragment EFWC_Fragment
            #include "EndfieldNativeMenuWallCapturedProgram.hlsl"
            ENDHLSL
        }
    }
}
