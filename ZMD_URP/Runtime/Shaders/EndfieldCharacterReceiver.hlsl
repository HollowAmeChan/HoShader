#ifndef HOSHADER_ENDFIELD_CHARACTER_RECEIVER_INCLUDED
#define HOSHADER_ENDFIELD_CHARACTER_RECEIVER_INCLUDED
#include "EndfieldGeometry.hlsl"

float _EndfieldReceiverRolePacked;
struct EndfieldReceiverOutput
{
    float4 owner : SV_Target0;
    float4 normal : SV_Target1;
    float rawDepth : SV_Target2;
};

void EndfieldReceiverClip(float2 uv)
{
    EndfieldClip(uv);
    // Original Hair PreGB _DRAW_UNDER_BROW fragment: SampleBias(t2.r) minus
    // the source threshold. This affects selective receiver identity/depth,
    // not Forward hair color or HairT. Original full MRT/stencil parity is
    // outside this Unity-skinned receiver adapter.
    if (_MaterialType > 2.5 && _MaterialType < 3.5 && _HairDrawUnderBrow > .5)
        clip(ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_HairBrowMask, sampler_LinearClamp, uv).r - _HairBrowMaskThreshold);
}

float4 EndfieldReceiverDepthFragment(EndfieldVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    EndfieldReceiverClip(input.uv);
    return 0;
}

// The existing receiver adapter publishes geometric front/back-adjusted
// normals in XZY oct order. Original mapped PreGB variants additionally
// consume their material normal maps and family-specific BA; this product
// must not be aliased to the native opaque Outline GBuffer-normal input.
float2 EndfieldReceiverOct(float3 normal)
{
    normal = normalize(normal);
    float3 oct = normal / dot(abs(normal), 1.0.xxx);
    float2 encoded = oct.xz;
    if (normal.y <= 0.0)
        encoded = float2(encoded.x >= 0.0 ? 1.0 : -1.0,
            encoded.y >= 0.0 ? 1.0 : -1.0) * (1.0 - abs(encoded.yx));
    return mad(encoded, 0.5, 0.5);
}

EndfieldReceiverOutput EndfieldCharacterReceiverFragment(EndfieldVaryings input,
    FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    EndfieldReceiverClip(input.uv);
    uint packed = (uint)_EndfieldReceiverRolePacked;
    EndfieldReceiverOutput output;
    output.owner = float4(float(packed & 1023u) / 1023.0,
        float((packed >> 10u) & 1023u) / 1023.0,
        float((packed >> 20u) & 1023u) / 1023.0, float(packed >> 30u) / 3.0);
    float sign = IS_FRONT_VFACE(facing, 1.0, 2.0 * _BackFaceNormalFlip - 1.0);
    output.normal = float4(EndfieldReceiverOct(normalize(input.normalWS) * sign),
        0.0, _MaterialType > 2.5 && _MaterialType < 3.5 ? 1.0 : 0.699999988079071);
    output.rawDepth = input.positionCS.z;
    return output;
}
#endif
