#ifndef HOSHADER_ENDFIELD_GEOMETRY_INCLUDED
#define HOSHADER_ENDFIELD_GEOMETRY_INCLUDED
#include "EndfieldInput.hlsl"
#include "EndfieldFur.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
EndfieldVaryings EndfieldVertex(EndfieldAttributes input)
{
    EndfieldVaryings output = (EndfieldVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs n = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    #if defined(_CHARACTER_FUR)
    // The captured raster position expands; lighting keeps the carrier position.
    p.positionCS = TransformWorldToHClip(EndfieldFurExpand(p.positionWS, n.normalWS, input.uv, input.uv1.x));
    #endif
    output.positionCS = p.positionCS;
    output.positionWS = p.positionWS;
    output.normalWS = n.normalWS;
    output.tangentWS = half4(n.tangentWS, input.tangentOS.w * GetOddNegativeScale());
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.uv1 = input.uv1;
    output.fog = ComputeFogFactor(p.positionCS.z);
    return output;
}
float3 _LightDirection;
float3 _LightPosition;
EndfieldVaryings EndfieldShadowVertex(EndfieldAttributes input)
{
    EndfieldVaryings output = EndfieldVertex(input);
    #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
        float3 lightDirection = normalize(_LightPosition - output.positionWS);
    #else
        float3 lightDirection = _LightDirection;
    #endif
    output.positionCS = TransformWorldToHClip(ApplyShadowBias(output.positionWS, output.normalWS, lightDirection));
    output.positionCS = ApplyShadowClamping(output.positionCS);
    return output;
}
half4 EndfieldDepthFragment(EndfieldVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    EndfieldClip(input.uv);
    return 0;
}
half4 EndfieldNormalsFragment(EndfieldVaryings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    EndfieldClip(input.uv);
    half3 n = EndfieldNormalWS(input, input.uv,IS_FRONT_VFACE(facing,1.0,2.0*_BackFaceNormalFlip-1.0));
    #if defined(_GBUFFER_NORMALS_OCT)
        float2 oct = PackNormalOctQuadEncode(n);
        return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0);
    #else
        return half4(n, 0);
    #endif
}
#endif
