#ifndef HO_EFFECT_VIEW_INCLUDED
#define HO_EFFECT_VIEW_INCLUDED
#include "effect_input.hlsl"
// Adapted from lilToon's MatCap view frame. MIT; see ThirdPartyNotices.md.
// Shared by layer coordinates and the independent MatCap / rim lighting effects.
float3 EffectViewNormalize(float3 value, float3 fallback)
{
    return dot(value,value) > 0.00000001 ? normalize(value) : fallback;
}
float3 EffectCameraDirection()
{
    #if defined(USING_STEREO_MATRICES)
        return EffectViewNormalize(unity_StereoMatrixV[0]._m20_m21_m22 + unity_StereoMatrixV[1]._m20_m21_m22,float3(0,0,-1));
    #else
        return UNITY_MATRIX_V._m20_m21_m22;
    #endif
}
float3 EffectViewDirection(float3 positionWS, float parallax)
{
    float3 cameraDirection = EffectCameraDirection();
    float3 view = EffectViewNormalize(_WorldSpaceCameraPos.xyz-positionWS,cameraDirection);
    #if defined(USING_STEREO_MATRICES)
        float3 center = (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1])*0.5;
        float3 head = EffectViewNormalize(center-positionWS,cameraDirection);
        return EffectViewNormalize(lerp(head,view,saturate(parallax)),cameraDirection);
    #else
        return view;
    #endif
}
// The deformed tangent carries UV orientation through skinning and mirroring.
float2 EffectViewUvOffset(float3 positionWS, float3 normalWS, float4 tangentWS, float2 amount)
{
    float3 tangent = tangentWS.xyz - normalWS * dot(tangentWS.xyz, normalWS);
    float lengthSquared = dot(tangent, tangent);
    if (lengthSquared <= 1e-8 || abs(tangentWS.w) < 0.5) return 0.0;
    tangent *= rsqrt(lengthSquared);
    float3 bitangent = cross(normalWS, tangent) * tangentWS.w;
    float3 view = unity_OrthoParams.w > 0.5 ? EffectCameraDirection() : EffectViewDirection(positionWS, 0.0);
    return amount * float2(dot(view, tangent), dot(view, bitangent));
}

// Centred [-1,1] coordinates, before a texture's independent transform.
float2 EffectMatCapCoordinates(EffectSurface s, float2 blendUV1, float cancelRoll, float perspective, float parallax)
{
    float3 view = EffectViewDirection(s.positionWS,parallax);
    view = unity_OrthoParams.w < 0.5 && perspective > 0.5 ? view : EffectCameraDirection();
    float3 up = cancelRoll > 0.5 ? float3(0,1,0) : UNITY_MATRIX_V._m10_m11_m12;
    float3 bitangent = up-view*dot(view,up);
    if(dot(bitangent,bitangent) < 0.00000001)
    {
        up = abs(view.z) < 0.99 ? float3(0,0,1) : float3(1,0,0);
        bitangent = up-view*dot(view,up);
    }
    bitangent = normalize(bitangent);
    float3 tangent = cross(view,bitangent);
    float2 uv = float2(dot(tangent,s.normalWS),dot(bitangent,s.normalWS));
    return lerp(uv,saturate(s.uv01.zw)*2-1,saturate(blendUV1));
}
#endif
