#ifndef HOSHADER_EYE_INPUT_INCLUDED
#define HOSHADER_EYE_INPUT_INCLUDED
#include "../../ShaderLibrary/AO/HoAmbientOcclusion.hlsl"
#include "../../ShaderLibrary/PBR/HoSurfacePBR.hlsl"
#include "../../ShaderLibrary/Emission/HoEmission.hlsl"
#include "../../ShaderLibrary/Outline/HoOutline.hlsl"
#include "../../ShaderLibrary/Specular/HoSpecular.hlsl"

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);
TEXTURE2D(_CoverageMap);
SAMPLER(sampler_CoverageMap);
TEXTURE2D(_EmissionMap);
SAMPLER(sampler_EmissionMap);
TEXTURE2D(_BumpMap);
SAMPLER(sampler_BumpMap);
TEXTURE2D(_OcclusionMap);
SAMPLER(sampler_OcclusionMap);
TEXTURE2D(_SmoothnessMap);
SAMPLER(sampler_SmoothnessMap);
TEXTURE2D(_RealtimeAOMask);
SAMPLER(sampler_RealtimeAOMask);
TEXTURE2D(_ShadowStrengthMask);
TEXTURE2D(_ShadowReceiveMask);
TEXTURE2D(_ShadowColorTex);
TEXTURE2D(_Shadow2ndColorTex);
TEXTURE2D(_Shadow3rdColorTex);

CBUFFER_START(UnityPerMaterial)
    float _EnvironmentCubeMode;
    float _HasEnvironmentCube;
    float4 _EnvironmentCubeColor;
    float4 _EnvironmentCube_HDR;
    float _UseEnvironmentLighting;
    float _UseSpecular;
    float4 _BaseMap_ST;
    float4 _BaseColor;
    float4 _EmissionMap_ST;
    float4 _EmissionColor;
    float _UseEmission;
    float _EmissionMainStrength;
    float4 _ShadowTint;
    float _SurfaceMode;
    float _Cutoff;
    float _TransparentAlphaFloor;
    float _AlphaToMask;
    float _BumpScale;
    float _Smoothness;
    float4 _SmoothnessMap_ST;
    float _SmoothnessMapScale;
    float _UseSmoothnessMap;
    float _AlphaSource;
    float _AOSource;
    float _OcclusionStrength;
    float _RealtimeAOStrength;
    float _RealtimeAOContrast;
    float _RealtimeAOLevel;
    float _MainLightStrength;
    float _ReceiveShadows;
    float _EnvironmentDiffuse;
    float _EnvironmentReflection;
    float _SpecularStrength;
    float _AlphaToCoverage;
    float _TransparentZWrite;
    float _HoCharacterCaptureOpacity;
    float _CastShadows;
    float _Cull;
    float _QueueOffset;
    float _DstBlend;
    float _ZWrite;
    float _StencilComp;
    float _ShadowMode;
    #include "../../ShaderLibrary/Shadow/HoThreeBandShadowParameters.hlsl"
    float _AdditionalLightStrength;
    float _AdditionalLightSaturation;
    float _AdditionalLightSpecular;
    float _AdditionalLightLimit;
CBUFFER_END

struct EyeAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct EyeVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    half3 normalWS : TEXCOORD1;
    half4 tangentWS : TEXCOORD2;
    float2 uv : TEXCOORD3;
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    half3 vertexLights : TEXCOORD4;
#endif
    half fogFactor : TEXCOORD5;
    float2 rawUV : TEXCOORD6;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

EyeVaryings EyeVertex(EyeAttributes input)
{
    EyeVaryings output = (EyeVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs frame = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    output.positionCS = position.positionCS;
    output.positionWS = position.positionWS;
    output.normalWS = frame.normalWS;
    output.tangentWS = half4(frame.tangentWS, input.tangentOS.w * GetOddNegativeScale());
    output.rawUV = input.uv;
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    return output;
}

half EyeCoverage(float2 uv)
{
    [branch] if (_AlphaSource > 0.5)
        return saturate(SAMPLE_TEXTURE2D(_CoverageMap, sampler_CoverageMap, uv).r * _BaseColor.a);
    return saturate(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a);
}

void EyeClipSolidCoverage(float2 uv)
{
    // Solid passes do not publish optical transparency as geometry or object coverage.
    if (_SurfaceMode >= 1.5)
        clip(-1.0);
    if (_SurfaceMode >= 0.5)
        clip(EyeCoverage(uv) - _Cutoff);
}

half EyeDisplayAlpha(float2 uv, bool alphaToCoverage)
{
    if (_SurfaceMode < 0.5)
        return 1.0h;

    half coverage = EyeCoverage(uv);
    if (_SurfaceMode >= 1.5)
    {
        clip(coverage - max(_TransparentAlphaFloor, 0.0001));
        return coverage;
    }

    clip(coverage - _Cutoff);
    if (alphaToCoverage && _AlphaToMask > 0.5)
        return saturate((coverage - _Cutoff) / max(fwidth(coverage), 0.001h) + 0.5h);
    return 1.0h;
}

half3 EyeNormalWS(EyeVaryings input, half3 geometricNormalWS)
{
    half3 tangentWS = input.tangentWS.xyz;
    tangentWS -= geometricNormalWS * dot(tangentWS, geometricNormalWS);
    float lengthSquared = dot(tangentWS, tangentWS);
    if (lengthSquared < 1e-6)
        return geometricNormalWS;

    tangentWS *= rsqrt(lengthSquared);
    half3 bitangentWS = cross(geometricNormalWS, tangentWS) * input.tangentWS.w;
    half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
    return NormalizeNormalPerPixel(mul(normalTS, half3x3(tangentWS, bitangentWS, geometricNormalWS)));
}

float EyeSmoothness(float2 rawUV)
{
    return _UseSmoothnessMap > 0.5
        ? HoPBRScalar(_Smoothness,SAMPLE_TEXTURE2D(_SmoothnessMap,sampler_SmoothnessMap,TRANSFORM_TEX(rawUV,_SmoothnessMap)).r,_SmoothnessMapScale,1.0)
        : saturate(_Smoothness);
}

float3 EyeEmission(float2 rawUV,float3 albedo)
{
    if (_UseEmission < 0.5) return 0.0;
    float4 value=SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, TRANSFORM_TEX(rawUV,_EmissionMap))*_EmissionColor;
    return HoEmission(value.rgb*value.a,1.0,albedo,_EmissionMainStrength,_UseEmission);
}

#endif
