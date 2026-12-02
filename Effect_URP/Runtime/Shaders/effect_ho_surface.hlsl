#ifndef HO_EFFECT_SURFACE_INCLUDED
#define HO_EFFECT_SURFACE_INCLUDED

#include "effect_forward.hlsl"

float2 EffectHoSurfaceOctEncode(float3 normalWS)
{
    return HoSurfaceOctEncode(normalWS);
}

float2 EffectHoSurfaceOwnerEncode(uint partId)
{
    return HoSurfaceOwnerEncode(partId);
}

struct EffectHoSurfaceBufferOutput
{
    half4 color : SV_Target0;
    half4 normal : SV_Target1;
    half4 material : SV_Target2;
#if defined(HO_GEOMETRY_SURFACE_UNIFIED)
    float4 reflection : SV_Target3;
#else
    half4 reflection : SV_Target3;
#endif
    half4 classification : SV_Target4;
#if defined(HO_GEOMETRY_SURFACE_UNIFIED)
    half4 emission : SV_Target5;
    half4 geometry : SV_Target6;
#else
    half4 owner : SV_Target5;
    half4 emission : SV_Target6;
#endif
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
#if defined(HO_GEOMETRY_SURFACE_UNIFIED)
    output.reflection.r = round(saturate(output.reflection.r) * 255.0) / 255.0;
    output.reflection.gb = encodedOwner;
    output.reflection.a = input.pos.z;
    output.geometry = half4(HoBufferNormalRGBEncode(surface.normalWS), -TransformWorldToView(input.positionWS).z);
#else
    output.owner = half4(encodedOwner, 0.0h, 0.0h);
#endif
    output.emission = half4(0.0h, 0.0h, 0.0h, 1.0h);
    return output;
}

#endif
