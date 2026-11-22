#ifndef HO_EFFECT_OUTLINE_INCLUDED
#define HO_EFFECT_OUTLINE_INCLUDED
#if defined(EFFECT_OUTLINE)
#if defined(_HO_GD_OUTLINE)
    #include "effect_geometry_outline.hlsl"
#endif

// GD selects a renderer/vertex buffer instead of the mesh colour stream, as in lilToon.
// Missing or invalid data must not accidentally decode the mesh colour or scale its width.
float EffectResolveOutlineCorrection(inout EffectAppData vertex)
{
    if(_OutlineVertexColorMode < 2.5) return _OutlineVertexColorMode;
    #if defined(_HO_GD_OUTLINE)
        float4 correction;
        if(EffectGDOutlineVertexColor(vertex.vertexID,correction))
        {
            vertex.color = correction;
            return 2;
        }
    #endif
    return 0;
}

// lilToon / HoUnityTools RGB: encoded tangent-space direction, A: width multiplier.
// No gamma conversion, alpha remapping or normal-map texture is involved.
float3 EffectOutlineDirection(EffectAppData vertex, float3 meshNormalWS, float correctionMode)
{
    if(correctionMode < 0.5) return meshNormalWS;
    bool defaultBlack = all(vertex.color.rgb <= 0.0001);
    bool defaultWhite = all(vertex.color.rgb >= 0.9999);
    float3 encoded = vertex.color.rgb*2-1;
    if(defaultBlack || defaultWhite || dot(encoded,encoded) < 0.00000001) return meshNormalWS;
    float normalLength = dot(vertex.normal,vertex.normal);
    float tangentLength = dot(vertex.tangent.xyz,vertex.tangent.xyz);
    if(normalLength < 0.00000001 || tangentLength < 0.00000001 || abs(vertex.tangent.w) < 0.0001)
        return meshNormalWS;
    float3 normalOS = vertex.normal*rsqrt(normalLength);
    float3 tangentOS = vertex.tangent.xyz*rsqrt(tangentLength);
    float3 bitangentOS = cross(normalOS,tangentOS);
    float bitangentLength = dot(bitangentOS,bitangentOS);
    if(bitangentLength < 0.00000001) return meshNormalWS;
    bitangentOS *= rsqrt(bitangentLength)*vertex.tangent.w;
    float3 directionOS = tangentOS*encoded.x + bitangentOS*encoded.y + normalOS*encoded.z;
    // This is a displacement direction, not a shading normal. Use M, not inverse-transpose(M).
    // Constructing TBN in object space accounts for tangent.w before a mirrored object transform.
    float3 directionWS = TransformObjectToWorldDir(directionOS, false);
    float directionLength = dot(directionWS,directionWS);
    return directionLength > 0.00000001 ? directionWS*rsqrt(directionLength) : meshNormalWS;
}
#endif
#endif
