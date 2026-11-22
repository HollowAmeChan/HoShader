#ifndef HOSHADER_ENDFIELD_CHARACTER_ATLAS_CASTER_INCLUDED
#define HOSHADER_ENDFIELD_CHARACTER_ATLAS_CASTER_INCLUDED
#include "EndfieldGeometry.hlsl"
// Explicit GPU clip matrix. The role route derives it from the captured
// world-to-shadow contract, preserving the original tile and depth interval.
// Current SkinnedMeshRenderer deformation is reused.
float4x4 _EndfieldCharacterAtlasGpuVP;
EndfieldVaryings EndfieldCharacterAtlasVertex(EndfieldAttributes input)
{
    EndfieldVaryings output = EndfieldVertex(input);
    output.positionCS = mul(_EndfieldCharacterAtlasGpuVP,float4(output.positionWS,1));
    return output;
}

half4 EndfieldCharacterAtlasFragment(EndfieldVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    if (_AtlasCasterDitherAlpha > 0.5)
    {
        // October CharacterNPR ShadowCaster 1908, Yvonne capture 2 draw 22.
        // The dither is evaluated at this atlas pixel's SV_Position.xy.
        float opacity = ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_BaseMap, sampler_LinearRepeat, input.uv).a;
        float coverage = sqrt(opacity * _BaseColor.a);
        float noise = frac(frac(dot(input.positionCS.xy,
            float2(0.0671105608344078, 0.005837149918079376))) * 52.98291778564453);
        clip(coverage - (coverage >= 0.0 ? noise : -noise));
    }
    else if (_AtlasCasterCutout > 0.5)
    {
        // Native ShadowCaster PS 044b75548e7c9fd7, Lifeng draws 17-19 and 25-26.
        float opacity = ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_BaseMap, sampler_LinearRepeat, input.uv).a;
        clip(mad(opacity, _BaseColor.a, -_Cutoff));
    }
    else
    {
        EndfieldClip(input.uv);
    }
    return 0;
}
#endif
