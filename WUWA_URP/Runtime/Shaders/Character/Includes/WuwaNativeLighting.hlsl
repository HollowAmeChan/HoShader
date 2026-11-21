#ifndef HOSHADER_WUWA_NATIVE_LIGHTING_INCLUDED
#define HOSHADER_WUWA_NATIVE_LIGHTING_INCLUDED

// The captured world mesh conversion is Unity=(-UE.x, UE.z, UE.y)*0.01.
// Directions/normals use the same orthogonal basis change without unit scaling.
float3 WuwaUnityToNativeDirection(float3 value)
{
    return float3(-value.x, value.z, value.y);
}

float3 WuwaNativeToUnityDirection(float3 value)
{
    return float3(-value.x, value.z, value.y);
}

float3 WuwaUnityToNativePosition(float3 value)
{
    return WuwaUnityToNativeDirection(value) * 100.0;
}

float3 WuwaNativeToUnityPosition(float3 value)
{
    return WuwaNativeToUnityDirection(value) * 0.01;
}

float WuwaNativeLightingSmooth(float value)
{
    float t = saturate(value);
    return t * t * (3.0 - 2.0 * t);
}

// Body Up: modeRegister=112. Hair/Face/Eye use their corresponding material
// register from their exact writer, not the Unity scene's main light.
// Captured lighting[23]=(-.819152,-.5735765,0,1),
// lighting[42]=(-.5792279,-.4055798,.7071068,1).
float3 WuwaNativeMaterialLight(float4 materialCB[192], float4 lightingCB[64],
    int modeRegister)
{
    float blend = materialCB[modeRegister].x >= 0.5
        ? materialCB[modeRegister].z : 0.0;
    float3 direction = lerp(lightingCB[42].xyz, lightingCB[23].xyz, blend);
    return direction * rsqrt(max(dot(direction, direction), 1e-20));
}

// Eye packs the light mode and blend into separate registers.
float3 WuwaNativeEyeMaterialLight(float4 materialCB[192], float4 lightingCB[64])
{
    float blend = materialCB[133].z >= 0.5 ? materialCB[134].x : 0.0;
    float3 direction = lerp(lightingCB[42].xyz, lightingCB[23].xyz, blend);
    return direction * rsqrt(max(dot(direction, direction), 1e-20));
}

// Exact active toon-12 consumer algebra from fullbody PS 5da634325e406e1a,
// lines 319-413,515,648-659, with captured cb1[290].xy=0 and no local lights.
// nativeColor is MRT3 RGB. subsurfaceColor is the decoded value B=(MRT2.rgb)^2;
// the recovered material helpers already return B before the writer's sqrt.
// Pass that field directly in Forward. Squaring it again darkens B to B^2.
// B is the material's subsurface/ramp color, not the diffuse MainTex.
// encodedShadow is MRT1.z, already containing material shadow and solid factor.
// shadowMask represents t5.r^2*t5.b^2 (captured preview t5 is white).
// materialAOWeight is the decoded high nibble of MRT6.w /255; captured=0.
// screenRim is the separate depth-dependent contribution at native lines516-643.
// Exposure and MRT0 emission are handled by the caller, outside this function.
float3 WuwaEvaluateNativeToonLighting(float3 nativeColor, float3 subsurfaceColor,
    float encodedShadow, float screenAO, float materialAOWeight,
    float shadowMask, float3 screenRim)
{
    const float3 environmentColor = float3(0.300000012, 0.405086040, 0.5);
    const float3 directColor = float3(1.0, 1.0, 1.0);

    float lowShadow = WuwaNativeLightingSmooth(encodedShadow * 2.0);
    float highShadow = WuwaNativeLightingSmooth((encodedShadow - 0.5) * 2.0);
    float mask = shadowMask;
    float lightMask = (mask - 1.0) * 0.649999976 + 1.0;
    float aoDelta = (screenAO - 1.0) * materialAOWeight;
    float responseScale = lerp(aoDelta * 0.600000024 + 1.0,
        aoDelta * 0.800000012 + 1.0, lightMask);

    // Preserve the native cubic instead of replacing it by 1. Its rounded
    // coefficients retain a small color-dependent residual even when AO=1.
    float3 curve0 = nativeColor * 2.04040003 - 0.332399994;
    float3 curve1 = nativeColor * -4.79510021 + 0.641700029;
    float3 curve2 = nativeColor * 2.75519991 + 0.690299988;
    float3 responseCurve = ((curve0 * responseScale + curve1)
        * responseScale + curve2) * responseScale;
    responseCurve = max(responseCurve, responseScale);

    float3 environment = responseCurve * environmentColor * nativeColor
        * (lowShadow * 0.300000012 + 0.699999988);
    float3 subsurface = lerp(environmentColor * 0.200000003,
        directColor * 0.5, lightMask) * nativeColor * subsurfaceColor;
    float3 lit = directColor * nativeColor
        * lerp(nativeColor, 1.0, responseScale);
    float3 responseA = lerp(environment + subsurface, lit, highShadow);
    float3 responseB = environment + (lit - environment)
        * (highShadow * 0.400000006) + subsurface;
    return max(0.0, lerp(responseB, responseA, lightMask) + screenRim);
}

#endif
