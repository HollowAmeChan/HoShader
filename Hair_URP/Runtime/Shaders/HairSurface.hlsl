#ifndef HOSHADER_HAIR_SURFACE_INCLUDED
#define HOSHADER_HAIR_SURFACE_INCLUDED

#include "HairInput.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

TEXTURE2D(_BumpMap);
SAMPLER(sampler_BumpMap);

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
    float3 facedNormal = normal * (_FlipNormal > 0.5h ? faceSign : 1.0h);
    frame.meshNormalWS = facedNormal;
    frame.normalWS = facedNormal;
    if (dot(tangent, tangent) < 1e-8 || abs(input.tangentWS.w) < 0.5)
        return frame;

    tangent = normalize(tangent);
    float handedness = sign(input.tangentWS.w);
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
