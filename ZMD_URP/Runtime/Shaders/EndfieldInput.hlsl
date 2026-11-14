#ifndef HOSHADER_ENDFIELD_INPUT_INCLUDED
#define HOSHADER_ENDFIELD_INPUT_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
TEXTURE2D(_PackedMap); SAMPLER(sampler_PackedMap);
TEXTURE2D(_DiffRampMap); SAMPLER(sampler_DiffRampMap);
TEXTURE2D(_SpecRampMap); SAMPLER(sampler_SpecRampMap);
TEXTURE2D(_SkinShadowLUT);
TEXTURE2D(_SDFLightmap); SAMPLER(sampler_SDFLightmap);
TEXTURE2D(_SDFMask); SAMPLER(sampler_SDFMask);
TEXTURE2D(_FaceHighlightMap); SAMPLER(sampler_FaceHighlightMap);
TEXTURE2D(_HairHighlightMap); SAMPLER(sampler_HairHighlightMap);
TEXTURE2D(_HairStrokeMap); SAMPLER(sampler_HairStrokeMap);
TEXTURE2D(_HairSpecularLUT); SAMPLER(sampler_HairSpecularLUT);
TEXTURE2D(_HairLineMap); SAMPLER(sampler_HairLineMap);
TEXTURE2D(_EyeMatcap); SAMPLER(sampler_EyeMatcap);
TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
TEXTURE2D(_MatcapMap); SAMPLER(sampler_MatcapMap);
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    float4 _HairLineMap_ST;
    half4 _BaseColor, _ShadowColor, _SpecColor, _EmissionColor, _RimColor, _HairSecondColor;
    float4 _HeadForward, _HeadRight, _HeadUp;
    half _MaterialType, _BumpScale, _NormalEncoding, _UsePackedMap;
    half _Metallic, _Roughness, _OcclusionStrength, _UseDiffRamp, _RampRow, _UseSpecRamp;
    half _ShadowThreshold, _ShadowSoftness, _ReceiveShadows, _IndirectIntensity, _DirectIntensity;
    half _FaceShadowSoftness, _FaceShadowOffset, _FaceGeometryBlend, _SpecularStrength, _Anisotropy, _AnisoShift;
    half _FaceHighlightRange, _FaceHighlightStrength;
    half _FaceSDFChannelMode, _FaceSDFGooCenter, _FaceSDFGooSharpness, _FaceSDFForwardSign;
    half _HairHighlightStrength, _HairStrokeScale, _HairAnisoDirection, _HairAnisoIntensity;
    half _HairSpecularLUTStrength, _HairLineAmount, _HairLineValue, _HairLineRange, _HairLineIntensity;
    half _EyeParallax, _EyeMatcapStrength, _EyeMatcapNormalScale, _EyeHighlightStrength, _EyeScatteringStrength, _EmissionStrength;
    half4 _EyeHighlightColor, _EyeScatteringColor;
    half _HairSecondShift, _HairSecondRoughness, _HairSecondStrength, _SpecRampStrength;
    half _SkinLutStrength, _SkinLutLayout, _SkinLutFlipY;
    half _RimPower, _RimStrength, _MatcapStrength, _Iridescence, _IridescencePower;
    half4 _MatcapColor, _SkinSSSColor;
    half _SkinSSSStrength, _SkinSSSRange, _ExternalSelfShadow, _ExternalScreenRim, _ExternalHairShadow, _ExternalGI;
    half _AlphaClip, _Cutoff, _Cull, _Surface, _SrcBlend, _DstBlend, _ZWrite, _DebugMode;
CBUFFER_END
// Opt-in producer contract. Never alias Ho buffers without an adapter: their identity/layout differ.
// x=self shadow, y=screen rim, z=hair shadow, w=GI. Set a bit ONLY with valid current-camera textures.
float4 _EndfieldExternalFlags;
TEXTURE2D_X(_EndfieldSelfShadowTexture);
TEXTURE2D_X(_EndfieldScreenRimTexture);
TEXTURE2D_X(_EndfieldHairShadowTexture);
TEXTURE2D_X(_EndfieldGITexture);
struct EndfieldAttributes
{
    float4 positionOS : POSITION;
    half3 normalOS : NORMAL;
    half4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct EndfieldVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    half3 normalWS : TEXCOORD1;
    half4 tangentWS : TEXCOORD2;
    float2 uv : TEXCOORD3;
    half fog : TEXCOORD4;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};
half3 EndfieldNormalTS(float2 uv)
{
    half4 raw = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv);
    if (_NormalEncoding < 0.5h) return UnpackNormalScale(raw, _BumpScale);
    half2 xy = (raw.rg * 2.0h - 1.0h) * _BumpScale;
    return half3(xy, sqrt(saturate(1.0h - dot(xy, xy))));
}
half3 EndfieldNormalWS(EndfieldVaryings input, float2 uv)
{
    half3 n = NormalizeNormalPerPixel(input.normalWS);
    half3 t = SafeNormalize(input.tangentWS.xyz);
    half3 b = cross(n, t) * input.tangentWS.w;
    return NormalizeNormalPerPixel(TransformTangentToWorld(EndfieldNormalTS(uv), half3x3(t,b,n)));
}
void EndfieldClip(float2 uv)
{
    if (_AlphaClip > 0.5h) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a - _Cutoff);
}
#endif
