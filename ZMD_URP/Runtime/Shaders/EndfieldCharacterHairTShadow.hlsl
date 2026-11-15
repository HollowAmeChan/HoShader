#ifndef HOSHADER_ENDFIELD_CHARACTER_HAIRT_SHADOW_INCLUDED
#define HOSHADER_ENDFIELD_CHARACTER_HAIRT_SHADOW_INCLUDED
#include "EndfieldGeometry.hlsl"
#include "EndfieldCharacterShadowFilter.hlsl"
float2 EndfieldCharacterHairTShadowFragment(EndfieldVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    EndfieldClip(input.uv);
    float raw=EndfieldCurrentRoleVisibility(input.positionWS,normalize(input.normalWS),uint2(input.positionCS.xy));
    // HairT consumes strengthened role G, unlike opaque raw G. CP1.z is
    // deliberately not applied here; the existing HairT consumer applies it to R.
    return float2(1,mad(_EndfieldCharacterDirectionalStrength,raw-1,1));
}
#endif
