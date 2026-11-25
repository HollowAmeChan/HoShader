#ifndef HOSHADER_ENDFIELD_SPEC_RAMP_INCLUDED
#define HOSHADER_ENDFIELD_SPEC_RAMP_INCLUDED

// CharacterNPR native664/ref111, Rossi Cloth03 PS1c713293230ca0d6.
// Mode is an unclamped source material scalar, independent of RS enable.
float2 EndfieldClothSpecRampUV(float ndfU, float roughnessV, float normalView, float mode)
{
    precise float difference = mad(normalView, normalView, -ndfU);
    precise float selected = mad(mode, difference, ndfU);
    return float2(selected, roughnessV);
}

float2 EndfieldClothSpecRampQuery(float ndf, float alpha, float roughness, float metallic,
    float normalView, float mode)
{
    precise float shiftedAlphaSquared = mad(alpha, alpha, asfloat(0x38d1b717u));
    precise float inverseWidth = 1.0 / shiftedAlphaSquared;
    precise float ndfU = ndf / inverseWidth;
    precise float nonMetal = 1.0 - metallic;
    precise float roughnessV = roughness * nonMetal;
    return EndfieldClothSpecRampUV(ndfU, roughnessV, normalView, mode);
}

float3 EndfieldClothSpecRampEnvironmentF0(float3 baseF0, float3 sampledRamp, float mode)
{
    // Retain the original two MADs. Subtracting baseF0 from an already
    // rounded direct-specular F0*RS changes this cutpoint.
    precise float3 difference = mad(baseF0, sampledRamp, -baseF0);
    precise float3 selected = mad(mode, difference, baseF0);
    return selected;
}

#endif
