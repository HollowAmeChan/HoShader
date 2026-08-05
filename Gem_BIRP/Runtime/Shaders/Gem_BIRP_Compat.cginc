#ifndef HOSHADER_GEM_BIRP_COMPAT_INCLUDED
#define HOSHADER_GEM_BIRP_COMPAT_INCLUDED

#include "UnityCG.cginc"
#include "Lighting.cginc"
#include "AutoLight.cginc"
#include "UnityStandardUtils.cginc"

#ifndef CBUFFER_START
    #define CBUFFER_START(name) cbuffer name {
    #define CBUFFER_END };
#endif

#ifndef SAMPLE_TEXTURE2D
    #define SAMPLE_TEXTURE2D(textureName, samplerName, uv) tex2D(textureName, uv)
#endif

#ifndef UNITY_NEAR_CLIP_VALUE
    #define UNITY_NEAR_CLIP_VALUE 0.0
#endif

half3 UnpackNormalScale(half4 packedNormal, half scale)
{
    return UnpackScaleNormal(packedNormal, scale);
}

struct VertexPositionInputs
{
    float3 positionWS;
    float4 positionCS;
};

struct VertexNormalInputs
{
    float3 normalWS;
    float3 tangentWS;
    float3 bitangentWS;
};

struct Light
{
    half3 direction;
    half3 color;
    half distanceAttenuation;
    half shadowAttenuation;
};

float3 SafeNormalize(float3 value)
{
    return normalize(value + 1e-8);
}

float3 TransformObjectToWorld(float3 positionOS)
{
    return mul(unity_ObjectToWorld, float4(positionOS, 1.0)).xyz;
}

float3 TransformObjectToWorldNormal(float3 normalOS)
{
    return UnityObjectToWorldNormal(normalOS);
}

float3 TransformWorldToObjectDir(float3 directionWS, bool doNormalize)
{
    float3 directionOS = mul((float3x3)unity_WorldToObject, directionWS);
    return doNormalize ? SafeNormalize(directionOS) : directionOS;
}

float4 TransformWorldToHClip(float3 positionWS)
{
    return UnityWorldToClipPos(positionWS);
}

VertexPositionInputs GetVertexPositionInputs(float3 positionOS)
{
    VertexPositionInputs result;
    result.positionWS = TransformObjectToWorld(positionOS);
    result.positionCS = UnityObjectToClipPos(float4(positionOS, 1.0));
    return result;
}

float GetOddNegativeScale()
{
    return unity_WorldTransformParams.w;
}

VertexNormalInputs GetVertexNormalInputs(float3 normalOS, float4 tangentOS)
{
    VertexNormalInputs result;
    result.normalWS = SafeNormalize(TransformObjectToWorldNormal(normalOS));
    result.tangentWS = SafeNormalize(mul((float3x3)unity_ObjectToWorld, tangentOS.xyz));
    result.bitangentWS = SafeNormalize(cross(result.normalWS, result.tangentWS) * tangentOS.w * GetOddNegativeScale());
    return result;
}

float3 GetWorldSpaceViewDir(float3 positionWS)
{
    return _WorldSpaceCameraPos - positionWS;
}

float3 GetCameraPositionWS()
{
    return _WorldSpaceCameraPos;
}

float2 GetNormalizedScreenSpaceUV(float4 positionCS)
{
    float4 screenPosition = ComputeScreenPos(positionCS);
    return screenPosition.xy / max(screenPosition.w, 1e-5);
}

half3 SampleSH(half3 normalWS)
{
    return ShadeSH9(half4(normalWS, 1.0h));
}

float4 TransformWorldToShadowCoord(float3 positionWS)
{
    // The BIRP adapter passes world position through this URP-compatible slot.
    return float4(positionWS, 1.0);
}

float3 ApplyShadowBias(float3 positionWS, float3 normalWS, float3 lightDirectionWS)
{
    return positionWS + normalWS * 0.005 - lightDirectionWS * 0.005;
}

half GemBIRPSampleMainShadow(float3 positionWS)
{
    #if defined(SHADOWS_SCREEN)
        #if defined(UNITY_NO_SCREENSPACE_SHADOWS)
            float4 shadowCoord = mul(unity_WorldToShadow[0], float4(positionWS, 1.0));
        #else
            float4 shadowCoord = ComputeScreenPos(UnityWorldToClipPos(positionWS));
        #endif
        return unitySampleShadow(shadowCoord);
    #else
        return 1.0h;
    #endif
}

Light GetMainLight()
{
    Light result;
    bool directional = abs(_WorldSpaceLightPos0.w) < 0.5;
    float3 lightVector = directional ? _WorldSpaceLightPos0.xyz : (_WorldSpaceLightPos0.xyz - _WorldSpaceCameraPos);
    result.direction = SafeNormalize(lightVector);
    result.color = _LightColor0.rgb;
    result.distanceAttenuation = 1.0h;
    result.shadowAttenuation = 1.0h;
    return result;
}

Light GetMainLight(float4 shadowPositionWS)
{
    Light result;
    float3 positionWS = shadowPositionWS.xyz;
    bool directional = abs(_WorldSpaceLightPos0.w) < 0.5;
    float3 lightVector = directional ? _WorldSpaceLightPos0.xyz : (_WorldSpaceLightPos0.xyz - positionWS);
    result.direction = SafeNormalize(lightVector);
    result.color = _LightColor0.rgb;
    result.distanceAttenuation = 1.0h;
    result.shadowAttenuation = GemBIRPSampleMainShadow(positionWS);
    return result;
}

uint GetAdditionalLightsCount()
{
    #if defined(VERTEXLIGHT_ON)
        return 4u;
    #else
        return 0u;
    #endif
}

Light GetAdditionalLight(uint lightIndex, float3 positionWS)
{
    Light result = (Light)0;
    #if defined(VERTEXLIGHT_ON)
        float3 lightPosition = float3(
            unity_4LightPosX0[lightIndex],
            unity_4LightPosY0[lightIndex],
            unity_4LightPosZ0[lightIndex]);
        float3 lightVector = lightPosition - positionWS;
        float distanceSquared = max(dot(lightVector, lightVector), 0.0001);
        result.direction = SafeNormalize(lightVector);
        result.distanceAttenuation = rcp(1.0h + distanceSquared * unity_4LightAtten0[lightIndex]);
        result.color = unity_LightColor[lightIndex].rgb;
        result.shadowAttenuation = 1.0h;
    #endif
    return result;
}

half3 GlossyEnvironmentReflection(
    float3 reflectionDirection,
    float3 positionWS,
    half perceptualRoughness,
    half occlusion,
    float2 screenUV)
{
    // BIRP has no URP probe atlas or probe blending API. Use the active probe.
    half reflectionMip = saturate(perceptualRoughness) * 6.0h;
    half4 encoded = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, reflectionDirection, reflectionMip);
    return DecodeHDR(encoded, unity_SpecCube0_HDR) * occlusion;
}

#endif
