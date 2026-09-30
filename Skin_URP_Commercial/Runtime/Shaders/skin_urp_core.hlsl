#ifndef HOSHADER_SKIN_URP_CORE_INCLUDED
#define HOSHADER_SKIN_URP_CORE_INCLUDED

// Two-stage artistic skin diffuse with standard URP specular/GI.
#include "skin_urp_input.hlsl"

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "skin_urp_thickness.hlsl"
#include "skin_urp_lighting.hlsl"
#if defined(LOD_FADE_CROSSFADE)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    float2 uv         : TEXCOORD0;
    float2 lightmapUV : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3  normalWS   : TEXCOORD2;
    half4  tangentWS  : TEXCOORD3;   // xyz：切线，w：副切线符号
    half   fogFactor  : TEXCOORD4;
    half3 vertexLighting : TEXCOORD6;
    DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 5);
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

// ---------------------------------------------------------------------------
// 采样与光照输入
// ---------------------------------------------------------------------------

// Base normal sampling: the neutral bump texture preserves the mesh normal.
half3 SampleNormalWS(Varyings input, half3 normalTS)
{
    half sign = input.tangentWS.w;
    half3 bitangent = sign * cross(input.normalWS.xyz, input.tangentWS.xyz);
    half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangent, input.normalWS.xyz);
    return NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));
}

InputData InitializeSkinInputData(Varyings input, half3 normalWS, half3 bakedGI)
{
    InputData inputData = (InputData)0;

    inputData.positionWS = input.positionWS;
    inputData.normalWS = normalWS;
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    inputData.bakedGI = bakedGI;
    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
    inputData.vertexLighting = input.vertexLighting;

#if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    inputData.shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#else
    inputData.shadowCoord = float4(0.0, 0.0, 0.0, 0.0);
#endif

    return inputData;
}

// ---------------------------------------------------------------------------
// 组分：边缘光（占位示例）
//
// Legacy skeleton compatibility. Disabled by default and outside the LUT diffuse model.
// ---------------------------------------------------------------------------

half3 ApplySkinRim(half3 color, half3 normalWS, half3 viewDirWS)
{
#if defined(_SKIN_RIM)
    half fresnel = 1.0h - saturate(dot(normalWS, viewDirWS));
    fresnel = pow(fresnel, max(_RimPower, 0.001h));
    color += _RimColor.rgb * (fresnel * _RimIntensity);
#endif
    return color;
}

// ---------------------------------------------------------------------------
// 顶点与片元
// ---------------------------------------------------------------------------

Varyings SkinPassVertex(Attributes input)
{
    Varyings output = (Varyings)0;

    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

    output.positionCS = positionInputs.positionCS;
    output.positionWS = positionInputs.positionWS;
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.normalWS = normalInputs.normalWS;
    output.tangentWS = half4(normalInputs.tangentWS, input.tangentOS.w * GetOddNegativeScale());
#if !defined(_FOG_FRAGMENT)
    output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
#endif
    output.vertexLighting = VertexLighting(positionInputs.positionWS, normalInputs.normalWS);

    OUTPUT_LIGHTMAP_UV(input.lightmapUV, unity_LightmapST, output.staticLightmapUV);
    OUTPUT_SH(output.normalWS.xyz, output.vertexSH);

    return output;
}

half4 SkinPassFragment(Varyings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 albedoAlpha = SampleAlbedoAlpha(input.uv);
    ApplyAlphaClip(albedoAlpha.a);

#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(input.positionCS);
#endif

    half3 normalTS = UnpackNormalScale(
        SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv),
        _NormalScale);
    half3 normalWS = SampleNormalWS(input, normalTS);

    half3 diffuseNormal = SafeNormalize(lerp(NormalizeNormalPerPixel(input.normalWS), normalWS, _DiffuseNormalStrength));
    half3 bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, diffuseNormal);
    InputData inputData = InitializeSkinInputData(input, normalWS, bakedGI);

    SurfaceData surfaceData = (SurfaceData)0;
    surfaceData.albedo = albedoAlpha.rgb;
    surfaceData.alpha = albedoAlpha.a;
    surfaceData.metallic = 0.0h;
    surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
    surfaceData.smoothness = _Smoothness;
    surfaceData.normalTS = normalTS;
    half rawAO = saturate(SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, input.uv).r);
    surfaceData.occlusion = lerp(1.0h, rawAO, _OcclusionStrength);
    surfaceData.emission = half3(0.0h, 0.0h, 0.0h);
    surfaceData.clearCoatMask = 0.0h;
    surfaceData.clearCoatSmoothness = 0.0h;

    SkinThicknessInput thickness = HO_SKIN_THICKNESS_SAMPLE(
        inputData.positionWS, inputData.normalWS, input.uv, inputData.normalizedScreenSpaceUV);
    half4 color = SkinFragmentLighting(inputData, surfaceData, diffuseNormal, rawAO, input.uv, thickness);
    if (_SkinDebugMode < 0.5h)
    {
        color.rgb = ApplySkinRim(color.rgb, inputData.normalWS, inputData.viewDirectionWS);
        color.rgb = MixFog(color.rgb, InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor));
    }
    color.a = albedoAlpha.a;

    return color;
}

#endif
