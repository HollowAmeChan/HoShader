#ifndef HO_ENVIRONMENT_URP_PLANAR_PROBE_INCLUDED
#define HO_ENVIRONMENT_URP_PLANAR_PROBE_INCLUDED

// The probe scheduler binds these inputs on the selected renderer/material slot for this camera.
TEXTURE2D(_HoPLRCapture);
float _HoPLRCaptureValid;
float4x4 _HoPLRCaptureVP;
float _HoPLRMaxMip;
float4 _HoPLRPlanePosition;
float4 _HoPLRPlaneRight;
float4 _HoPLRPlaneUp;
float4 _HoPLRPlaneForward;
float4 _HoPLRInfluenceExtents;
float _HoPLRProjectOnProbePlane;
half4 _HoPLRReflectionTint;
float4 _HoPLRReflectionResponse;
float4 _HoPLRReflectionDistance;

half3 EnvironmentSamplePlanarProbe(InputData input, float3 meshNormalWS, half smoothness,
    half perceptualRoughness, out half weight)
{
    weight = 0.0h;
    UNITY_BRANCH
    if (_HoPLRCaptureValid < 0.5 || _HoPLRReflectionResponse.x <= 0.0)
        return 0.0h;

    half minimumSmoothness = saturate(_HoPLRReflectionResponse.y);
    half smoothnessWeight = minimumSmoothness >= 1.0h ? step(1.0h, smoothness)
        : saturate((smoothness - minimumSmoothness) / (1.0h - minimumSmoothness));
    if (smoothnessWeight <= 0.0h)
        return 0.0h;

    float3 planeOffset = input.positionWS - _HoPLRPlanePosition.xyz;
    float signedHeight = dot(planeOffset, _HoPLRPlaneUp.xyz);
    float3 planeLocal = abs(float3(dot(planeOffset, _HoPLRPlaneRight.xyz), signedHeight,
        dot(planeOffset, _HoPLRPlaneForward.xyz)));
    float3 influence = planeLocal / max(_HoPLRInfluenceExtents.xyz, 0.0001);
    if (any(influence > 1.0))
        return 0.0h;

    half normalAlignment = abs(dot(NormalizeNormalPerPixel(meshNormalWS), _HoPLRPlaneUp.xyz));
    half planeWeight = (1.0h - smoothstep(0.8h, 1.0h, influence.y)) * smoothstep(0.7h, 0.95h, normalAlignment);
    if (planeWeight <= 0.0h)
        return 0.0h;

    float3 samplePosition = input.positionWS;
    if (_HoPLRProjectOnProbePlane > 0.5)
    {
        float3 viewRay = GetWorldSpaceViewDir(input.positionWS);
        float rayNormal = dot(viewRay, _HoPLRPlaneUp.xyz);
        if (abs(rayNormal) > 0.0001)
            samplePosition -= viewRay * (signedHeight / rayNormal);
    }

    float4 projected = mul(_HoPLRCaptureVP, float4(samplePosition, 1.0));
    if (projected.w <= 0.00001)
        return 0.0h;

    float2 uv = projected.xy / projected.w * 0.5 + 0.5;
#if UNITY_UV_STARTS_AT_TOP
    uv.y = 1.0 - uv.y;
#endif
    if (_HoPLRReflectionResponse.w > 0.5)
        uv.y = 1.0 - uv.y;
    if (any(uv < 0.0) || any(uv > 1.0))
        return 0.0h;

    float2 distanceToEdge = min(uv, 1.0 - uv);
    half edgeWeight = _HoPLRReflectionResponse.z > 0.0
        ? saturate(min(distanceToEdge.x, distanceToEdge.y) * _HoPLRReflectionResponse.z) : 1.0h;
    half distanceWeight = 1.0h;
    if (_HoPLRReflectionDistance.y > _HoPLRReflectionDistance.x)
    {
        float distanceToCamera = distance(_WorldSpaceCameraPos, input.positionWS);
        distanceWeight = 1.0 - smoothstep(_HoPLRReflectionDistance.x, _HoPLRReflectionDistance.y, distanceToCamera);
    }

    weight = saturate(_HoPLRReflectionResponse.x * _HoPLRReflectionTint.a *
        smoothnessWeight * edgeWeight * distanceWeight) * planeWeight;
    UNITY_BRANCH
    if (weight <= 0.0h)
        return 0.0h;

    float mip = perceptualRoughness * _HoPLRMaxMip;
    half3 radiance = SAMPLE_TEXTURE2D_LOD(_HoPLRCapture, sampler_LinearClamp, uv, mip).rgb;
    return radiance * _HoPLRReflectionTint.rgb;
}

#endif
