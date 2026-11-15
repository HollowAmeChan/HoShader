#ifndef HOSHADER_ENDFIELD_LIGHTING_INCLUDED
#define HOSHADER_ENDFIELD_LIGHTING_INCLUDED
#include "EndfieldGeometry.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "EndfieldEye.hlsl"
#include "EndfieldNativeMainComposition.hlsl"
half EndfieldPow5(half x) { half x2=x*x; return x2*x2*x; }
// 32x32x32 LUT in a 1024x32 strip, with explicit authoring convention controls.
half3 EndfieldSkinLookup(half3 linearColor)
{
    half3 c = saturate(LinearToSRGB(linearColor));
    if (_SkinLutLayout > 0.5h) c = c.brg;
    float slice = c.b * 31.0;
    float lo = floor(slice), hi = min(lo+1.0,31.0);
    float y = lerp(c.g,1.0-c.g,_SkinLutFlipY);
    float2 uv0 = float2((lo*32.0+c.r*31.0+0.5)/1024.0,(y*31.0+0.5)/32.0);
    float2 uv1 = float2((hi*32.0+c.r*31.0+0.5)/1024.0,uv0.y);
    return lerp(SAMPLE_TEXTURE2D_LOD(_SkinShadowLUT,sampler_LinearClamp,uv0,0).rgb,
        SAMPLE_TEXTURE2D_LOD(_SkinShadowLUT,sampler_LinearClamp,uv1,0).rgb,frac(slice));
}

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
    float2 uv;
};
#include "EndfieldHair.hlsl"
#include "EndfieldSkin.hlsl"
bool EndfieldIsNativeSkin()
{
    return _SkinNative > 0.5 && (_MaterialType < 0.5h || (_MaterialType > 1.5h && _MaterialType < 2.5h));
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
    half frontDot = dot(planarLight, f) * (_FaceSDFForwardSign > 0.5h ? -1.0h : 1.0h);
    if (_FaceSDFChannelMode > 2.5h)
    {
        // The native SDF stores a continuous response in the average of RG.
        // Its interval changes with light angle; it is not a hard threshold.
        half3 cameraBack = SafeNormalize(UNITY_MATRIX_V[2].xyz);
        half3 cameraPlanar = SafeNormalize(cameraBack - u * dot(cameraBack,u));
        half backWrap = saturate(dot(planarLight,cameraPlanar)) * saturate(-frontDot) * _DiffuseWrap;
        half wrapped = frontDot + backWrap * 0.5h * (1.0h-frontDot*frontDot);
        half halfWrap = wrapped * 0.5h;
        half threshold = clamp(0.5h-halfWrap+_FaceShadowOffset,0.001h,0.999h);
        half lo = max(2.0h*threshold-1.0h,0.0h), hi = min(2.0h*threshold,1.0h);
        half t = saturate((dot(fields,half2(0.5h,0.5h))-lo)/max(hi-lo,0.001h));
        return saturate(t*t*(3.0h-2.0h*t)+ceil(halfWrap)*halfWrap);
    }
    half frontMask = 1.0h - smoothstep(frontDot - _FaceShadowSoftness,
        frontDot + _FaceShadowSoftness, 1.0h - fields.g);
    half backCoord = saturate(frontDot * 0.5h + 0.5h);
    half backMask = 1.0h - smoothstep(backCoord - _FaceShadowSoftness,
        min(backCoord + _FaceShadowSoftness, 1.0h), 1.0h - fields.r);
    half averageMask = smoothstep(
        acos(clamp(frontDot, -1.0h, 1.0h)) / PI + _FaceShadowOffset - _FaceShadowSoftness,
        acos(clamp(frontDot, -1.0h, 1.0h)) / PI + _FaceShadowOffset + _FaceShadowSoftness,
        (fields.r + fields.g) * 0.5h);
    half angle01 = abs(atan2(dot(planarLight, r), frontDot)) / PI;
    half gooCenter = angle01 + _FaceSDFGooCenter;
    half gooDenominator = 1.0h + pow(100000.0h,
        -3.0h * max(_FaceSDFGooSharpness, 0.05h) * ((fields.r + fields.g) * 0.5h - gooCenter));
    half gooMask = saturate(rcp(max(gooDenominator, 0.0001h)));
    half frontOrBack = step(0.0h, frontDot);
    half channelMask = lerp(backMask, frontMask, frontOrBack);
    if (_FaceSDFChannelMode > 1.5h) return gooMask;
    if (_FaceSDFChannelMode > 0.5h) return averageMask;
    return channelMask;
}
half3 EndfieldDiffuseResponse(EndfieldSurface s, half grade, half visibility)
{
    half3 shaded = s.albedo * _ShadowColor.rgb * _ShadowColorBrightness;
    half shadedLuma = dot(shaded,half3(0.2126729h,0.7152h,0.072175h));
    shaded = max(shadedLuma + _ShadowColorSaturation*(shaded-shadedLuma),0.0h);
    if (_SkinLutStrength > 0.0h)
        shaded = lerp(shaded,EndfieldSkinLookup(EndfieldIsNativeSkin()?s.shadowLutAlbedo:s.albedo),_SkinLutStrength);
    if (_UseDiffRamp < 0.5h)
    {
        half lit = smoothstep(_ShadowThreshold-_ShadowSoftness,_ShadowThreshold+_ShadowSoftness,min(grade,visibility));
        return lerp(shaded,s.albedo*s.diffuseTint,lit);
    }

    half4 response = SAMPLE_TEXTURE2D_LOD(_DiffRampMap,sampler_LinearClamp,half2(saturate(grade),_RampRow),0);
    half3 cameraBack = SafeNormalize(UNITY_MATRIX_V[2].xyz);
    half viewAlpha = SAMPLE_TEXTURE2D_LOD(_DiffRampMap,sampler_LinearClamp,
        half2(saturate(dot(s.diffuseNormal,cameraBack)*0.5h+0.5h),_RampRow),0).a;
    half litWeight = min(response.a,s.ao) * visibility;
    half3 dark = shaded * _ShadowDiffuseScale;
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
// Endfield hair uses a strand/cylinder LUT rather than the cloth NdotH ramp.
// The strand axis comes from the imported tangent and the HN soft normal; this
// keeps the P.G/P.A authored rhythm and remains stable for skinned meshes.
half3 EndfieldHairKajiya(EndfieldSurface s, half3 halfVector, half3 f0)
{
    half3 hn = SafeNormalize(s.diffuseNormal);
    half3 camForward = SafeNormalize(-s.view);
    half3 camRight = SafeNormalize(cross(half3(0,1,0), camForward));
    if (dot(camRight, camRight) < 0.001h) camRight = SafeNormalize(cross(half3(1,0,0), camForward));
    half3 cylinder = SafeNormalize(hn - camRight * dot(hn, camRight));
    half3 flatHN = SafeNormalize(lerp(hn, cylinder, _HairKajiyaFlatten));
    half3 strandOrtho = s.tangent - hn * dot(hn, s.tangent);
    half3 strand = SafeNormalize(dot(strandOrtho, strandOrtho) > 0.0001h ? strandOrtho : s.tangent);
    half3 strandBinormal = SafeNormalize(cross(hn, strand));
    half3 fakeTangent = SafeNormalize(cross(half3(0,1,0), flatHN));
    half3 flatBinormal = SafeNormalize(cross(flatHN, fakeTangent));
    half3 binormal = SafeNormalize(lerp(flatBinormal, strandBinormal, saturate(s.hairAnisoMask)));
    half toHalf = dot(halfVector, SafeNormalize(binormal + hn * _AnisoShift));
    half lutU = sqrt(saturate(1.0h - toHalf * toHalf));
    lutU = saturate(exp2(_HairKajiyaPower * log2(max(lutU, 0.0001h))) * saturate(s.reflectivity));
    half2 viewProj = half2(dot(s.view, camRight), dot(s.view, camForward));
    half2 normalProj = half2(dot(hn, camRight), dot(hn, camForward));
    half viewNormal = pow(saturate(dot(viewProj, normalProj)), _HairKajiyaViewPower);
    half lutV = viewNormal * viewNormal * step(0.0h, toHalf);
    half3 rs = SAMPLE_TEXTURE2D_LOD(_HairRSMap, sampler_HairSpecularLUT, half2(lutU, lutV), 0).rgb;
    half3 back = _HairBackColor.rgb * _HairBackStrength * s.hairAnisoIntensity * s.roughness
        * pow(sqrt(saturate(1.0h - toHalf * toHalf)), _HairKajiyaPower);
    return rs * f0 * _HairRSGain * _HairRSStrength + back;
}
half3 EndfieldSpecular(EndfieldSurface s, Light light, float castShadow, out float3 sourceMainSpecularColor)
{
    sourceMainSpecularColor = 0.0;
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
    half3 f0 = lerp(0.08h * s.reflectivity * _SpecColor.rgb, s.albedo, s.metallic);
    half3 fresnel = f0 + (1.0h-f0) * EndfieldPow5(1.0h-lh);
    half lobe = min(distribution * visibility * nl, 12.0h);
    half3 secondary = 0;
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
        half3 clothF0 = lerp(0.04h * s.reflectivity, s.albedo, s.metallic);
        half3 clothRamp = 1.0h.xxx;
        if (_UseSpecRamp > 0.5h)
        {
            float2 clothRsUV = float2(clothNdf * (clothAlphaSq + 0.0001),
                (1.0 - s.metallic) * perceptualRoughness);
            half3 authoredRs = SAMPLE_TEXTURE2D_LOD(_SpecRampMap, sampler_LinearClamp, clothRsUV, 0).rgb;
            half rsWeight = saturate(_SpecRampStrength * _ClothRsStrength);
            clothRamp = lerp(1.0h.xxx, authoredRs, rsWeight);
        }
        clothSpecular = clothF0 * clothRamp * (half)clothLobe;
        sourceMainSpecularColor = clothF0 * clothRamp;

        // Optional artistic lobes stay separate from the native cloth lobe.
        // Set both strengths to zero for a source-formula material comparison.
        h = (half3)clothHalf;
        nh = saturate((half)clothNH);
        lh = saturate(dot(light.direction,h));
        half broadRough = max(_ClothBroadRoughness, 0.05h);
        half broad = pow(saturate(nh), lerp(8.0h, 2.0h, broadRough))
            * smoothstep(0.0h, 0.35h, nl) * _ClothBroadStrength;
        half3 clothAxis = SafeNormalize(s.tangent + s.normal * _ClothAnisoDirection);
        half clothSin = sqrt(saturate(1.0h - dot(clothAxis, h) * dot(clothAxis, h)));
        half clothAniso = pow(clothSin, lerp(96.0h, 8.0h, max(_ClothAnisoRoughness, 0.05h)))
            * smoothstep(0.05h, 0.45h, nl) * _ClothAnisoStrength;
        secondary += clothF0 * clothRamp * (broad + clothAniso);
    }
    if (_MaterialType > 2.5h && _MaterialType < 3.5h)
    {
        half4 stroke = SAMPLE_TEXTURE2D_LOD(_HairStrokeMap, sampler_HairStrokeMap, s.uv, 0);
        half strokeAniso = saturate(stroke.r * _HairStrokeScale);
        half strokeShift = (stroke.g * 2.0h - 1.0h) * _HairStrokeScale * 0.1h;
        half3 strand = SafeNormalize(s.tangent + s.normal * (_AnisoShift + _HairAnisoDirection * 0.1h));
        half th = dot(strand,h);
        half sinTH = sqrt(saturate(1.0h-th*th));
        half anisotropic = pow(sinTH, lerp(128.0h, 8.0h, rough))
            * smoothstep(-0.25h,0.5h,nl);
        half strandMask = SAMPLE_TEXTURE2D_LOD(_HairHighlightMap, sampler_HairHighlightMap, s.uv, 0).r;
        lobe += anisotropic * (1.0h + _HairHighlightStrength * strandMask)
            * saturate(_Anisotropy + strokeAniso * _HairAnisoIntensity)
            * lerp(0.35h, 1.0h, s.hairAnisoMask) * lerp(0.35h, 1.0h, s.hairAnisoIntensity);
        half3 secondStrand = SafeNormalize(s.tangent + s.normal * (_HairSecondShift + strokeShift));
        half secondTH = dot(secondStrand,h);
        half secondLobe = pow(sqrt(saturate(1.0h-secondTH*secondTH)),lerp(128.0h,8.0h,_HairSecondRoughness));
        secondary = secondLobe * _HairSecondStrength * _HairSecondColor.rgb * fresnel * smoothstep(-0.25h,0.5h,nl);
        if (_HairSpecularLUTStrength > 0.0h)
        {
            half2 lutUV = half2(saturate(sinTH), saturate(dot(s.normal, s.view)));
            half3 lut = SAMPLE_TEXTURE2D_LOD(_HairSpecularLUT, sampler_HairSpecularLUT, lutUV, 0).rgb;
            secondary += lut * _HairSpecularLUTStrength * fresnel * smoothstep(0.0h, 0.35h, nl);
        }
        if (_HairLineIntensity > 0.0h)
        {
            half lineMask = SAMPLE_TEXTURE2D_LOD(_HairLineMap, sampler_HairLineMap, TRANSFORM_TEX(s.uv,_HairLineMap), 0).r;
            half lineValue = pow(saturate(abs(dot(strand,h)) + _HairLineRange), max(_HairLineAmount, 1.0h));
            secondary += lineValue * lineMask * _HairLineIntensity * _SpecColor.rgb;
        }
        if (_HairRSStrength > 0.0h)
            secondary += EndfieldHairKajiya(s, h, f0);
    }
    half3 spec = ((clothNative ? clothSpecular : fresnel * lobe) + secondary) * _SpecularStrength;
    // Cloth variants expose an optional clear coat. Keep it neutral by default,
    // while preserving a separate narrow lobe when the source material enables it.
    half clearCoatMask = _ClearCoatMask * SAMPLE_TEXTURE2D_LOD(_ClearCoatMap, sampler_SpecRampMap, s.uv, 0).r;
    if (clearCoatMask > 0.001h)
    {
        half coatRough = lerp(0.08h, 0.35h, 1.0h - saturate(_ClearCoatSmoothness));
        half coatA2 = max(coatRough * coatRough * coatRough * coatRough, 0.0001h);
        half coatD = coatA2 / max(PI * pow(nh * nh * (coatA2 - 1.0h) + 1.0h, 2.0h), 0.0001h);
        half coatK = (coatRough + 1.0h) * (coatRough + 1.0h) * 0.125h;
        half coatV = rcp(max((nv * (1.0h-coatK) + coatK) * (nl * (1.0h-coatK) + coatK) * 4.0h, 0.001h));
        half3 coatF = 0.04h.xxx + 0.96h.xxx * EndfieldPow5(1.0h-lh);
        spec += coatF * coatD * coatV * nl * clearCoatMask;
    }
    if (_UseSpecRamp > 0.5h && !clothNative)
    {
        half3 ramp = SAMPLE_TEXTURE2D_LOD(_SpecRampMap, sampler_LinearClamp, float2(nh,rough), 0).rgb;
        spec *= lerp(1.0h.xxx,ramp,_SpecRampStrength);
    }
    return spec;
}
half3 EndfieldSpecular(EndfieldSurface s, Light light, float castShadow = 1.0)
{
    float3 unused;
    return EndfieldSpecular(s,light,castShadow,unused);
}
void EndfieldEvaluateLight(EndfieldSurface s, Light light, half externalShadow, bool allowSkinHighlight,
    out half3 diffuse, out half3 specular)
{
    half visibility = lerp(1.0h, light.shadowAttenuation, _ReceiveShadows) * externalShadow;
    half nl = dot(s.diffuseNormal,light.direction);
    half3 cameraBack = SafeNormalize(UNITY_MATRIX_V[2].xyz);
    half3 cameraFlat = SafeNormalize(half3(cameraBack.x,0.000061035h,cameraBack.z));
    half3 lightFlat = SafeNormalize(half3(light.direction.x,0.000061035h,light.direction.z));
    half cameraFade = saturate(2.0h*(0.75h-abs(cameraBack.y)));
    cameraFade = cameraFade*cameraFade*(3.0h-2.0h*cameraFade);
    half wrap = saturate(dot(cameraFlat,lightFlat))*cameraFade*_DiffuseWrap;
    half grade = saturate((nl+wrap*(0.5h-0.5h*nl*nl))*0.5h+0.5h);
    if (_MaterialType > 3.5h && _MaterialType < 4.5h && _EyeNative > 0.5h)
        grade = saturate(dot(s.diffuseNormal,EndfieldEyePlanarLight(light.direction))*0.5h+0.5h);
    if (_MaterialType > 1.5h && _MaterialType < 2.5h)
    {
        half cmmGeometry = EndfieldIsNativeSkin() ? s.skinCmm.g
            : SAMPLE_TEXTURE2D_LOD(_SDFMask,sampler_SDFMask,s.uv,0).g;
        half geometryWeight = cmmGeometry * _FaceGeometryBlend;
        half sdf = EndfieldFaceSDF(s.uv,light.direction);
        grade = _FaceSDFChannelMode > 2.5h ? lerp(sdf,saturate(nl*0.5h+0.5h),geometryWeight)
            : min(sdf,lerp(1.0h,grade,geometryWeight));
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
    if ((_MaterialType < 0.5h || (_MaterialType > 1.5h && _MaterialType < 2.5h)) && _SkinSSSStrength > 0.0h)
    {
        half backLight = saturate(-dot(s.normal, light.direction));
        half viewFade = pow(1.0h - saturate(dot(s.normal, s.view)), 0.35h);
        // CMM.R is the skin scattering region mask. A white default keeps
        // non-face materials and unmasked face materials unchanged.
        half scatterMask = 1.0h;
        if (_MaterialType > 1.5h && _MaterialType < 2.5h)
            scatterMask = SAMPLE_TEXTURE2D_LOD(_SDFMask, sampler_SDFMask, s.uv, 0).r;
        half sss = pow(backLight, lerp(4.0h, 1.0h, saturate(_SkinSSSRange)))
            * _SkinSSSStrength * viewFade * scatterMask;
        diffuse += s.albedo * _SkinSSSColor.rgb * sss * radiance * 0.5h;
    }
    if (skinNative)
    {
        // URP radiance/shadow adapter. Original CP illumination and its
        // screen-shadow field must be supplied before claiming game parity.
        half rampA = _UseDiffRamp > 0.5h ? SAMPLE_TEXTURE2D_LOD(_DiffRampMap,
            sampler_LinearClamp,half2(grade,_RampRow),0).a : grade;
        half attenuation = min(rampA,s.ao)*visibility;
        half ambientDiffuse = lerp(_ShadowDiffuseScale,1.0h,attenuation)*(attenuation*0.5h+0.5h);
        float3 nativeSpec = EndfieldNativeSkinSpecular(s,nativeSkin,light.direction,cameraBack,visibility);
        float3 highlight = allowSkinHighlight && _MaterialType > 1.5h
            ? s.skinHighlight*_FaceLipStrength : 0.0.xxx;
        specular = (nativeSpec*_SpecularStrength+highlight)*radiance*ambientDiffuse;
    }
    else if (_MaterialType > 2.5h && _MaterialType < 3.5h && _HairNative > 0.5h)
    {
        half3 hairSpecular;
        half lineMod;
        EndfieldNativeHairLobes(s, light.direction, 1.0, hairSpecular, lineMod);
        diffuse = EndfieldNativeHairLineDiffuse(diffuse * 0.96h, lineMod);
        // URP lighting adapter only. Native CharacterParams13.w/specAmbInt
        // are not material values and remain a separate integration task.
        specular = hairSpecular * radiance * visibility * _SpecularStrength;
    }
    else specular = EndfieldSpecular(s, light) * radiance * visibility;
}
#include "EndfieldIlluminationBinding.hlsl"
half4 EndfieldFragment(EndfieldVaryings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    EndfieldSurface s = (EndfieldSurface)0;
    s.view = GetWorldSpaceNormalizeViewDir(input.positionWS);
    s.tangent = SafeNormalize(input.tangentWS.xyz);
    s.uv = input.uv;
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
    if (_AlphaClip > 0.5h) clip(base.a-_Cutoff);
    s.alpha = base.a;
    s.albedo = base.rgb;
    if (EndfieldIsNativeSkin()) s.albedo = EndfieldNativeSkinEmotionAlbedo(s.uv,s.albedo);
    s.shadowLutAlbedo = s.albedo;
    s.normal = EndfieldNormalWS(input,s.uv,IS_FRONT_VFACE(facing,1.0,2.0*_BackFaceNormalFlip-1.0));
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
    if (_MaterialType > 2.5h && _MaterialType < 3.5h)
    {
        if (_HairNative > 0.5h)
            EndfieldNativeHairSetup(input, IS_FRONT_VFACE(facing, 1.0h, 2.0h*_BackFaceNormalFlip-1.0h), packed, s);
        else
        {
        // HN stores the regular normal in RG and the soft normal in BA. Hair P.R is a blend mask.
        half2 xy = (SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,s.uv).ba*2.0h-1.0h)*_BumpScale;
        half3 softTS = half3(xy,sqrt(saturate(1.0h-dot(xy,xy))));
        half3 n = NormalizeNormalPerPixel(input.normalWS);
        half3 b = cross(n,s.tangent)*input.tangentWS.w;
        half3 softWS = NormalizeNormalPerPixel(TransformTangentToWorld(softTS,half3x3(s.tangent,b,n)));
        s.diffuseNormal = SafeNormalize(lerp(softWS,s.normal,lerp(1.0h,packed.r,_UsePackedMap)));
        if (_HairSphereNormalStrength > 0.001h)
        {
            half3 sphereNormal = SafeNormalize(input.positionWS - _HairSphereCenter.xyz);
            s.diffuseNormal = SafeNormalize(lerp(s.diffuseNormal, sphereNormal, _HairSphereNormalStrength));
        }
        s.metallic = 0;
        // Hair P.A is anisotropic intensity, not cloth smoothness.
        s.roughness = clamp(_Roughness, 0.05h, 1.0h);
        s.reflectivity = 0.5h;
        }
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
    if (_MaterialType > 2.5h && _MaterialType < 3.5h && _HairNative > 0.5h) indirect *= 0.96h;
    // Native radiance already contains its ambient/tint term. Generic SH would
    // add it a second time. Explicit renderer feature GI remains a separate adapter.
    if (nativeIllumination) indirect = externalGI*s.albedo;
    half3 f0 = lerp(0.08h * s.reflectivity * _SpecColor.rgb,s.albedo,s.metallic);
    half fresnel = EndfieldPow5(1.0h-saturate(dot(s.normal,s.view)));
    if (!nativeIllumination && !(_MaterialType > 3.5h && _MaterialType < 4.5h)
        && !(_MaterialType > 2.5h && _MaterialType < 3.5h && _HairNative > 0.5h) && !EndfieldIsNativeSkin())
        indirect += GlossyEnvironmentReflection(reflect(-s.view,s.normal),input.positionWS,s.roughness,s.ao,screenUV)
            * lerp(f0,1.0h.xxx,fresnel) * _SpecularStrength;
    half3 emission = ENDFIELD_SAMPLE_SURFACE_TEXTURE2D(_EmissionMap,sampler_EmissionMap,s.uv,EndfieldNativeSurfaceSamplingEnabled()).rgb * _EmissionColor.rgb * _EmissionStrength;
    if(nativeIllumination&&_MaterialType>0.5h&&_MaterialType<1.5h)
        // Original dry Cloth emission follows S and shares diffuse's source
        // alpha-premultiply factor; main specular remains independent.
        emission *= lerp(1.0h,s.alpha,_NativeAlphaPremultiply);
    half3 rim = _RimColor.rgb * pow(1.0h-saturate(dot(s.normal,s.view)),_RimPower) * _RimStrength;
    half3 color = diffuse + specular + nativeMainCompositionDelta + nativePostMainAdditive
        + indirect + emission + rim + externalRim;
    if (_MaterialType > 1.5h && _MaterialType < 2.5h && _FaceHighlightStrength > 0.0h)
    {
        half mask = SAMPLE_TEXTURE2D_LOD(_FaceHighlightMap,sampler_FaceHighlightMap,s.uv,0).r;
        half3 halfVector = SafeNormalize(mainLight.direction + s.view);
        half highlight = pow(saturate(dot(s.normal,halfVector)),1.0h/max(_FaceHighlightRange,0.001h));
        color += mask * highlight * _FaceHighlightStrength * _SpecColor.rgb;
    }
    if (_MaterialType > 1.5h && _MaterialType < 2.5h)
    {
        // Face lip highlight and CMM.A rim are authored masks. They are kept
        // separate from the geometric rim so profile lighting cannot paint
        // the entire face uniformly.
        half3 headForward = SafeNormalize(_HeadForward.xyz);
        half3 headRight = SafeNormalize(_HeadRight.xyz);
        half3 headUp = SafeNormalize(_HeadUp.xyz);
        half3 planar = mainLight.direction - headUp * dot(mainLight.direction, headUp);
        planar = SafeNormalize(dot(planar, planar) > 0.0001h ? planar : headForward);
        half front = dot(planar, headForward);
        if (_FaceLipStrength > 0.0h && !EndfieldIsNativeSkin())
        {
            half side = dot(s.view, headRight);
            half2 lipUV = s.uv + half2(side * _FaceLipViewOffset, 0);
            half lipMask = SAMPLE_TEXTURE2D_LOD(_FaceLipMap, sampler_FaceHighlightMap, lipUV, 0).r;
            lipMask *= smoothstep(0.0h, max(_FaceLipLightFade, 0.001h), front);
            color += lipMask * _FaceLipStrength * _SpecColor.rgb * mainLight.color;
        }
        if (_FaceRimStrength > 0.0h)
        {
            half cmmA = SAMPLE_TEXTURE2D_LOD(_FaceColorMask, sampler_SDFMask, s.uv, 0).a;
            half lightSide = step(0.0h, dot(planar, headRight));
            half halfMask = lerp(1.0h - step(0.5h, s.uv.x), step(0.5h, s.uv.x), lightSide);
            half viewMask = saturate(dot(headForward, s.view));
            half rimMask = pow(saturate(cmmA), rcp(max(_FaceRimWidth, 0.05h)))
                * halfMask * viewMask * saturate(front) * _FaceRimStrength;
            color += rimMask * _SpecColor.rgb * mainLight.color;
        }
    }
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
    if (_MaterialType < 1.5h && _MatcapStrength > 0.0h)
    {
        half3 reflection = reflect(-s.view, s.normal);
        half3 viewReflection = TransformWorldToViewDir(reflection);
        half2 matcapUV = saturate(viewReflection.xy * 0.5h + 0.5h);
        half3 matcap = SAMPLE_TEXTURE2D(_MatcapMap, sampler_MatcapMap, matcapUV).rgb * _MatcapColor.rgb;
        color += matcap * _MatcapStrength * (0.25h + 0.75h * saturate(dot(s.normal, s.view)));
        if (_Iridescence > 0.0h)
        {
            half phase = pow(1.0h - saturate(dot(s.normal, s.view)), max(_IridescencePower, 0.1h));
            half3 spectral = half3(phase, saturate(1.0h - abs(phase - 0.5h) * 2.0h), 1.0h - phase);
            color += spectral * _Iridescence * _MatcapStrength;
        }
    }
    if (_MaterialType > 4.5h) color = s.albedo;
    if (nativeIllumination) color = EndfieldApplyBoundPunctual(nativePunctual,input.positionWS,color);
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
    if (_DebugMode > 12.5h && _DebugMode < 13.5h) return half4(SAMPLE_TEXTURE2D_LOD(_FaceColorMask,sampler_SDFMask,s.uv,0).rgb,1);
    if (_DebugMode > 13.5h && _DebugMode < 14.5h) return half4(SAMPLE_TEXTURE2D_LOD(_HairRSMap,sampler_HairSpecularLUT,half2(saturate(dot(s.normal,s.view)),saturate(dot(s.diffuseNormal,s.view))),0).rgb,1);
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
    if (_DebugMode > 18.5h) return half4(nativeDiagnostic.probe*.5+.5,1);
    if (nativeIllumination) color *= _EndfieldSceneExposure.y;
    return half4(MixFog(color,input.fog),_Surface > 0.5h ? s.alpha : 1.0h);
}
#endif
