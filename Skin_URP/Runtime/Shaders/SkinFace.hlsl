#ifndef HOSHADER_SKIN_STYLIZED_FACE_INCLUDED
#define HOSHADER_SKIN_STYLIZED_FACE_INCLUDED

struct SkinFaceLighting
{
    float grade;
    float sdfGrade;
    float geometryBlend;
    float3 diffuseNormalWS;
};

#if defined(_SKIN_FACE_SDF)
UNITY_INSTANCING_BUFFER_START(SkinFaceFrame)
    UNITY_DEFINE_INSTANCED_PROP(float4, _SkinFaceHeadRight)
    UNITY_DEFINE_INSTANCED_PROP(float4, _SkinFaceHeadUp)
    UNITY_DEFINE_INSTANCED_PROP(float4, _SkinFaceHeadForward)
UNITY_INSTANCING_BUFFER_END(SkinFaceFrame)
#endif

SkinFaceLighting SkinEvaluateFace(float2 rawUv, float3 normalWS, float3 lightWS, float3 viewWS)
{
    SkinFaceLighting result = (SkinFaceLighting)0;
    result.grade = saturate(dot(normalWS, lightWS) * 0.5 + 0.5);
    result.geometryBlend = 1.0;
    result.diffuseNormalWS = normalWS;

#if defined(_SKIN_FACE_SDF)
    float4 headForward = UNITY_ACCESS_INSTANCED_PROP(SkinFaceFrame, _SkinFaceHeadForward);
    if (headForward.w < 0.5)
        return result;

    float3 headRight = UNITY_ACCESS_INSTANCED_PROP(SkinFaceFrame, _SkinFaceHeadRight).xyz;
    float3 headUp = UNITY_ACCESS_INSTANCED_PROP(SkinFaceFrame, _SkinFaceHeadUp).xyz;
    const float epsilon = 1.0 / 16384.0;
    float2 headLight = float2(dot(lightWS, headRight), dot(lightWS, headForward.xyz));
    float headLightLengthSquared = dot(headLight, headLight);
    if (headLightLengthSquared <= epsilon * epsilon)
        return result;

    bool useOriginalU = headLight.x > 0.0;
    float2 sampleUV = float2(useOriginalU ? rawUv.x : 1.0 - rawUv.x, rawUv.y);
    float3 sdf = SAMPLE_TEXTURE2D_LOD(_FaceSdfMap, sampler_LinearClamp, sampleUV, 0).rgb;
    float front = headLight.y * rsqrt(headLightLengthSquared + epsilon * epsilon);

    // Adapt the original camera wrap to the URP surface-to-camera direction.
    float2 lightXZ = lightWS.xz * rsqrt(dot(lightWS.xz, lightWS.xz) + epsilon * epsilon);
    float2 viewXZ = viewWS.xz * rsqrt(max(dot(viewWS.xz, viewWS.xz), epsilon * epsilon));
    float wrapWeight = saturate(-dot(lightXZ, viewXZ)) * saturate(-front);
    float wrappedFront = clamp(front + wrapWeight * 0.5 * (1.0 - front * front), -1.0, 1.0);
    float threshold = clamp(0.5 - 0.5 * wrappedFront, 0.001, 0.999);
    float lower = max(2.0 * threshold - 1.0, 0.0);
    float upper = min(2.0 * threshold, 1.0);
    float t = saturate((0.5 * (sdf.r + sdf.g) - lower) / (upper - lower));
    float sdfGrade = t * t * (3.0 - 2.0 * t) + max(0.5 * wrappedFront, 0.0);
    float geometryBlend = saturate(_FaceGeometryBlend);
    result.grade = saturate(lerp(sdfGrade, result.grade, geometryBlend));
    result.sdfGrade = saturate(sdfGrade);
    result.geometryBlend = geometryBlend;

    float lateralNormal = (useOriginalU ? 1.0 : -1.0) * (2.0 * sdf.b - 1.0);
    float3 sdfNormalWS = normalize(headRight * lateralNormal + headUp * epsilon
        + headForward.xyz * (1.0 - abs(lateralNormal)));
    float3 mixedNormalWS = lerp(sdfNormalWS, normalWS, geometryBlend);
    float mixedLengthSquared = dot(mixedNormalWS, mixedNormalWS);
    if (mixedLengthSquared > epsilon * epsilon)
        result.diffuseNormalWS = mixedNormalWS * rsqrt(mixedLengthSquared);
#endif

    return result;
}

#endif
