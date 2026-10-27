#include "effect_layers.hlsl"
struct EffectShadowVaryings
{
    V2F_SHADOW_CASTER;
    float4 uv01 : TEXCOORD1;
    float4 uv23 : TEXCOORD2;
    float3 positionWS : TEXCOORD3;
    float3 normalWS : TEXCOORD4;
    float4 screenPos : TEXCOORD5;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};
EffectShadowVaryings EffectShadowVert(EffectAppData v)
{
    EffectShadowVaryings o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(EffectShadowVaryings,o);
    UNITY_TRANSFER_INSTANCE_ID(v,o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.uv01 = float4(v.uv0,v.uv1);
    o.uv23 = float4(v.uv2,v.uv3);
    o.positionWS = mul(unity_ObjectToWorld,v.vertex).xyz;
    o.normalWS = UnityObjectToWorldNormal(v.normal);
    TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
    o.screenPos = ComputeScreenPos(o.pos);
    return o;
}
float4 EffectShadowFrag(EffectShadowVaryings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    clip(_CastShadows-0.5);
    if((_RenderMode > 0.5 && _RenderMode < 1.5) || (_RenderMode > 1.5 && _ShadowClip > 0.5))
    {
        EffectSurface s;
        s.positionWS = i.positionWS;
        s.normalWS = normalize(i.normalWS);
        s.uv01 = i.uv01;
        s.uv23 = i.uv23;
        s.screenPos = i.screenPos;
        // Window coordinates here belong to the shadow camera. Prefer UV alpha masks for stable casts.
        clip(EffectEvaluateLayers(s).a-_Cutoff);
    }
    SHADOW_CASTER_FRAGMENT(i)
}
