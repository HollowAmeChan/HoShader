#ifndef HOSHADER_ENDFIELD_CHARACTER_ATLAS_CASTER_INCLUDED
#define HOSHADER_ENDFIELD_CHARACTER_ATLAS_CASTER_INCLUDED
#include "EndfieldGeometry.hlsl"
// Explicit GPU clip matrix. The role route derives it from the captured
// world-to-shadow contract, preserving the original tile and depth interval.
// Current SkinnedMeshRenderer deformation and the formal alpha test are reused.
float4x4 _EndfieldCharacterAtlasGpuVP;
EndfieldVaryings EndfieldCharacterAtlasVertex(EndfieldAttributes input)
{
    EndfieldVaryings output = EndfieldVertex(input);
    output.positionCS = mul(_EndfieldCharacterAtlasGpuVP,float4(output.positionWS,1));
    return output;
}
#endif
