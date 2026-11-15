Shader "Hidden/HoShader/Endfield/Research/WallProductionIncludeV1c"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Original wall BC7 sRGB",2D)="white"{}
        [NoScaleOffset] _InkWashDistortNoiseTex("Explicit inactive noise control",2D)="black"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        // Source serialized dynamic properties resolved by M_charInfo_wall.
        // LEqual -> native GE on this reversed-Z host is explicit derivation;
        // these authored states do not claim a live D3D11 GetDesc recovery.
        Pass
        {
            Name "OriginalRigidSamePacketSourceAuthoredState"
            Cull Front ZWrite On ZTest LEqual
            Blend 0 One Zero, One Zero
            Blend 1 One Zero, One One
            Stencil { Ref 0 ReadMask 255 WriteMask 255 Comp Always Pass Keep Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFWC_Vertex
            #pragma fragment EFWC_Fragment
            #define EFWC_MAIN_REPEAT 1
            #include "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeMenuWallCapturedProgram.hlsl"
            ENDHLSL
        }
    }
}
