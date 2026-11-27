#ifndef HO_SHARED_SPECULAR_HOSPECULAR_HLSL
#define HO_SHARED_SPECULAR_HOSPECULAR_HLSL

float3 HoSpecularSafeDirection(float3 value, float3 fallback)
{
    float lengthSquared=dot(value,value);
    return lengthSquared > 1e-12 ? value*rsqrt(lengthSquared) : fallback;
}
// FP32 GGX NDF + height-correlated Smith G2 + Schlick Fresnel.
// This returns pi * physical-BRDF * NdotL (URP's pi-free light convention):
// D_pi = alpha^2 / (sin^2(N,H) + alpha^2*cos^2(N,H))^2, and
// V = G2/(4*NdotV*NdotL). Do not multiply by NdotL or divide by pi again.
// Validate against an independent double-precision D*G2*F/(4*NdotV) reference.
float3 HoEvaluateGGX(float3 N, float3 V, float3 L, float alpha, float3 F0)
{
    N = HoSpecularSafeDirection(N, float3(0.0, 1.0, 0.0));
    V = HoSpecularSafeDirection(V, 0.0);
    L = HoSpecularSafeDirection(L, 0.0);
    float nv = saturate(dot(N, V));
    float nl = saturate(dot(N, L));
    float3 halfDirection = V + L;
    float halfLengthSquared = dot(halfDirection, halfDirection);
    if (nv <= 0.0 || nl <= 0.0 || halfLengthSquared <= 1e-12) return 0.0;
    float3 H = halfDirection * rsqrt(max(halfLengthSquared, 1e-12));
    float nh = saturate(dot(N, H));
    float lh = saturate(dot(L, H));
    // This is an internal alpha floor, not a material roughness edit or knob.
    alpha = max(saturate(alpha), 0.002);
    float alphaSquared = alpha * alpha;
    float3 crossNH = cross(N, H);
    float denominator = dot(crossNH, crossNH) + alphaSquared * nh * nh;
    float distributionPi = alphaSquared / max(denominator * denominator, 1e-20);
    float lambdaV = nl * sqrt(alphaSquared + (1.0 - alphaSquared) * nv * nv);
    float lambdaL = nv * sqrt(alphaSquared + (1.0 - alphaSquared) * nl * nl);
    float visibility = 0.5 / max(lambdaV + lambdaL, 1e-12);
    return distributionPi * visibility * nl * (saturate(F0)+(1.0-saturate(F0))*pow(1.0-lh,5.0));
}


#endif
