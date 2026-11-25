#ifndef HOSHADER_ENDFIELD_LIGHTING_INCLUDED
#define HOSHADER_ENDFIELD_LIGHTING_INCLUDED
#include "EndfieldGeometry.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "EndfieldEye.hlsl"
#include "EndfieldNativeMainComposition.hlsl"
#include "EndfieldVfxColorAdjustment.hlsl"
half EndfieldPow5(half x) { half x2=x*x; return x2*x2*x; }
#include "EndfieldShadowLut.hlsl"
struct EndfieldSurface
{
    half3 albedo, normal, diffuseNormal, tangent, view, diffuseTint;
    half3 shadowLutAlbedo;
    float3 geometricNormal;
    half metallic, roughness, reflectivity, ao, alpha;
    half hairAnisoMask, hairAnisoIntensity, hairTangentSign, hairTangentBlend;
    half4 skinCmm;
    float skinCameraForwardXZ;
    float3 skinHighlight;
    float hairStrokeSample, hairLineSample;
    float3 silkShadowAlbedo, silkTangent;
    float silkAnisotropy, silkViewOpacity, silkSpecularIntensity, silkTangentSign;
    #if defined(_CHARACTER_FUR)
    float furDiffuseLift, furLayer, furNoiseSampleR;
    #endif
    #if defined(_CLEARCOAT)
    float clearCoatMask;
    #endif
    float2 uv;
};
#include "EndfieldHair.hlsl"
#include "EndfieldSkin.hlsl"
#include "EndfieldSilk.hlsl"
#include "EndfieldSpecRamp.hlsl"
bool EndfieldIsNativeSkin()
{
    return (_MaterialType < 0.5h || (_MaterialType > 1.5h && _MaterialType < 2.5h));
}
void EndfieldSkinReferenceAxes(out float3 x, out float3 y, out float3 z)
{
    x = float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20);
    y = float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21);
    z = float3(UNITY_MATRIX_M._m02, UNITY_MATRIX_M._m12, UNITY_MATRIX_M._m22);
    if (_SkinNativeReferenceFrameEnabled > 0.5)
    {
        x = _SkinNativeReferenceFrameX.xyz;
        y = _SkinNativeReferenceFrameY.xyz;
        z = _SkinNativeReferenceFrameZ.xyz;
    }
}
// Face SDF is evaluated in the animated head frame, never object/world fixed axes.
half EndfieldFaceSDF(float2 uv, half3 lightDirection)
{
    half3 f = SafeNormalize(_HeadForward.xyz);
    half3 r = SafeNormalize(_HeadRight.xyz);
    half3 u = SafeNormalize(_HeadUp.xyz);
    half3 projectedLight = lightDirection - u * dot(lightDirection,u);
    half3 planarLight = dot(projectedLight,projectedLight) > 0.0001h ? normalize(projectedLight) : f;
    half side = dot(planarLight, r);
    float2 sampleUV = float2(side < 0 ? 1.0 - uv.x : uv.x, uv.y);
    half2 fields = SAMPLE_TEXTURE2D_LOD(_SDFLightmap, sampler_SDFLightmap, sampleUV, 0).rg;
    half frontDot = dot(planarLight, f);
    // The native SDF stores a continuous response in the average of RG.
    // Its interval changes with light angle; it is not a hard threshold.
    half3 cameraBack = SafeNormalize(UNITY_MATRIX_V[2].xyz);
    half3 cameraPlanar = SafeNormalize(cameraBack - u * dot(cameraBack,u));
    half backWrap = saturate(dot(planarLight,cameraPlanar)) * saturate(-frontDot);
    half wrapped = frontDot + backWrap * 0.5h * (1.0h-frontDot*frontDot);
    half halfWrap = wrapped * 0.5h;
    half threshold = clamp(0.5h-halfWrap,0.001h,0.999h);
    half lo = max(2.0h*threshold-1.0h,0.0h), hi = min(2.0h*threshold,1.0h);
    half t = saturate((dot(fields,half2(0.5h,0.5h))-lo)/max(hi-lo,0.001h));
    return saturate(t*t*(3.0h-2.0h*t)+ceil(halfWrap)*halfWrap);
}

half3 EndfieldDiffuseResponse(EndfieldSurface s, half grade, half visibility)
{
    half3 shaded = s.albedo * _ShadowColorBrightness;
    half shadedLuma = dot(shaded,half3(0.2126729h,0.7152h,0.072175h));
    shaded = max(shadedLuma + _ShadowColorSaturation*(shaded-shadedLuma),0.0h);
    #if defined(_SILK_STOCKINGS)
    if(_MaterialType>0.5h&&_MaterialType<1.5h)shaded=s.silkShadowAlbedo;
    #endif
    if (_SkinLutStrength > 0.0h)
        shaded = lerp(shaded,EndfieldSkinLookup(EndfieldIsNativeSkin()?s.shadowLutAlbedo:s.albedo),_SkinLutStrength);
    if (_UseDiffRamp < 0.5h)
    {
        half lit = smoothstep(0.5h-0.12h,0.5h+0.12h,min(grade,visibility));
        return lerp(shaded,s.albedo*s.diffuseTint,lit);
    }

    half4 response = SAMPLE_TEXTURE2D_LOD(_DiffRampMap,sampler_LinearClamp,half2(saturate(grade),_RampRow),0);
    half3 cameraBack = SafeNormalize(UNITY_MATRIX_V[2].xyz);
    half viewAlpha = SAMPLE_TEXTURE2D_LOD(_DiffRampMap,sampler_LinearClamp,
        half2(saturate(dot(s.diffuseNormal,cameraBack)*0.5h+0.5h),_RampRow),0).a;
    half litWeight = min(response.a,s.ao) * visibility;
    half3 dark = shaded * 0.7h;
    half3 deep = dark * 0.65h;
    half deepLuma = dot(deep,half3(0.2126729h,0.7152h,0.072175h));
    deep = max(deepLuma + 1.2h*(deep-deepLuma),0.0h);
    half3 shadowBranch = lerp(deep,dark,saturate(viewAlpha*s.ao+response.a));
    half3 composed = lerp(shadowBranch,s.albedo*s.diffuseTint,litWeight);
    half chroma = Max3(response.r,response.g,response.b)-Min3(response.r,response.g,response.b);
    half3 tinted = composed * (1.0h-chroma+response.rgb*chroma);
    half targetLuma = dot(composed,half3(0.2126729h,0.7152h,0.072175h));
    half tintLuma = dot(tinted,half3(0.2126729h,0.7152h,0.072175h));
    // RD RGB is a chromatic correction, not an albedo multiplier. Restore
    // luminance after it, otherwise low green values produce rust-red cloth.
    return max(tinted * clamp(targetLuma/max(tintLuma,0.001h),0.0h,1.5h),0.0h);
}
#if defined(_CLEARCOAT)
float3 EndfieldClearCoatNormal(EndfieldSurface surface)
{
    return lerp(surface.geometricNormal, surface.normal, _ClearCoatNormalMode);
}
#endif

half3 EndfieldSpecular(EndfieldSurface s, Light light, float castShadow,
    bool evaluateClearCoat, out float3 sourceMainSpecularColor,
    out float3 sourceEnvironmentF0, out float2 sourceSpecRampUV,
    out float3 clearCoatF0, out float3 clearCoatDiffuseTransmission)
{
    sourceMainSpecularColor = 0.0;
    sourceEnvironmentF0 = 0.0;
    sourceSpecRampUV = 0.0;
    clearCoatF0 = 0.0;
    clearCoatDiffuseTransmission = 1.0;
    // The source Eye family also renders brows. Neither variant has the
    // generic cloth/body GGX lobe, even when iris geometry is disabled.
    if (_MaterialType > 3.5h && _MaterialType < 4.5h) return 0.0h.xxx;
    half3 h = SafeNormalize(light.direction + s.view);
    half nl = saturate(dot(s.normal,light.direction));
    half nh = saturate(dot(s.normal,h));
    half nv = saturate(dot(s.normal,s.view));
    half lh = saturate(dot(light.direction,h));
    half rough = max(s.roughness, 0.08h);
    half a2 = max(rough * rough * rough * rough, 0.0001h);
    half d = nh * nh * (a2 - 1.0h) + 1.0h;
    half distribution = a2 / max(PI * d * d, 0.0001h);
    half k = (rough + 1.0h) * (rough + 1.0h) * 0.125h;
    half visibility = rcp(max((nv * (1.0h-k) + k) * (nl * (1.0h-k) + k) * 4.0h, 0.001h));
    half3 f0 = lerp(0.08h * s.reflectivity, s.albedo, s.metallic);
    half3 fresnel = f0 + (1.0h-f0) * EndfieldPow5(1.0h-lh);
    half lobe = min(distribution * visibility * nl, 12.0h);
    bool clothNative = _MaterialType > 0.5h && _MaterialType < 1.5h;
    half3 clothSpecular = 0;
    if (clothNative)
    {
        // HGRP_CharacterNPR_Fix 550-595: the cloth half-vector tracks the
        // camera, and its NDF/visibility are not the generic GGX above.
        // Keep these intermediate values float: the near-mirror denominator
        // can be ~3.7e-9, below half's range even though the final lobe is capped.
        float3 cameraBack = float3(UNITY_MATRIX_I_V._m02, UNITY_MATRIX_I_V._m12, UNITY_MATRIX_I_V._m22);
        float3 cameraModified = SafeNormalize(float3(cameraBack.x, lerp(0.5,light.direction.y,castShadow), cameraBack.z));
        float3 clothHalf = SafeNormalize((castShadow+2.0) * s.view + light.direction*castShadow + 2.0 * cameraModified);
        float clothNH = clamp(dot(s.normal, clothHalf), -1.0, 1.0);
        float clothNV = saturate(dot(s.normal, s.view));
        float perceptualRoughness = saturate(s.roughness);
        float clothAlpha = max(perceptualRoughness * perceptualRoughness, 0.0078125);
        float clothAlphaSq = clothAlpha * clothAlpha;
        float clothDenominator = (clothNH * clothAlphaSq - clothNH) * clothNH + 1.0;
        float clothNdf = clothAlphaSq / max(clothDenominator * clothDenominator, 1e-12);
        float clothLobe = clamp(clothNdf * 0.5 / (clothNV * 2.0 + clothAlpha + 0.0001)
            - 0.00006103515625, 0.0, 20.0);
        #if defined(_SILK_STOCKINGS)
        clothLobe+=EndfieldNativeSilkAnisotropicLobe(s.normal,s.silkTangent,s.silkTangentSign,
            s.view,clothHalf,s.roughness,s.silkAnisotropy,s.silkViewOpacity,s.silkSpecularIntensity);
        #endif
        half3 clothF0 = lerp(0.04h * s.reflectivity, s.albedo, s.metallic);
        sourceEnvironmentF0 = clothF0;
        half3 clothRamp = 1.0h.xxx;
        bool useBaseRamp = _UseSpecRamp > 0.5h;
        #if defined(_CLEARCOAT)
        useBaseRamp = useBaseRamp && !evaluateClearCoat;
        #endif
        if (useBaseRamp)
        {
            float2 clothRsUV = EndfieldClothSpecRampQuery(clothNdf, clothAlpha,
                perceptualRoughness, s.metallic, clothNV, _SpecRampIridescentMode);
            sourceSpecRampUV = clothRsUV;
            half3 authoredRs = SAMPLE_TEXTURE2D_LOD(_SpecRampMap, sampler_LinearClamp, clothRsUV, 0).rgb;
            half rsWeight = saturate(_SpecRampStrength * _ClothRsStrength);
            // Formal source materials use RS directly. A lerp evaluated at
            // weight1 may round (RS-1)+1 before either original F0 consumer.
            clothRamp = rsWeight == 1.0 ? authoredRs : lerp(1.0h.xxx, authoredRs, rsWeight);
            sourceEnvironmentF0 = EndfieldClothSpecRampEnvironmentF0(clothF0, clothRamp, _SpecRampIridescentMode);
        }
        clothSpecular = clothF0 * clothRamp * (half)clothLobe;
        sourceMainSpecularColor = clothF0 * clothRamp;
        #if defined(_CLEARCOAT)
        // Dry CharacterNPR cloth_03 forward variant, build 20260711_22ed0593, entry 567.
        if (evaluateClearCoat && s.clearCoatMask > 0.001)
        {
            float3 coatNormal = EndfieldClearCoatNormal(s);
            float coatNV = saturate(dot(coatNormal, s.view));
            float coatNH = clamp(dot(coatNormal, clothHalf), -1.0, 1.0);
            clearCoatF0 = (0.04 + 0.96 * _ClearCoatMetallic) * _ClearCoatColor.rgb;
            if (_UseSpecRamp > 0.5)
                clearCoatF0 *= SAMPLE_TEXTURE2D_LOD(_SpecRampMap, sampler_LinearClamp,
                    float2(coatNV * coatNV, 0.5), 0).rgb;

            float grazing = 1.0 - saturate(dot(s.view, clothHalf));
            float grazingSq = grazing * grazing;
            float fresnelWeight = grazing * grazingSq * grazingSq;
            float3 maskedFresnel = lerp(clearCoatF0, 1.0, fresnelWeight) * s.clearCoatMask;
            float coatRoughness = 1.0 - _ClearCoatSmoothness;
            float coatAlpha = max(coatRoughness * coatRoughness, 0.0078125);
            float coatAlphaSq = coatAlpha * coatAlpha;
            precise float coatNHSq = coatNH * coatNH;
            precise float coatDenominator = (1.0 - coatNHSq) + coatAlphaSq * coatNHSq;
            precise float coatDenominatorSq = coatDenominator * coatDenominator;
            precise float coatNdf = coatDenominatorSq == coatAlphaSq
                ? 1.0
                : coatAlphaSq / max(coatDenominatorSq, 1e-12);
            float coatVisibility = 0.5 / (coatNV * 2.0 + coatAlpha + 0.0001);
            float3 coveredBase = 1.0 - maskedFresnel;
            clothSpecular = clothSpecular * coveredBase * coveredBase
                + clamp(coatNdf * coatVisibility * maskedFresnel, 0.0, 20.0);
            clearCoatDiffuseTransmission = 1.0 - s.clearCoatMask * maskedFresnel;
        }
        #endif
    }
    half3 spec = (clothNative ? clothSpecular : fresnel * lobe) * _SpecularStrength;
    if (_UseSpecRamp > 0.5h && !clothNative)
    {
        half3 ramp = SAMPLE_TEXTURE2D_LOD(_SpecRampMap, sampler_LinearClamp, float2(nh,rough), 0).rgb;
        spec *= lerp(1.0h.xxx,ramp,_SpecRampStrength);
    }
    return spec;
}
void EndfieldEvaluateLight(EndfieldSurface s, Light light, half externalShadow, bool mainLight,
    out half3 diffuse, out half3 specular)
{
    half visibility = lerp(1.0h, light.shadowAttenuation, _ReceiveShadows) * externalShadow;
    half nl = dot(s.diffuseNormal,light.direction);
    #if defined(_CHARACTER_FUR)
    if (mainLight)
        nl = _FurNoise == 0.0 ? clamp(nl + s.furDiffuseLift, -1.0, 1.0)
            : EndfieldFurNoiseMainNoL(_FurTTIntensity, s.furNoiseSampleR, _FurNoise,
                s.furLayer, s.diffuseNormal, light.direction, UNITY_MATRIX_V[2].xyz);
    #endif
    half3 cameraBack = SafeNormalize(UNITY_MATRIX_V[2].xyz);
    half3 cameraFlat = SafeNormalize(half3(cameraBack.x,0.000061035h,cameraBack.z));
    half3 lightFlat = SafeNormalize(half3(light.direction.x,0.000061035h,light.direction.z));
    half cameraFade = saturate(2.0h*(0.75h-abs(cameraBack.y)));
    cameraFade = cameraFade*cameraFade*(3.0h-2.0h*cameraFade);
    half wrap = saturate(dot(cameraFlat,lightFlat))*cameraFade;
    half grade = saturate((nl+wrap*(0.5h-0.5h*nl*nl))*0.5h+0.5h);
    if (_MaterialType > 3.5h && _MaterialType < 4.5h && _EyeNative > 0.5h)
        grade = saturate(dot(s.diffuseNormal,EndfieldEyePlanarLight(light.direction))*0.5h+0.5h);
    if (_MaterialType > 1.5h && _MaterialType < 2.5h)
    {
        half cmmGeometry = EndfieldIsNativeSkin() ? s.skinCmm.g
            : SAMPLE_TEXTURE2D_LOD(_SDFMask,sampler_SDFMask,s.uv,0).g;
        half geometryWeight = cmmGeometry;
        half sdf = EndfieldFaceSDF(s.uv,light.direction);
        grade = lerp(sdf,saturate(nl*0.5h+0.5h),geometryWeight);
    }
    half3 radiance = light.color * light.distanceAttenuation * _DirectIntensity;
    EndfieldSurface diffuseSurface = s;
    EndfieldNativeSkinData nativeSkin = (EndfieldNativeSkinData)0;
    bool skinNative = EndfieldIsNativeSkin();
    if (skinNative)
    {
        nativeSkin = EndfieldNativeSkinMaterial(s,s.skinCmm,_MaterialType > 1.5h,s.skinCameraForwardXZ);
        diffuseSurface.albedo = nativeSkin.rimAlbedo;
    }
    half3 diffuseColor = EndfieldDiffuseResponse(diffuseSurface,grade,visibility);
    diffuse = diffuseColor * (1.0h-s.metallic) * radiance;
    if (skinNative) diffuse *= 0.96h;
    if (skinNative)
    {
        // URP radiance/shadow adapter. Original CP illumination and its
        // screen-shadow field must be supplied before claiming game parity.
        half rampA = _UseDiffRamp > 0.5h ? SAMPLE_TEXTURE2D_LOD(_DiffRampMap,
            sampler_LinearClamp,half2(grade,_RampRow),0).a : grade;
        half attenuation = min(rampA,s.ao)*visibility;
        half ambientDiffuse = lerp(0.7h,1.0h,attenuation)*(attenuation*0.5h+0.5h);
        float3 nativeSpec = EndfieldNativeSkinSpecular(s,nativeSkin,light.direction,cameraBack,visibility);
        float3 highlight = mainLight && _MaterialType > 1.5h
            ? s.skinHighlight*_FaceLipStrength : 0.0.xxx;
        specular = (nativeSpec*_SpecularStrength+highlight)*radiance*ambientDiffuse;
    }
    else if (_MaterialType > 2.5h && _MaterialType < 3.5h)
    {
        half3 hairSpecular;
        half lineMod;
        EndfieldNativeHairLobes(s, light.direction, 1.0, hairSpecular, lineMod);
        diffuse = EndfieldNativeHairLineDiffuse(diffuse * 0.96h, lineMod);
        // URP lighting adapter only. Native CharacterParams13.w/specAmbInt
        // are not material values and remain a separate integration task.
        specular = hairSpecular * radiance * visibility * _SpecularStrength;
    }
    else
    {
        float3 sourceF0, environmentF0, coatF0, diffuseTransmission;
        float2 specRampUV;
        specular = EndfieldSpecular(s, light, 1.0, false, sourceF0, environmentF0, specRampUV, coatF0, diffuseTransmission)
            * radiance * visibility;
        diffuse *= diffuseTransmission;
    }
}
#include "EndfieldIlluminationBinding.hlsl"

#if defined(_CHARACTER_VFX_SPECIAL)
#include "EndfieldClothVfxBinding.hlsl"
#endif

TEXTURE2D_X_FLOAT(_EndfieldOpaqueHairReceiverDepth);
float _EndfieldOpaqueHairReceiverValid;

half4 EndfieldFragment(EndfieldVaryings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    EndfieldClipOverlayFromSurface();
    if (_HairNativeDepthEquality > .5 && _MaterialType > 2.5 && _MaterialType < 3.5 && _Surface < .5)
    {
        // Source opaque Hair uses ZTest Equal against its selective PreGB.
        // The ordinary preview depth test is LEqual; retain the source actor
        // equality using this camera's already-generated receiver raw depth.
        clip(_EndfieldOpaqueHairReceiverValid - .5);
        float receiverDepth = LOAD_TEXTURE2D_X(_EndfieldOpaqueHairReceiverDepth, uint2(input.positionCS.xy)).r;
        clip(input.positionCS.z == receiverDepth ? 1.0 : -1.0);
    }
    EndfieldSurface s = (EndfieldSurface)0;
    s.view = GetWorldSpaceNormalizeViewDir(input.positionWS);
    s.tangent = SafeNormalize(input.tangentWS.xyz);
    s.uv = input.uv;
    #if defined(_CHARACTER_VFX_SPECIAL)
    EndfieldClothVfxParameters vfxParams=EndfieldBoundClothVfxParameters();
    EndfieldClothVfxSamples vfxSamples=EndfieldSampleClothVfx(input.uv,input.uv1,vfxParams,EndfieldClothVfxTime(_Time.y));
    #endif
    s.geometricNormal=NormalizeNormalPerPixel(input.normalWS)*IS_FRONT_VFACE(facing,1.0,2.0*_BackFaceNormalFlip-1.0);
    s.diffuseTint = 1.0h.xxx;
    half3 eyeLightingNormal = 0, eyeMatcapNormal = 0;
    half eyeOutsideIris = 0;
    if (_MaterialType > 3.5h && _MaterialType < 4.5h)
    {
        if (_EyeNative > 0.5h)
            EndfieldEyeGeometry(input,s.view,s.uv,eyeLightingNormal,eyeMatcapNormal,eyeOutsideIris);
        else
        {
        half3 n = NormalizeNormalPerPixel(input.normalWS);
        half3 b = cross(n,s.tangent)*input.tangentWS.w;
        half2 viewTS = half2(dot(s.view,s.tangent),dot(s.view,b));
        s.uv -= clamp(viewTS/max(abs(dot(s.view,n)),0.25h),-2.0h,2.0h) * _EyeParallax;
        }
    }
    half4 baseSample = ENDFIELD_SAMPLE_SURFACE_TEXTURE2D(_BaseMap,sampler_BaseMap,s.uv,EndfieldNativeSurfaceSamplingEnabled());
    half4 base = baseSample * _BaseColor;
    #if defined(_CHARACTER_FUR)
    base = EndfieldFurColor(base, input.uv1.x, input.uv);
    #endif
    if (_AlphaClip > 0.5h && _ForwardAlphaClip > 0.5) clip(base.a-_Cutoff);
    s.alpha = base.a;
    #if defined(_CHARACTER_FUR)
    s.alpha = EndfieldFurCoverage(s.uv, input.uv1.x, input.normalWS, s.view, s.furNoiseSampleR);
    s.furLayer = input.uv1.x;
    s.furDiffuseLift = input.uv1.x * _FurTTIntensity;
    #if !defined(_CHARACTER_VFX_SPECIAL)
    clip(s.alpha - 0.003);
    #endif
    #endif
    #if defined(_CHARACTER_VFX_SPECIAL)
    if (_MaterialType > .5 && _MaterialType < 1.5 && vfxSamples.valid)
        s.alpha *= EndfieldClothVfxTotalMaterialAlphaFactor(vfxSamples.rawCoverage,vfxParams);
    #if defined(_CHARACTER_FUR)
    clip(s.alpha - 0.003);
    #endif
    #endif
    s.albedo = base.rgb;
    if (EndfieldIsNativeSkin()) s.albedo = EndfieldNativeSkinEmotionAlbedo(s.uv,s.albedo);
    s.shadowLutAlbedo = s.albedo;
    #if defined(_CHARACTER_FUR)
    float sourceFurNormalZBeforeScale;
    s.normal=EndfieldNormalWSWithFurInputs(input,s.uv,
        IS_FRONT_VFACE(facing,1.0,2.0*_BackFaceNormalFlip-1.0),sourceFurNormalZBeforeScale);
    #else
    s.normal = EndfieldNormalWS(input,s.uv,IS_FRONT_VFACE(facing,1.0,2.0*_BackFaceNormalFlip-1.0));
    #endif
    if (_MaterialType > 3.5h && _MaterialType < 4.5h && _EyeNative > 0.5h)
    {
        s.normal = eyeLightingNormal;
        s.diffuseTint = EndfieldEyeBrightTint(base.a,eyeOutsideIris);
    }
    half4 packed = ENDFIELD_SAMPLE_SURFACE_TEXTURE2D(_PackedMap,sampler_PackedMap,s.uv,EndfieldNativeSurfaceSamplingEnabled());
    s.metallic = saturate(_Metallic * lerp(1.0h,packed.r,_UsePackedMap));
    half authoredRoughness = _Roughness * lerp(1.0h,1.0h-packed.a,_UsePackedMap);
    bool nativeIllumination = EndfieldUsesNativeIllumination();
    s.roughness = EndfieldIsNativeSkin() || nativeIllumination ? saturate(authoredRoughness) : clamp(authoredRoughness,0.05h,1.0h);
    if (nativeIllumination && _MaterialType > 0.5h && _MaterialType < 1.5h && _UsePackedMap > 0.5h)
    {
        // Original _METALLICSPECGLOSSMAP selects authored R/A directly. The
        // material's scalar _Metallic/_Smoothness belong to its no-map variant.
        s.metallic = packed.r;
        s.roughness = 1.0h-packed.a;
    }
    // Normal-variance filtering suppresses subpixel sparkle on patterned cloth.
    float variance = dot(ddx(s.normal),ddx(s.normal))+dot(ddy(s.normal),ddy(s.normal));
    if (!EndfieldIsNativeSkin() && !nativeIllumination) s.roughness = sqrt(saturate(s.roughness*s.roughness + min(variance*0.2,0.25)));
    s.reflectivity = lerp(_Reflectivity,packed.g,_UsePackedMap);
    s.ao = lerp(1.0h,lerp(1.0h,packed.b,_UsePackedMap),_OcclusionStrength);
    #if defined(_CHARACTER_FUR)
    // Audited mapped Fur769 uses original tangent Z before BumpScale,
    // not the density/noise map, normalized WS normal or packed AO.
    // The selected source has no Packed-map AO and dormant terrain/snow blend.
    if (_NormalEncoding > 0.5 && _UseBumpMap > 0.5 && _UsePackedMap < 0.5)
        s.ao = EndfieldFurNormalOcclusion(sourceFurNormalZBeforeScale,_FurAO,input.uv1.x);
    else
        s.ao *= lerp(_FurAO,1.0,input.uv1.x);
    #endif
    if (EndfieldIsNativeSkin())
    {
        // Selected native Body/Face read the original texture alpha for AO.
        // BaseColor alpha is not a consumer in either original pixel program.
        s.ao = lerp(1.0h,baseSample.a,_OcclusionStrength);
        s.skinCmm = EndfieldNativeSkinCmm(s.uv);
        float3 rx,ry,rz;EndfieldSkinReferenceAxes(rx,ry,rz);
        s.skinCameraForwardXZ = EndfieldNativeSkinCameraForwardXZ(UNITY_MATRIX_V[2].xyz,rx,rz);
        // The original UV/view-dependent texture query is independent of the
        // light loop. Evaluate its derivatives here, before varying light
        // iteration, and reuse the result for the main light only.
        if(_MaterialType>1.5h) s.skinHighlight=EndfieldNativeSkinHighlight(s.uv,s.view,rx,ry);
    }
    s.hairAnisoMask = saturate(packed.g);
    s.hairAnisoIntensity = saturate(packed.a);
    s.diffuseNormal = s.normal;
    #if defined(_CLEARCOAT)
    if (nativeIllumination && _MaterialType > 0.5h && _MaterialType < 1.5h)
        s.clearCoatMask = ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_ClearCoatMask, sampler_LinearRepeat, s.uv).r;
    #endif
    #if defined(_SILK_STOCKINGS)
    if(_MaterialType>0.5h&&_MaterialType<1.5h)
    {
        float3 shadowAlbedo=EndfieldIlluminationSaturation(s.albedo*_ShadowColorBrightness,_ShadowColorSaturation);
        float4 silkMask=1.0;
        if(_SilkStockingsAdvance>0.5)
            silkMask=ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_SilkStockingsMask,sampler_LinearRepeat,s.uv);
        // Captured showroom is dry. Rain/snow weather-byte transport and its
        // surface overlays require an independent per-actor producer.
        EndfieldSilkMaterial silk=EndfieldNativeSilkMaterial(baseSample,_BaseColor,
            shadowAlbedo,s.roughness,dot(s.normal,s.view),0.0,silkMask);
        s.albedo=silk.albedo; s.silkShadowAlbedo=silk.shadowAlbedo; s.roughness=silk.roughness;
        s.silkAnisotropy=silk.anisotropy; s.silkViewOpacity=silk.viewOpacity;
        s.silkSpecularIntensity=silk.specularIntensity;
        s.silkTangent=EndfieldNativeSilkTangent(s.normal,input.tangentWS.xyz);
        s.silkTangentSign=input.tangentWS.w;
    }
    #endif
    if (_MaterialType > 2.5h && _MaterialType < 3.5h)
    {
        EndfieldNativeHairSetup(input, IS_FRONT_VFACE(facing, 1.0h, 2.0h*_BackFaceNormalFlip-1.0h), packed, s);
    }

    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
    half externalShadow = 1.0h;
    half3 externalRim = 0, externalGI = 0;
    if (_EndfieldExternalFlags.x > 0.5 && _ExternalSelfShadow > 0)
        externalShadow *= lerp(1.0h,SAMPLE_TEXTURE2D_X(_EndfieldSelfShadowTexture,sampler_LinearClamp,screenUV).r,_ExternalSelfShadow);
    if (_EndfieldExternalFlags.z > 0.5 && _ExternalHairShadow > 0 && _MaterialType > 1.5h && _MaterialType < 2.5h)
        externalShadow *= lerp(1.0h,SAMPLE_TEXTURE2D_X(_EndfieldHairShadowTexture,sampler_LinearClamp,screenUV).r,_ExternalHairShadow);
    if (_EndfieldExternalFlags.y > 0.5 && _ExternalScreenRim > 0)
        externalRim = SAMPLE_TEXTURE2D_X(_EndfieldScreenRimTexture,sampler_LinearClamp,screenUV).rgb * _ExternalScreenRim;
    if (_EndfieldExternalFlags.w > 0.5 && _ExternalGI > 0)
        externalGI = SAMPLE_TEXTURE2D_X(_EndfieldGITexture,sampler_LinearClamp,screenUV).rgb * _ExternalGI;
    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.normalWS = s.normal;
    inputData.viewDirectionWS = s.view;
    inputData.normalizedScreenSpaceUV = screenUV;
    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
        inputData.shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
    #endif
    Light mainLight = GetMainLight(inputData.shadowCoord,input.positionWS,half4(1,1,1,1));
    half3 diffuse = 0, specular = 0;
    EndfieldIlluminationDiagnostics nativeDiagnostic=(EndfieldIlluminationDiagnostics)0;
    EndfieldPunctualMaterialContext nativePunctual=(EndfieldPunctualMaterialContext)0;
    float3 nativeRadiance=0,nativeDiffuseColor=0;
    float3 nativePostMainAdditive=0,nativeMainCompositionDelta=0;
    uint meshLayers = GetMeshRenderingLayer();
    if (nativeIllumination)
    {
        Light resolvedLight; float3 authored;
        EndfieldIlluminationResult nativeResult = EndfieldEvaluateNativeMain(s,input,mainLight,
            screenUV,externalShadow,eyeMatcapNormal,eyeOutsideIris,resolvedLight,authored,
            nativePostMainAdditive,nativeDiagnostic,nativePunctual);
        nativeRadiance=nativeResult.radiance; nativeDiffuseColor=nativeResult.diffuseColor;
        diffuse = nativeResult.diffuse; specular = authored; mainLight = resolvedLight;
        if (_MaterialType < 4.5h)
        {
            // The source transforms main diffuse/specular, Face Highlight
            // and Iris MatCap; independent rims/CP13 Eye additive follow it.
            // Freeze this delta before optional URP additional-light adapters;
            // keep diagnostic diffuse/specular cut points untransformed.
            float3 mainColor=nativeResult.diffuse+authored;
            nativeMainCompositionDelta=EndfieldNativeMainComposition(mainColor)-mainColor;
        }
    }
    else
    {
    #ifdef _LIGHT_LAYERS
    if (IsMatchingLightLayer(mainLight.layerMask,meshLayers))
    #endif
        EndfieldEvaluateLight(s,mainLight,externalShadow,true,diffuse,specular);
    }
    // PerVertex URP assets still use per-pixel toon/specular evaluation to preserve material response.
    #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
    if (!nativeIllumination || (_EndfieldIlluminationState.w > 0.5 && _EndfieldCharacterParams12.z > 0.5))
    {
        #if USE_CLUSTER_LIGHT_LOOP
        UNITY_LOOP for (uint lightIndex=0; lightIndex<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS); lightIndex++)
        {
            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
            Light light = GetAdditionalLight(lightIndex,input.positionWS,half4(1,1,1,1));
            #ifdef _LIGHT_LAYERS
            if (!IsMatchingLightLayer(light.layerMask,meshLayers)) continue;
            #endif
            half3 d,sp; EndfieldEvaluateLight(s,light,1,false,d,sp); diffuse+=d; specular+=sp;
        }
        #endif
        uint pixelLightCount = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(pixelLightCount)
            Light light = GetAdditionalLight(lightIndex,input.positionWS,half4(1,1,1,1));
            #ifdef _LIGHT_LAYERS
            if (!IsMatchingLightLayer(light.layerMask,meshLayers)) continue;
            #endif
            half3 d,sp; EndfieldEvaluateLight(s,light,1,false,d,sp); diffuse+=d; specular+=sp;
        LIGHT_LOOP_END
    }
    #endif
    AmbientOcclusionFactor screenAO = GetScreenSpaceAmbientOcclusion(screenUV);
    if (!nativeIllumination) diffuse *= screenAO.directAmbientOcclusion;
    half3 ambient = max(SampleSH(s.normal),0.0h) * _IndirectIntensity;
    half3 indirect = (ambient + externalGI) * s.albedo * (1.0h-s.metallic) * s.ao * screenAO.indirectAmbientOcclusion;
    if (EndfieldIsNativeSkin())
    {
        EndfieldNativeSkinData nativeSkin = EndfieldNativeSkinMaterial(s,s.skinCmm,_MaterialType > 1.5h,s.skinCameraForwardXZ);
        indirect = (ambient + externalGI)*nativeSkin.diffuseColor*s.ao*screenAO.indirectAmbientOcclusion;
    }
    if (_MaterialType > 2.5h && _MaterialType < 3.5h) indirect *= 0.96h;
    // Native radiance already contains its ambient/tint term. Generic SH would
    // add it a second time. Explicit renderer feature GI remains a separate adapter.
    if (nativeIllumination) indirect = externalGI*s.albedo;
    half3 f0 = lerp(0.08h * s.reflectivity,s.albedo,s.metallic);
    half fresnel = EndfieldPow5(1.0h-saturate(dot(s.normal,s.view)));
    if (!nativeIllumination && !(_MaterialType > 3.5h && _MaterialType < 4.5h)
        && !(_MaterialType > 2.5h && _MaterialType < 3.5h) && !EndfieldIsNativeSkin())
        indirect += GlossyEnvironmentReflection(reflect(-s.view,s.normal),input.positionWS,s.roughness,s.ao,screenUV)
            * lerp(f0,1.0h.xxx,fresnel) * _SpecularStrength;
    half3 emission = ENDFIELD_SAMPLE_SURFACE_TEXTURE2D(_EmissionMap,sampler_EmissionMap,s.uv,EndfieldNativeSurfaceSamplingEnabled()).rgb * _EmissionColor.rgb * _EmissionStrength;
    #if defined(_CHARACTER_VFX_SPECIAL)
    if (_MaterialType > 0.5h && _MaterialType < 1.5h)
        emission += EndfieldClothVfxEmission(vfxSamples,vfxParams,input.normalWS,s.normal,s.view);
    #endif
    if(nativeIllumination&&_MaterialType>0.5h&&_MaterialType<1.5h)
        // Original dry Cloth emission follows S and shares diffuse's source
        // alpha-premultiply factor; main specular remains independent.
        emission *= lerp(1.0h,s.alpha,_NativeAlphaPremultiply);
    half3 color = diffuse + specular + nativeMainCompositionDelta + nativePostMainAdditive
        + indirect + emission + externalRim;
    if (_MaterialType > 3.5h && _MaterialType < 4.5h)
    {
        if (nativeIllumination) { /* Authored MatCap and CP13 additive were evaluated once above. */ }
        else if (_EyeNative > 0.5h)
        {
            half eyeGrade = saturate(dot(s.diffuseNormal,EndfieldEyePlanarLight(mainLight.direction))*0.5h+0.5h);
            color += EndfieldEyeNativeMatcap(eyeMatcapNormal,eyeGrade,mainLight.color*_DirectIntensity);
        }
        else
        {
        half3 vn = TransformWorldToViewDir(s.normal);
        half2 matcapUV = vn.xy * (0.5h * _EyeMatcapNormalScale) + 0.5h;
        color += SAMPLE_TEXTURE2D(_EyeMatcap,sampler_LinearClamp,matcapUV).rgb*_EyeMatcapStrength;
        half3 eyeHalf = SafeNormalize(mainLight.direction + s.view);
        half eyeHighlight = pow(saturate(dot(s.normal, eyeHalf)), 48.0h)
            * _EyeHighlightStrength;
        half eyeScatter = pow(1.0h - saturate(dot(s.normal, s.view)), 2.0h)
            * saturate(-dot(s.normal, mainLight.direction)) * _EyeScatteringStrength;
        color += _EyeHighlightColor.rgb * eyeHighlight + _EyeScatteringColor.rgb * eyeScatter;
        }
    }
    if (nativeIllumination) color = EndfieldApplyBoundPunctual(nativePunctual,input.positionWS,color);
    // Selected source tail2254..2276 follows every light/IBL/emission term.
    // Overlay has its own factor/alpha composition in EndfieldOverlayCore.
    if(_MaterialType<4.5h)
        color=EndfieldVfxColorAdjustment(color,dot(s.view,s.normal),
            float4(_EnableVFXColorAdjustment,_ColorAdjustmentBrightness,_ColorAdjustmentSaturation,_ColorAdjustmentContrast),
            float2(_ColorAdjustmentRimWidth,_ColorAdjustmentRimIntensity),_ColorAdjustmentColorBlend,_ColorAdjustmentRimColor.rgb);
    if (_DebugMode > 0.5h && _DebugMode < 1.5h) return half4(s.albedo,1);
    if (_DebugMode > 1.5h && _DebugMode < 2.5h) return half4(s.normal*0.5h+0.5h,1);
    if (_DebugMode > 2.5h && _DebugMode < 3.5h) return half4(packed.rgb,1);
    if (_DebugMode > 3.5h && _DebugMode < 4.5h) return half4(diffuse+indirect,1);
    if (_DebugMode > 4.5h && _DebugMode < 5.5h) return half4(specular+nativePostMainAdditive,1);
    if (_DebugMode > 5.5h && _DebugMode < 6.5h) return half4(EndfieldFaceSDF(s.uv,mainLight.direction).xxx,1);
    if (_DebugMode > 6.5h && _DebugMode < 7.5h) return half4(s.ao.xxx,1);
    if (_DebugMode > 7.5h && _DebugMode < 8.5h) return half4(externalShadow,externalRim.r,externalGI.r,1);
    if (_DebugMode > 8.5h && _DebugMode < 9.5h) return half4(mainLight.shadowAttenuation.xxx,1);
    if (_DebugMode > 9.5h && _DebugMode < 10.5h) return half4(s.roughness.xxx,1);
    if (_DebugMode > 10.5h && _DebugMode < 11.5h) return half4(EndfieldSkinLookup(s.albedo),1);
    if (_DebugMode > 11.5h && _DebugMode < 12.5h) return half4(s.hairAnisoMask.xxx,1);
    if (_DebugMode > 12.5h && _DebugMode < 13.5h) return half4(s.skinCmm.rgb,1);
    if (_DebugMode > 13.5h && _DebugMode < 14.5h) return half4(SAMPLE_TEXTURE2D_LOD(_SpecRampMap,sampler_LinearClamp,half2(saturate(dot(s.normal,s.view)),saturate(dot(s.diffuseNormal,s.view))),0).rgb,1);
    if (_DebugMode > 14.5h && _DebugMode < 15.5h) return half4(nativeRadiance,1);
    if (_DebugMode > 15.5h && _DebugMode < 16.5h) return half4(nativeDiagnostic.gates.x.xxx,1);
    // Scale diagnostic RGB so legitimate gate=(1,0,1) is distinguishable
    // from the renderer's exact magenta error shader in automated captures.
    if (_DebugMode > 16.5h && _DebugMode < 17.5h) return half4(nativeDiagnostic.gates.yzw*.75,1);
    if (_DebugMode > 17.5h && _DebugMode < 18.5h) return half4(nativeDiffuseColor,1);
    if (_DebugMode > 19.5h && _DebugMode < 22.5h)
    {
        if (_EndfieldPunctualResources.y < .5 || _MaterialType < 2.5h || _MaterialType > 3.5h || _Surface > .5h)
            return half4(.25h,.25h,.25h,1);
        float fragmentDepth = -TransformWorldToView(input.positionWS).z;
        float raw = SAMPLE_TEXTURE2D_X_LOD(_EndfieldPunctualCameraDepth,sampler_PointClamp,screenUV,0).r;
        float flippedRaw = SAMPLE_TEXTURE2D_X_LOD(_EndfieldPunctualCameraDepth,sampler_PointClamp,float2(screenUV.x,1-screenUV.y),0).r;
        if (_DebugMode > 21.5h) return half4(raw,fragmentDepth,LinearEyeDepth(raw,_EndfieldPunctualDepthZBufferParams),1);
        if (_DebugMode < 20.5h)
            return half4(saturate(abs(LinearEyeDepth(raw,_EndfieldPunctualDepthZBufferParams)-fragmentDepth)*10),
                saturate(abs(LinearEyeDepth(flippedRaw,_EndfieldPunctualDepthZBufferParams)-fragmentDepth)*10),0,1);
        float2 gates = 0;
        UNITY_LOOP for(uint debugLight=0u; debugLight<(uint)_EndfieldPunctualState.y; debugLight++)
        {
            if ((uint)_EndfieldPunctualMetadata[debugLight].z != 3u) continue;
            float2 depthUV=EndfieldPunctualHairRimSampleUV(screenUV,
                mul((float3x3)UNITY_MATRIX_V,s.diffuseNormal).xy,_EndfieldPunctualScreenParams,
                _EndfieldPunctualRecords[debugLight*8u+4u].x);
            float a=SAMPLE_TEXTURE2D_X_LOD(_EndfieldPunctualCameraDepth,sampler_PointClamp,depthUV,0).r;
            float b=SAMPLE_TEXTURE2D_X_LOD(_EndfieldPunctualCameraDepth,sampler_PointClamp,float2(depthUV.x,1-depthUV.y),0).r;
            gates=max(gates,float2(EndfieldPunctualHairRimDepthGate(LinearEyeDepth(a,_EndfieldPunctualDepthZBufferParams),fragmentDepth),
                EndfieldPunctualHairRimDepthGate(LinearEyeDepth(b,_EndfieldPunctualDepthZBufferParams),fragmentDepth)));
        }
        return half4(gates,0,1);
    }
    // Internal source cutpoints, before color adjustment/exposure/fog. Real
    // Forward tests bind the ordinary native-light caller and raw uniforms.
    if (_DebugMode > 22.5h && _DebugMode < 23.5h) return half4(nativePunctual.nativeRimTintPrelight,1);
    if (_DebugMode > 23.5h && _DebugMode < 24.5h) return half4(nativePunctual.nativeRimTintOffset,1);
    if (_DebugMode > 24.5h && _DebugMode < 25.5h) return half4(
        EndfieldNativeRimTintApply(nativePunctual.nativeRimTintOffset,_EndfieldRimTintDebugStrength,0.5),1);
    if (_DebugMode > 25.5h && _DebugMode < 26.5h) return half4(nativePunctual.nativeRimTintEnergy.xxx,1);
    if (_DebugMode > 26.5h && _DebugMode < 27.5h) return half4(nativePunctual.nativeAutoRimTintOffset,1);
    if (_DebugMode > 27.5h && _DebugMode < 28.5h) return half4(
        EndfieldNativeRimTintApply(nativePunctual.nativeAutoRimTintOffset,_EndfieldRimTintDebugStrength,0.25),1);
    if (_DebugMode > 28.5h && _DebugMode < 29.5h) return half4(
        nativePunctual.alphaPremultiply,s.alpha,nativePunctual.nativeRimTintEnabled,1);
    if (_DebugMode > 29.5h && _DebugMode < 30.5h) return half4(nativeDiagnostic.environmentF0,1);
    if (_DebugMode > 30.5h && _DebugMode < 31.5h) return half4(nativeDiagnostic.specRampUV,0,1);
    if (_DebugMode > 31.5h && _DebugMode < 32.5h) return half4(nativePunctual.sourceMainSpecularColor,1);
    if (_DebugMode > 32.5h && _DebugMode < 33.5h)
    {
        // Actual-mesh RS cutpoint, independent of the preview light's RGB.
        float3 directF0, environmentF0, coatF0, transmission;float2 rsUV;
        EndfieldSpecular(s,mainLight,1.0,false,directF0,environmentF0,rsUV,coatF0,transmission);
        return half4(directF0,1);
    }
    if (_DebugMode > 33.5h && _DebugMode < 34.5h)
        return half4(_SpecRampIridescentMode,_ClothRsStrength,_UseSpecRamp,1);
    if (_DebugMode > 34.5h && _DebugMode < 35.5h)
    {
        float3 directF0, environmentF0, coatF0, transmission;float2 rsUV;
        EndfieldSpecular(s,mainLight,1.0,false,directF0,environmentF0,rsUV,coatF0,transmission);
        return half4(rsUV,.125,1);
    }
    if (_DebugMode > 18.5h) return half4(nativeDiagnostic.probe*.5+.5,1);
    if (nativeIllumination) color *= _EndfieldSceneExposure.y;
    return half4(MixFog(color,input.fog),_Surface > 0.5h ? s.alpha : 1.0h);
}
#endif
