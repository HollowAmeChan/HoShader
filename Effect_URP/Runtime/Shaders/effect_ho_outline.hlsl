#ifndef HO_EFFECT_OUTLINE_NORMAL_DEPTH_INCLUDED
#define HO_EFFECT_OUTLINE_NORMAL_DEPTH_INCLUDED

#include "effect_forward.hlsl"

struct EffectHoOutlineOutput
{
    half4 normalDepth : SV_Target0;
    half4 ownerWeightCoverage : SV_Target1;
};

float2 EffectHoOutlineOwnerEncode(uint partId)
{
    return float2((float)((partId >> 8u) & 0xFFu) / 255.0, (float)(partId & 0xFFu) / 255.0);
}

EffectHoOutlineOutput EffectOutlineNormalDepthFrag(EffectVaryings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    clip(_EnableOutline - 0.5);
    float faceSign = IS_FRONT_VFACE(facing, 1.0, -1.0);
    EffectSurface surface;
    surface.positionWS = input.positionWS;
    surface.normalWS = normalize(input.normalWS) * faceSign;
    surface.uv01 = input.uv01;
    surface.uv23 = input.uv23;
    surface.screenPos = input.screenPos;

    // Opaque outline presets use a solid shell; cutout presets reuse the layer alpha.
    float alpha = _RenderMode > 0.5 ? EffectEvaluateLayers(surface).a : 1.0;
    EffectClip(alpha);

    uint partId = unity_RendererUserValue & 0xFFFFu;
    float2 encodedOwner = EffectHoOutlineOwnerEncode(partId);
    EffectHoOutlineOutput output;
    output.normalDepth = half4(surface.normalWS * 0.5 + 0.5, LinearEyeDepth(input.pos.z, _ZBufferParams));
    output.ownerWeightCoverage = half4(encodedOwner, 1.0h, 1.0h);
    return output;
}

#endif
