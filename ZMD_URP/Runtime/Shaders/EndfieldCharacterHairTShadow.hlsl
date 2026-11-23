#ifndef HOSHADER_ENDFIELD_CHARACTER_HAIRT_SHADOW_INCLUDED
#define HOSHADER_ENDFIELD_CHARACTER_HAIRT_SHADOW_INCLUDED
#include "EndfieldGeometry.hlsl"
#include "EndfieldCharacterShadowFilter.hlsl"
float2 EndfieldCharacterHairTShadowFragment(EndfieldVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    EndfieldClip(input.uv);
    #if defined(_CHARACTER_FUR)
    // Receiver coverage is the same live shell as the transparent color pass.
    float coverage = EndfieldFurCoverage(input.uv, input.uv1.x, input.normalWS,
        GetWorldSpaceNormalizeViewDir(input.positionWS));
    clip(coverage - 0.003);
    #endif
    float raw=EndfieldCurrentRoleVisibility(input.positionWS,normalize(input.normalWS),uint2(input.positionCS.xy));
    // HairT consumes strengthened role G, unlike opaque raw G. CP1.z is
    // deliberately not applied here; the existing HairT consumer applies it to R.
    return float2(1,mad(_EndfieldCharacterDirectionalStrength,raw-1,1));
}
#endif
