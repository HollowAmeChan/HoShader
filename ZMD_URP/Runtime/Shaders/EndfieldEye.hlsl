#ifndef HOSHADER_ENDFIELD_EYE_INCLUDED
#define HOSHADER_ENDFIELD_EYE_INCLUDED

// Independently expressed from the recovered iris forward program. The circle
// mask is an authored UV contract: it is not the base-map alpha channel.
void EndfieldEyeGeometry(EndfieldVaryings input, half3 view,
    out float2 sampleUV, out half3 lightingNormal, out half3 matcapNormal, out half outsideIris)
{
    half3 n = SafeNormalize(input.normalWS);
    half3 t = SafeNormalize(input.tangentWS.xyz);
    half3 b = cross(n,t)*input.tangentWS.w;
    float2 disk = frac(input.uv)-0.5;
    float radiusSquared = dot(disk,disk);
    outsideIris = step(0.25,radiusSquared);
    half parallax = saturate((0.25-radiusSquared)*5.0);
    parallax = parallax*parallax*(3.0h-2.0h*parallax);
    half2 tangentView = half2(dot(view,t),dot(view,b));
    sampleUV = input.uv-tangentView*_EyeParallax*half2(1.0h,0.25h)*parallax;
    half2 sphereXY = (half2)disk*2.0h;
    half sphereZ = max(sqrt(saturate(1.0h-dot(sphereXY,sphereXY))),0.0001h);
    half2 scaled = -sphereXY*_EyeMatcapNormalScale;
    half mask = 0.125h*(outsideIris-1.0h);
    lightingNormal = SafeNormalize(t*(scaled.x*mask)+b*(scaled.y*mask)+n*lerp(sphereZ,1.0h,outsideIris));
    matcapNormal = SafeNormalize(t*scaled.x+b*scaled.y+n*sphereZ);
}

half3 EndfieldEyeBrightTint(half baseAlpha,half outsideIris)
{
    half3 highlight = 1.0h-outsideIris + outsideIris*_EyeHighlightColor.rgb*_EyeHighlightStrength;
    half3 scattering = lerp(1.0h.xxx,_EyeScatteringColor.rgb,saturate(baseAlpha)*_EyeScatteringStrength);
    return highlight*scattering;
}

half3 EndfieldEyePlanarLight(half3 direction)
{
    half3 local = TransformWorldToObjectDir(direction);
    local.y = 0.000061035h;
    return SafeNormalize(TransformObjectToWorldDir(SafeNormalize(local)));
}

half3 EndfieldEyeNativeMatcap(half3 matcapNormal,half grade,half3 radiance)
{
    half3 viewNormal = SafeNormalize(TransformWorldToViewDir(matcapNormal));
    half4 source = SAMPLE_TEXTURE2D(_EyeMatcap,sampler_LinearClamp,viewNormal.xy*0.5h+0.5h);
    half rampAlpha = _UseDiffRamp > 0.5h ? SAMPLE_TEXTURE2D_LOD(_DiffRampMap,sampler_LinearClamp,
        half2(saturate(grade),_RampRow),0).a : 1.0h;
    half intensity = lerp(_ShadowDiffuseScale,1.0h,rampAlpha)*(rampAlpha*0.5h+0.5h);
    return (source.rgb*_EyeMatcapColor.a+source.a*_EyeMatcapColor.rgb)
        * intensity * _EyeMatcapStrength * radiance;
}
#endif
