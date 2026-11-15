// Fixed-capture study only. Both stages retain their own original register layouts.
struct EFWC_Varyings
{
    float4 position : SV_Position;
    float4 uv : TEXCOORD0;
    float4 unused : TEXCOORD1;
    float4 color : TEXCOORD2;
    float3 currentClip : TEXCOORD3;
    float3 previousClip : TEXCOORD4;
    nointerpolation uint instanceIndex : TEXCOORD5;
};
#if defined(SHADER_STAGE_VERTEX)
    #include "EndfieldNativeMenuWallMeshVertex.hlsl"
    EFWC_Varyings EFWC_Vertex(EFWV_MeshAttributes mesh)
    {
        EFWV_Output original = EFWV_MeshVertex(mesh);
        EFWC_Varyings output;
        output.position = original.EFWV_gl_Position;
        output.uv = original.EFWV_TEXCOORD_2;
        output.unused = original.EFWV_TEXCOORD_1_1;
        output.color = original.EFWV_TEXCOORD_2_1;
        output.currentClip = original.EFWV_TEXCOORD_3;
        output.previousClip = original.EFWV_TEXCOORD_4_1;
        output.instanceIndex = original.EFWV_TEXCOORD_5;
        return output;
    }
#else
    SamplerState EFWC_linear_repeat_sampler;
    SamplerState EFWC_linear_clamp_sampler;
    #define EFW_NoiseSampler EFWC_linear_repeat_sampler
    #if defined(EFWC_MAIN_REPEAT)
        #define EFW_MainSampler EFWC_linear_repeat_sampler
    #else
        #define EFW_MainSampler EFWC_linear_clamp_sampler
    #endif
    #include "EndfieldNativeMenuWallCore.hlsl"
    EFW_Output EFWC_Fragment(EFWC_Varyings varying)
    {
        EFW_Input input;
        input.gl_FragCoord = varying.position;
        input.TEXCOORD = varying.uv;
        input.TEXCOORD_1 = varying.unused;
        input.TEXCOORD_2 = varying.color;
        input.TEXCOORD_3 = varying.currentClip;
        input.TEXCOORD_4 = varying.previousClip;
        input.TEXCOORD_5 = varying.instanceIndex;
        return EFW_Fragment(input);
    }
#endif
