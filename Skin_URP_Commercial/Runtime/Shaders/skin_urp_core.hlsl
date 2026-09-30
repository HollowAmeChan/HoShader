#ifndef HOSHADER_SKIN_URP_CORE_INCLUDED
#define HOSHADER_SKIN_URP_CORE_INCLUDED

// HoShader Skin URP —— 运行时核心（ForwardLit）。
//
// 当前状态：初始化骨架。
// 本文件提供 URP 标准光照所需的输入结构、顶点/片元入口，
// 以及一个用于演示「组分编译开关」约定的边缘光组分。
// 正式的皮肤光照模型（次表面散射/透射、多层高光、细节法线）尚未实现。

#include "skin_urp_input.hlsl"

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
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
    DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 5);
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

// ---------------------------------------------------------------------------
// 采样与光照输入
// ---------------------------------------------------------------------------

// 占位实现始终采样法线贴图：未指定贴图时默认值 "bump" 解包为 (0, 0, 1)，
// 顶点法线原样通过，因此不需要 _NORMALMAP 关键字也能得到正确结果。
// 正式实现应当补上 _NORMALMAP 编译开关以省掉这次采样。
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

#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#else
    inputData.shadowCoord = float4(0.0, 0.0, 0.0, 0.0);
#endif

    return inputData;
}

// ---------------------------------------------------------------------------
// 组分：边缘光（占位示例）
//
// 这个组分是给后续皮肤组分照抄的模板：材质属性 + `_SKIN_RIM` 局部关键字 +
// 面板标题栏左侧的编译开关三者一一对应。
// 关闭编译开关时，关键字变体连同这段代码一起从片元阶段移除。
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
    output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);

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

    half3 bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, normalWS);
    InputData inputData = InitializeSkinInputData(input, normalWS, bakedGI);

    SurfaceData surfaceData = (SurfaceData)0;
    surfaceData.albedo = albedoAlpha.rgb;
    surfaceData.alpha = albedoAlpha.a;
    surfaceData.metallic = 0.0h;
    surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
    surfaceData.smoothness = _Smoothness;
    surfaceData.normalTS = normalTS;
    surfaceData.occlusion = lerp(
        1.0h,
        SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, input.uv).r,
        _OcclusionStrength);
    surfaceData.emission = half3(0.0h, 0.0h, 0.0h);
    surfaceData.clearCoatMask = 0.0h;
    surfaceData.clearCoatSmoothness = 0.0h;

    half4 color = UniversalFragmentPBR(inputData, surfaceData);
    color.rgb = ApplySkinRim(color.rgb, inputData.normalWS, inputData.viewDirectionWS);
    color.rgb = MixFog(color.rgb, input.fogFactor);
    color.a = albedoAlpha.a;

    return color;
}

#endif
