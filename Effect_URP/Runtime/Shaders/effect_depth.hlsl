#include "effect_layers.hlsl"

#if defined(EFFECT_SHADOWCASTER)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
    float3 _LightDirection;
    float3 _LightPosition;
#endif

struct EffectDepthVaryings
{
    float4 pos : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 uv01 : TEXCOORD2;
    float4 uv23 : TEXCOORD3;
    float4 screenPos : TEXCOORD4;
    #if defined(EFFECT_MOTION)
        float4 positionNow : TEXCOORD5;
        float4 positionPrevious : TEXCOORD6;
    #endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

EffectDepthVaryings EffectDepthVert(EffectAppData v)
{
    EffectDepthVaryings o = (EffectDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v,o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionWS = TransformObjectToWorld(v.vertex.xyz);
    o.normalWS = TransformObjectToWorldNormal(v.normal);
    o.uv01 = float4(v.uv0,v.uv1);
    o.uv23 = float4(v.uv2,v.uv3);
    #if defined(EFFECT_SHADOWCASTER)
        #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
            float3 lightDirection = normalize(_LightPosition-o.positionWS);
        #else
            float3 lightDirection = _LightDirection;
        #endif
        o.pos = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.positionWS,o.normalWS,lightDirection)));
    #else
        o.pos = TransformWorldToHClip(o.positionWS);
    #endif
    o.screenPos = ComputeScreenPos(o.pos);
    #if defined(EFFECT_MOTION)
        float4 previous = unity_MotionVectorsParams.x > 0.5
            ? float4(v.previousPositionOS,1.0) : v.vertex;
        o.positionNow = mul(_NonJitteredViewProjMatrix,mul(UNITY_MATRIX_M,v.vertex));
        o.positionPrevious = mul(_PrevViewProjMatrix,mul(UNITY_PREV_MATRIX_M,previous));
    #endif
    return o;
}

void EffectClipDepth(EffectDepthVaryings i, float3 normalWS)
{
    bool cutout = _RenderMode > 0.5 && _RenderMode < 1.5;
    #if defined(EFFECT_SHADOWCASTER)
        clip(_CastShadows-0.5);
        bool testAlpha = cutout || (_RenderMode > 1.5 && _ShadowClip > 0.5);
    #else
        clip(min(_SurfaceEnabled,_ZWrite)-0.5);
        bool testAlpha = cutout;
    #endif
    if(testAlpha)
    {
        EffectSurface s;
        s.positionWS = i.positionWS;
        s.normalWS = normalWS;
        s.uv01 = i.uv01;
        s.uv23 = i.uv23;
        s.screenPos = i.screenPos;
        clip(EffectEvaluateLayers(s).a-_Cutoff);
    }
}

float EffectDepthFrag(EffectDepthVaryings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    #if defined(EFFECT_SHADOWCASTER)
        // Keep the original outward normal and the light camera's Window UV for shadow coverage.
        EffectClipDepth(i,normalize(i.normalWS));
        return 0;
    #else
        EffectClipDepth(i,normalize(i.normalWS)*IS_FRONT_VFACE(facing,1.0,-1.0));
        return i.pos.z;
    #endif
}

#if !defined(EFFECT_SHADOWCASTER)
void EffectDepthNormalsFrag(EffectDepthVaryings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC,
    out half4 outNormalWS : SV_Target0
    #if defined(_WRITE_RENDERING_LAYERS)
        , out uint outRenderingLayers : SV_Target1
    #endif
)
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 normalWS = normalize(i.normalWS)*IS_FRONT_VFACE(facing,1.0,-1.0);
    EffectClipDepth(i,normalWS);
    #if defined(_GBUFFER_NORMALS_OCT)
        float2 octNormal = PackNormalOctQuadEncode(normalWS);
        outNormalWS = half4(PackFloat2To888(saturate(octNormal*0.5+0.5)),0);
    #else
        outNormalWS = half4(normalWS,0);
    #endif
    #if defined(_WRITE_RENDERING_LAYERS)
        outRenderingLayers = EncodeMeshRenderingLayer();
    #endif
}
#endif
