#ifndef HO_EFFECT_INPUT_INCLUDED
#define HO_EFFECT_INPUT_INCLUDED
#include "UnityCG.cginc"
#include "Lighting.cginc"

// One shared repeat sampler avoids D3D11's 16-sampler limit with five layers.
// Import masks as linear data. Texture ST is explicit so masks keep independent UVs.
UNITY_DECLARE_TEX2D_NOSAMPLER(_MainTex);
SamplerState sampler_LinearRepeat;

UNITY_DECLARE_TEX2D_NOSAMPLER(_MainMask);
float4 _Color, _MainColorB, _MainRamp, _MainUV, _MainScroll, _MainPivot;
float4 _MainPosition, _MainEuler, _MainScale, _MainMaskUV;
float _MainColorMode, _MainMapping, _MainSpace, _MainRotation, _MainAspect;
float _MainSharpness, _MainAxis, _MainDecalDepth, _MainDecalFront;
float _MainMaskMapping, _MainMaskChannel, _MainMaskInvert, _MainWeight, _MainBlend, _MainAlphaMode;

UNITY_DECLARE_TEX2D_NOSAMPLER(_Layer2Tex);
UNITY_DECLARE_TEX2D_NOSAMPLER(_Layer2Mask);
float4 _Layer2Color, _Layer2ColorB, _Layer2Ramp, _Layer2UV, _Layer2Scroll, _Layer2Pivot;
float4 _Layer2Position, _Layer2Euler, _Layer2Scale, _Layer2MaskUV;
float _Layer2ColorMode, _Layer2Mapping, _Layer2Space, _Layer2Rotation, _Layer2Aspect;
float _Layer2Sharpness, _Layer2Axis, _Layer2DecalDepth, _Layer2DecalFront;
float _Layer2MaskMapping, _Layer2MaskChannel, _Layer2MaskInvert, _Layer2Weight, _Layer2Blend, _Layer2AlphaMode;

UNITY_DECLARE_TEX2D_NOSAMPLER(_Layer3Tex);
UNITY_DECLARE_TEX2D_NOSAMPLER(_Layer3Mask);
float4 _Layer3Color, _Layer3ColorB, _Layer3Ramp, _Layer3UV, _Layer3Scroll, _Layer3Pivot;
float4 _Layer3Position, _Layer3Euler, _Layer3Scale, _Layer3MaskUV;
float _Layer3ColorMode, _Layer3Mapping, _Layer3Space, _Layer3Rotation, _Layer3Aspect;
float _Layer3Sharpness, _Layer3Axis, _Layer3DecalDepth, _Layer3DecalFront;
float _Layer3MaskMapping, _Layer3MaskChannel, _Layer3MaskInvert, _Layer3Weight, _Layer3Blend, _Layer3AlphaMode;

UNITY_DECLARE_TEX2D_NOSAMPLER(_Layer4Tex);
UNITY_DECLARE_TEX2D_NOSAMPLER(_Layer4Mask);
float4 _Layer4Color, _Layer4ColorB, _Layer4Ramp, _Layer4UV, _Layer4Scroll, _Layer4Pivot;
float4 _Layer4Position, _Layer4Euler, _Layer4Scale, _Layer4MaskUV;
float _Layer4ColorMode, _Layer4Mapping, _Layer4Space, _Layer4Rotation, _Layer4Aspect;
float _Layer4Sharpness, _Layer4Axis, _Layer4DecalDepth, _Layer4DecalFront;
float _Layer4MaskMapping, _Layer4MaskChannel, _Layer4MaskInvert, _Layer4Weight, _Layer4Blend, _Layer4AlphaMode;

UNITY_DECLARE_TEX2D_NOSAMPLER(_Layer5Tex);
UNITY_DECLARE_TEX2D_NOSAMPLER(_Layer5Mask);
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
#define EFFECT_MAP(T) UNITY_DECLARE_TEX2D_NOSAMPLER(T); float4 T##_ST;
EFFECT_MAP(_ShadowColorTex)
EFFECT_MAP(_Shadow2ColorTex)
EFFECT_MAP(_BrightColorTex)
EFFECT_MAP(_Shadow3ColorTex)
EFFECT_MAP(_ShadowMask)
EFFECT_MAP(_ShadowBorderMask)
EFFECT_MAP(_AOMap)
EFFECT_MAP(_OutlineTex)
EFFECT_MAP(_OutlineWidthMask)
EFFECT_MAP(_OutlineZBiasMask)
EFFECT_MAP(_MatCapTex)
EFFECT_MAP(_MatCapBlendMask)
EFFECT_MAP(_RimColorTex)
EFFECT_MAP(_RimBlendMask)
#undef EFFECT_MAP
float4 _BrightColor, _ShadowColor, _Shadow2Color, _Shadow3Color, _OutlineColor;
float _RenderMode, _SurfaceEnabled, _CastShadows, _Cutoff, _ShadowClip, _Opacity;
float _Lighting, _LightMin, _LightMax, _AmbientStrength, _AdditionalLightStrength;
float _UseShadow, _ShadowStrength, _ShadowBlend, _ShadowBorder, _ShadowBlur, _Shadow2Border, _Shadow2Blur;
float _Shadow3Border, _Shadow3Blur, _Shadow3Receive;
float _ShadowSoftLightMode;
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
#define EFFECT_SAMPLE(T, UV) T.Sample(sampler_LinearRepeat, UV)
#define EFFECT_SAMPLE_ST(T, UV) EFFECT_SAMPLE(T, (UV) * T##_ST.xy + T##_ST.zw)
#endif
