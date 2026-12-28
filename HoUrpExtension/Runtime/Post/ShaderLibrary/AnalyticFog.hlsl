#ifndef HO_ANALYTIC_FOG_INCLUDED
#define HO_ANALYTIC_FOG_INCLUDED

// Integrate 1 - r^2 along the part of the viewing ray inside a sphere.
// Normalized so a complete central chord has weight 1 at every radius.
// Keep ray distances and the polynomial in float, even on half color targets.
float HoParabolicFogIntegral(float3 origin, float3 delta, float4 sphere, bool sky, float skyDistance)
{
    if (sphere.w <= 0 || (sky && skyDistance <= 0)) return 0;
    float radius = max(.0001, sphere.w);
    float distanceWS = max(1e-5, length(delta));
    float3 direction = delta / distanceWS;
    float3 local = (origin - sphere.xyz) / radius;
    float b = dot(direction, local);
    // Use the perpendicular distance to avoid subtracting large, nearly equal squares.
    float3 perpendicular = local - b * direction;
    float halfChordSq = max(0, 1 - dot(perpendicular, perpendicular));
    float h = sqrt(halfChordSq);
    float a = clamp(b, -h, h);
    float z = clamp(b + (sky ? skyDistance : distanceWS) / radius, -h, h);
    return saturate(.75 * (z - a) * (halfChordSq - (a*a + a*z + z*z) / 3));
}

// Stylized color-weighted fog. Depth uses eye metres, the spherical term
// uses the integrated central weight. Each term is independent and optional.
// The two limits cap opacity, not the incident color.
float4 HoAnalyticFog(float3 origin, float3 delta, float eyeDepth, bool sky, float skyDistance,
    float4 sphere, float4 optical, float3 depthColor, float3 sphereColor)
{
    float d = sky ? 0 : 1 - exp(-max(0, eyeDepth) * max(0, optical.x));
    float s = optical.z > 0 ? optical.z * HoParabolicFogIntegral(origin, delta, sphere, sky, skyDistance) : 0;
    float amount = saturate(min(d, saturate(optical.y)) + min(s, saturate(optical.w)));
    return float4(d * depthColor + s * sphereColor, amount);
}
#endif
