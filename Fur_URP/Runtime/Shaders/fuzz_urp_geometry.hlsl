#ifndef HOSHADER_FUZZ_GEOMETRY_INCLUDED
#define HOSHADER_FUZZ_GEOMETRY_INCLUDED
#include "fuzz_urp_input.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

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
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct FuzzVertexData
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 lightmapUV : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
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
    return output;
}

FuzzVaryings FuzzShellVertex(FuzzVertexData input, float height)
{
    FuzzVaryings output = (FuzzVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_TRANSFER_VERTEX_OUTPUT_STEREO(input, output);
    VertexNormalInputs frame = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    float sign = input.tangentOS.w * GetOddNegativeScale();
    float3 bitangent = cross(frame.normalWS, frame.tangentWS) * sign;
    output.uv = FuzzUV(input.uv);
    half3 directionTS = UnpackNormalScale(SAMPLE_TEXTURE2D_LOD(_DirectionMap,
        sampler_DirectionMap, output.uv, 0), 1.0);
    float3 direction = SafeNormalize(float3(_FurDirection.xy + directionTS.xy * _DirectionStrength,
        max(_FurDirection.z * directionTS.z, 0.05)));
    float3 directionWS = SafeNormalize(direction.x * frame.tangentWS + direction.y * bitangent
        + direction.z * frame.normalWS);
    float lengthMask = saturate(SAMPLE_TEXTURE2D_LOD(_LengthMap, sampler_LengthMap, output.uv, 0).r);
    float length = max(_FurLength, 0.0) * lengthMask;
    float3 curvature = (directionWS - frame.normalWS * dot(directionWS, frame.normalWS)) * _Bend
        + float3(0, -_Gravity, 0);
    output.positionWS = TransformObjectToWorld(input.positionOS.xyz)
        + length * (directionWS * height + curvature * height * height);
    output.fiberWS = SafeNormalize(directionWS + 2.0 * curvature * height);
    output.normalWS = frame.normalWS;
    output.tangentWS = half4(frame.tangentWS, sign);
    output.height = height;
    output.lightmapUV = input.lightmapUV * unity_LightmapST.xy + unity_LightmapST.zw;
    output.positionCS = TransformWorldToHClip(output.positionWS);
    output.fog = ComputeFogFactor(output.positionCS.z);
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
    [loop] for (uint batch = 0; batch < 8; ++batch)
    {
        uint sampleIndex = shell + batch * 32;
        if (sampleIndex > count) break;
        float height = sampleIndex == 0 ? 0.0 : ((float)sampleIndex - 0.5) / (float)count;
        [unroll] for (uint i = 0; i < 3; ++i)
            stream.Append(FuzzShellVertex(input[i], height));
        stream.RestartStrip();
    }
}
#endif
