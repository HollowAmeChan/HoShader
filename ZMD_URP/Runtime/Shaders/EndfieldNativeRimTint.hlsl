#ifndef HOSHADER_ENDFIELD_NATIVE_RIM_TINT_INCLUDED
#define HOSHADER_ENDFIELD_NATIVE_RIM_TINT_INCLUDED

float EndfieldNativeRimTintEnergy(float metallic)
{
    precise float energy=mad(-metallic,asfloat(0x3f75c28fu),asfloat(0x3f75c28fu));
    return energy;
}
float3 EndfieldNativeRimTintOffset(float3 prelight,float energy,float midpoint)
{
    // Preserve the original prelight and energy operands. Subtracting from
    // an already rounded diffuse product loses this first MAD cutpoint.
    precise float3 sourceOffset=mad(prelight,energy,-midpoint);
    return sourceOffset;
}
float3 EndfieldNativeRimTintApply(float3 sourceOffset,float strength,float midpoint)
{
    precise float3 tint=mad(strength,sourceOffset,midpoint);
    return tint;
}
#endif
