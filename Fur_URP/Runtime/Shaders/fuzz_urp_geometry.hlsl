#ifndef HOSHADER_FUZZ_GEOMETRY_INCLUDED
#define HOSHADER_FUZZ_GEOMETRY_INCLUDED
#include "fuzz_urp_input.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
#if defined(FUZZ_MOTION_PASS)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"
#endif

#if defined(FUZZ_SHADOW_PASS)
float3 _LightDirection;
float3 _LightPosition;
#endif

struct FuzzAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 lightmapUV : TEXCOORD1;
#if defined(FUZZ_MOTION_PASS)
    float3 previousPositionOS : TEXCOORD4;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct FuzzVertexData
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 lightmapUV : TEXCOORD1;
#if defined(FUZZ_MOTION_PASS)
    float3 previousPositionOS : TEXCOORD4;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
#if defined(FUZZ_MOTION_PASS)
    float3 previousNormalOS : TEXCOORD5;
    float3 previousTangentOS : TEXCOORD6;
#endif
    UNITY_VERTEX_OUTPUT_STEREO
};

struct FuzzVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3 normalWS : TEXCOORD2;
    half4 tangentWS : TEXCOORD3;
    half3 fiberWS : TEXCOORD4;
    float2 lightmapUV : TEXCOORD5;
    float height : TEXCOORD6;
    half fog : TEXCOORD7;
#if defined(FUZZ_MOTION_PASS)
    float4 positionNow : TEXCOORD8;
    float4 positionPrevious : TEXCOORD9;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

FuzzVertexData FuzzVertex(FuzzAttributes input)
{
    FuzzVertexData output = (FuzzVertexData)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionOS = input.positionOS;
    output.normalOS = input.normalOS;
    output.tangentOS = input.tangentOS;
    output.uv = input.uv;
    output.lightmapUV = input.lightmapUV;
#if defined(FUZZ_MOTION_PASS)
    output.previousPositionOS = unity_MotionVectorsParams.x == 1.0 ? input.previousPositionOS : input.positionOS.xyz;
    output.previousNormalOS = input.normalOS;
    output.previousTangentOS = input.tangentOS.xyz;
#endif
    return output;
}

// Shared shape evaluation for visible/depth shells and both motion-vector frames.
// Material shape inputs have no time animation; previous transforms must still
// re-evaluate the frame because gravity is in world space.
float3 FuzzShellPosition(float3 rootWS, float3 normalWS, float3 tangentWS, float sign,
    float2 uv, float height, out float3 fiberWS)
{
    float3 bitangent = cross(normalWS, tangentWS) * sign;
    half3 directionTS = UnpackNormalScale(SAMPLE_TEXTURE2D_LOD(_DirectionMap,
        sampler_DirectionMap, uv, 0), 1.0);
    float3 direction = SafeNormalize(float3(_FurDirection.xy + directionTS.xy * _DirectionStrength,
        max(_FurDirection.z * directionTS.z, 0.05)));
    float3 directionWS = SafeNormalize(direction.x * tangentWS + direction.y * bitangent
        + direction.z * normalWS);
    float lengthMask = saturate(SAMPLE_TEXTURE2D_LOD(_LengthMap, sampler_LengthMap, uv, 0).r);
    float length = max(_FurLength, 0.0) * lengthMask;
    float3 curvature = (directionWS - normalWS * dot(directionWS, normalWS)) * _Bend
        + float3(0, -_Gravity, 0);
    fiberWS = SafeNormalize(directionWS + 2.0 * curvature * height);
    return rootWS + length * (directionWS * height + curvature * height * height);
}

FuzzVaryings FuzzShellVertex(FuzzVertexData input, float height)
{
    FuzzVaryings output = (FuzzVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_TRANSFER_VERTEX_OUTPUT_STEREO(input, output);
    VertexNormalInputs frame = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    float sign = input.tangentOS.w * GetOddNegativeScale();
    output.uv = FuzzUV(input.uv);
    float3 fiberWS;
    output.positionWS = FuzzShellPosition(TransformObjectToWorld(input.positionOS.xyz),
        frame.normalWS, frame.tangentWS, sign, output.uv, height, fiberWS);
    output.fiberWS = fiberWS;
    output.normalWS = frame.normalWS;
    output.tangentWS = half4(frame.tangentWS, sign);
    output.height = height;
    output.lightmapUV = input.lightmapUV * unity_LightmapST.xy + unity_LightmapST.zw;
    output.positionCS = TransformWorldToHClip(output.positionWS);
    output.fog = ComputeFogFactor(output.positionCS.z);
#if defined(FUZZ_MOTION_PASS)
    float3 previousNormalWS = SafeNormalize(mul(input.previousNormalOS, (float3x3)UNITY_PREV_MATRIX_I_M));
    float3 previousTangentWS = SafeNormalize(mul((float3x3)UNITY_PREV_MATRIX_M, input.previousTangentOS));
    float previousSign = input.tangentOS.w * (determinant((float3x3)UNITY_PREV_MATRIX_M) < 0.0 ? -1.0 : 1.0);
    float3 unusedFiber;
    float3 previousWS = FuzzShellPosition(mul(UNITY_PREV_MATRIX_M, float4(input.previousPositionOS, 1.0)).xyz,
        previousNormalWS, previousTangentWS, previousSign, output.uv, height, unusedFiber);
    output.positionNow = mul(_NonJitteredViewProjMatrix, float4(output.positionWS, 1.0));
    output.positionPrevious = mul(_PrevViewProjMatrix, float4(previousWS, 1.0));
#endif
#if defined(FUZZ_SHADOW_PASS)
    #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 lightDirection = normalize(_LightPosition - output.positionWS);
    #else
    float3 lightDirection = _LightDirection;
    #endif
    float3 biasedPosition = ApplyShadowBias(output.positionWS, output.normalWS, lightDirection);
    output.positionCS = TransformWorldToHClip(biasedPosition);
    #if UNITY_REVERSED_Z
    output.positionCS.z = min(output.positionCS.z, UNITY_NEAR_CLIP_VALUE * output.positionCS.w);
    #else
    output.positionCS.z = max(output.positionCS.z, UNITY_NEAR_CLIP_VALUE * output.positionCS.w);
    #endif
#endif
    return output;
}

#if defined(FUZZ_MOTION_PASS)
// Unity's skinned old-vertex stream has positions only. Transport the current
// smooth normal/tangent by the old triangle frame, retaining smooth shell flow
// under rigid bone rotation instead of treating all shell offsets as stationary.
// General per-vertex skinning normal history is not available in this stream.
float3x3 FuzzPreviousTriangleRotation(FuzzVertexData a, FuzzVertexData b, FuzzVertexData c)
{
    float3 edge = b.positionOS.xyz - a.positionOS.xyz;
    float3 oldEdge = b.previousPositionOS - a.previousPositionOS;
    float3 normal = cross(edge, c.positionOS.xyz - a.positionOS.xyz);
    float3 oldNormal = cross(oldEdge, c.previousPositionOS - a.previousPositionOS);
    if (min(dot(edge, edge), dot(oldEdge, oldEdge)) < 1e-12 ||
        min(dot(normal, normal), dot(oldNormal, oldNormal)) < 1e-12)
        return float3x3(1,0,0, 0,1,0, 0,0,1);
    edge = normalize(edge); oldEdge = normalize(oldEdge);
    normal = normalize(normal); oldNormal = normalize(oldNormal);
    float3x3 currentFrame = float3x3(edge, cross(normal, edge), normal);
    float3x3 previousFrame = float3x3(oldEdge, cross(oldNormal, oldEdge), oldNormal);
    return mul(transpose(previousFrame), currentFrame);
}
#endif

// 32 invocations x 8 samples, including the base. Output stays below SM5's component budget.
#if !defined(_FUZZ_SHELLS_OFF)
[instance(32)]
#else
[instance(1)]
#endif
[maxvertexcount(24)]
void FuzzGeometry(triangle FuzzVertexData input[3], inout TriangleStream<FuzzVaryings> stream,
    uint shell : SV_GSInstanceID)
{
    UNITY_SETUP_INSTANCE_ID(input[0]);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input[0]);
    uint count = (uint)clamp(round(_LayerCount), 1.0, 255.0);
    #if defined(_FUZZ_SHELLS_OFF)
    count = 0;
    #endif
    if (_EnableFuzz < 0.5 || _FurLength <= 0.0) count = 0;
#if defined(FUZZ_MOTION_PASS)
    float3x3 previousRotation = FuzzPreviousTriangleRotation(input[0], input[1], input[2]);
#endif
    [loop] for (uint batch = 0; batch < 8; ++batch)
    {
        uint sampleIndex = shell + batch * 32;
        if (sampleIndex > count) break;
        float height = sampleIndex == 0 ? 0.0 : ((float)sampleIndex - 0.5) / (float)count;
        [unroll] for (uint i = 0; i < 3; ++i)
        {
            FuzzVertexData vertex = input[i];
#if defined(FUZZ_MOTION_PASS)
            vertex.previousNormalOS = mul(previousRotation, vertex.normalOS);
            vertex.previousTangentOS = mul(previousRotation, vertex.tangentOS.xyz);
#endif
            stream.Append(FuzzShellVertex(vertex, height));
        }
        stream.RestartStrip();
    }
}
#endif
