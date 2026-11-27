#ifndef HOSHADER_CLOTH_INPUT_INCLUDED
#define HOSHADER_CLOTH_INPUT_INCLUDED
#include "../../ShaderLibrary/AO/HoAmbientOcclusion.hlsl"
#include "../../ShaderLibrary/PBR/HoSurfacePBR.hlsl"
#include "../../ShaderLibrary/Emission/HoEmission.hlsl"
#include "../../ShaderLibrary/MatCap/HoMatCap.hlsl"
#include "../../ShaderLibrary/Outline/HoOutline.hlsl"
#include "../../ShaderLibrary/Specular/HoSpecular.hlsl"
#include "../../ShaderLibrary/HoPass/Encoding/HoBufferEncoding.hlsl"

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

TEXTURE2D(_MatCapMask); SAMPLER(sampler_MatCapMask);

CBUFFER_START(UnityPerMaterial)
    float _EnvironmentCubeMode;
    float _HasEnvironmentCube;
    float4 _EnvironmentCubeColor;
    float4 _EnvironmentCube_HDR;
    float4 _MatCapMask_ST;
    float _SurfaceMode;
    float4 _BaseMap_ST;
    float4 _BaseColor;
    float4 _ColorAdjustment;
    float _Cutoff;
    float _AlphaMaskMode;
    float4 _AlphaMask_ST;
    float _AlphaMaskScale;
    float _AlphaMaskValue;
    float4 _BumpMap_ST;
    float _BumpScale;
    float _FlipNormal;
    float _PBRInputMode;
    float4 _PBRMap_ST;
    float4 _MetallicGlossMap_ST;
    float _Metallic;
    float _MetallicMapScale;
    float4 _ReflectanceTex_ST;
    float _Reflectance;
    float4 _SmoothnessTex_ST;
    float _Smoothness;
    float _SmoothnessMapScale;
    float _GSAAStrength;
    float4 _PBRMapFlags;
    float _AOSource;
    float4 _AOMap_ST;
    float _AOStrength;
    float _RealtimeAOStrength;
    float _UseAODarkening;
    float4 _AODarkColor;
    float _AODarkStrength;
    float _MainLightStrength;
    float _AdditionalLightIntensity;
    float _ReceiveShadows;
    float _MainLightShadowStrength;
    float _AdditionalLightShadowStrength;
    float _UseEnvironmentLighting;
    float _EnvironmentDiffuseStrength;
    float _EnvironmentReflections;
    float _ProbeReflections;
    float _EnvironmentReflectionStrength;
    float _UsePlanarReflection;
    float _PlanarReflectionStrength;
    float _PlanarReflectionMinSmoothness;
    float4 _PlanarReflectionTint;
    #include "../../ShaderLibrary/Shadow/HoThreeBandShadowParameters.hlsl"
    float _UseSpecular;
    float _SpecularStrength;
    float _ApplySpecular;
    float _UseSilk;
    float _SilkStrength;
    float _SilkAnisotropy;
    float _SilkViewShift;
    float _UseMatCap;
    float4 _MatCapColor;
    float _MatCapStrength;
    float _MatCapBlend;
    float _UseBacklight;
    float4 _BacklightColor;
    float _BacklightStrength;
    float _BacklightWidth;
    float _UseRim;
    float4 _RimColor;
    float _RimStrength;
    float _RimWidth;
    float _RimSoftness;
    float _RimDirectionStrength;
    float _UseLightRim;
    float _LightRimStrength;
    float _UseEmission;
    float4 _EmissionMap_ST;
    float4 _EmissionColor;
    float _HoTesionEnabled;
    float _HoTesionStrength;
    float4 _HoTesionMaps;
    float4 _HoTesionStretchBaseColor_ST;
    float4 _HoTesionStretchColor;
    float _HoTesionStretchNormalScale;
    float4 _HoTesionStretchRange;
    float _HoTesionStretchStrength;
    float4 _HoTesionCompressionBaseColor_ST;
    float4 _HoTesionCompressionColor;
    float _HoTesionCompressionNormalScale;
    float4 _HoTesionCompressionRange;
    float _HoTesionCompressionStrength;
    float _OutlineEnabled;
    float4 _OutlineColor;
    float4 _OutlineColorMap_ST;
    float4 _OutlineCoverageMap_ST;
    float _UseOutlineCoverageMap;
    float _OutlineCutoff;
    float _OutlineWidth;
    float _OutlineWidthMode;
    float _OutlineFixWidth;
    float _OutlineVertexR2Width;
    float _OutlineDeleteMesh;
    float _OutlineZBias;
    float _OutlineDepthBias;
    float _OutlineBaseColorWeight;
    float4 _OutlineMask_ST;
    float _OutlineMaskStrength;
    float _OutlineUseSmoothNormals;
    float _HoSemanticWeight;
    float4 _HoSemanticMask_ST;
    float _CastShadows;
    float _TransparentHoCoverage;
    float _UseHoOIT;
    float _Cull;
    float _QueueOffset;
    float _QueueControl;
    float _SrcBlend;
    float _DstBlend;
    float _ZWrite;
    float _HoOITMaterialQueue;
    float _ClothMaterialVersion;
    float _StencilRef;
    float _StencilReadMask;
    float _StencilWriteMask;
    float _StencilComp;
    float _StencilPass;
    float _StencilFail;
    float _StencilZFail;
    float _OutlineStencilRef;
    float _OutlineStencilReadMask;
    float _OutlineStencilWriteMask;
    float _OutlineStencilComp;
    float _OutlineStencilPass;
    float _OutlineStencilFail;
    float _OutlineStencilZFail;
CBUFFER_END

TEXTURE2D(_ShadowStrengthMask);
TEXTURE2D(_ShadowReceiveMask);
TEXTURE2D(_ShadowColorTex);
TEXTURE2D(_Shadow2ndColorTex);
TEXTURE2D(_Shadow3rdColorTex);

TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_AlphaMask); SAMPLER(sampler_AlphaMask);
TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
TEXTURE2D(_PBRMap); SAMPLER(sampler_PBRMap);
TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
TEXTURE2D(_ReflectanceTex); SAMPLER(sampler_ReflectanceTex);
TEXTURE2D(_SmoothnessTex); SAMPLER(sampler_SmoothnessTex);
TEXTURE2D(_AOMap); SAMPLER(sampler_AOMap);
TEXTURE2D(_RealtimeAOMask); SAMPLER(sampler_RealtimeAOMask);
TEXTURE2D(_MatCapMap); SAMPLER(sampler_MatCapMap);
TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
TEXTURE2D(_HoTesionStretchBaseColor); SAMPLER(sampler_HoTesionStretchBaseColor);
TEXTURE2D(_HoTesionStretchNormal); SAMPLER(sampler_HoTesionStretchNormal);
TEXTURE2D(_HoTesionCompressionBaseColor); SAMPLER(sampler_HoTesionCompressionBaseColor);
TEXTURE2D(_HoTesionCompressionNormal); SAMPLER(sampler_HoTesionCompressionNormal);
TEXTURE2D(_OutlineMask); SAMPLER(sampler_OutlineMask);
TEXTURE2D(_OutlineColorMap); SAMPLER(sampler_OutlineColorMap);
TEXTURE2D(_OutlineCoverageMap); SAMPLER(sampler_OutlineCoverageMap);
TEXTURE2D(_OutlineWidthMask); SAMPLER(sampler_OutlineWidthMask);
TEXTURE2D(_OutlineZBiasMask); SAMPLER(sampler_OutlineZBiasMask);
TEXTURE2D(_HoSemanticMask); SAMPLER(sampler_HoSemanticMask);

bool ClothIsTransparent() { return _SurfaceMode > 1.5; }
float2 ClothOwnerBytes(uint owner) {
    return HoSurfaceOwnerEncode(owner);
}
float3 ClothSafeDirection(float3 direction, float3 fallback)
{
    float lengthSquared = dot(direction,direction);
    return lengthSquared > 1e-12 && lengthSquared < 1e30 ? direction * rsqrt(lengthSquared) : fallback;
}
float3 ClothFresnelTerm(float3 f0, float cosine)
{
    float grazing = 1.0 - saturate(cosine);
    float squared = grazing*grazing;
    return f0 + (1.0-f0) * (squared*squared*grazing);
}
#endif
