Shader "Hidden/HoShader/Endfield/NativeReceiver105"
{
    Properties {
        [NoScaleOffset] _CSMShadowmapTex("Explicit controlled CSM",2D)="white"{}
        [NoScaleOffset] _CharacterShadowmapTex("Actual original caster atlas",2D)="white"{}
        [NoScaleOffset] _CloudShadowTex("Explicit controlled cloud",2D)="white"{}
        [NoScaleOffset] _ASMShadowmapTex("Explicit controlled ASM",2D)="white"{}
        [NoScaleOffset] _ABLutTex("Original AB LUT",2D)="white"{}
        [NoScaleOffset] _VisibilitySHRT("Current character plus floor SH",2D)="black"{}
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline"}
        Pass {
            Name "Original105MultiplyReceiver"
            Cull Back ZWrite Off ZTest LEqual Blend Zero SrcColor ColorMask RGBA
            Stencil { Ref 32 ReadMask 32 WriteMask 255 Comp NotEqual Pass Keep Fail Keep ZFail Keep }
            HLSLPROGRAM
            #pragma target 5.0
            #pragma only_renderers d3d11
            #pragma vertex ER105_Vertex
            #pragma fragment ER105_Fragment
            struct ER105_Varyings { float4 position:SV_Position;float3 world:TEXCOORD1;float3 normal:TEXCOORD2;nointerpolation uint instance:TEXCOORD3; };
            #if defined(SHADER_STAGE_VERTEX)
            #include "Receiver105/EndfieldNativeReceiver105VS.hlsl"
            struct ER105_Attributes {float3 position:POSITION;float3 normal:NORMAL;};
            ER105_Varyings ER105_Vertex(ER105_Attributes mesh){ER105V_Input i;i.ER105V_POSITION=float4(mesh.position,1);i.ER105V_NORMAL=mesh.normal;i.ER105V_gl_InstanceIndex=0;ER105V_Output v=ER105V_Vertex(i,0);ER105_Varyings o;o.position=v.ER105V_gl_Position;o.world=v.ER105V_TEXCOORD;o.normal=v.ER105V_TEXCOORD_1;o.instance=v.ER105V_TEXCOORD_2;return o;}
            #else
            SamplerState ER105_linear_clamp_sampler;
            SamplerState ER105_linear_repeat_sampler;
            SamplerComparisonState ER105_linear_clamp_compare_sampler;
            #include "Receiver105/EndfieldNativeReceiver105PS.hlsl"
            ER105P_Output ER105_Fragment(ER105_Varyings v){ER105P_Input i;i.ER105P_gl_FragCoord=v.position;i.ER105P_TEXCOORD=v.world;i.ER105P_TEXCOORD_1=v.normal;i.ER105P_TEXCOORD_2=v.instance;return ER105P_Fragment(i);}
            #endif
            ENDHLSL
        }
    }
    Fallback Off
}
