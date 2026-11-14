#ifndef HOSHADER_ENDFIELD_EYE_INCLUDED
#define HOSHADER_ENDFIELD_EYE_INCLUDED

// Independently expressed from the recovered iris forward program. The circle
// mask is an authored UV contract: it is not the base-map alpha channel.
void EndfieldEyeGeometry(EndfieldVaryings input, half3 view,
    out float2 sampleUV, out half3 lightingNormal, out half3 matcapNormal, out half outsideIris)
{
    // Iris source 334-343 retains raw interpolated N/T. Its common inverse-N
    // scale is followed by normalization of the complete view projection;
    // independently normalizing the basis changes non-orthogonal frames.
    float3 n = input.normalWS;
    float3 t = input.tangentWS.xyz;
    float3 crossNT = cross(n,t);
    float inverseNormalLength = 1.0 / sqrt(dot(n,n));
    // Only parallax reduces the source tangent W to its strict +/- sign.
    // The lighting/MatCap basis below consumes the original W magnitude.
    float parallaxHandedness = input.tangentWS.w > 0.0 ? 1.0 : -1.0;
    float3 tangentView = float3(dot(inverseNormalLength*t,view),
        dot(inverseNormalLength*(parallaxHandedness*crossNT),view),
        dot(inverseNormalLength*n,view));
    tangentView = tangentView * rsqrt(dot(tangentView,tangentView));
    float3 b = crossNT*input.tangentWS.w;
    float2 disk = frac(input.uv)-0.5;
    float radiusSquared = dot(disk,disk);
    outsideIris = step(0.25,radiusSquared);
    float parallax = saturate((0.25-radiusSquared)*5.0);
    parallax = (parallax*parallax)*mad(parallax,-2.0,3.0);
    sampleUV = input.uv-(tangentView.xy*_EyeParallax)*float2(1.0,0.25)*parallax;
    float2 sphereXY = disk*2.0;
    float sphereZ = max(sqrt(1.0-min(dot(sphereXY,sphereXY),1.0)),1.0000000168623835e-16);
    float2 scaled = sphereXY*(-_EyeMatcapNormalScale);
    float2 lightingXY = scaled*(0.125*(outsideIris-1.0));
    float lightingZ = lerp(sphereZ,1.0,outsideIris);
    float3 lightingCombined = mad(lightingZ,n,mad(lightingXY.x,t,b*lightingXY.y));
    // Source 381-387 normalizes once after raw-basis combination. Iris's main
    // lighting normal does not consume its separate geometric-facing factor.
    lightingNormal = lightingCombined*rsqrt(dot(lightingCombined,lightingCombined));
    // Source 806-813 transforms this raw combination to view space BEFORE
    // normalization; both MatCap callers perform that final normalization.
    matcapNormal = mad(sphereZ,n,mad(scaled.x,t,b*scaled.y));
}

half3 EndfieldEyeBrightTint(half baseAlpha,half outsideIris)
{
    half3 highlight = 1.0h-outsideIris + outsideIris*_EyeHighlightColor.rgb*_EyeHighlightStrength;
    half3 scattering = lerp(1.0h.xxx,_EyeScatteringColor.rgb,baseAlpha*_EyeScatteringStrength);
    return highlight*scattering;
}

half3 EndfieldEyePlanarLight(half3 direction)
{
    half3 local = TransformWorldToObjectDir(direction);
    local.y = 0.000061035h;
    return SafeNormalize(TransformObjectToWorldDir(SafeNormalize(local)));
}

float3 EndfieldEyeNativePlanarLight(float3 direction,
    float3 referenceX,float3 referenceY,float3 referenceZ)
{
    // Original Iris/Brow project by dotting the raw palette columns, then
    // reproject only local X/Z. This is not an inverse-object transform and
    // has no invented local-Y epsilon, including the vertical-light case.
    float3 local=float3(dot(direction,referenceX),dot(direction,referenceY),dot(direction,referenceZ));
    local*=rsqrt(max(dot(local,local),1.17549435e-38));
    float3 planar=referenceX*local.x+referenceZ*local.z;
    return planar*rsqrt(max(dot(planar,planar),1.17549435e-38));
}

half3 EndfieldEyeNativeMatcap(half3 matcapNormal,half grade,half3 radiance)
{
    half3 viewNormal = SafeNormalize(TransformWorldToViewDir(matcapNormal));
    half4 source = ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_EyeMatcap,sampler_LinearClamp,viewNormal.xy*0.5h+0.5h);
    half rampAlpha = _UseDiffRamp > 0.5h ? SAMPLE_TEXTURE2D_LOD(_DiffRampMap,sampler_LinearClamp,
        half2(saturate(grade),_RampRow),0).a : 1.0h;
    half intensity = lerp(_ShadowDiffuseScale,1.0h,rampAlpha)*(rampAlpha*0.5h+0.5h);
    return (source.rgb*_EyeMatcapColor.a+source.a*_EyeMatcapColor.rgb)
        * intensity * _EyeMatcapStrength * radiance;
}
#endif
