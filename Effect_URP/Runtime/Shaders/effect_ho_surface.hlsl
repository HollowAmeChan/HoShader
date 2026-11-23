#ifndef HO_EFFECT_SURFACE_INCLUDED
#define HO_EFFECT_SURFACE_INCLUDED

#include "effect_forward.hlsl"

float2 EffectHoSurfaceOctEncode(float3 normalWS)
{
    normalWS /= max(1.0e-6, abs(normalWS.x) + abs(normalWS.y) + abs(normalWS.z));
    float2 encoded = normalWS.xy;
    if (normalWS.z < 0.0)
    {
        encoded = (1.0 - abs(normalWS.yx)) * float2(normalWS.x >= 0.0 ? 1.0 : -1.0, normalWS.y >= 0.0 ? 1.0 : -1.0);
    }
    return encoded * 0.5 + 0.5;
}

float2 EffectHoSurfaceOwnerEncode(uint partId)
{
    return float2((float)((partId >> 8u) & 0xFFu) / 255.0, (float)(partId & 0xFFu) / 255.0);
}

struct EffectHoSurfaceBufferOutput
{
    half4 color : SV_Target0;
    half4 normal : SV_Target1;
    half4 material : SV_Target2;
    half4 reflection : SV_Target3;
    half4 classification : SV_Target4;
    half4 owner : SV_Target5;
    half4 emission : SV_Target6;
};

EffectHoSurfaceBufferOutput EffectSurfaceBufferFrag(EffectVaryings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    clip(min(_SurfaceEnabled, _ZWrite) - 0.5);

    float faceSign = IS_FRONT_VFACE(facing, 1.0, -1.0);
    EffectSurface surface;
    surface.positionWS = input.positionWS;
    surface.normalWS = normalize(input.normalWS) * faceSign;
    surface.uv01 = input.uv01;
    surface.uv23 = input.uv23;
    surface.screenPos = input.screenPos;

    float4 layers = EffectEvaluateLayers(surface);
    EffectClip(layers.a);
    if (_RenderMode < 1.5)
    {
        layers.a = 1.0;
    }

    float2 encodedNormal = EffectHoSurfaceOctEncode(surface.normalWS);
    uint partId = unity_RendererUserValue & 0xFFFFu;
    float2 encodedOwner = EffectHoSurfaceOwnerEncode(partId);

    EffectHoSurfaceBufferOutput output;
    output.color = half4(layers.rgb, 1.0h);
    // Effect URP has no normal-map or metallic workflow. Use the mesh normal,
    // fully rough material defaults, and zero thickness so it cannot opt into SSS.
    output.normal = half4(encodedNormal, encodedNormal);
    output.material = half4(1.0h, 0.0h, 0.0h, 1.0h);
    output.reflection = half4(0.0h, 0.0h, 0.0h, 0.0h);
    output.classification = half4(0.0h, 0.0h, 0.0h, 0.0h);
    output.owner = half4(encodedOwner, 0.0h, 0.0h);
    output.emission = half4(0.0h, 0.0h, 0.0h, 1.0h);
    return output;
}

#endif
