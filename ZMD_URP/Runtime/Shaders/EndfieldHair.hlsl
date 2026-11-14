#ifndef HOSHADER_ENDFIELD_HAIR_INCLUDED
#define HOSHADER_ENDFIELD_HAIR_INCLUDED

// Material-local reconstruction verified against the release Hair pixel shader.
// CharacterParams illumination, height darkening and screen effects are separate
// integration contracts; none of their runtime values are inferred here.
void EndfieldNativeHairSetup(EndfieldVaryings input, half faceSign, half4 packed,
    inout EndfieldSurface s)
{
    float3 n = NormalizeNormalPerPixel(input.normalWS);
    float3 t = SafeNormalize(input.tangentWS.xyz);
    float3 b = cross(n, t) * input.tangentWS.w;
    float4 hn = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, s.uv);

    // Native HN.RG is diffuse; HN.BA is specular. Reconstruct Z before
    // applying the independent XY scales, then normalize after the TBN.
    float2 diffuseXY = hn.rg * 2.0 - 1.0;
    float2 specularXY = hn.ba * 2.0 - 1.0;
    float diffuseZ = max(sqrt(1.0 - saturate(dot(diffuseXY, diffuseXY))), 1e-16);
    float specularZ = max(sqrt(1.0 - saturate(dot(specularXY, specularXY))), 1e-16);
    float3 diffuseN = SafeNormalize(t * (diffuseXY.x * _BumpScale)
        + b * (diffuseXY.y * _BumpScale) + n * diffuseZ);
    float3 specularN = SafeNormalize(t * (specularXY.x * _SpecBumpScale)
        + b * (specularXY.y * _SpecBumpScale) + n * specularZ);
    s.diffuseNormal = faceSign * (_UseBumpMap > 0.5h ? diffuseN : n);
    s.normal = _UseBumpMap > 0.5h && _UseSpecBumpMap > 0.5h
        ? specularN : s.diffuseNormal;
    s.hairTangentSign = input.tangentWS.w;
    s.hairTangentBlend = lerp(_Metallic, packed.r, _UsePackedMap);
    s.hairAnisoIntensity = lerp(1.0h - saturate(_Roughness), packed.a, _UsePackedMap);
    s.reflectivity = lerp(_Reflectivity, packed.g, _UsePackedMap);
    s.ao = lerp(1.0h, packed.b, _UsePackedMap);
    // P.R selects the anisotropy frame. It never enters the metallic workflow.
    s.metallic = 0.0h;
    s.roughness = clamp(_Roughness, 0.05h, 1.0h);
}

void EndfieldNativeHairLobes(EndfieldSurface s, half3 lightDirection, float castShadow,
    out half3 specular, out half lineMod)
{
    float3 objectX = float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20);
    float3 objectY = float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21);
    float3 objectZ = float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22);
    // The native skinned branch reads these columns from its skinning palette.
    // The explicit publisher must identify that reference frame; do not guess
    // rootBone, bones[0], or head from a converted FBX hierarchy.
    if (_HairNativeReferenceFrameEnabled > 0.5)
    {
        objectX = _HairNativeReferenceFrameX.xyz;
        objectY = _HairNativeReferenceFrameY.xyz;
        objectZ = _HairNativeReferenceFrameZ.xyz;
    }
    float3 specN = s.normal;
    float3 anisoDirection = SafeNormalize(objectX * _AnisotropyDirX + objectY);
    float3 anisoBitan = cross(specN, anisoDirection);
    float3 blendedBitan = lerp(anisoBitan, s.tangent, s.hairTangentBlend);
    float signScale = lerp(1.0, s.hairTangentSign, s.hairTangentBlend);
    float3 modBitan = signScale * cross(specN, blendedBitan);

    float2 viewXZ = float2(dot(s.view, objectX), dot(s.view, objectZ));
    float2 normalXZ = float2(dot(specN, objectX), dot(specN, objectZ));
    float2 normalizedViewXZ = viewXZ * rsqrt(max(dot(viewXZ, viewXZ), 1e-20));
    float2 normalizedNormalXZ = normalXZ * rsqrt(max(dot(normalXZ, normalXZ), 1e-20));
    float edgeDot = saturate(dot(normalizedNormalXZ, normalizedViewXZ));
    float edgeFade = pow(edgeDot, _AnisotropyEdgeFade);
    float3 worldContribution = objectX * viewXZ.x + objectY * lerp(0.5,lightDirection.y,castShadow) + objectZ * viewXZ.y;
    float3 modifiedLight = lightDirection * castShadow + worldContribution * 2.0;
    float3 h = SafeNormalize(SafeNormalize(modifiedLight) + s.view);

    float shift1 = _AnisotropyValue * 2.0 - 1.0;
    float shift2 = _AnisotropyValue2 * 2.0 - 1.0;
    #if defined(_STROKE_ON)
        float stroke = SAMPLE_TEXTURE2D(_HairStrokeMap, sampler_BaseMap,
            TRANSFORM_TEX(s.uv, _HairStrokeMap)).r * 2.0 - 1.0;
        shift1 += stroke * _StrokeScale;
        shift2 += stroke * _StrokeScale;
    #endif

    float3 tangent1 = SafeNormalize(specN * shift1 + modBitan);
    float toHalf1 = dot(tangent1, h);
    float sin1 = max(sqrt(saturate(1.0 - toHalf1 * toHalf1)), 0.0001);
    float strand1 = saturate(s.reflectivity * pow(sin1, 200.0));
    float3 ramp = 1.0.xxx;
    if (_UseSpecRamp > 0.5h)
        ramp = SAMPLE_TEXTURE2D_LOD(_SpecRampMap, sampler_LinearClamp,
            float2(strand1, edgeFade * edgeFade * (toHalf1 > 0.0 ? 1.0 : 0.0)), 0).rgb;
    float3 primary = edgeFade * strand1 * ramp;
    float primaryMax = max(primary.r, max(primary.g, primary.b));

    float3 tangent2 = SafeNormalize(specN * shift2 + modBitan);
    float toHalf2 = dot(tangent2, h);
    float sin2 = max(sqrt(saturate(1.0 - toHalf2 * toHalf2)), 0.0001);
    float secondaryExponent = trunc(max(1.0 - _AnisotropyRange2, 0.0) * 200.0);
    float3 secondary = edgeFade * pow(sin2, secondaryExponent)
        * s.hairAnisoIntensity * _AnisotropyColor2.rgb;
    // The native dielectric term is .04 * P.G, in addition to P.G in strand1.
    specular = (0.04 * s.reflectivity) * primary * _AnisotropyIntensity * 5.0
        + lerp(secondary, 0.0.xxx, primaryMax);

    lineMod = 1.0h;
    #if defined(_SPECULAR_LINE)
        float lineMap = SAMPLE_TEXTURE2D(_HairLineMap, sampler_BaseMap,
            TRANSFORM_TEX(s.uv, _HairLineMap)).r;
        float3 lineTangent = SafeNormalize(specN * (_LineValue * 2.0 - 1.0) + modBitan);
        float lineToHalf = dot(lineTangent, h);
        float lineSin = max(sqrt(saturate(1.0 - lineToHalf * lineToHalf)), 0.0001);
        float proceduralLine = ceil(max(frac(s.uv.x * _LineAmount) - 0.5, 0.0));
        float lineBlend = lerp(proceduralLine, 1.0 - lineMap, _UseLineMap)
            * _LineIntensity + (1.0 - _LineIntensity);
        float lineExponent = trunc(max(1.0 - _LineRange, 0.0) * 200.0);
        lineMod = s.reflectivity * (lineBlend + (1.0 - lineBlend) * primaryMax - 1.0)
            * pow(lineSin, lineExponent) + 1.0;
    #endif
}

half3 EndfieldNativeHairLineDiffuse(half3 diffuse, half lineMod)
{
    // Specular Line darkens/saturates diffuse. It is never additive emission.
    half3 lineLit = lineMod * diffuse;
    half luminance = dot(lineLit, half3(0.2126729h, 0.7151522h, 0.072175h));
    half saturation = lineMod * (1.0h - _LineSaturation) + _LineSaturation;
    return saturation * (lineLit - luminance) + luminance;
}
#endif
