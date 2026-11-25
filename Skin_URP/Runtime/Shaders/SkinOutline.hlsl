#ifndef HOSHADER_SKIN_OUTLINE_INCLUDED
#define HOSHADER_SKIN_OUTLINE_INCLUDED

#include "SkinInput.hlsl"
#include "SkinHoTension.hlsl"

#if defined(_HO_GD_OUTLINE)
// GeometryData owns the high bits of RendererUserValue. The low bits remain the Ho owner.
struct SkinGDOutlineEntry
{
    uint offset;
    uint count;
    uint valid;
    uint reserved;
};

StructuredBuffer<SkinGDOutlineEntry> _HoGDOutlineEntries;
StructuredBuffer<float4> _HoGDOutlineValues;
uint _HoGDOutlineEntryCount;
float _HoGDOutlineAvailable;

bool SkinReadOutlineCorrection(uint vertexId, out float4 correction)
{
    correction = 0.0;
#if defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_USE_RENDERINGLAYER_ARRAY)
    return false;
#else
    uint slot = unity_RendererUserValue >> 16u;
    if (_HoGDOutlineAvailable < 0.5 || slot == 0u || slot >= _HoGDOutlineEntryCount)
        return false;

    SkinGDOutlineEntry entry = _HoGDOutlineEntries[slot];
    if (entry.valid == 0u || vertexId >= entry.count)
        return false;

    correction = _HoGDOutlineValues[entry.offset + vertexId];
    return true;
#endif
}
#endif

struct SkinOutlineAttributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 smoothNormalXY : TEXCOORD2;
#if defined(_HO_GD_OUTLINE) || defined(_HO_GD_TENSION)
    uint vertexId : SV_VertexID;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct SkinOutlineVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float eyeDepth : TEXCOORD2;
    nointerpolation uint owner : TEXCOORD3;
#if defined(_HO_GD_TENSION)
    float4 tension : TEXCOORD4;
#endif
    UNITY_VERTEX_OUTPUT_STEREO
};

float3 SkinOutlineDirectionOS(SkinOutlineAttributes input, out float widthScale)
{
    widthScale = 1.0;
    float3 normalOS = SafeNormalize(input.normalOS);
    float3 tangentOS = input.tangentOS.xyz - normalOS * dot(normalOS, input.tangentOS.xyz);
    if (dot(tangentOS, tangentOS) < 1e-8 || abs(input.tangentOS.w) < 0.5)
        return normalOS;

    float3 directionTS;
    if (_OutlineNormalSource > 1.5)
    {
#if defined(_HO_GD_OUTLINE)
        float4 correction;
        if (!SkinReadOutlineCorrection(input.vertexId, correction))
            return normalOS;

        widthScale = saturate(correction.a);
        // GeometryData preserves the legacy default-color sentinels.
        if (all(correction.rgb <= 0.0001) || all(correction.rgb >= 0.9999))
            return normalOS;

        directionTS = correction.rgb * 2.0 - 1.0;
        if (dot(directionTS, directionTS) < 1e-8)
            return normalOS;
#else
        return normalOS;
#endif
    }
    else if (_OutlineNormalSource > 0.5)
    {
        float2 xy = input.smoothNormalXY;
        directionTS = float3(xy, sqrt(saturate(1.0 - dot(xy, xy))));
    }
    else
        return normalOS;

    tangentOS = normalize(tangentOS);
    float3 bitangentOS = cross(normalOS, tangentOS) * sign(input.tangentOS.w);
    return mul(directionTS, float3x3(tangentOS, bitangentOS, normalOS));
}

SkinOutlineVaryings SkinOutlineVertex(SkinOutlineAttributes input)
{
    SkinOutlineVaryings output = (SkinOutlineVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    bool worldWidth = _OutlineWidthMode > 0.5;
    float width = worldWidth ? _OutlineWidthMeters : _OutlineWidth;
    if (_OutlineEnabled < 0.5 || width <= 0.0)
    {
        output.positionCS = float4(0.0, 0.0, 2.0, 1.0);
        return output;
    }

    float3 positionVS = TransformWorldToView(TransformObjectToWorld(input.positionOS));
    float4 positionCS = mul(UNITY_MATRIX_P, float4(positionVS, 1.0));
    output.positionCS = positionCS;
    output.uv = input.uv;
    output.normalWS = TransformObjectToWorldNormal(input.normalOS, false);
    output.eyeDepth = -positionVS.z;
    output.owner = unity_RendererUserValue & 0xFFFFu;
#if defined(_HO_GD_TENSION)
    if (_OutlineBaseColorWeight > 0.0)
        output.tension = SkinReadTension(input.vertexId);
#endif
    if (positionCS.w <= 1e-5 || output.eyeDepth < _ProjectionParams.y)
        return output;

    float2 mask = 1.0;
    if (_OutlineMaskStrength > 0.0)
    {
        float2 maskUV = TRANSFORM_TEX(input.uv, _OutlineMask);
        float2 sampled = SAMPLE_TEXTURE2D_LOD(_OutlineMask, sampler_OutlineMask, maskUV, 0).rg;
        mask = lerp(mask, saturate(sampled), saturate(_OutlineMaskStrength));
    }

    float widthScale;
    float3 normalOS = SkinOutlineDirectionOS(input, widthScale);
    float3 normalWS = TransformObjectToWorldNormal(normalOS);
    float3 directionVS = TransformWorldToViewDir(normalWS, false);
    width *= mask.r * widthScale;

    if (worldWidth)
    {
        positionVS += width * directionVS;
        positionCS = mul(UNITY_MATRIX_P, float4(positionVS, 1.0));
        output.positionCS = positionCS;
        output.eyeDepth = -positionVS.z;
        if (positionCS.w <= 1e-5 || output.eyeDepth < _ProjectionParams.y)
            return output;
    }

    float2 positionNDC = positionCS.xy / positionCS.w;
    if (!worldWidth)
    {
        // Differentiate the perspective divide, then apply the width in scaled render pixels.
        float4 directionCS = mul(UNITY_MATRIX_P, float4(directionVS, 0.0));
        float2 renderSize = max(GetScaledScreenParams().xy, 1.0);
        float2 projected = (directionCS.xy - positionNDC * directionCS.w) * renderSize;
        float2 unitDirection = projected * rsqrt(max(dot(projected, projected), 1e-8));
        positionNDC += unitDirection * (2.0 * width / renderSize);
    }

    // Positive bias pushes the shell away from the camera without moving its screen footprint.
    positionVS.z = min(positionVS.z - _OutlineDepthBias * mask.g, -_ProjectionParams.y);
    positionCS = mul(UNITY_MATRIX_P, float4(positionVS, 1.0));
    positionCS.xy = positionNDC * positionCS.w;
    output.positionCS = positionCS;
    output.eyeDepth = -positionVS.z;
    return output;
}

half4 SkinOutlineFragment(SkinOutlineVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    SkinClipCoverage(input.uv);
    half3 tint = 1.0h;
    UNITY_BRANCH if (_OutlineBaseColorWeight > 0.0)
    {
        half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(input.uv, _BaseMap)).rgb
            * _BaseColor.rgb;
#if defined(_HO_GD_TENSION)
        albedo = SkinTensionAlbedo(albedo, input.uv, input.tension);
#endif
        tint = lerp(tint, albedo, saturate(_OutlineBaseColorWeight));
    }
    return half4(_OutlineColor.rgb * tint, 1.0h);
}

struct SkinOutlineGeometryOutput
{
    float4 normalDepth : SV_Target0;
    float4 ownerWeightCoverage : SV_Target1;
};

SkinOutlineGeometryOutput SkinOutlineGeometryFragment(SkinOutlineVaryings input)
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    SkinClipCoverage(input.uv);
    float2 owner = float2(input.owner >> 8u, input.owner & 0xFFu) / 255.0;
    float mask = SAMPLE_TEXTURE2D(_HoSemanticMask, sampler_HoSemanticMask, TRANSFORM_TEX(input.uv, _BaseMap)).r;
    SkinOutlineGeometryOutput output;
    output.normalDepth = float4(SafeNormalize(input.normalWS) * 0.5 + 0.5, input.eyeDepth);
    output.ownerWeightCoverage = float4(owner, saturate(_HoSemanticWeight) * saturate(mask), 1.0);
    return output;
}

#endif
