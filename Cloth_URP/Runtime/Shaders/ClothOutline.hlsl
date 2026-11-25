#ifndef HOSHADER_CLOTH_OUTLINE_INCLUDED
#define HOSHADER_CLOTH_OUTLINE_INCLUDED

#include "ClothAlpha.hlsl"




struct ClothOutlineAttributes
{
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
    nointerpolation uint owner : TEXCOORD3;
    UNITY_VERTEX_OUTPUT_STEREO
};

float3 GetClothOutlineNormalWS(ClothOutlineAttributes input)
{
    float3 normalOS = SafeNormalize(input.normalOS);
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

    return TransformObjectToWorldNormal(normalOS, false);
}

ClothOutlineVaryings ClothOutlineVertex(ClothOutlineAttributes input)
{
    ClothOutlineVaryings output = (ClothOutlineVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    if (_OutlineEnabled < 0.5 || _OutlineWidth <= 0.0 || ClothIsTransparent())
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

    // Keep raster clipping intact for vertices nearer than the near plane.
    if (positionCS.w <= 1e-5 || output.eyeDepth < _ProjectionParams.y)
        return output;

    float2 mask = 1.0;
    if (_OutlineMaskStrength > 0.0h)
    {
        float2 maskUV = TRANSFORM_TEX(input.uv, _OutlineMask);
        float2 sampledMask = SAMPLE_TEXTURE2D_LOD(_OutlineMask, sampler_OutlineMask, maskUV, 0).rg;
        mask = lerp(mask, saturate(sampledMask), saturate(_OutlineMaskStrength));
    }

    float3 expansionNormalVS = TransformWorldToViewDir(GetClothOutlineNormalWS(input), false);
    float4 directionCS = mul(UNITY_MATRIX_P, float4(expansionNormalVS, 0.0));
    float2 positionNDC = positionCS.xy / positionCS.w;
    float2 renderSize = max(GetScaledScreenParams().xy, 1.0);
    // Differentiate the perspective divide, then normalize in pixel coordinates.
    float2 directionPixels = (directionCS.xy - positionNDC * directionCS.w) * renderSize;
    float2 unitDirectionPixels = directionPixels * rsqrt(max(dot(directionPixels, directionPixels), 1e-8));
    float widthPixels = _OutlineWidth * mask.r;
    float2 expansionNDC = unitDirectionPixels * (2.0 * widthPixels / renderSize);

    // Bias depth in view units, away from the camera when positive, while
    // keeping the XY projection fixed. Reproject so hardware and Ho read
    // the same displaced eye depth on perspective and orthographic cameras.
    float depthBias = _OutlineDepthBias * mask.g;
    if (depthBias != 0.0)
    {
        positionVS.z = min(positionVS.z - depthBias, -_ProjectionParams.y);
        positionCS = mul(UNITY_MATRIX_P, float4(positionVS, 1.0));
        output.eyeDepth = -positionVS.z;
    }

    positionCS.xy = (positionNDC + expansionNDC) * positionCS.w;
    output.positionCS = positionCS;
    return output;
}

half4 ClothOutlineFragment(ClothOutlineVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 baseSample = ClothSampleBase(input.uv);
    ClothClipAlpha(ClothAlpha(input.uv,baseSample.a));
    half3 tint = lerp(1.0h, baseSample.rgb * _BaseColor.rgb, saturate(_OutlineBaseColorWeight));
    return half4(_OutlineColor.rgb * tint, 1.0h);
}

struct ClothOutlineGeometryOutput
{
    float4 normalDepth : SV_Target0;
    float4 ownerWeightCoverage : SV_Target1;
};

ClothOutlineGeometryOutput ClothOutlineGeometryBufferFragment(ClothOutlineVaryings input)
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
#if defined(_ALPHATEST_ON)
    ClothClipAlpha(ClothAlpha(input.uv,ClothSampleBase(input.uv).a));
#endif

    float3 normalWS = SafeNormalize(input.normalWS);
    float2 owner = float2(input.owner >> 8u, input.owner & 0xFFu) / 255.0;
    float semanticMask = SAMPLE_TEXTURE2D(_HoSemanticMask, sampler_HoSemanticMask, TRANSFORM_TEX(input.uv,_HoSemanticMask)).r;
    float semanticWeight = saturate(_HoSemanticWeight) * saturate(semanticMask);

    ClothOutlineGeometryOutput output;
    output.normalDepth = float4(normalWS * 0.5 + 0.5, input.eyeDepth);
    output.ownerWeightCoverage = float4(owner, semanticWeight, 1.0);
    return output;
}

#endif
