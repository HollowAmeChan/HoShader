Shader "Hidden/HoShader/Endfield/NativeMenuFloorConsumer" {
    Properties {
        [NoScaleOffset] _EndfieldFloorSDF("Explicit SDF input",2D)="white"{}
        [NoScaleOffset] _EndfieldFloorBase("Explicit base input",2D)="white"{}
        [NoScaleOffset] _EndfieldFloorScattering("External integrated scattering input",3D)="black"{}
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline"}
        Pass {
            Name "Floor54Clamp"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFF_ControlledVertex
            #pragma fragment EFF_ControlledFragment
            SamplerState EFF_linear_clamp_sampler;
            SamplerState EFF_linear_repeat_sampler;
            #define EFF_SDFSampler EFF_linear_clamp_sampler
            #define EFF_BaseSampler EFF_linear_clamp_sampler
            #define EFF_FogSampler EFF_linear_clamp_sampler
            #include "EndfieldNativeMenuFloor54Core.hlsl"
cbuffer EFF_ControlCB : register(b3) {float4 EFF_Control[6];};
struct V {float4 p:SV_Position;float2 uv:TEXCOORD0;float2 uv1:TEXCOORD1;float4 color:TEXCOORD2;float3 currentClip:TEXCOORD3;float3 previousClip:TEXCOORD4;nointerpolation uint instanceIndex:TEXCOORD5;};
V EFF_ControlledVertex(uint id:SV_VertexID){float2 uv=float2((id<<1u)&2u,id&2u);V o;o.p=float4(uv*float2(2,-2)+float2(-1,1),EFF_Control[5].x,1);o.uv=mad(uv,EFF_Control[0].xy,EFF_Control[0].zw);o.uv1=mad(uv,EFF_Control[1].xy,EFF_Control[1].zw);o.color=EFF_Control[2];o.currentClip=EFF_Control[3].xyz;o.previousClip=EFF_Control[4].xyz;o.instanceIndex=asuint(EFF_Control[5].y);return o;}

EFF54_Output EFF_ControlledFragment(V v){EFF54_Input i;i.EFF54_gl_FragCoord=v.p;i.EFF54_TEXCOORD=v.uv;i.EFF54_TEXCOORD_1=v.uv1;i.EFF54_TEXCOORD_2=v.color;i.EFF54_TEXCOORD_3=v.currentClip;i.EFF54_TEXCOORD_4=v.previousClip;i.EFF54_TEXCOORD_5=v.instanceIndex;return EFF54_Fragment(i);}
            ENDHLSL
        }
        Pass {
            Name "Floor54Repeat"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFF_ControlledVertex
            #pragma fragment EFF_ControlledFragment
            SamplerState EFF_linear_clamp_sampler;
            SamplerState EFF_linear_repeat_sampler;
            #define EFF_SDFSampler EFF_linear_repeat_sampler
            #define EFF_BaseSampler EFF_linear_repeat_sampler
            #define EFF_FogSampler EFF_linear_clamp_sampler
            #include "EndfieldNativeMenuFloor54Core.hlsl"
cbuffer EFF_ControlCB : register(b3) {float4 EFF_Control[6];};
struct V {float4 p:SV_Position;float2 uv:TEXCOORD0;float2 uv1:TEXCOORD1;float4 color:TEXCOORD2;float3 currentClip:TEXCOORD3;float3 previousClip:TEXCOORD4;nointerpolation uint instanceIndex:TEXCOORD5;};
V EFF_ControlledVertex(uint id:SV_VertexID){float2 uv=float2((id<<1u)&2u,id&2u);V o;o.p=float4(uv*float2(2,-2)+float2(-1,1),EFF_Control[5].x,1);o.uv=mad(uv,EFF_Control[0].xy,EFF_Control[0].zw);o.uv1=mad(uv,EFF_Control[1].xy,EFF_Control[1].zw);o.color=EFF_Control[2];o.currentClip=EFF_Control[3].xyz;o.previousClip=EFF_Control[4].xyz;o.instanceIndex=asuint(EFF_Control[5].y);return o;}

EFF54_Output EFF_ControlledFragment(V v){EFF54_Input i;i.EFF54_gl_FragCoord=v.p;i.EFF54_TEXCOORD=v.uv;i.EFF54_TEXCOORD_1=v.uv1;i.EFF54_TEXCOORD_2=v.color;i.EFF54_TEXCOORD_3=v.currentClip;i.EFF54_TEXCOORD_4=v.previousClip;i.EFF54_TEXCOORD_5=v.instanceIndex;return EFF54_Fragment(i);}
            ENDHLSL
        }
        Pass {
            Name "Floor87Clamp"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFF_ControlledVertex
            #pragma fragment EFF_ControlledFragment
            SamplerState EFF_linear_clamp_sampler;
            SamplerState EFF_linear_repeat_sampler;
            #define EFF_SDFSampler EFF_linear_clamp_sampler
            #define EFF_BaseSampler EFF_linear_clamp_sampler
            #define EFF_FogSampler EFF_linear_clamp_sampler
            #include "EndfieldNativeMenuFloor87Core.hlsl"
cbuffer EFF_ControlCB : register(b3) {float4 EFF_Control[6];};
struct V {float4 p:SV_Position;float2 uv:TEXCOORD0;float2 uv1:TEXCOORD1;float4 color:TEXCOORD2;float3 currentClip:TEXCOORD3;float3 previousClip:TEXCOORD4;nointerpolation uint instanceIndex:TEXCOORD5;};
V EFF_ControlledVertex(uint id:SV_VertexID){float2 uv=float2((id<<1u)&2u,id&2u);V o;o.p=float4(uv*float2(2,-2)+float2(-1,1),EFF_Control[5].x,1);o.uv=mad(uv,EFF_Control[0].xy,EFF_Control[0].zw);o.uv1=mad(uv,EFF_Control[1].xy,EFF_Control[1].zw);o.color=EFF_Control[2];o.currentClip=EFF_Control[3].xyz;o.previousClip=EFF_Control[4].xyz;o.instanceIndex=asuint(EFF_Control[5].y);return o;}

EFF87_Output EFF_ControlledFragment(V v){EFF87_Input i;i.EFF87_gl_FragCoord=v.p;i.EFF87_TEXCOORD=v.uv;i.EFF87_TEXCOORD_1=v.uv1;i.EFF87_TEXCOORD_2=v.color;i.EFF87_TEXCOORD_3=v.currentClip;i.EFF87_TEXCOORD_4=v.previousClip;i.EFF87_TEXCOORD_5=v.instanceIndex;return EFF87_Fragment(i);}
            ENDHLSL
        }
        Pass {
            Name "Floor87Repeat"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex EFF_ControlledVertex
            #pragma fragment EFF_ControlledFragment
            SamplerState EFF_linear_clamp_sampler;
            SamplerState EFF_linear_repeat_sampler;
            #define EFF_SDFSampler EFF_linear_repeat_sampler
            #define EFF_BaseSampler EFF_linear_repeat_sampler
            #define EFF_FogSampler EFF_linear_clamp_sampler
            #include "EndfieldNativeMenuFloor87Core.hlsl"
cbuffer EFF_ControlCB : register(b3) {float4 EFF_Control[6];};
struct V {float4 p:SV_Position;float2 uv:TEXCOORD0;float2 uv1:TEXCOORD1;float4 color:TEXCOORD2;float3 currentClip:TEXCOORD3;float3 previousClip:TEXCOORD4;nointerpolation uint instanceIndex:TEXCOORD5;};
V EFF_ControlledVertex(uint id:SV_VertexID){float2 uv=float2((id<<1u)&2u,id&2u);V o;o.p=float4(uv*float2(2,-2)+float2(-1,1),EFF_Control[5].x,1);o.uv=mad(uv,EFF_Control[0].xy,EFF_Control[0].zw);o.uv1=mad(uv,EFF_Control[1].xy,EFF_Control[1].zw);o.color=EFF_Control[2];o.currentClip=EFF_Control[3].xyz;o.previousClip=EFF_Control[4].xyz;o.instanceIndex=asuint(EFF_Control[5].y);return o;}

EFF87_Output EFF_ControlledFragment(V v){EFF87_Input i;i.EFF87_gl_FragCoord=v.p;i.EFF87_TEXCOORD=v.uv;i.EFF87_TEXCOORD_1=v.uv1;i.EFF87_TEXCOORD_2=v.color;i.EFF87_TEXCOORD_3=v.currentClip;i.EFF87_TEXCOORD_4=v.previousClip;i.EFF87_TEXCOORD_5=v.instanceIndex;return EFF87_Fragment(i);}
            ENDHLSL
        }
    }
}
