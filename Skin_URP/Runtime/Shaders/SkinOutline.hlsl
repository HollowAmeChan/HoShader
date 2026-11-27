#ifndef HOSHADER_SKIN_OUTLINE_INCLUDED
#define HOSHADER_SKIN_OUTLINE_INCLUDED
#include "../../ShaderLibrary/HoPass/Encoding/HoBufferEncoding.hlsl"

#include "SkinInput.hlsl"
#include "SkinHoTension.hlsl"
SAMPLER(sampler_OutlineLinearRepeat);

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
    float4 color : COLOR;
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
    float3 fogPositionWS : TEXCOORD6;
    nointerpolation uint owner : TEXCOORD3;
    float outlineWidth : TEXCOORD5;
#if defined(_HO_GD_TENSION)
    float4 tension : TEXCOORD4;
#endif
    UNITY_VERTEX_OUTPUT_STEREO
};

// Object-unit mode shares the material contract with Cloth/Hair, while keeping
// its implementation local and preserving Skin's existing pixel/meter modes.
float3 SkinObjectOutlineDirectionOS(SkinOutlineAttributes input, out float weight)
{
    float3 normalOS = input.normalOS;
    float4 correction = input.color;
    uint source = (uint)round(_OutlineVertexR2Width);
    weight = 1.0;
    if (source == 3u)
    {
#if defined(_HO_GD_OUTLINE)
        source = SkinReadOutlineCorrection(input.vertexId, correction) ? 2u : 0u;
#else
        source = 0u;
#endif
    }
    if (source == 1u) weight = correction.r;
    if (source == 2u)
    {
        weight = correction.a;
        if (!all(correction.rgb <= 0.0001) && !all(correction.rgb >= 0.9999))
        {
            float3 bitangentOS = SafeNormalize(cross(input.normalOS, input.tangentOS.xyz))
                * (input.tangentOS.w * length(input.normalOS));
            float3 decoded = correction.rgb * 2.0 - 1.0;
            normalOS = decoded.x * input.tangentOS.xyz + decoded.y * bitangentOS + decoded.z * input.normalOS;
        }
    }
    return normalOS;
}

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

    bool objectWidth = _OutlineWidthMode > 1.5;
    bool worldWidth = _OutlineWidthMode > 0.5 && !objectWidth;
    float width = worldWidth ? HoOutlineMillimetersToMeters(_OutlineWidthMillimeters) : _OutlineWidth;
    bool biasOnly = objectWidth && _OutlineDeleteMesh < 0.5 && _OutlineZBias != 0.0;
    if (_OutlineEnabled < 0.5 || (width <= 0.0 && !biasOnly))
    {
        output.positionCS = float4(0.0, 0.0, 2.0, 1.0);
        return output;
    }

    float3 positionOS = input.positionOS;
    output.outlineWidth = width;
    if (objectWidth)
    {
        float weight;
        float3 directionOS = SkinObjectOutlineDirectionOS(input, weight);
        float2 sourceUV = TRANSFORM_TEX(input.uv, _BaseMap);
        output.outlineWidth *= weight * SAMPLE_TEXTURE2D_LOD(_OutlineWidthMask, sampler_OutlineLinearRepeat, sourceUV, 0).r;
        float distanceToCamera = length(_WorldSpaceCameraPos.xyz - TransformObjectToWorld(positionOS));
        positionOS += directionOS * (HoOutlineMillimetersToMeters(output.outlineWidth) * lerp(1.0, saturate(distanceToCamera), _OutlineFixWidth));
        float biasMask = SAMPLE_TEXTURE2D_LOD(_OutlineZBiasMask, sampler_OutlineLinearRepeat, sourceUV, 0).r;
        float3 viewOS = unity_OrthoParams.w == 0.0
            ? TransformWorldToObject(_WorldSpaceCameraPos.xyz) - positionOS
            : mul((float3x3)UNITY_MATRIX_I_M, UNITY_MATRIX_V._m20_m21_m22);
        positionOS -= SafeNormalize(viewOS) * (HoOutlineMillimetersToMeters(_OutlineZBias) * biasMask);
    }
    float3 positionVS = TransformWorldToView(TransformObjectToWorld(positionOS));
    float4 positionCS = mul(UNITY_MATRIX_P, float4(positionVS, 1.0));
    output.positionCS = positionCS;
    output.uv = input.uv;
    output.normalWS = TransformObjectToWorldNormal(input.normalOS, false);
    output.eyeDepth = -positionVS.z;
    output.fogPositionWS = mul(UNITY_MATRIX_I_V, float4(positionVS, 1.0)).xyz;
    output.owner = unity_RendererUserValue & 0xFFFFu;
#if defined(_HO_GD_TENSION)
    if (_OutlineBaseColorWeight > 0.0)
        output.tension = SkinReadTension(input.vertexId);
#endif
    if (positionCS.w <= 1e-5 || output.eyeDepth < _ProjectionParams.y)
        return output;
    if (objectWidth) return output;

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
        output.fogPositionWS = mul(UNITY_MATRIX_I_V, float4(positionVS, 1.0)).xyz;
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
        positionNDC += HoOutlinePixelOffset(projected,width,renderSize,1.0);
    }

    // Positive bias pushes the shell away from the camera without moving its screen footprint.
    positionVS.z = min(positionVS.z - HoOutlineMillimetersToMeters(_OutlineDepthBias) * mask.g, -_ProjectionParams.y);
    positionCS = mul(UNITY_MATRIX_P, float4(positionVS, 1.0));
    positionCS.xy = positionNDC * positionCS.w;
    output.positionCS = positionCS;
    output.eyeDepth = -positionVS.z;
    output.fogPositionWS = mul(UNITY_MATRIX_I_V, float4(positionVS, 1.0)).xyz;
    return output;
}

half4 SkinOutlineFragment(SkinOutlineVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(_OutlineEnabled - 0.5h);
    if (_OutlineWidthMode > 1.5 && _OutlineDeleteMesh > 0.5) clip(abs(input.outlineWidth) - 1e-5);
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
    half3 colorMap = SAMPLE_TEXTURE2D(_OutlineColorMap, sampler_OutlineColorMap, TRANSFORM_TEX(input.uv, _OutlineColorMap)).rgb;
    return half4(MixFog(HoOutlineTint(_OutlineColor.rgb,colorMap,tint,1.0), InitializeInputDataFog(float4(input.fogPositionWS, 1.0), 0.0)), 1.0h);
}

struct SkinOutlineGeometryOutput
{
    float4 normalDepth : SV_Target0;
    float4 ownerWeightCoverage : SV_Target1;
};

SkinOutlineGeometryOutput SkinOutlineGeometryFragment(SkinOutlineVaryings input)
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(_OutlineEnabled - 0.5h);
    if (_OutlineWidthMode > 1.5 && _OutlineDeleteMesh > 0.5) clip(abs(input.outlineWidth) - 1e-5);
    SkinClipCoverage(input.uv);
    float2 owner = HoSurfaceOwnerEncode(input.owner);
    float mask = SAMPLE_TEXTURE2D(_HoSemanticMask, sampler_HoSemanticMask, TRANSFORM_TEX(input.uv, _BaseMap)).r;
    SkinOutlineGeometryOutput output;
    output.normalDepth = float4(HoBufferNormalRGBEncode(SafeNormalize(input.normalWS)), input.eyeDepth);
    output.ownerWeightCoverage = float4(owner, saturate(_HoSemanticWeight) * saturate(mask), 1.0);
    return output;
}

#endif
