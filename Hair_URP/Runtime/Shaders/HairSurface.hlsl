#ifndef HOSHADER_HAIR_SURFACE_INCLUDED
#define HOSHADER_HAIR_SURFACE_INCLUDED

#include "HairInput.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

TEXTURE2D(_BumpMap);
SAMPLER(sampler_BumpMap);
TEXTURE2D(_HairTangentCorrectionMap);

struct HairSurfaceAttributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct HairSurfaceVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3 normalWS : TEXCOORD2;
    half4 tangentWS : TEXCOORD3;
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    half3 vertexLights : TEXCOORD4;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

HairSurfaceVaryings HairSurfaceVertex(HairSurfaceAttributes input)
{
    HairSurfaceVaryings output = (HairSurfaceVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs position = GetVertexPositionInputs(input.positionOS);
    output.positionCS = position.positionCS;
    output.positionWS = position.positionWS;
    output.uv = input.uv;
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz, false),
                            input.tangentOS.w * GetOddNegativeScale());
    return output;
}

struct HairSurfaceFrame
{
    half3 meshNormalWS;
    half3 normalWS;
    float3 tangentWS;
    float3 bitangentWS;
};

HairSurfaceFrame GetHairSurfaceFrame(HairSurfaceVaryings input, half faceSign)
{
    HairSurfaceFrame frame = (HairSurfaceFrame)0;
    half4 packedNormal = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, TRANSFORM_TEX(input.uv, _BumpMap));
    float3 normal = normalize(input.normalWS);
    float3 tangent = input.tangentWS.xyz - normal * dot(normal, input.tangentWS.xyz);
    float3 facedNormal = normal * faceSign;
    frame.meshNormalWS = facedNormal;
    frame.normalWS = facedNormal;
    if (dot(tangent, tangent) < 1e-8 || abs(input.tangentWS.w) < 0.5)
        return frame;

    tangent = normalize(tangent);
    float handedness = sign(input.tangentWS.w);
    [branch] if (_UseHairTangentCorrection > 0.5h)
    {
        float3 correction = SAMPLE_TEXTURE2D_LOD(_HairTangentCorrectionMap, sampler_PointClamp, input.uv, 0).rgb;
        float2 rotation = correction.rg * 2.0 - 1.0;
        float rotationLengthSq = dot(rotation, rotation);
        // Reject the default white, unbaked black, and samples outside the quantized unit circle.
        if (rotationLengthSq >= 0.98 && rotationLengthSq <= 1.02 && (correction.b <= 0.02 || correction.b >= 0.98))
        {
            // UNorm8 cannot encode 0.5 exactly. Keep an authored identity rotation exact.
            if (rotation.x < 1.0 || abs(rotation.y) > 1.0 / 255.0 + 1e-6)
            {
                rotation *= rsqrt(rotationLengthSq);
                float3 bitangent = cross(normal, tangent) * handedness;
                tangent = normalize(tangent * rotation.x + bitangent * rotation.y);
            }
            handedness *= correction.b < 0.5 ? -1.0 : 1.0;
        }
    }

    // Rotate in the unflipped frame so the back face keeps the same corrected T.
    frame.tangentWS = tangent;
    frame.bitangentWS = cross(facedNormal, tangent) * handedness;
    half3 normalTS = UnpackNormalScale(packedNormal, _BumpScale);
    half3x3 tangentToWorld = half3x3(frame.tangentWS, frame.bitangentWS, facedNormal);
    frame.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));
    return frame;
}

half3 GetHairNormalWS(HairSurfaceVaryings input, half faceSign)
{
    return GetHairSurfaceFrame(input, faceSign).normalWS;
}

#endif
