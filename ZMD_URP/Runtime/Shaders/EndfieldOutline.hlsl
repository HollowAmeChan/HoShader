#ifndef HOSHADER_ENDFIELD_OUTLINE_INCLUDED
#define HOSHADER_ENDFIELD_OUTLINE_INCLUDED
#include "EndfieldInput.hlsl"
#if defined(ENDFIELD_NATIVE_OPAQUE_OUTLINE)
#define ENDFIELD_SCHEDULED_NATIVE_OUTLINE
#include "EndfieldOutlineOpaqueNative.hlsl"
#elif defined(ENDFIELD_LATE_HAIR_OUTLINE)
#define ENDFIELD_SCHEDULED_NATIVE_OUTLINE
#include "EndfieldOutlineNative.hlsl"
#endif

struct EndfieldOutlineAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 smoothNormalTS : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct EndfieldOutlineVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    #if defined(ENDFIELD_SCHEDULED_NATIVE_OUTLINE)
    float3 carrierWS : TEXCOORD1;
    float3 rawVSNormalWS : TEXCOORD2;
    float4 carrierMainClip : TEXCOORD3;
    #endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

EndfieldOutlineVaryings EndfieldOutlineVertex(EndfieldOutlineAttributes input)
{
    EndfieldOutlineVaryings output = (EndfieldOutlineVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    if (_OutlineNative > .5)
    {
        #if defined(ENDFIELD_SCHEDULED_NATIVE_OUTLINE)
        #if defined(ENDFIELD_NATIVE_OPAQUE_OUTLINE)
        if (!EndfieldOutlineOpaqueInputsReady() || _OutlineStrength <= 0.0) return output;
        #else
        if (!EndfieldOutlineNativeInputsReady() || _OutlineStrength <= 0.0) return output;
        #endif
        output.carrierWS=TransformObjectToWorld(input.positionOS.xyz);
        float3 normalWS=TransformObjectToWorldNormal(input.normalOS,false);
        normalWS=EndfieldOutlineNativeVertexNormalize(normalWS);
        float3 tangentWS=TransformObjectToWorldDir(input.tangentOS.xyz,false);
        tangentWS=EndfieldOutlineNativeVertexNormalize(tangentWS);
        output.uv=TRANSFORM_TEX(input.uv,_BaseMap);
        output.rawVSNormalWS=normalWS;
        output.carrierMainClip=mul(_EndfieldOutlineCameraNoJitterVP,float4(output.carrierWS,1));
        output.positionCS=EndfieldOutlineNativePosition(output.carrierWS,normalWS,
            float4(tangentWS,input.tangentOS.w*GetOddNegativeScale()),input.smoothNormalTS,output.uv);
        #endif
        // Native geometry has one dedicated scheduled draw. The ordinary
        // CharacterOutline pass cannot accidentally submit it a second time.
        return output;
    }

    VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    if (_OutlineStrength <= 0.0001h)
    {
        output.positionCS = float4(0, 0, 0, 0);
        return output;
    }

    half3 normalWS = SafeNormalize(normal.normalWS);
    if (_OutlineAverageNormal > 0.5h && dot(input.smoothNormalTS, input.smoothNormalTS) > 0.0001h)
    {
        half z = sqrt(saturate(1.0h - dot(input.smoothNormalTS, input.smoothNormalTS)));
        half3 bitangentWS = cross(normal.normalWS, normal.tangentWS) * input.tangentOS.w;
        normalWS = SafeNormalize(normal.tangentWS * input.smoothNormalTS.x +
            bitangentWS * input.smoothNormalTS.y + normal.normalWS * z);
    }

    float4 clipPosition = position.positionCS;
    float2 screenNormal = mul((float3x3)UNITY_MATRIX_VP, normalWS).xy;
    float screenNormalInvLength = rsqrt(dot(screenNormal, screenNormal) + 1e-8);
    float tanHalfFov = -1.0 / UNITY_MATRIX_P._m11;
    float halfFov = atan(abs(tanHalfFov));
    float width = (0.3926990 / max(halfFov, 0.001)) * _OutlineWidth;
    float distanceAttenuation = saturate(clipPosition.w * halfFov * 4.5837);
    float aspect = _ScreenParams.y / _ScreenParams.x;
    float2 offset = float2(
        distanceAttenuation * width * screenNormalInvLength * screenNormal.x * aspect * 0.005,
        distanceAttenuation * width * screenNormalInvLength * screenNormal.y * 0.005);
    float widthMask = 1.0;
    float zOffset = _OutlineOffsetZ;
    if (_OutlineMaskEnable > 0.5h)
    {
        half2 mask = SAMPLE_TEXTURE2D_LOD(_OutlineMask, sampler_OutlineMask,
            TRANSFORM_TEX(input.uv, _BaseMap), 0).rg;
        widthMask = mask.r;
        zOffset *= mask.g;
    }
    clipPosition.xy += offset * widthMask;
    clipPosition.z += (-0.1 * zOffset) / max(_ProjectionParams.z, 0.001);
    output.positionCS = clipPosition;
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    return output;
}

float4 EndfieldOutlineFragment(EndfieldOutlineVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    EndfieldClipOverlayFromSurface();
    #if defined(ENDFIELD_NATIVE_OPAQUE_OUTLINE)
    clip(_OutlineNative > .5 ? 1.0 : -1.0);
    return EndfieldOutlineOpaqueNativeFragment(input.carrierWS,input.rawVSNormalWS,
        input.carrierMainClip,input.uv,input.positionCS);
    #endif
    if (_OutlineNative > .5)
    {
        #if defined(ENDFIELD_LATE_HAIR_OUTLINE)
        return EndfieldOutlineNativeFragment(input.carrierWS,input.rawVSNormalWS,
            input.carrierMainClip,input.uv,input.positionCS);
        #else
        clip(-1.0);
        #endif
    }
    #if defined(ENDFIELD_LATE_HAIR_OUTLINE)
    bool nativeAlpha = _LateHairOutlineNativeAlpha > 0.5 && _Surface == 1.0;
    float4 baseSample = nativeAlpha
        ? ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_BaseMap, sampler_LinearRepeat, input.uv)
        : SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
    half4 base = baseSample * _BaseColor;
    // The captured outline uses a saturated dot of two copies of BaseMap.a * BaseColor.a.
    float alpha = nativeAlpha ? saturate(baseSample.a * _BaseColor.a * 2.0) : saturate(_OutlineStrength);
    #else
    half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
    half alpha = saturate(_OutlineStrength);
    #endif
    if (_AlphaClip > 0.5h) clip(base.a - _Cutoff);
    half3 scaled = base.rgb * _OutlineColorBrightness;
    half luminance = dot(scaled, half3(0.2126729h, 0.7152h, 0.072175h));
    half3 outline = luminance.xxx + _OutlineColorSaturation * (scaled - luminance.xxx);
    outline *= _OutlineColor.rgb;
    return half4(max(outline, 0), alpha);
}
#endif
