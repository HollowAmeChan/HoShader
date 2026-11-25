#ifndef HOSHADER_ENDFIELD_CLEAR_COAT_CORE_INCLUDED
#define HOSHADER_ENDFIELD_CLEAR_COAT_CORE_INCLUDED

float EndfieldClearCoatAlpha(float smoothness)
{
    // Selected Yvonne PS9c7e7b7df24d3228 original430..432.
    precise float roughness=1.0-smoothness;
    precise float squared=roughness*roughness;
    return max(squared,0.0078125);
}

float EndfieldClearCoatNdf(float rawNormalHalf,float alphaSquared)
{
    // Original1616..1623. Keep the two MADs and source equal-value
    // selection; no NoH clamp, expanded denominator or added epsilon.
    precise float delta=mad(rawNormalHalf,alphaSquared,-rawNormalHalf);
    precise float denominator=mad(delta,rawNormalHalf,1.0);
    precise float squared=denominator*denominator;
    precise float divided=alphaSquared/squared;
    return squared!=alphaSquared?divided:1.0;
}
#endif
