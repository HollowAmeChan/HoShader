#ifndef HOSHADER_ENDFIELD_VFX_COLOR_ADJUSTMENT_INCLUDED
#define HOSHADER_ENDFIELD_VFX_COLOR_ADJUSTMENT_INCLUDED

// CharacterNPR PS168c2bd7f2a0ccdb original2254..2276. This tail uses
// post-lighting RGB and signed view dot shading-normal, before exposure.
float3 EndfieldVfxColorAdjustment(float3 color,float signedNoV,float4 adjustment,
    float2 rim,float4 blend,float3 rimColor)
{
    if(!(0.5<adjustment.x))return color;
    precise float grey=dot(color,float3(asfloat(0x3e59c6edu),asfloat(0x3f371437u),asfloat(0x3d93d07du)));
    precise float3 difference=-grey+color;
    precise float3 saturated=mad(adjustment.z,difference,grey);
    precise float3 centered=saturated+(-0.5);
    precise float3 contrasted=mad(adjustment.w,centered,0.5);
    precise float3 bright=contrasted*adjustment.y;
    precise float3 blendDifference=mad(-contrasted,adjustment.y,blend.rgb);
    precise float3 adjusted=mad(blend.a,blendDifference,bright);
    precise float edge=1.0-rim.x;
    precise float nv=saturate(signedNoV);
    precise float grazing=-nv+1.0;
    precise float denominator=-edge+1.0;
    precise float numerator=-edge+grazing;
    precise float inverse=1.0/denominator;
    precise float t=saturate(numerator*inverse);
    precise float curve=mad(t,-2.0,3.0);
    precise float squared=t*t;
    precise float weight=squared*curve;
    precise float3 tint=weight*rimColor;
    return mad(tint,rim.y,adjusted);
}
#endif
