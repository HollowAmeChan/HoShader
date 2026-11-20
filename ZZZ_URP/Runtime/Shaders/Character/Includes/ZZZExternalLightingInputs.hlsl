#ifndef HOSHADER_ZZZ_EXTERNAL_LIGHTING_INPUTS_INCLUDED
#define HOSHADER_ZZZ_EXTERNAL_LIGHTING_INPUTS_INCLUDED

// Reserved data boundary only. No renderer pass or global texture producer is installed.
// A consumer must check availableMask before interpreting any external field.
#define ZZZ_EXTERNAL_SHADOW_VALID 1u
#define ZZZ_EXTERNAL_INDIRECT_VALID 2u
#define ZZZ_EXTERNAL_ADDITIONAL_LIGHT_VALID 4u

struct ZZZExternalLightingInputs
{
    uint availableMask;
    float shadowVisibility;
    float3 indirectDiffuse;
    float3 additionalLight;
};

ZZZExternalLightingInputs ZZZCreateUnavailableExternalLighting()
{
    ZZZExternalLightingInputs value;
    value.availableMask = 0u;
    value.shadowVisibility = 1.0;
    value.indirectDiffuse = 0.0;
    value.additionalLight = 0.0;
    return value;
}

#endif
