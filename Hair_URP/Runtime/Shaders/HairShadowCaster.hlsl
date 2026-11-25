#include "HairDepth.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;

HairDepthVaryings HairShadowVertex(HairDepthAttributes input)
{
    HairDepthVaryings output = (HairDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.uv = input.uv;

    float3 positionWS = TransformObjectToWorld(input.positionOS);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
    float3 lightDirectionWS = _LightDirection;
#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    lightDirectionWS = normalize(_LightPosition - positionWS);
#endif
    output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
    return output;
}

float HairShadowFragment(HairDepthVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    [branch] if (HairIsTransparent())
    {
        clip(_TransparentShadows - 0.5h);
        clip(HairOpacity(SampleHairBase(input.uv).a) - max(_Cutoff, 0.001h));
    }
#if defined(_ALPHATEST_ON)
    else
        ClipHairAlpha(SampleHairBase(input.uv).a);
#endif
    return 0.0;
}
