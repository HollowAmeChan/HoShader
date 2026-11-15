Shader "Hidden/EndfieldTests/NativeWallSceneStudy" {
    Properties {
        [NoScaleOffset] _MainTex("Original local BC7 wall",2D)="white"{}
        [NoScaleOffset] _InkWashDistortNoiseTex("Explicit inactive controlled noise",2D)="black"{}
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Background" }
        Pass {
            Name "FixedCaptureWallBackgroundStudy"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFWS_Vertex
            #pragma fragment EFWC_Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeMenuWallCapturedProgram.hlsl"
            #if defined(SHADER_STAGE_VERTEX)
            EFWC_Varyings EFWS_Vertex(EFWV_MeshAttributes mesh) {
                EFWC_Varyings result = EFWC_Vertex(mesh);
                // Native clip space to the active URP camera target's projection convention.
                // Only pipeline target orientation is adapted; original geometry/matrices remain raw.
                result.position.y *= _ProjectionParams.x;
                return result;
            }
            #endif
            ENDHLSL
        }
    }
}
