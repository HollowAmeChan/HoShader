#ifndef HOSHADER_CLOTH_SURFACE_INCLUDED
#define HOSHADER_CLOTH_SURFACE_INCLUDED

#include "ClothAlpha.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "ClothTension.hlsl"
#include "ClothSpecular.hlsl"

struct ClothAttributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 lightmapUV : TEXCOORD1;
#if defined(_HO_GD_TENSION)
    uint vertexId : SV_VertexID;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct ClothVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float2 uv : TEXCOORD1;
    float3 normalWS : TEXCOORD2;
    float4 tangentWS : TEXCOORD3;
    DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 4);
#if defined(_HO_GD_TENSION)
    float4 tension : TEXCOORD5;
#endif
#if defined(USE_APV_PROBE_OCCLUSION)
    float4 probeOcclusion : TEXCOORD6;
#endif
    float4 vertexLightAndFog : TEXCOORD7;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

ClothVaryings ClothVertex(ClothAttributes input)
{
    ClothVaryings output = (ClothVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input,output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    VertexPositionInputs p = GetVertexPositionInputs(input.positionOS);
    output.positionCS = p.positionCS;
    output.positionWS = p.positionWS;
    output.uv = input.uv;
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    // Do not normalize a zero tangent before validating the frame.
    output.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz,false),
        input.tangentOS.w * GetOddNegativeScale());
#if defined(_HO_GD_TENSION)
    output.tension = ClothReadTension(input.vertexId);
#endif
    OUTPUT_LIGHTMAP_UV(input.lightmapUV,unity_LightmapST,output.lightmapUV);
    OUTPUT_SH4(p.positionWS,output.normalWS,GetWorldSpaceNormalizeViewDir(p.positionWS),
        output.vertexSH,output.probeOcclusion);
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    output.vertexLightAndFog.xyz = VertexLighting(p.positionWS,output.normalWS);
#endif
    output.vertexLightAndFog.w = ComputeFogFactor(p.positionCS.z);
    return output;
}

struct ClothSurface
{
    float3 albedo;
    float3 emission;
    float3 normalWS;
    float3 geometricNormalWS;
    float3 tangentWS;
    float3 bitangentWS;
    float3 f0;
    float3 bakedAO;
    float alpha;
    float metallic;
    float dielectricF0;
    float smoothness;
    float perceptualRoughness;
    float roughness;
    float diffuseWeight;
};

ClothSurface ClothEvaluateSurface(ClothVaryings input,float facing)
{
    ClothSurface surface = (ClothSurface)0;
    float4 baseSample = ClothSampleBase(input.uv);
    surface.alpha = ClothAlpha(input.uv,baseSample.a);
    ClothClipAlpha(surface.alpha);
    float3 hsv = RgbToHsv(max(baseSample.rgb,0.0));
    hsv.x = frac(hsv.x + _ColorAdjustment.x);
    hsv.y = saturate(hsv.y * _ColorAdjustment.y);
    hsv.z *= max(_ColorAdjustment.z,0.0);
    surface.albedo = PositivePow(max(HsvToRgb(hsv),0.0),rcp(max(_ColorAdjustment.w,0.001))) * _BaseColor.rgb;
#if defined(_HO_GD_TENSION)
    surface.albedo = ClothTensionAlbedo(surface.albedo,input.uv,input.tension);
#endif
    float3 meshNormal = ClothSafeDirection(input.normalWS,float3(0,1,0));
    float faceSign = _FlipNormal > 0.5 ? facing : 1.0;
    surface.geometricNormalWS = meshNormal * faceSign;
    surface.normalWS = surface.geometricNormalWS;
    float3 meshTangent = input.tangentWS.xyz;
    float3 meshBitangent = cross(meshNormal,meshTangent) * input.tangentWS.w;
    float3 t,b;
    if (ClothBuildSilkFrame(meshNormal,meshTangent,meshBitangent,meshNormal,t,b))
    {
        float3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,
            TRANSFORM_TEX(input.uv,_BumpMap)),_BumpScale);
#if defined(_HO_GD_TENSION)
        normalTS = ClothTensionNormal(normalTS,input.uv,input.tension);
#endif
        surface.normalWS = ClothSafeDirection(mul(normalTS,float3x3(t,b,meshNormal)),meshNormal) * faceSign;
    }
    ClothBuildSilkFrame(surface.normalWS,meshTangent,meshBitangent,meshNormal,
        surface.tangentWS,surface.bitangentWS);

    surface.metallic = saturate(_Metallic);
    surface.smoothness = saturate(_Smoothness);
    surface.dielectricF0 = saturate(_Reflectance);
    surface.bakedAO = SAMPLE_TEXTURE2D(_AOMap,sampler_BaseMap,TRANSFORM_TEX(input.uv,_AOMap)).rgb;
    [branch] if (_PBRInputMode > 0.5)
    {
        [branch] if (_PBRMapFlags.x > 0.5)
        {
            float4 packed = SAMPLE_TEXTURE2D(_PBRMap,sampler_BaseMap,TRANSFORM_TEX(input.uv,_PBRMap));
            surface.metallic = saturate(packed.r * _MetallicMapScale);
            surface.dielectricF0 *= saturate(packed.g);
            surface.bakedAO = packed.bbb;
            surface.smoothness = saturate(packed.a * _SmoothnessMapScale);
        }
    }
    else
    {
        [branch] if (_PBRMapFlags.y > 0.5)
            surface.metallic = saturate(_MetallicMapScale * SAMPLE_TEXTURE2D(_MetallicGlossMap,
                sampler_BaseMap,TRANSFORM_TEX(input.uv,_MetallicGlossMap)).r);
        [branch] if (_PBRMapFlags.z > 0.5)
            surface.dielectricF0 *= saturate(SAMPLE_TEXTURE2D(_ReflectanceTex,sampler_BaseMap,
                TRANSFORM_TEX(input.uv,_ReflectanceTex)).r);
        [branch] if (_PBRMapFlags.w > 0.5)
            surface.smoothness = saturate(_SmoothnessMapScale * SAMPLE_TEXTURE2D(_SmoothnessTex,
                sampler_BaseMap,TRANSFORM_TEX(input.uv,_SmoothnessTex)).r);
    }
    surface.bakedAO = lerp(1.0,saturate(surface.bakedAO),saturate(_AOStrength));
#if defined(CLOTH_FORWARD) || defined(CLOTH_HO_SURFACE)
    float3 dx = ddx(surface.normalWS),dy = ddy(surface.normalWS);
    float variance = min(dot(dx,dx)+dot(dy,dy),1.0) * saturate(_GSAAStrength);
    float perceptual = 1.0-surface.smoothness;
    surface.smoothness = 1.0-sqrt(saturate(perceptual*perceptual+variance));
#endif
    surface.perceptualRoughness = 1.0-surface.smoothness;
    surface.roughness = surface.perceptualRoughness*surface.perceptualRoughness;
    surface.f0 = lerp(surface.dielectricF0.xxx,saturate(surface.albedo),surface.metallic);
    surface.diffuseWeight = (1.0-surface.dielectricF0)*(1.0-surface.metallic);
    [branch] if (_UseEmission > 0.5)
        surface.emission = SAMPLE_TEXTURE2D(_EmissionMap,sampler_BaseMap,
            TRANSFORM_TEX(input.uv,_EmissionMap)).rgb * _EmissionColor.rgb;
    return surface;
}

InputData ClothInputData(ClothVaryings input,ClothSurface surface)
{
    InputData data = (InputData)0;
    data.positionWS = input.positionWS;
    data.positionCS = input.positionCS;
    data.normalWS = surface.normalWS;
    data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    data.fogCoord = input.vertexLightAndFog.w;
    data.vertexLighting = input.vertexLightAndFog.xyz;
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
    data.shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
#else
    data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#endif
#if !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
    data.bakedGI = SAMPLE_GI(input.vertexSH,GetAbsolutePositionWS(input.positionWS),data.normalWS,
        data.viewDirectionWS,input.positionCS.xy,input.probeOcclusion,data.shadowMask);
#else
    data.bakedGI = SAMPLE_GI(input.lightmapUV,input.vertexSH,data.normalWS);
    data.shadowMask = SAMPLE_SHADOWMASK(input.lightmapUV);
#endif
    return data;
}

#endif
