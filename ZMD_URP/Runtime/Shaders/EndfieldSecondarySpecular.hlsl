#ifndef HOSHADER_ENDFIELD_SECONDARY_SPECULAR_INCLUDED
#define HOSHADER_ENDFIELD_SECONDARY_SPECULAR_INCLUDED

// Resource-free original CP8/9 AutoRim and Face CP14/15 consumers. These are
// independent of punctual NPR type3, main GGX and CP13.w. The caller supplies
// source cut points, current camera/depth and source-qualified CP values.
float EndfieldSecondarySmooth(float value)
{
    return (value * value) * mad(value, -2.0, 3.0);
}

float3 EndfieldSecondaryAutoRimDirection(float2 cp9Direction, float cp15Mode,
    float3 cameraRight, float3 cameraUp, float3 cameraBackward)
{
    float3 worldDirection = float3(cp9Direction, 0.0);
    float3 cameraDirection = cameraRight * cp9Direction.x
        + cameraUp * cp9Direction.y;
    float3 direction = mad(cp15Mode, cameraDirection - worldDirection, worldDirection);
    // The source uses ONE cross here. Punctual Rim's double-cross direction
    // is a different operation. A parallel/zero frame is not silently repaired.
    float3 perpendicular = cross(cameraBackward, direction);
    return perpendicular * rsqrt(dot(perpendicular, perpendicular));
}

float EndfieldSecondaryAutoRimViewGate(float3 viewDirection,
    float3 materialLightNormal, float cp9Width)
{
    float edge = 1.0 - abs(dot(viewDirection, materialLightNormal));
    float low = mad(cp9Width, -0.6000000238418579, 0.800000011920929);
    float high = mad(cp9Width, -0.3999999761581421, 0.8999999761581421);
    float value = saturate((1.0 / (high - low)) * (edge - low));
    return EndfieldSecondarySmooth(value);
}

float EndfieldSecondaryFaceAutoRimGate(float3 viewDirection,
    float3 materialLightNormal, float3 cameraBackward, float3 rimDirection,
    float cameraForwardXZ, float cmmAlpha, float cp9Width)
{
    float cameraEdge = saturate((abs(cameraForwardXZ) - 0.8999999761581421)
        * 9.999998092651367);
    float cameraGate = EndfieldSecondarySmooth(cameraEdge);
    float viewGate = cameraGate * EndfieldSecondaryAutoRimViewGate(
        viewDirection, materialLightNormal, cp9Width);
    float widthBlend = saturate(mad(cp9Width, 10.0, -3.0));
    float behind = dot(cameraBackward, rimDirection) < -0.009999999776482582 ? 1.0 : 0.0;
    return mad(widthBlend, max(cameraGate, behind) * cmmAlpha - viewGate, viewGate);
}

float3 EndfieldSecondaryAutoRimColor(float4 cp8, float4 cp9,
    float3 materialLightNormal, float3 rimDirection,
    float3 sourcePaletteRadialDirection, float materialAO, float screenShadowG,
    float familyViewOrDepthGate, float3 nativeDiffuseColor)
{
    float eligibility = min(screenShadowG, min(materialAO,
        saturate(dot(sourcePaletteRadialDirection, rimDirection) + 1.0)));
    float normalLight = saturate(dot(rimDirection, materialLightNormal));
    float3 tint = mad(cp9.z, nativeDiffuseColor - 0.25, 0.25);
    // No main specular multiplier, extra CP0 light factor, alpha premultiply,
    // punctual shadow, or material specular F0 belongs to this product.
    return (eligibility * ((familyViewOrDepthGate * cp8.rgb) * cp8.w))
        * (normalLight * tint);
}

float3 EndfieldSecondaryFaceAutoRimColor(float4 cp8, float4 cp9,
    float cp16FaceSuppression, float cmmGreen,
    float3 materialLightNormal, float3 rimDirection,
    float3 sourcePaletteRadialDirection, float materialAO, float screenShadowG,
    float faceViewGate, float3 nativeDiffuseColor)
{
    float suppression = mad(-cp16FaceSuppression, 1.0 - cmmGreen, 1.0);
    return EndfieldSecondaryAutoRimColor(cp8, cp9, materialLightNormal,
        rimDirection, sourcePaletteRadialDirection, materialAO, screenShadowG,
        faceViewGate, nativeDiffuseColor) * suppression;
}

float EndfieldSecondaryFaceRimGate(float cp15DirectionZ,
    float sourceMainDirectionSdfRedGreenSum, float cmmGreen)
{
    float halfDirection = 0.5 * cp15DirectionZ;
    float threshold = clamp(mad(-cp15DirectionZ, 0.5, 0.5),
        0.0010000000474974513, 0.9990000128746033);
    float low = max(threshold - (1.0 - threshold), 0.0);
    float high = min(threshold + threshold, 1.0);
    float value = saturate(mad(sourceMainDirectionSdfRedGreenSum, 0.5, -low)
        * (1.0 / (high - low)));
    float signedSdf = abs(-EndfieldSecondarySmooth(value)
        - ceil(halfDirection) * halfDirection);
    float rim = saturate(mad(signedSdf, 2.0, -0.5));
    return (1.0 - cmmGreen) * EndfieldSecondarySmooth(rim);
}

float3 EndfieldSecondaryFaceRimColor(float4 cp14, float sourceFaceRimGate,
    float3 nativeDiffuseColor)
{
    return nativeDiffuseColor * ((sourceFaceRimGate * cp14.rgb) * cp14.w);
}

float2 EndfieldSecondaryHairAutoRimDepthUV(float2 screenUV,
    float2 diffuseNormalViewXY, float4 nativeScreenParams, float cp9Width)
{
    float inverseLength = rsqrt(dot(diffuseNormalViewXY, diffuseNormalViewXY));
    float2 direction = diffuseNormalViewXY * inverseLength;
    direction.x = (nativeScreenParams.y / nativeScreenParams.x) * direction.x;
    float2 shifted = mad(direction * cp9Width, 0.006000000052154064, screenUV);
    return min(2.0 - nativeScreenParams.zw, max(nativeScreenParams.zw - 1.0, shifted));
}

float EndfieldSecondaryHairAutoRimDepthGate(float sampledLinearEyeDepth,
    float fragmentLinearEyeDepth)
{
    float value = saturate(((sampledLinearEyeDepth - fragmentLinearEyeDepth)
        - 0.10000000149011612) * 10.0);
    return EndfieldSecondarySmooth(value);
}

#endif
