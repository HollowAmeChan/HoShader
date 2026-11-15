// Mechanical VisibilitySH port. Original arithmetic is unchanged.
// See Documentation~/NativeVisibilitySH.md and mechanical-port-v1.json.
#if defined(SHADER_STAGE_FRAGMENT)
// Original 061736 event 68, ps. Shader HGRP/VisibilitySH, pass index 0.
// Exact original DXBC SHA-256 17A292FF10F509FBF387C66D53C1DBE7FC9A63BFE1642FC4C476E653AE021B11; runtime FNV64 b9745dd00c8247fb.
// Symbols from direct original serialized descriptors/common fields.
// Numeric storage unchanged; arithmetic text reverses exactly to decompiler output.
Texture2D<float4> _InputDepthTexture : register(t0);
SamplerState s_point_clamp_sampler : register(s0);



static float gl_FragDepth;
static float2 TEXCOORD;

struct SPIRV_Cross_Input
{
    float2 TEXCOORD : TEXCOORD0;
};

struct SPIRV_Cross_Output
{
    float gl_FragDepth : SV_Depth;
};

void frag_main()
{
    float4 _33 = _InputDepthTexture.GatherRed(s_point_clamp_sampler, float2(TEXCOORD.x, TEXCOORD.y));
    gl_FragDepth = min(min(_33.w, _33.z), min(_33.y, _33.x));
}

SPIRV_Cross_Output EndfieldVisibilityDepthPS(SPIRV_Cross_Input stage_input)
{
    TEXCOORD = stage_input.TEXCOORD;
    frag_main();
    SPIRV_Cross_Output stage_output;
    stage_output.gl_FragDepth = gl_FragDepth;
    return stage_output;
}

#endif // SHADER_STAGE_FRAGMENT
