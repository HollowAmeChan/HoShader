#ifndef HO_SHARED_OUTLINE_HOOUTLINE_HLSL
#define HO_SHARED_OUTLINE_HOOUTLINE_HLSL

// Physical material/MPB lengths are millimetres. Pixel widths remain pixels.
float HoOutlineMillimetersToMeters(float value) { return value * 0.001; }
float2 HoOutlinePixelOffset(float2 direction, float widthPixels, float2 screenSize, float clipW)
{
    float lengthSquared=dot(direction,direction);
    return direction*rsqrt(max(lengthSquared,1e-8))*widthPixels*(2.0/max(screenSize,1.0))*clipW;
}
float3 HoOutlineTint(float3 tint, float3 map, float3 baseColor, float baseWeight)
{
    return tint*map*lerp(1.0,baseColor,saturate(baseWeight));
}

float3 HoOutlineDisplace(float3 positionWS,float3 directionWS,float widthMillimeters,float distanceScale)
{
    return positionWS+directionWS*HoOutlineMillimetersToMeters(max(widthMillimeters,0.0))*distanceScale;
}
#endif
