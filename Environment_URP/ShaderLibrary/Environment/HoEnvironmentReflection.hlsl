#ifndef HO_SHARED_ENVIRONMENT_REFLECTION_INCLUDED
#define HO_SHARED_ENVIRONMENT_REFLECTION_INCLUDED
// Probe blending, atlas sampling, box projection and rotation adapted from URP 17.3
// GlobalIllumination.hlsl, Copyright (c) 2020 Unity Technologies ApS.
// Licensed under the Unity Companion License for Unity-dependent projects:
// https://unity.com/legal/licenses/unity-companion-license
// The Unity portions are provided AS IS, without warranties or conditions of any kind.
// Cube sources share one trilinear clamp sampler to keep tension/alpha/probe variants
// within the desktop sampler budget. Black probes are valid,
// and never trigger a brightness-based fallback.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/GlobalIllumination.hlsl"
TEXTURECUBE(_EnvironmentCube);
half3 HoCustomEnvironmentCube(half3 direction, half perceptualRoughness)
{
    half mip=PerceptualRoughnessToMipmapLevel(perceptualRoughness);
    half4 encoded=SAMPLE_TEXTURECUBE_LOD(_EnvironmentCube,sampler_TrilinearClamp,direction,mip);
    return DecodeHDREnvironment(encoded,_EnvironmentCube_HDR)*_EnvironmentCubeColor.rgb;
}
float HoEnvironmentProbeWeight(float3 positionWS,float4 boxMin,float4 boxMax)
{
    // Native non-blended renderers can leave unused probe bounds at zero.
    // A degenerate volume is not a local probe; avoid 0/0 poisoning the fallback weight.
    // Unity binds +/-infinite bounds for its default sky cube, with weight one.
    // That binding is the environment fallback, not a local reflection probe.
    if (any(abs(boxMin.xyz) > 1e20) || any(abs(boxMax.xyz) > 1e20)
        || any(boxMax.xyz <= boxMin.xyz)) return 0.0;
    if (boxMax.w <= 1e-6)
        return all(positionWS >= boxMin.xyz) && all(positionWS <= boxMax.xyz) ? 1.0 : 0.0;
    return CalculateProbeWeight(positionWS,boxMin,boxMax);
}
half3 HoProbeRadiance(half3 reflectVector, float3 positionWS, half perceptualRoughness, float2 normalizedScreenSpaceUV, bool customFallback)
{
    half3 irradiance = half3(0.0h, 0.0h, 0.0h);
    half mip = PerceptualRoughnessToMipmapLevel(perceptualRoughness);
#if USE_CLUSTER_LIGHT_LOOP && CLUSTER_HAS_REFLECTION_PROBES
    float totalWeight = 0.0f;
    uint probeIndex;
    ClusterIterator it = ClusterInit(normalizedScreenSpaceUV, positionWS, 1);
    [loop] while (ClusterNext(it, probeIndex) && totalWeight < 0.99f)
    {
        probeIndex -= URP_FP_PROBES_BEGIN;

#if defined(REFLECTION_PROBE_ROTATION)
        // We need to rotated positionWS such that we can assume the influence volumes to be axis aligned
        // when calculating the weight and box projection.
        float3 probeCenterPosWS = GetReflectionProbeCenter(urp_ReflProbes_BoxMin[probeIndex], urp_ReflProbes_BoxMax[probeIndex]);
        float3 rotPosWS = GetRotatedPoint(probeCenterPosWS, urp_ReflProbes_Rotation[probeIndex], positionWS);
#else
        float3 rotPosWS = positionWS;
#endif
        float weight = customFallback
            ? HoEnvironmentProbeWeight(rotPosWS, urp_ReflProbes_BoxMin[probeIndex], urp_ReflProbes_BoxMax[probeIndex])
            : CalculateProbeWeight(rotPosWS, urp_ReflProbes_BoxMin[probeIndex], urp_ReflProbes_BoxMax[probeIndex]);
        weight = min(weight, 1.0f - totalWeight);

        half3 sampleVector = reflectVector;
        if (_REFLECTION_PROBE_BOX_PROJECTION)
        {
            #if defined(REFLECTION_PROBE_ROTATION)
            sampleVector = BoxProjectedCubemapDirection(urp_ReflProbes_Rotation[probeIndex], reflectVector, rotPosWS, urp_ReflProbes_ProbePosition[probeIndex], urp_ReflProbes_BoxMin[probeIndex], urp_ReflProbes_BoxMax[probeIndex]);
            #else
            sampleVector = BoxProjectedCubemapDirection(reflectVector, rotPosWS, urp_ReflProbes_ProbePosition[probeIndex], urp_ReflProbes_BoxMin[probeIndex], urp_ReflProbes_BoxMax[probeIndex]);
            #endif
        }

        uint maxMip = (uint)abs(urp_ReflProbes_ProbePosition[probeIndex].w) - 1;
        half probeMip = min(mip, maxMip);
        float2 uv = saturate(PackNormalOctQuadEncode(sampleVector) * 0.5 + 0.5);

        float mip0 = floor(probeMip);
        float mip1 = mip0 + 1;
        float mipBlend = probeMip - mip0;
        float4 scaleOffset0 = urp_ReflProbes_MipScaleOffset[probeIndex * 7 + (uint)mip0];
        float4 scaleOffset1 = urp_ReflProbes_MipScaleOffset[probeIndex * 7 + (uint)mip1];

        half3 irradiance0 = half4(SAMPLE_TEXTURE2D_LOD(urp_ReflProbes_Atlas, sampler_LinearClamp, uv * scaleOffset0.xy + scaleOffset0.zw, 0.0)).rgb;
        half3 irradiance1 = half4(SAMPLE_TEXTURE2D_LOD(urp_ReflProbes_Atlas, sampler_LinearClamp, uv * scaleOffset1.xy + scaleOffset1.zw, 0.0)).rgb;
        irradiance += weight * lerp(irradiance0, irradiance1, mipBlend);
        totalWeight += weight;
    }
#else
#if defined(REFLECTION_PROBE_ROTATION)
    // We need to rotated positionWS such that we can assume the influence volumes to be axis aligned
    // when calculating the weight and box projection.
    float3 probeCenterPosWS0 = GetReflectionProbeCenter(unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax);
    float3 rotPosWS0 = GetRotatedPoint(probeCenterPosWS0, unity_SpecCube0_Rotation, positionWS);
    float3 probeCenterPosWS1 = GetReflectionProbeCenter(unity_SpecCube1_BoxMin, unity_SpecCube1_BoxMax);
    float3 rotPosWS1 = GetRotatedPoint(probeCenterPosWS1, unity_SpecCube1_Rotation, positionWS);
#else
    float3 rotPosWS0 = positionWS;
    float3 rotPosWS1 = positionWS;
#endif

    half probe0Volume = CalculateProbeVolumeSqrMagnitude(unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax);
    half probe1Volume = CalculateProbeVolumeSqrMagnitude(unity_SpecCube1_BoxMin, unity_SpecCube1_BoxMax);

    half volumeDiff = probe0Volume - probe1Volume;
    float importanceSign = unity_SpecCube1_BoxMin.w;

    // A probe is dominant if its importance is higher
    // Or have equal importance but smaller volume
    bool probe0Dominant = importanceSign > 0.0f || (importanceSign == 0.0f && volumeDiff < -0.0001h);
    bool probe1Dominant = importanceSign < 0.0f || (importanceSign == 0.0f && volumeDiff > 0.0001h);

    float desiredWeightProbe0 = customFallback
        ? HoEnvironmentProbeWeight(rotPosWS0, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax)
        : CalculateProbeWeight(rotPosWS0, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax);
    float desiredWeightProbe1 = customFallback
        ? HoEnvironmentProbeWeight(rotPosWS1, unity_SpecCube1_BoxMin, unity_SpecCube1_BoxMax)
        : CalculateProbeWeight(rotPosWS1, unity_SpecCube1_BoxMin, unity_SpecCube1_BoxMax);

    // Subject the probes weight if the other probe is dominant
    float weightProbe0 = probe1Dominant ? min(desiredWeightProbe0, 1.0f - desiredWeightProbe1) : desiredWeightProbe0;
    float weightProbe1 = probe0Dominant ? min(desiredWeightProbe1, 1.0f - desiredWeightProbe0) : desiredWeightProbe1;

    float totalWeight = weightProbe0 + weightProbe1;

    // If either probe 0 or probe 1 is dominant the sum of weights is guaranteed to be 1.
    // If neither is dominant this is not guaranteed - only normalize weights if totalweight exceeds 1.
    weightProbe0 /= max(totalWeight, 1.0f);
    weightProbe1 /= max(totalWeight, 1.0f);

    // Sample the first reflection probe
    if (weightProbe0 > 0.01f)
    {
        half3 reflectVector0 = reflectVector;
        if (_REFLECTION_PROBE_BOX_PROJECTION)
        {
            #if defined(REFLECTION_PROBE_ROTATION)
            reflectVector0 = BoxProjectedCubemapDirection(unity_SpecCube0_Rotation, reflectVector, rotPosWS0, unity_SpecCube0_ProbePosition, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax);
            #else
            reflectVector0 = BoxProjectedCubemapDirection(reflectVector, rotPosWS0, unity_SpecCube0_ProbePosition, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax);
             #endif
         }

        half4 encodedIrradiance = half4(SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, sampler_TrilinearClamp, reflectVector0, mip));

        irradiance += weightProbe0 * DecodeHDREnvironment(encodedIrradiance, unity_SpecCube0_HDR);
    }

    // Sample the second reflection probe
    if (weightProbe1 > 0.01f)
    {
        half3 reflectVector1 = reflectVector;
        if (_REFLECTION_PROBE_BOX_PROJECTION)
        {
            #if defined(REFLECTION_PROBE_ROTATION)
            reflectVector1 = BoxProjectedCubemapDirection(unity_SpecCube1_Rotation, reflectVector, rotPosWS1, unity_SpecCube1_ProbePosition, unity_SpecCube1_BoxMin, unity_SpecCube1_BoxMax);
            #else
            reflectVector1 = BoxProjectedCubemapDirection(reflectVector, rotPosWS1, unity_SpecCube1_ProbePosition, unity_SpecCube1_BoxMin, unity_SpecCube1_BoxMax);
            #endif
        }
        half4 encodedIrradiance = half4(SAMPLE_TEXTURECUBE_LOD(unity_SpecCube1, sampler_TrilinearClamp, reflectVector1, mip));

        irradiance += weightProbe1 * DecodeHDREnvironment(encodedIrradiance, unity_SpecCube1_HDR);
    }
#endif

    // Use any remaining weight to blend to environment reflection cube map
    if (totalWeight < 0.99f)
    {
        half3 environment;
        if (customFallback) environment=HoCustomEnvironmentCube(reflectVector,perceptualRoughness);
        else
        {
            half4 encoded=SAMPLE_TEXTURECUBE_LOD(_GlossyEnvironmentCubeMap,sampler_TrilinearClamp,reflectVector,mip);
            environment=DecodeHDREnvironment(encoded,_GlossyEnvironmentCubeMap_HDR);
        }
        irradiance += (1.0f-totalWeight) * environment;
    }

    return irradiance;
}

half3 HoSceneEnvironmentReflection(half3 reflectVector, float3 positionWS, half perceptualRoughness, half occlusion, float2 normalizedScreenSpaceUV)
{
    half3 irradiance;

#if !defined(_ENVIRONMENTREFLECTIONS_OFF)
    if (_REFLECTION_PROBE_BLENDING)
    {
        irradiance = HoProbeRadiance(reflectVector, positionWS, perceptualRoughness, normalizedScreenSpaceUV, false);
    }
    else
    {
        if (_REFLECTION_PROBE_BOX_PROJECTION)
        {
            #if defined(REFLECTION_PROBE_ROTATION)
            float3 probeCenterPosWS0 = unity_SpecCube0_BoxMin.xyz + (unity_SpecCube0_BoxMax.xyz - unity_SpecCube0_BoxMin.xyz) / 2;
            float3 rotPosWS0 = RotateVectorByQuat(unity_SpecCube0_Rotation, positionWS - probeCenterPosWS0) + probeCenterPosWS0;
            half3 rotReflectVector0 = RotateVectorByQuat(unity_SpecCube0_Rotation, reflectVector);
            float4 inverseRotation0 = -unity_SpecCube0_Rotation;
            inverseRotation0.w = -inverseRotation0.w;
            reflectVector = BoxProjectedCubemapDirection(rotReflectVector0, rotPosWS0, unity_SpecCube0_ProbePosition, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax);
            reflectVector = RotateVectorByQuat(inverseRotation0, reflectVector);
            #else
            reflectVector = BoxProjectedCubemapDirection(reflectVector, positionWS, unity_SpecCube0_ProbePosition, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax);
            #endif
        }
        half mip = PerceptualRoughnessToMipmapLevel(perceptualRoughness);
        half4 encodedIrradiance = half4(SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, sampler_TrilinearClamp, reflectVector, mip));

        irradiance = DecodeHDREnvironment(encodedIrradiance, unity_SpecCube0_HDR);
    }
#else // _ENVIRONMENTREFLECTIONS_OFF
    irradiance = _GlossyEnvironmentColor.rgb;
#endif // !_ENVIRONMENTREFLECTIONS_OFF

    return irradiance * occlusion;
}

half3 HoEnvironmentReflection(half3 direction,float3 positionWS,half roughness,half occlusion,float2 screenUV)
{
#if defined(_ENVIRONMENTREFLECTIONS_OFF)
    return _GlossyEnvironmentColor.rgb*occlusion;
#else
    // A missing custom texture never replaces the scene. Mode values add no keywords.
    if (_EnvironmentCubeMode < 0.5 || _HasEnvironmentCube < 0.5)
        return HoSceneEnvironmentReflection(direction,positionWS,roughness,occlusion,screenUV);
    if (_EnvironmentCubeMode > 1.5)
        return HoCustomEnvironmentCube(direction,roughness)*occlusion;
    return HoProbeRadiance(direction,positionWS,roughness,screenUV,true)*occlusion;
#endif
}
#endif
