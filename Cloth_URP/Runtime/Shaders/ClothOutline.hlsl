#ifndef HOSHADER_CLOTH_OUTLINE_INCLUDED
#define HOSHADER_CLOTH_OUTLINE_INCLUDED

#include "ClothAlpha.hlsl"




// GeometryData transport is a package-local implementation of the Ho ABI.
// The material package remains usable without any GeometryData producer.
#if defined(_HO_GD_OUTLINE)
struct ClothOutlineEntry { uint offset; uint count; uint valid; uint reserved; };
StructuredBuffer<ClothOutlineEntry> _HoGDOutlineEntries;
StructuredBuffer<float4> _HoGDOutlineValues;
uint _HoGDOutlineEntryCount;
float _HoGDOutlineAvailable;
#endif
SAMPLER(sampler_OutlineLinearRepeat);

bool ClothReadOutlineCorrection(uint vertexId, out float4 correction)
{
    correction = 0.0;
#if defined(_HO_GD_OUTLINE) && !(defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_USE_RENDERINGLAYER_ARRAY))
    if (_HoGDOutlineAvailable < 0.5) return false;
    uint slot = unity_RendererUserValue >> 16u;
    if (slot == 0u || slot >= _HoGDOutlineEntryCount) return false;
    ClothOutlineEntry entry = _HoGDOutlineEntries[slot];
    if (entry.valid == 0u || vertexId >= entry.count) return false;
    correction = _HoGDOutlineValues[entry.offset + vertexId];
    return true;
#else
    return false;
#endif
}

struct ClothOutlineAttributes
{
    uint vertexId : SV_VertexID;
    float4 color : COLOR;
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 smoothNormalXY : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct ClothOutlineVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float eyeDepth : TEXCOORD2;
    float3 fogPositionWS : TEXCOORD6;
    nointerpolation uint owner : TEXCOORD3;
    float outlineWidth : TEXCOORD4;
    UNITY_VERTEX_OUTPUT_STEREO
};

float3 GetClothOutlineNormalOS(ClothOutlineAttributes input, out float widthWeight)
{
    float3 normalOS = _OutlineWidthMode > 0.5 ? input.normalOS : SafeNormalize(input.normalOS);
    if (_OutlineUseSmoothNormals > 0.5h)
    {
        float3 tangentOS = input.tangentOS.xyz - normalOS * dot(normalOS, input.tangentOS.xyz);
        if (dot(tangentOS, tangentOS) > 1e-8 && abs(input.tangentOS.w) > 0.5)
        {
            tangentOS = normalize(tangentOS);
            float3 bitangentOS = cross(normalOS, tangentOS) * sign(input.tangentOS.w);
            // UV2 contains signed tangent-space XY on the positive normal hemisphere.
            // Unwritten UV2 is (0, 0), which reconstructs the original mesh normal.
            float2 xy = input.smoothNormalXY;
            float z = sqrt(saturate(1.0 - dot(xy, xy)));
            normalOS = xy.x * tangentOS + xy.y * bitangentOS + z * normalOS;
        }
    }

    widthWeight = 1.0;
    float4 correction = input.color;
    uint source = (uint)round(_OutlineVertexR2Width);
    if (source == 3u)
    {
        bool hasCorrection = ClothReadOutlineCorrection(input.vertexId, correction);
        source = hasCorrection ? 2u : 0u;
        if (!hasCorrection) normalOS = input.normalOS;
    }
    if (source == 1u) widthWeight = correction.r;
    if (source == 2u)
    {
        widthWeight = correction.a;
        // Default black/white vertex colors contain no encoded direction.
        if (!all(correction.rgb <= 0.0001) && !all(correction.rgb >= 0.9999))
        {
            float3 bitangentOS = SafeNormalize(cross(input.normalOS, input.tangentOS.xyz))
                * (input.tangentOS.w * length(input.normalOS));
            float3 decoded = correction.rgb * 2.0 - 1.0;
            normalOS = decoded.x * input.tangentOS.xyz + decoded.y * bitangentOS + decoded.z * input.normalOS;
        }
        else normalOS = input.normalOS;
    }
    return normalOS;
}

ClothOutlineVaryings ClothOutlineVertex(ClothOutlineAttributes input)
{
    ClothOutlineVaryings output = (ClothOutlineVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    if (_OutlineEnabled < 0.5 || _OutlineWidth <= 0.0)
    {
        output.positionCS = float4(0.0, 0.0, 2.0, 1.0);
        return output;
    }

    float widthWeight;
    float3 expansionNormalOS = GetClothOutlineNormalOS(input, widthWeight);
    float3 positionOS = input.positionOS;
    output.outlineWidth = _OutlineWidth * widthWeight;
    if (_OutlineWidthMode > 0.5)
    {
        // Object-mode width is stored in local millimetres.
        float2 sourceUV = TRANSFORM_TEX(input.uv, _BaseMap);
        float widthMask = SAMPLE_TEXTURE2D_LOD(_OutlineWidthMask, sampler_OutlineLinearRepeat, sourceUV, 0).r;
        output.outlineWidth *= widthMask;
        float cameraDistance = length(_WorldSpaceCameraPos.xyz - TransformObjectToWorld(positionOS));
        float widthOS = HoOutlineMillimetersToMeters(output.outlineWidth) * lerp(1.0, saturate(cameraDistance), _OutlineFixWidth);
        positionOS += expansionNormalOS * widthOS;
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

    // Keep raster clipping intact for vertices nearer than the near plane.
    if (positionCS.w <= 1e-5 || output.eyeDepth < _ProjectionParams.y)
        return output;

    if (_OutlineWidthMode > 0.5) return output;

    float2 mask = 1.0;
    if (_OutlineMaskStrength > 0.0h)
    {
        float2 maskUV = TRANSFORM_TEX(input.uv, _OutlineMask);
        float2 sampledMask = SAMPLE_TEXTURE2D_LOD(_OutlineMask, sampler_OutlineMask, maskUV, 0).rg;
        mask = lerp(mask, saturate(sampledMask), saturate(_OutlineMaskStrength));
    }

    float3 expansionNormalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(expansionNormalOS, false), false);
    float4 directionCS = mul(UNITY_MATRIX_P, float4(expansionNormalVS, 0.0));
    float2 positionNDC = positionCS.xy / positionCS.w;
    float2 renderSize = max(GetScaledScreenParams().xy, 1.0);
    // Differentiate the perspective divide, then normalize in pixel coordinates.
    float2 directionPixels = (directionCS.xy - positionNDC * directionCS.w) * renderSize;
    float2 unitDirectionPixels = directionPixels * rsqrt(max(dot(directionPixels, directionPixels), 1e-8));
    float widthPixels = output.outlineWidth * mask.r;
    output.outlineWidth = widthPixels;
    float2 expansionNDC = HoOutlinePixelOffset(directionPixels,widthPixels,renderSize,1.0);

    // Bias depth in view units, away from the camera when positive, while
    // keeping the XY projection fixed. Reproject so hardware and Ho read
    // the same displaced eye depth on perspective and orthographic cameras.
    float depthBias = HoOutlineMillimetersToMeters(_OutlineDepthBias) * mask.g;
    if (depthBias != 0.0)
    {
        positionVS.z = min(positionVS.z - depthBias, -_ProjectionParams.y);
        positionCS = mul(UNITY_MATRIX_P, float4(positionVS, 1.0));
        output.eyeDepth = -positionVS.z;
        output.fogPositionWS = mul(UNITY_MATRIX_I_V, float4(positionVS, 1.0)).xyz;
    }

    positionCS.xy = (positionNDC + expansionNDC) * positionCS.w;
    output.positionCS = positionCS;
    return output;
}

// An assigned R map is the complete shell coverage before OutlineColor.a;
// it never inherits BaseMap ST or its alpha-mask domain.
float ClothOutlineCoverage(float2 uv)
{
    float coverage = _UseOutlineCoverageMap > 0.5
        ? SAMPLE_TEXTURE2D(_OutlineCoverageMap, sampler_OutlineCoverageMap, TRANSFORM_TEX(uv, _OutlineCoverageMap)).r
        : ClothAlpha(uv, ClothSampleBase(uv).a);
    return saturate(coverage * saturate(_OutlineColor.a));
}

void ClothClipOutlineCoverage(float alpha)
{
    if (ClothIsTransparent()) clip(alpha - max(_OutlineCutoff, 0.001));
#if defined(_ALPHATEST_ON)
    else clip(alpha - (_UseOutlineCoverageMap > 0.5 ? _OutlineCutoff : _Cutoff));
#endif
}

half4 ClothOutlineFragment(ClothOutlineVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(_OutlineEnabled - 0.5h);
    if (_OutlineDeleteMesh > 0.5) clip(abs(input.outlineWidth) - (_OutlineWidthMode > 0.5 ? 1e-5 : 1e-6));

    half4 baseSample = ClothSampleBase(input.uv);
    float coverage = ClothOutlineCoverage(input.uv);
    ClothClipOutlineCoverage(coverage);
    half3 tint = lerp(1.0h, baseSample.rgb * _BaseColor.rgb, saturate(_OutlineBaseColorWeight));
    half3 colorMap = SAMPLE_TEXTURE2D(_OutlineColorMap, sampler_OutlineColorMap, TRANSFORM_TEX(input.uv, _OutlineColorMap)).rgb;
    half alpha = ClothIsTransparent() ? coverage : 1.0h;
    return half4(MixFog(HoOutlineTint(_OutlineColor.rgb,colorMap,baseSample.rgb*_BaseColor.rgb,_OutlineBaseColorWeight), InitializeInputDataFog(float4(input.fogPositionWS, 1.0), 0.0)) * alpha, alpha);
}

struct ClothOutlineGeometryOutput
{
    float4 normalDepth : SV_Target0;
    float4 ownerWeightCoverage : SV_Target1;
};

ClothOutlineGeometryOutput ClothOutlineGeometryBufferFragment(ClothOutlineVaryings input)
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(_OutlineEnabled - 0.5h);
    if (_OutlineDeleteMesh > 0.5) clip(abs(input.outlineWidth) - (_OutlineWidthMode > 0.5 ? 1e-5 : 1e-6));
    if (ClothIsTransparent()) clip(_TransparentHoCoverage - 0.5);
    ClothClipOutlineCoverage(ClothOutlineCoverage(input.uv));

    float3 normalWS = SafeNormalize(input.normalWS);
    float2 owner = HoSurfaceOwnerEncode(input.owner);
    float semanticMask = SAMPLE_TEXTURE2D(_HoSemanticMask, sampler_HoSemanticMask, TRANSFORM_TEX(input.uv,_HoSemanticMask)).r;
    float semanticWeight = saturate(_HoSemanticWeight) * saturate(semanticMask);

    ClothOutlineGeometryOutput output;
    output.normalDepth = float4(HoBufferNormalRGBEncode(normalWS), input.eyeDepth);
    output.ownerWeightCoverage = float4(owner, semanticWeight, 1.0);
    return output;
}

#endif
