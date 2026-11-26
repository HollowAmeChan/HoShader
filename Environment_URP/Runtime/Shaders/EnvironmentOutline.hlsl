#include "EnvironmentInput.hlsl"

#if defined(LOD_FADE_CROSSFADE)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

struct EnvironmentOutlineAttributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 smoothNormalXY : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct EnvironmentOutlineVaryings
{
    float4 positionCS : SV_POSITION;
    float2 baseUV : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half fogFactor : TEXCOORD2;
#if defined(HO_ENVIRONMENT_OUTLINE_BUFFER)
    half3 meshNormalWS : TEXCOORD3;
    nointerpolation uint owner : TEXCOORD4;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

float3 GetEnvironmentOutlineNormalOS(EnvironmentOutlineAttributes input)
{
    float3 normalOS = SafeNormalize(input.normalOS);
    if (_OutlineUseSmoothNormals < 0.5h)
        return normalOS;

    float3 tangentOS = input.tangentOS.xyz - normalOS * dot(normalOS, input.tangentOS.xyz);
    if (dot(tangentOS, tangentOS) < 1e-8 || abs(input.tangentOS.w) < 0.5)
        return normalOS;

    tangentOS = normalize(tangentOS);
    float3 bitangentOS = cross(normalOS, tangentOS) * sign(input.tangentOS.w);
    // The third UV set carries signed XY. An unwritten set reconstructs the mesh normal.
    float2 xy = input.smoothNormalXY;
    float z = sqrt(saturate(1.0 - dot(xy, xy)));
    return xy.x * tangentOS + xy.y * bitangentOS + z * normalOS;
}

EnvironmentOutlineVaryings EnvironmentOutlineVertex(EnvironmentOutlineAttributes input)
{
    EnvironmentOutlineVaryings output = (EnvironmentOutlineVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionCS = float4(0.0, 0.0, 2.0, 1.0);
    if (_OutlineEnabled < 0.5h || _OutlineWidth <= 0.0)
        return output;

    VertexPositionInputs position = GetVertexPositionInputs(input.positionOS);
    output.positionCS = position.positionCS;
    output.positionWS = position.positionWS;
    output.baseUV = TRANSFORM_TEX(input.uv, _BaseMap);
#if defined(HO_ENVIRONMENT_OUTLINE_BUFFER)
    output.meshNormalWS = TransformObjectToWorldNormal(input.normalOS);
    output.owner = unity_RendererUserValue & 0xFFFFu;
#endif
#if !defined(_FOG_FRAGMENT)
    output.fogFactor = ComputeFogFactor(position.positionCS.z);
#endif

    // Do not push vertices over the near plane or divide by a nearly zero clip W.
    if (position.positionCS.w <= 1e-5 || -position.positionVS.z < _ProjectionParams.y)
        return output;

    float3 normalWS = TransformObjectToWorldNormal(GetEnvironmentOutlineNormalOS(input), false);
    float3 normalVS = TransformWorldToViewDir(normalWS, false);
    float4 normalCS = mul(UNITY_MATRIX_P, float4(normalVS, 0.0));
    float2 screenSize = max(GetScaledScreenParams().xy, 1.0);
    float2 ndc = position.positionCS.xy / position.positionCS.w;
    float2 screenDirection = (normalCS.xy - ndc * normalCS.w) * screenSize;
    screenDirection *= rsqrt(max(dot(screenDirection, screenDirection), 1e-8));

    float2 maskUV = TRANSFORM_TEX(input.uv, _OutlineWidthMask);
    float mask = SAMPLE_TEXTURE2D_LOD(_OutlineWidthMask, sampler_OutlineWidthMask, maskUV, 0).r;
    output.positionCS.xy += screenDirection * (2.0 * _OutlineWidth * saturate(mask) / screenSize) * position.positionCS.w;
    return output;
}

half SampleEnvironmentOutlineOpacity(EnvironmentOutlineVaryings input)
{
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(input.positionCS);
#endif

    half opacity = _OutlineColor.a;
#if defined(_ALPHATEST_ON) || defined(_SURFACE_TYPE_TRANSPARENT)
    half alpha = EnvironmentCoverage(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.baseUV).a, false);
    #if defined(_SURFACE_TYPE_TRANSPARENT)
    opacity *= alpha;
    #endif
#endif
    return opacity;
}

#if defined(HO_ENVIRONMENT_OUTLINE_BUFFER)
struct EnvironmentOutlineBufferOutput
{
    float4 normalDepth : SV_Target0;
    float4 ownerWeightCoverage : SV_Target1;
};

EnvironmentOutlineBufferOutput EnvironmentOutlineBufferFragment(EnvironmentOutlineVaryings input)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(_OutlineEnabled - 0.5h);
    clip(0.5h - _Surface);
    half opacity = SampleEnvironmentOutlineOpacity(input);
    clip(opacity - 1e-5h);

    EnvironmentOutlineBufferOutput output;
    float eyeDepth = -TransformWorldToView(input.positionWS).z;
    output.normalDepth = float4(HoBufferNormalRGBEncode(NormalizeNormalPerPixel(input.meshNormalWS)), eyeDepth);
    output.ownerWeightCoverage = float4(EncodeEnvironmentOwner(input.owner), 1.0, opacity);
    return output;
}
#else
half4 EnvironmentOutlineFragment(EnvironmentOutlineVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(_OutlineEnabled - 0.5h);
    half opacity = SampleEnvironmentOutlineOpacity(input);
    half fog = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
    return half4(MixFog(_OutlineColor.rgb, fog), opacity);
}
#endif
