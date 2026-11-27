#ifndef HO_SHARED_OUTLINE_HOOUTLINE_HLSL
#define HO_SHARED_OUTLINE_HOOUTLINE_HLSL

// Physical widths remain metres in material storage; GUI mm conversion is presentation only.
float2 HoOutlinePixelOffset(float2 direction, float widthPixels, float2 screenSize, float clipW)
{
    float lengthSquared=dot(direction,direction);
    return direction*rsqrt(max(lengthSquared,1e-8))*widthPixels*(2.0/max(screenSize,1.0))*clipW;
}
float3 HoOutlineTint(float3 tint, float3 map, float3 baseColor, float baseWeight)
{
    return tint*map*lerp(1.0,baseColor,saturate(baseWeight));
}

float3 HoOutlineDisplace(float3 positionWS,float3 directionWS,float widthMeters,float distanceScale)
{
    return positionWS+directionWS*max(widthMeters,0.0)*distanceScale;
}
#endif
