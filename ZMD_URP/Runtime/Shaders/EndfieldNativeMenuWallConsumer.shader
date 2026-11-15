Shader "Hidden/HoShader/Endfield/NativeMenuWallConsumer" {
    Properties {
        [NoScaleOffset] _MainTex("Original MainTex input",2D)="white"{}
        [NoScaleOffset] _InkWashDistortNoiseTex("External InkWash noise input",2D)="black"{}
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass {
            Name "NativeConsumerClamp"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFW_ControlledVertex
            #pragma fragment EFW_ControlledFragment
            SamplerState EFW_linear_repeat_sampler;
            SamplerState EFW_linear_clamp_sampler;
            #define EFW_NoiseSampler EFW_linear_repeat_sampler
            #define EFW_MainSampler EFW_linear_clamp_sampler
            #include "EndfieldNativeMenuWallCore.hlsl"
cbuffer EFW_ControlCB : register(b4) { float4 EFW_Control0,EFW_Control1,EFW_Control2,EFW_Control3,EFW_Control4; uint4 EFW_Control5; };
struct WallVaryings { float4 position : SV_Position; float4 uv : TEXCOORD0; float4 unused : TEXCOORD1; float4 color : TEXCOORD2; float3 currentClip : TEXCOORD3; float3 previousClip : TEXCOORD4; nointerpolation uint instanceIndex : TEXCOORD5; };
WallVaryings EFW_ControlledVertex(uint id:SV_VertexID) {
    float2 uv=float2((id<<1u)&2u,id&2u);
    WallVaryings o;
    o.position=float4(uv*float2(2,-2)+float2(-1,1),0.5,1);
    o.uv=float4(mad(uv,EFW_Control0.xy,EFW_Control0.zw),mad(uv.x,EFW_Control1.w,EFW_Control1.x),mad(uv.y,EFW_Control1.z,EFW_Control1.y));
    o.unused=0; o.color=EFW_Control2; o.currentClip=EFW_Control3.xyz; o.previousClip=EFW_Control4.xyz; o.instanceIndex=EFW_Control5.x;
    return o;
}
EFW_Output EFW_ControlledFragment(WallVaryings v) {
    EFW_Input i; i.gl_FragCoord=v.position; i.TEXCOORD=v.uv; i.TEXCOORD_1=v.unused; i.TEXCOORD_2=v.color;
    i.TEXCOORD_3=v.currentClip; i.TEXCOORD_4=v.previousClip; i.TEXCOORD_5=v.instanceIndex;
    return EFW_Fragment(i);
}
            ENDHLSL
        }
        Pass {
            Name "NativeConsumerRepeat"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFW_ControlledVertex
            #pragma fragment EFW_ControlledFragment
            SamplerState EFW_linear_repeat_sampler;
            SamplerState EFW_linear_clamp_sampler;
            #define EFW_NoiseSampler EFW_linear_repeat_sampler
            #define EFW_MainSampler EFW_linear_repeat_sampler
            #include "EndfieldNativeMenuWallCore.hlsl"
cbuffer EFW_ControlCB : register(b4) { float4 EFW_Control0,EFW_Control1,EFW_Control2,EFW_Control3,EFW_Control4; uint4 EFW_Control5; };
struct WallVaryings { float4 position : SV_Position; float4 uv : TEXCOORD0; float4 unused : TEXCOORD1; float4 color : TEXCOORD2; float3 currentClip : TEXCOORD3; float3 previousClip : TEXCOORD4; nointerpolation uint instanceIndex : TEXCOORD5; };
WallVaryings EFW_ControlledVertex(uint id:SV_VertexID) {
    float2 uv=float2((id<<1u)&2u,id&2u);
    WallVaryings o;
    o.position=float4(uv*float2(2,-2)+float2(-1,1),0.5,1);
    o.uv=float4(mad(uv,EFW_Control0.xy,EFW_Control0.zw),mad(uv.x,EFW_Control1.w,EFW_Control1.x),mad(uv.y,EFW_Control1.z,EFW_Control1.y));
    o.unused=0; o.color=EFW_Control2; o.currentClip=EFW_Control3.xyz; o.previousClip=EFW_Control4.xyz; o.instanceIndex=EFW_Control5.x;
    return o;
}
EFW_Output EFW_ControlledFragment(WallVaryings v) {
    EFW_Input i; i.gl_FragCoord=v.position; i.TEXCOORD=v.uv; i.TEXCOORD_1=v.unused; i.TEXCOORD_2=v.color;
    i.TEXCOORD_3=v.currentClip; i.TEXCOORD_4=v.previousClip; i.TEXCOORD_5=v.instanceIndex;
    return EFW_Fragment(i);
}
            ENDHLSL
        }
    }
}
