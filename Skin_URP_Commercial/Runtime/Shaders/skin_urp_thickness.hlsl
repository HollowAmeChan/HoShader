#ifndef HOSHADER_SKIN_THICKNESS_INCLUDED
#define HOSHADER_SKIN_THICKNESS_INCLUDED

// Provider contract only. Base shader does not sample thickness or add transmission.
// Validity is independent of values: a valid zero thickness is not "missing data".
struct SkinThicknessInput
{
    float thicknessMeters;   // >= 0, meaningful only when hasMetricThickness is true.
    half thinness;           // Artist weight: 0 = thick/no transmission, 1 = thin.
    half valid;
    half hasMetricThickness;
};

SkinThicknessInput SkinNoThickness()
{
    return (SkinThicknessInput)0;
}

SkinThicknessInput SkinMakeThinness(half thinness)
{
    SkinThicknessInput input = SkinNoThickness();
    input.thinness = saturate(thinness);
    input.valid = 1.0h;
    return input;
}

SkinThicknessInput SkinMakeMetricThickness(float thicknessMeters, half thinness)
{
    SkinThicknessInput input = SkinMakeThinness(thinness);
    input.thicknessMeters = max(thicknessMeters, 0.0);
    input.hasMetricThickness = 1.0h;
    return input;
}

// A separately compiled adapter can override this macro before including the core.
// Its provider must return SkinThicknessInput and match the visible surface/UV/stereo eye.
// A renderer feature alone does not activate this hook; the shader adapter is also required.
#ifndef HO_SKIN_THICKNESS_SAMPLE
    #define HO_SKIN_THICKNESS_SAMPLE(positionWS, normalWS, uv, screenUV) SkinNoThickness()
#endif

#endif
