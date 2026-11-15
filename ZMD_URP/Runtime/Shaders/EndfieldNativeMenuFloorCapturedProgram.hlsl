// Fixed captured camera-relative/TAA projection. Original VS and both complete
// PS programs retain their independent raw register layouts. No free-camera claim.
struct EFFC_Varyings
{
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
    float2 uv1 : TEXCOORD1;
    float4 color : TEXCOORD2;
    float3 currentClip : TEXCOORD3;
    float3 previousClip : TEXCOORD4;
    nointerpolation uint instanceIndex : TEXCOORD5;
};
#if defined(SHADER_STAGE_VERTEX)
    #include "EndfieldNativeMenuFloorVertex.hlsl"
    struct EFFC_Attributes { float3 position : POSITION0; float2 uv : TEXCOORD0; };
    EFFC_Varyings EFFC_Vertex(EFFC_Attributes mesh)
    {
        // Original IA has a white stride-zero color, all UV channels sharing
        // float2 slot1; D3D expansion supplies UV4.zw=(0,1). Captured instance0.
        EFFV_Input input;
        input.EFFV_POSITION = mesh.position;
        input.EFFV_COLOR = 1;
        input.EFFV_TEXCOORD = mesh.uv;
        input.EFFV_TEXCOORD_1 = mesh.uv;
        input.EFFV_TEXCOORD_4 = float4(mesh.uv, 0, 1);
        input.EFFV_gl_InstanceIndex = 0;
        EFFV_Output native = EFFV_Vertex(input, 0);
        EFFC_Varyings output;
        output.position = native.EFFV_gl_Position;
        output.uv = native.EFFV_TEXCOORD_2;
        output.uv1 = native.EFFV_TEXCOORD_1_1;
        output.color = native.EFFV_TEXCOORD_2_1;
        output.currentClip = native.EFFV_TEXCOORD_3;
        output.previousClip = native.EFFV_TEXCOORD_4_1;
        output.instanceIndex = native.EFFV_TEXCOORD_5;
        return output;
    }
#else
    SamplerState EFFC_linear_clamp_sampler;
    SamplerState EFFC_linear_repeat_sampler;
    #define EFF_FogSampler EFFC_linear_clamp_sampler
    #if defined(EFFC_REPEAT)
        #define EFF_SDFSampler EFFC_linear_repeat_sampler
        #define EFF_BaseSampler EFFC_linear_repeat_sampler
    #else
        #define EFF_SDFSampler EFFC_linear_clamp_sampler
        #define EFF_BaseSampler EFFC_linear_clamp_sampler
    #endif
    #if defined(EFFC_HGBUFFER)
        #include "EndfieldNativeMenuFloor54Core.hlsl"
        EFF54_Output EFFC_Fragment(EFFC_Varyings varying)
        {
            EFF54_Input input;
            input.EFF54_gl_FragCoord = varying.position;
            input.EFF54_TEXCOORD = varying.uv;
            input.EFF54_TEXCOORD_1 = varying.uv1;
            input.EFF54_TEXCOORD_2 = varying.color;
            input.EFF54_TEXCOORD_3 = varying.currentClip;
            input.EFF54_TEXCOORD_4 = varying.previousClip;
            input.EFF54_TEXCOORD_5 = varying.instanceIndex;
            return EFF54_Fragment(input);
        }
    #else
        #include "EndfieldNativeMenuFloor87Core.hlsl"
        EFF87_Output EFFC_Fragment(EFFC_Varyings varying)
        {
            EFF87_Input input;
            input.EFF87_gl_FragCoord = varying.position;
            input.EFF87_TEXCOORD = varying.uv;
            input.EFF87_TEXCOORD_1 = varying.uv1;
            input.EFF87_TEXCOORD_2 = varying.color;
            input.EFF87_TEXCOORD_3 = varying.currentClip;
            input.EFF87_TEXCOORD_4 = varying.previousClip;
            input.EFF87_TEXCOORD_5 = varying.instanceIndex;
            return EFF87_Fragment(input);
        }
    #endif
#endif
