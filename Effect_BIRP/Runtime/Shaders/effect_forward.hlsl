#include "effect_lighting.hlsl"
#include "AutoLight.cginc"
#include "effect_surface_effects.hlsl"
#include "effect_outline.hlsl"

// AutoLight.cginc distance/cookie factors without shadow multiplication.
// Do not divide combined attenuation by visibility: fully shadowed coloured bands need distance too.
float EffectBuiltinDistanceAttenuation(float3 positionWS)
{
#if defined(POINT)
    float3 lightCoord = mul(unity_WorldToLight,float4(positionWS,1)).xyz;
    return tex2D(_LightTexture0,dot(lightCoord,lightCoord).rr).r;
#elif defined(SPOT)
    float4 lightCoord = mul(unity_WorldToLight,float4(positionWS,1));
    return (lightCoord.z > 0) * UnitySpotCookie(lightCoord) * UnitySpotAttenuate(lightCoord.xyz);
#elif defined(POINT_COOKIE)
    float3 lightCoord = mul(unity_WorldToLight,float4(positionWS,1)).xyz;
    return tex2D(_LightTextureB0,dot(lightCoord,lightCoord).rr).r * texCUBE(_LightTexture0,lightCoord).w;
#elif defined(DIRECTIONAL_COOKIE)
    float2 lightCoord = mul(unity_WorldToLight,float4(positionWS,1)).xy;
    return tex2D(_LightTexture0,lightCoord).w;
#else
    return 1.0;
#endif
}

struct EffectVaryings
{
    float4 pos : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 uv01 : TEXCOORD2;
    float4 uv23 : TEXCOORD3;
    float4 screenPos : TEXCOORD4;
    float3 vertexLight : TEXCOORD5;
    UNITY_FOG_COORDS(6)
    UNITY_LIGHTING_COORDS(7,8)
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};
EffectVaryings EffectVert(EffectAppData v)
{
    EffectVaryings o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(EffectVaryings,o);
    UNITY_TRANSFER_INSTANCE_ID(v,o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionWS = mul(unity_ObjectToWorld,v.vertex).xyz;
    o.normalWS = UnityObjectToWorldNormal(v.normal);
    o.uv01 = float4(v.uv0,v.uv1);
    o.uv23 = float4(v.uv2,v.uv3);
    o.pos = UnityObjectToClipPos(v.vertex);
    #if defined(EFFECT_OUTLINE)
        float2 uv = _OutlineUV < 0.5 ? v.uv0 : _OutlineUV < 1.5 ? v.uv1 : _OutlineUV < 2.5 ? v.uv2 : v.uv3;
        float width = _OutlineWidth * _OutlineWidthMask.SampleLevel(sampler_LinearRepeat,uv*_OutlineWidthMask_ST.xy+_OutlineWidthMask_ST.zw,0).r;
        if(_OutlineVertexColorMode > 1.5) width *= v.color.a;
        else if(_OutlineVertexWidth > 0.5) width *= EffectChannel(v.color,_OutlineVertexWidth-1);
        float3 viewPos = mul(UNITY_MATRIX_V,float4(o.positionWS,1)).xyz;
        float distanceScale = lerp(1,max(abs(viewPos.z),0.01),_OutlineFixedWidth);
        float3 outlineDirection = EffectOutlineDirection(v,normalize(o.normalWS));
        float3 extruded = o.positionWS + outlineDirection*width*distanceScale;
        viewPos = mul(UNITY_MATRIX_V,float4(extruded,1)).xyz;
        float bias = _OutlineZBiasMask.SampleLevel(sampler_LinearRepeat,uv*_OutlineZBiasMask_ST.xy+_OutlineZBiasMask_ST.zw,0).r * _OutlineZBias;
        viewPos.z -= bias;
        o.pos = mul(UNITY_MATRIX_P,float4(viewPos,1));
        // NaN rejects every triangle touching a zero-width vertex; fragment clipping alone cannot.
        if(_EnableOutline < 0.5 || (_OutlineDeleteZero > 0.5 && width <= 0.0000001))
            o.pos = asfloat(0x7fc00000u).xxxx;
    #endif
    o.screenPos = ComputeScreenPos(o.pos);
    #if defined(VERTEXLIGHT_ON)
        o.vertexLight = Shade4PointLights(unity_4LightPosX0,unity_4LightPosY0,unity_4LightPosZ0,
            unity_LightColor[0].rgb,unity_LightColor[1].rgb,unity_LightColor[2].rgb,unity_LightColor[3].rgb,
            unity_4LightAtten0,o.positionWS,normalize(o.normalWS));
    #endif
    UNITY_TRANSFER_LIGHTING(o,v.uv1);
    UNITY_TRANSFER_FOG(o,o.pos);
    return o;
}
float4 EffectFrag(EffectVaryings i, float facing : VFACE) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    EffectSurface s;
    s.positionWS = i.positionWS;
    s.normalWS = normalize(i.normalWS)*(facing >= 0 ? 1 : -1);
    #if defined(EFFECT_OUTLINE)
        // Keep the body's outward normal when drawing backfaces of the outline shell.
        s.normalWS = normalize(i.normalWS);
    #endif
    s.uv01 = i.uv01;
    s.uv23 = i.uv23;
    s.screenPos = i.screenPos;
    float4 col = 1;
    #if defined(EFFECT_OUTLINE)
        if(_RenderMode > 0.5) col = EffectEvaluateLayers(s);
    #else
        col = EffectEvaluateLayers(s);
    #endif
    EffectClip(col.a);
    float attenuation = UNITY_SHADOW_ATTENUATION(i,s.positionWS);
    float3 lightDir = EffectLightDirection(s);
    #if defined(EFFECT_OUTLINE)
        clip(_EnableOutline-0.5);
        float2 outlineUV = EffectUV(s,_OutlineUV);
        float4 outline = EFFECT_SAMPLE_ST(_OutlineTex,outlineUV)*_OutlineColor;
        col.a *= outline.a;
        col.rgb = outline.rgb;
        if(_OutlineShadow > 0) col.rgb = lerp(outline.rgb,EffectToon(outline.rgb,s,lightDir,attenuation,1.0),_OutlineShadow);
        if(_OutlineLighting > 0) col.rgb *= lerp(1,EffectLightColor(s,i.vertexLight),_OutlineLighting);
    #elif defined(EFFECT_ADD)
        clip(_SurfaceEnabled-0.5);
        float distanceAttenuation = EffectBuiltinDistanceAttenuation(s.positionWS);
        if (_UseShadow > 0.5)
            col.rgb = EffectThreeBand(col.rgb,s,lightDir,attenuation,_LightColor0.rgb,facing >= 0 ? 1.0 : -1.0) * distanceAttenuation;
        else
            col.rgb *= _LightColor0.rgb * attenuation * saturate(dot(s.normalWS,lightDir)) * distanceAttenuation;
        col.rgb *= _Lighting * _AdditionalLightStrength;
        // Transparent/additive material add lights must follow surface coverage too.
        if(_RenderMode > 1.5 && _RenderMode < 4.5) col.rgb *= col.a;
        col.a = 0;
        UNITY_APPLY_FOG_COLOR(i.fogCoord,col,float4(0,0,0,0));
        return col;
    #else
        clip(_SurfaceEnabled-0.5);
        float3 albedo = col.rgb;
        col.rgb = EffectToon(col.rgb,s,lightDir,attenuation,facing >= 0 ? 1.0 : -1.0);
        col.rgb *= lerp(1,EffectLightColor(s,i.vertexLight),_Lighting);
        #if defined(_EFFECT_MATCAP) || defined(_EFFECT_RIM)
            EffectApplySurfaceEffects(col.rgb,albedo,col.a,s,lightDir,attenuation,i.vertexLight,facing);
        #endif
    #endif
    if(_RenderMode < 1.5) col.a = 1;
    // Additive light fades towards black. Fog precedes premultiplication so
    // a transparent fragment cannot add the fog colour to the background.
    if(_RenderMode > 3.5 && _RenderMode < 4.5)
    {
        UNITY_APPLY_FOG_COLOR(i.fogCoord,col,float4(0,0,0,0));
    }
    else
    {
        UNITY_APPLY_FOG(i.fogCoord,col);
    }
    if(_RenderMode > 2.5 && _RenderMode < 4.5) col.rgb *= col.a;
    return col;
}
