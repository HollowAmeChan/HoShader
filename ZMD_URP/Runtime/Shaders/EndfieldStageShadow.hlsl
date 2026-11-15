#ifndef HOSHADER_ENDFIELD_STAGE_SHADOW_INCLUDED
#define HOSHADER_ENDFIELD_STAGE_SHADOW_INCLUDED
// Dedicated URP floor-only atlas. It is deliberately unrelated to the native
// role-shadow RG, URP main shadows and character self-shadow material inputs.
TEXTURE2D_SHADOW(_EndfieldStageShadowTexture);
SAMPLER_CMP(sampler_EndfieldStageShadowTexture);
float4x4 _EndfieldStageWorldToShadow;
float4 _EndfieldStageShadowParams; // valid, strength, PCF texel radius, receiver depth bias
float4 _EndfieldStageShadowTexelSize;

float EndfieldFloorCastShadow(float3 positionWS)
{
    [branch] if (_EndfieldStageShadowParams.x < .5) return 1;
    float3 coordinate = mul(_EndfieldStageWorldToShadow, float4(positionWS, 1)).xyz;
    float2 border = (_EndfieldStageShadowParams.z + 1) * _EndfieldStageShadowTexelSize.xy;
    if (any(coordinate.xy < border) || any(coordinate.xy > 1 - border) || coordinate.z <= 0 || coordinate.z >= 1) return 1;
    #if UNITY_REVERSED_Z
        coordinate.z += _EndfieldStageShadowParams.w;
    #else
        coordinate.z -= _EndfieldStageShadowParams.w;
    #endif
    float visibility = 0;
    [unroll] for (int y = -1; y <= 1; y++)
    {
        [unroll] for (int x = -1; x <= 1; x++)
        {
            float2 offset = float2(x, y) * _EndfieldStageShadowTexelSize.xy * _EndfieldStageShadowParams.z;
            visibility += SAMPLE_TEXTURE2D_SHADOW(_EndfieldStageShadowTexture, sampler_EndfieldStageShadowTexture, float3(coordinate.xy + offset, coordinate.z));
        }
    }
    return lerp(1, visibility * (1.0 / 9.0), _EndfieldStageShadowParams.y);
}
#endif
