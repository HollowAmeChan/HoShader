#ifndef HO_EFFECT_INPUT_INCLUDED
#define HO_EFFECT_INPUT_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// One shared repeat sampler avoids D3D11's 16-sampler limit with five layers.
// Import masks as linear data. Texture ST is explicit so masks keep independent UVs.
TEXTURE2D(_MainTex);
TEXTURE2D(_MainMask);
TEXTURE2D(_HoSemanticWeightTex);
TEXTURE2D(_Layer2Tex);
TEXTURE2D(_Layer2Mask);
TEXTURE2D(_Layer3Tex);
TEXTURE2D(_Layer3Mask);
TEXTURE2D(_Layer4Tex);
TEXTURE2D(_Layer4Mask);
TEXTURE2D(_Layer5Tex);
TEXTURE2D(_Layer5Mask);
TEXTURE2D(_ShadowColorTex);
TEXTURE2D(_Shadow2ColorTex);
TEXTURE2D(_BrightColorTex);
TEXTURE2D(_Shadow3ColorTex);
TEXTURE2D(_ShadowMask);
TEXTURE2D(_ShadowBorderMask);
TEXTURE2D(_AOMap);
TEXTURE2D(_OutlineTex);
TEXTURE2D(_OutlineWidthMask);
TEXTURE2D(_OutlineZBiasMask);
TEXTURE2D(_MatCapTex);
TEXTURE2D(_MatCapBlendMask);
TEXTURE2D(_RimColorTex);
TEXTURE2D(_RimBlendMask);

CBUFFER_START(UnityPerMaterial)
float4 _Color, _MainColorB, _MainRamp, _MainUV, _MainScroll, _MainPivot;
float4 _MainPosition, _MainEuler, _MainScale, _MainMaskUV;
float _MainColorMode, _MainMapping, _MainSpace, _MainRotation, _MainAspect;
float _MainSharpness, _MainAxis, _MainDecalDepth, _MainDecalFront;
float _MainMaskMapping, _MainMaskChannel, _MainMaskInvert, _MainWeight, _MainBlend, _MainAlphaMode;
float _HoSemanticWeight, _HoSemanticMaskOn;

float4 _Layer2Color, _Layer2ColorB, _Layer2Ramp, _Layer2UV, _Layer2Scroll, _Layer2Pivot;
float4 _Layer2Position, _Layer2Euler, _Layer2Scale, _Layer2MaskUV;
float _Layer2ColorMode, _Layer2Mapping, _Layer2Space, _Layer2Rotation, _Layer2Aspect;
float _Layer2Sharpness, _Layer2Axis, _Layer2DecalDepth, _Layer2DecalFront;
float _Layer2MaskMapping, _Layer2MaskChannel, _Layer2MaskInvert, _Layer2Weight, _Layer2Blend, _Layer2AlphaMode;

float4 _Layer3Color, _Layer3ColorB, _Layer3Ramp, _Layer3UV, _Layer3Scroll, _Layer3Pivot;
float4 _Layer3Position, _Layer3Euler, _Layer3Scale, _Layer3MaskUV;
float _Layer3ColorMode, _Layer3Mapping, _Layer3Space, _Layer3Rotation, _Layer3Aspect;
float _Layer3Sharpness, _Layer3Axis, _Layer3DecalDepth, _Layer3DecalFront;
float _Layer3MaskMapping, _Layer3MaskChannel, _Layer3MaskInvert, _Layer3Weight, _Layer3Blend, _Layer3AlphaMode;

float4 _Layer4Color, _Layer4ColorB, _Layer4Ramp, _Layer4UV, _Layer4Scroll, _Layer4Pivot;
float4 _Layer4Position, _Layer4Euler, _Layer4Scale, _Layer4MaskUV;
float _Layer4ColorMode, _Layer4Mapping, _Layer4Space, _Layer4Rotation, _Layer4Aspect;
float _Layer4Sharpness, _Layer4Axis, _Layer4DecalDepth, _Layer4DecalFront;
float _Layer4MaskMapping, _Layer4MaskChannel, _Layer4MaskInvert, _Layer4Weight, _Layer4Blend, _Layer4AlphaMode;

float4 _Layer5Color, _Layer5ColorB, _Layer5Ramp, _Layer5UV, _Layer5Scroll, _Layer5Pivot;
float4 _Layer5Position, _Layer5Euler, _Layer5Scale, _Layer5MaskUV;
float _Layer5ColorMode, _Layer5Mapping, _Layer5Space, _Layer5Rotation, _Layer5Aspect;
float _Layer5Sharpness, _Layer5Axis, _Layer5DecalDepth, _Layer5DecalFront;
float _Layer5MaskMapping, _Layer5MaskChannel, _Layer5MaskInvert, _Layer5Weight, _Layer5Blend, _Layer5AlphaMode;

float _MainUseHSV, _MainHue, _MainSaturation, _MainValue, _MainHueSpeed;
float _Layer2UseHSV, _Layer2Hue, _Layer2Saturation, _Layer2Value, _Layer2HueSpeed;
float _Layer3UseHSV, _Layer3Hue, _Layer3Saturation, _Layer3Value, _Layer3HueSpeed;
float _Layer4UseHSV, _Layer4Hue, _Layer4Saturation, _Layer4Value, _Layer4HueSpeed;
float _Layer5UseHSV, _Layer5Hue, _Layer5Saturation, _Layer5Value, _Layer5HueSpeed;
float4 _MainTex_ST;
float _MainBlendBase;
float4 _ShadowColorTex_ST, _Shadow2ColorTex_ST, _BrightColorTex_ST, _Shadow3ColorTex_ST;
float4 _ShadowMask_ST, _ShadowBorderMask_ST, _AOMap_ST;
float4 _OutlineTex_ST, _OutlineWidthMask_ST, _OutlineZBiasMask_ST;
float4 _MatCapTex_ST, _MatCapBlendMask_ST, _RimColorTex_ST, _RimBlendMask_ST;
float4 _BrightColor, _ShadowColor, _Shadow2Color, _Shadow3Color, _OutlineColor;
float _RenderMode, _SurfaceEnabled, _CastShadows, _Cutoff, _ShadowClip, _Opacity, _ZWrite;
float _Lighting, _LightMin, _LightMax, _AmbientStrength, _AdditionalLightStrength;
float _UseShadow, _ShadowStrength, _ShadowBlend, _ShadowBorder, _ShadowBlur, _Shadow2Border, _Shadow2Blur;
float _Shadow3Border, _Shadow3Blur, _Shadow3Receive;
float _ShadowBorderMaskStrength, _AOStrength, _AODarken, _ReceiveShadow, _Shadow2Receive, _LightingUV;
float _EnableOutline, _OutlineWidth, _OutlineVertexWidth, _OutlineDeleteZero, _OutlineFixedWidth;
float _OutlineVertexColorMode;
float _OutlineZBias, _OutlineUV, _OutlineLighting, _OutlineShadow;
float4 _MatCapColor, _MatCapBlendUV1, _RimColor, _RimIndirColor;
float _UseMatCap, _MatCapBlend, _MatCapMaskUVMode, _MatCapBlendMode, _MatCapMainStrength;
float _MatCapZRotCancel, _MatCapPerspective, _MatCapVRParallaxStrength, _MatCapLod;
float _MatCapEnableLighting, _MatCapShadowMask, _MatCapBackfaceMask, _MatCapApplyTransparency;
float _UseRim, _RimBlend, _RimUVMode, _RimBlendMode, _RimMainStrength, _RimBorder, _RimBlur, _RimFresnelPower;
float _RimEnableLighting, _RimShadowMask, _RimBackfaceMask, _RimVRParallaxStrength, _RimApplyTransparency;
float _RimDirStrength, _RimDirRange, _RimIndirRange, _RimIndirBorder, _RimIndirBlur;
// Append URP-only layer controls after the existing material layout.
float4 _Layer2MatCapBlendUV1, _Layer2Orbit;
float4 _Layer3MatCapBlendUV1, _Layer3Orbit;
float4 _Layer4MatCapBlendUV1, _Layer4Orbit;
float4 _Layer5MatCapBlendUV1, _Layer5Orbit;
float4 _MainMatCapBlendUV1, _MainOrbit;
float _Layer2RotationSpeed, _Layer2MatCapZRotCancel, _Layer2MatCapPerspective, _Layer2MatCapVRParallaxStrength, _Layer2MatCapClamp;
float _Layer3RotationSpeed, _Layer3MatCapZRotCancel, _Layer3MatCapPerspective, _Layer3MatCapVRParallaxStrength, _Layer3MatCapClamp;
float _Layer4RotationSpeed, _Layer4MatCapZRotCancel, _Layer4MatCapPerspective, _Layer4MatCapVRParallaxStrength, _Layer4MatCapClamp;
float _Layer5RotationSpeed, _Layer5MatCapZRotCancel, _Layer5MatCapPerspective, _Layer5MatCapVRParallaxStrength, _Layer5MatCapClamp;
float _MainRotationSpeed, _MainMatCapZRotCancel, _MainMatCapPerspective, _MainMatCapVRParallaxStrength, _MainMatCapClamp;
CBUFFER_END

struct EffectAppData
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    float4 tangent : TANGENT;
    float2 uv0 : TEXCOORD0;
    float2 uv1 : TEXCOORD1;
    float2 uv2 : TEXCOORD2;
    float2 uv3 : TEXCOORD3;
    float4 color : COLOR;
    #if defined(EFFECT_OUTLINE) && defined(_HO_GD_OUTLINE)
        uint vertexID : SV_VertexID;
    #endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct EffectSurface
{
    float3 positionWS;
    float3 normalWS;
    float4 uv01;
    float4 uv23;
    float4 screenPos;
};
float2 EffectUV(EffectSurface s, float mode)
{
    if(mode < 0.5) return s.uv01.xy;
    if(mode < 1.5) return s.uv01.zw;
    if(mode < 2.5) return s.uv23.xy;
    return s.uv23.zw;
}
float EffectChannel(float4 t, float channel)
{
    if(channel > 3.5) return dot(t.rgb, float3(0.2126,0.7152,0.0722));
    return channel < 0.5 ? t.r : channel < 1.5 ? t.g : channel < 2.5 ? t.b : t.a;
}
#define EFFECT_SAMPLE(T, UV) SAMPLE_TEXTURE2D(T, sampler_LinearRepeat, UV)
#define EFFECT_SAMPLE_LOD(T, UV, LOD) SAMPLE_TEXTURE2D_LOD(T, sampler_LinearRepeat, UV, LOD)
#define EFFECT_SAMPLE_ST(T, UV) EFFECT_SAMPLE(T, (UV) * T##_ST.xy + T##_ST.zw)
#endif
