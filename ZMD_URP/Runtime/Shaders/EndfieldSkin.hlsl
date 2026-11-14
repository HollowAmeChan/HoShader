#ifndef HOSHADER_ENDFIELD_SKIN_INCLUDED
#define HOSHADER_ENDFIELD_SKIN_INCLUDED

// Material-local Skin reconstruction from the release face/body pixel programs.
// Include after EndfieldSurface. CharacterParams lighting, exposure, screen
// masks, weather, CP8/9 skin specular and CP14/15 secondary specular are separate
// runtime inputs; this file does not manufacture values for them.
struct EndfieldNativeSkinData
{
    float3 rimAlbedo;
    float3 diffuseColor;
    float3 specularF0;
    float oneMinusReflectivity;
    float rimAmount;
};

float3 EndfieldSkinSafeNormalize(float3 value)
{
    // Matches the source guard for the camera vector and also defines the
    // otherwise undefined exactly-zero half-vector/frame projection case.
    return value * rsqrt(max(dot(value, value), 1.17549435e-38));
}

float4 EndfieldNativeSkinCmm(float2 uv)
{
    // Release face pixel line 381: SampleBias(s_linear_clamp_sampler, uv,
    // ShaderVariablesGlobal_raw[26].x). Preserve implicit derivatives/mips
    // and the shader sampler even when the resource's wrap mode is Repeat.
    // URP Core SAMPLE_TEXTURE2D already injects its own _GlobalMipBias.x;
    // that is an explicit URP adapter, not a recovered original CB value.
    // Do not add that bias a second time or replace this with fixed LOD 0.
    return SAMPLE_TEXTURE2D(_SDFMask, sampler_LinearClamp, uv);
}

float2 EndfieldNativeSkinEmotionUV(float2 uv, float emotionIndex)
{
    float halfIndex = emotionIndex * 0.5;
    // DXBC uses a signed fractional operation here. For the authored indices
    // 0..3 this addresses the four cells of the 2x2 atlas without reordering.
    float signedFraction = frac(abs(halfIndex));
    signedFraction = halfIndex >= -halfIndex ? signedFraction : -signedFraction;
    return uv * 0.5 + float2(signedFraction, floor(halfIndex) * 0.5);
}

float3 EndfieldNativeSkinEmotionAlbedo(float2 uv, float3 baseAlbedo)
{
    #if defined(_EMOTION_MAP)
        float4 emotion = SAMPLE_TEXTURE2D(_EmotionMap, sampler_BaseMap,
            EndfieldNativeSkinEmotionUV(uv, _EmotionIndex));
        // The atlas RGB replaces the already tinted base albedo. It is not
        // multiplied by BaseColor again, and it does not replace BaseMap.A.
        return lerp(baseAlbedo, emotion.rgb, emotion.a * _EmotionBlend);
    #else
        return baseAlbedo;
    #endif
}

float EndfieldNativeSkinCameraForwardXZ(float3 cameraBackward,
    float3 referenceX, float3 referenceZ)
{
    // The release skinned program gets these columns from its skinning
    // palette. A caller must publish that identity explicitly; neither the
    // animated head nor rootBone/bones[0] is inferred in this material module.
    // Preserve the columns' lengths and handedness. The source's intermediate
    // 3D normalization cancels from this final XZ ratio.
    float2 cameraXZ = float2(dot(cameraBackward, referenceX),
        dot(cameraBackward, referenceZ));
    return cameraXZ.y * rsqrt(max(dot(cameraXZ, cameraXZ), 1.17549435e-38));
}

EndfieldNativeSkinData EndfieldNativeSkinMaterial(EndfieldSurface s,
    float4 cmm, bool isFace, float cameraForwardXZ)
{
    EndfieldNativeSkinData result;
    float rimModifier = 1.0;
    float rimOffScale = _SkinRimOffScale;
    float specularScale = s.reflectivity;
    if (isFace)
    {
        float cameraGate = saturate(cameraForwardXZ + 0.5);
        rimModifier = lerp(cameraGate, 1.0, cmm.g) * cmm.r;
        rimOffScale = lerp(_FaceRimOffScale, _SkinRimOffScale, cmm.b);
        specularScale *= cmm.g;
    }
    float normalView = saturate(dot(s.normal, s.view));
    float fresnelRim = 1.0 - (normalView * 0.85 + 0.15);
    result.rimAmount = saturate(fresnelRim * rimModifier * rimOffScale);
    result.rimAlbedo = s.albedo
        * lerp(1.0.xxx, _SDFRimColor.rgb, result.rimAmount);
    result.oneMinusReflectivity = (1.0 - s.metallic) * 0.96;
    result.diffuseColor = result.rimAlbedo * result.oneMinusReflectivity;
    result.specularF0 = lerp((0.04 * specularScale).xxx,
        result.rimAlbedo, s.metallic);
    return result;
}

float EndfieldNativeSkinNdf(EndfieldSurface s, float3 adjustedLightDirection,
    float3 cameraBackward, float castShadow)
{
    // castShadow is the release screen-shadow value after CP1.z blending.
    // It changes the half-vector, not only the final radiance. Keep it an
    // explicit runtime argument. In a URP adapter, its provenance must be
    // documented rather than claiming the adapter is the original CP state.
    float3 cameraModified = EndfieldSkinSafeNormalize(float3(cameraBackward.x,
        lerp(0.5, adjustedLightDirection.y, castShadow), cameraBackward.z));
    float3 h = EndfieldSkinSafeNormalize(s.view * (castShadow + 2.0)
        + adjustedLightDirection * castShadow + cameraModified * 2.0);
    float normalHalf = dot(s.normal, h);
    float normalView = saturate(dot(s.normal, s.view));
    // s.roughness is perceptual 1-Smoothness, including the value zero.
    // All NDF intermediates remain float at the near-mirror boundary.
    float roughness = max(s.roughness * s.roughness, 0.0078125);
    float roughnessSquared = roughness * roughness;
    float denominator = (normalHalf * roughnessSquared - normalHalf)
        * normalHalf + 1.0;
    float denominatorSquared = denominator * denominator;
    float distribution = denominatorSquared != roughnessSquared
        ? roughnessSquared / denominatorSquared : 1.0;
    return clamp(distribution * 0.5
        / (normalView * 2.0 + roughness + 0.0001)
        - 0.00006103515625, 0.0, 20.0);
}

float3 EndfieldNativeSkinSpecular(EndfieldSurface s,
    EndfieldNativeSkinData material, float3 adjustedLightDirection,
    float3 cameraBackward, float castShadow)
{
    // Native F0 times the native NDF/visibility term. There is no Schlick
    // Fresnel, PI division, NdotL multiplier or URP generic Smith term here.
    // The caller owns original CP13.w and the ambient/diffuse radiance factor.
    return material.specularF0 * EndfieldNativeSkinNdf(s,
        adjustedLightDirection, cameraBackward, castShadow);
}

float3 EndfieldNativeSkinHighlight(float2 uv, float3 viewDirection,
    float3 referenceX, float3 referenceY)
{
    #if defined(_HIGHLIGHT_MAP)
        float2 offset = float2(dot(viewDirection, referenceX),
            dot(viewDirection, referenceY)) * _HighlightMapVector.xy;
        // _FaceLipMap is the compatibility texture slot for original
        // _HighlightMap. Preserve all RGB channels and both authored offsets.
        // The native pass applies its ambient/diffuse radiance factor outside
        // this sample; no invented light-facing or lip smoothstep is applied.
        return SAMPLE_TEXTURE2D(_FaceLipMap, sampler_BaseMap, uv + offset).rgb;
    #else
        return 0.0.xxx;
    #endif
}

#endif
