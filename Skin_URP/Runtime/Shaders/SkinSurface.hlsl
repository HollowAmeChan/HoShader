#ifndef HOSHADER_SKIN_SURFACE_INCLUDED
#define HOSHADER_SKIN_SURFACE_INCLUDED

#include "SkinInput.hlsl"
#include "SkinHoTension.hlsl"

struct SkinAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
#if defined(_HO_GD_TENSION)
    uint vertexId : SV_VertexID;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct SkinVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    half3 normalWS : TEXCOORD1;
    half4 tangentWS : TEXCOORD2;
    float2 uv : TEXCOORD3;
#if defined(_HO_GD_TENSION)
    float4 tension : TEXCOORD4;
#endif
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    half3 vertexLights : TEXCOORD5;
#endif
    half fogFactor : TEXCOORD6;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

SkinVaryings SkinVertex(SkinAttributes input)
{
    SkinVaryings output = (SkinVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs frame = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    output.positionCS = position.positionCS;
    output.positionWS = position.positionWS;
    output.normalWS = frame.normalWS;
    output.tangentWS = half4(frame.tangentWS, input.tangentOS.w * GetOddNegativeScale());
    output.uv = input.uv;
#if defined(_HO_GD_TENSION)
    output.tension = SkinReadTension(input.vertexId);
#endif
    return output;
}

struct SkinSurface
{
    float3 albedo;
    float3 emission;
    half3 normalWS;
    half3 geometricNormalWS;
    half smoothness;
    half reflectance;
    half ao;
};

half3 SkinNormalWS(SkinVaryings input, half3 geometricNormalWS)
{
    half3 tangentWS = input.tangentWS.xyz;
    tangentWS -= geometricNormalWS * dot(tangentWS, geometricNormalWS);
    float tangentLengthSquared = dot(tangentWS, tangentWS);
    if (tangentLengthSquared < 1e-6)
        return geometricNormalWS;

    tangentWS *= rsqrt(tangentLengthSquared);
    half3 bitangentWS = cross(geometricNormalWS, tangentWS) * input.tangentWS.w;
    half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap,
        TRANSFORM_TEX(input.uv, _BaseMap)), _BumpScale);
#if defined(_HO_GD_TENSION)
    normalTS = SkinTensionNormal(normalTS, input.uv, input.tension);
#endif
    return NormalizeNormalPerPixel(mul(normalTS, half3x3(tangentWS, bitangentWS, geometricNormalWS)));
}

SkinSurface SkinEvaluateSurface(SkinVaryings input, half facing)
{
    SkinClipCoverage(input.uv);
    SkinSurface surface;
    float2 surfaceUV = TRANSFORM_TEX(input.uv, _BaseMap);
    half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, surfaceUV);
    surface.albedo = baseSample.rgb * _BaseColor.rgb;
#if defined(_HO_GD_TENSION)
    surface.albedo = SkinTensionAlbedo(surface.albedo, input.uv, input.tension);
#endif
    half3 meshNormal = NormalizeNormalPerPixel(input.normalWS);
    surface.geometricNormalWS = meshNormal * facing;
    surface.normalWS = SkinNormalWS(input, meshNormal) * facing;
    surface.smoothness = _UseSmoothnessMap > 0.5
        ? HoPBRScalar(_Smoothness,SAMPLE_TEXTURE2D(_SmoothnessMap,sampler_SmoothnessMap,TRANSFORM_TEX(input.uv,_SmoothnessMap)).r,_SmoothnessMapScale,1.0)
        : saturate(_Smoothness);
    surface.emission = SkinEmission(input.uv,surface.albedo);
    surface.reflectance = 0.04h * clamp(_SpecularStrength, 0.0h, 2.0h);
    half ao = _OcclusionSource > 0.5 ? baseSample.a : SAMPLE_TEXTURE2D(_OcclusionMap,
        sampler_OcclusionMap, surfaceUV).r;
    surface.ao = HoAOUsesBaked(_AOSource) ? lerp(1.0h, saturate(ao), saturate(_OcclusionStrength)) : 1.0h;
    return surface;
}

#endif
