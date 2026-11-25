#ifndef HOSHADER_CLOTH_SPECULAR_INCLUDED
#define HOSHADER_CLOTH_SPECULAR_INCLUDED
#include "ClothInput.hlsl"

// FP32 GGX NDF + height-correlated Smith G2 + Schlick Fresnel.
// This returns pi * physical-BRDF * NdotL (URP's pi-free light convention):
// D_pi = alpha^2 / (sin^2(N,H) + alpha^2*cos^2(N,H))^2, and
// V = G2/(4*NdotV*NdotL). Do not multiply by NdotL or divide by pi again.
// Validate against an independent double-precision D*G2*F/(4*NdotV) reference.
float3 ClothEvaluateGGX(float3 N, float3 V, float3 L, float alpha, float3 F0)
{
    N = ClothSafeDirection(N, float3(0.0, 1.0, 0.0));
    V = ClothSafeDirection(V, 0.0);
    L = ClothSafeDirection(L, 0.0);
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
    return distributionPi * visibility * nl * ClothFresnelTerm(saturate(F0), lh);
}

// Project the shader-visible mesh frame onto the final PBR normal. An invalid
// shader-visible frame disables only the silk lobe; do not invent a world-space tangent.
// Unity may bind a valid default TANGENT when the mesh has no tangent channel,
// so this shader cannot determine whether the direction was authored from UVs.
// MatCap's artistic direction input is intentionally unrelated to this frame.
bool ClothBuildSilkFrame(float3 N, float3 meshTangent, float3 meshBitangent, float3 meshNormal,
    out float3 T, out float3 B)
{
    T = 0.0;
    B = 0.0;
    N = ClothSafeDirection(N, float3(0.0, 1.0, 0.0));
    meshTangent = ClothSafeDirection(meshTangent, 0.0);
    meshBitangent = ClothSafeDirection(meshBitangent, 0.0);
    meshNormal = ClothSafeDirection(meshNormal, 0.0);
    float handedness = dot(cross(meshNormal, meshTangent), meshBitangent);
    float3 projectedTangent = meshTangent - N * dot(N, meshTangent);
    float tangentLengthSquared = dot(projectedTangent, projectedTangent);
    if (abs(handedness) <= 1e-6 || tangentLengthSquared <= 1e-12) return false;
    T = projectedTangent * rsqrt(max(tangentLengthSquared, 1e-12));
    B = cross(N, T) * (handedness < 0.0 ? -1.0 : 1.0);
    return true;
}

// Source-inspired NativeSilk directional NDF, adapted to Ho's real-light path.
// This is an additional artistic lobe, not the complete source pixel shader or
// a physical anisotropic-GGX BRDF. Keep native axis signs, shifted half-vector,
// product^3 / projected-length^4 and cap 20; adapt with shared F0 and NdotL only.
// Strength, light radiance, visibility and transparent coverage are applied by
// the caller exactly once, together with the base GGX contribution.
float3 ClothEvaluateNativeSilk(float3 N, float3 V, float3 L, float3 T, float3 B,
    float alpha, float3 F0, float anisotropy, float viewShift)
{
    N = ClothSafeDirection(N, float3(0.0, 1.0, 0.0));
    V = ClothSafeDirection(V, 0.0);
    L = ClothSafeDirection(L, 0.0);
    T = ClothSafeDirection(T, 0.0);
    B = ClothSafeDirection(B, 0.0);
    float nv = saturate(dot(N, V));
    float nl = saturate(dot(N, L));
    // Valid cached frames are orthonormal. Reject zero/parallel input frames
    // here as well so isolated kernel callers have the same safe failure mode.
    if (nv <= 0.0 || nl <= 0.0 || abs(dot(cross(N, T), B)) <= 1e-6) return 0.0;
    float3 halfDirection = V + L;
    float halfLengthSquared = dot(halfDirection, halfDirection);
    if (halfLengthSquared <= 1e-12) return 0.0;
    float3 H = halfDirection * rsqrt(max(halfLengthSquared, 1e-12));
    float3 shiftedHalf = H + V * clamp(viewShift, 0.0, 2.0);
    float shiftedHalfLengthSquared = dot(shiftedHalf, shiftedHalf);
    if (shiftedHalfLengthSquared <= 1e-12) return 0.0;
    shiftedHalf *= rsqrt(max(shiftedHalfLengthSquared, 1e-12));

    float a = clamp(anisotropy, -0.95, 0.95);
    float2 axes = max(saturate(alpha), 0.0078125) * float2(1.0 + a, 1.0 - a);
    float product = axes.x * axes.y;
    // Positive a follows the source expression directly: no physical-roughness
    // axis swap is hidden in these names.
    float3 projected = float3(axes.x * dot(T, shiftedHalf), axes.y * dot(B, shiftedHalf),
        product * saturate(dot(N, shiftedHalf)));
    float projectedLengthSquared = dot(projected, projected);
    float nativeNDF = min(product * product * product /
        max(projectedLengthSquared * projectedLengthSquared, 1e-20), 20.0);
    return nativeNDF * saturate(F0) * nl;
}

#endif
