Shader "Hidden/HoShader/Endfield/NativeMenuFloorCaptured"
{
    Properties
    {
        [NoScaleOffset] _EndfieldFloorSDF("Original SDF texture input",2D)="white"{}
        [NoScaleOffset] _EndfieldFloorBase("Original floor texture input",2D)="white"{}
        [NoScaleOffset] _EndfieldFloorScattering("External integrated scattering input",3D)="black"{}
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Name "Floor54Clamp"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFFC_Vertex
            #pragma fragment EFFC_Fragment
            #define EFFC_HGBUFFER 1
            #include "EndfieldNativeMenuFloorCapturedProgram.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Floor54Repeat"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFFC_Vertex
            #pragma fragment EFFC_Fragment
            #define EFFC_HGBUFFER 1
            #define EFFC_REPEAT 1
            #include "EndfieldNativeMenuFloorCapturedProgram.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Floor87Clamp"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFFC_Vertex
            #pragma fragment EFFC_Fragment
            #include "EndfieldNativeMenuFloorCapturedProgram.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Floor87Repeat"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFFC_Vertex
            #pragma fragment EFFC_Fragment
            #define EFFC_REPEAT 1
            #include "EndfieldNativeMenuFloorCapturedProgram.hlsl"
            ENDHLSL
        }
    }
}
