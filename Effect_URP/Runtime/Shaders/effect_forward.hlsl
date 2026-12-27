#include "effect_lighting.hlsl"
#include "effect_outline.hlsl"
#include "effect_surface_effects.hlsl"

struct EffectVaryings
{
    float4 pos : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 uv01 : TEXCOORD2;
    float4 uv23 : TEXCOORD3;
    float4 screenPos : TEXCOORD4;
    float eyeDepth : TEXCOORD6;
#if defined(EFFECT_FORWARD_VIEW_UV_OFFSET)
    float4 tangentWS : TEXCOORD7;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

EffectVaryings EffectVert(EffectAppData v)
{
    EffectVaryings o = (EffectVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v,o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionWS = TransformObjectToWorld(v.vertex.xyz);
    o.normalWS = TransformObjectToWorldNormal(v.normal);
#if defined(EFFECT_FORWARD_VIEW_UV_OFFSET)
    o.tangentWS = float4(TransformObjectToWorldDir(v.tangent.xyz, false), v.tangent.w * GetOddNegativeScale());
#endif
    o.uv01 = float4(v.uv0,v.uv1);
    o.uv23 = float4(v.uv2,v.uv3);
    o.pos = TransformWorldToHClip(o.positionWS);
    o.eyeDepth = -TransformWorldToView(o.positionWS).z;
    #if defined(EFFECT_OUTLINE)
        float correctionMode = EffectResolveOutlineCorrection(v);
        float2 uv = _OutlineUV < 0.5 ? v.uv0 : _OutlineUV < 1.5 ? v.uv1 : _OutlineUV < 2.5 ? v.uv2 : v.uv3;
        float width = _OutlineWidth * EFFECT_SAMPLE_LOD(_OutlineWidthMask, uv*_OutlineWidthMask_ST.xy+_OutlineWidthMask_ST.zw, 0).r;
        if(correctionMode > 1.5) width *= v.color.a;
        else if(_OutlineVertexColorMode < 1.5 && _OutlineVertexWidth > 0.5) width *= EffectChannel(v.color,_OutlineVertexWidth-1);
        float distanceScale = lerp(1, max(abs(TransformWorldToView(o.positionWS).z),0.01), _OutlineFixedWidth);
        float3 extruded = HoOutlineDisplace(o.positionWS,EffectOutlineDirection(v,o.normalWS,correctionMode),width,distanceScale);
        float3 viewPos = TransformWorldToView(extruded);
        float bias = EFFECT_SAMPLE_LOD(_OutlineZBiasMask, uv*_OutlineZBiasMask_ST.xy+_OutlineZBiasMask_ST.zw, 0).r * HoOutlineMillimetersToMeters(_OutlineZBias);
        viewPos.z -= bias;
        o.pos = mul(GetViewToHClipMatrix(),float4(viewPos,1));
        o.eyeDepth = -viewPos.z;
        // Reject triangles that touch a zero-width vertex, as in the BIRP outline.
        if(_EnableOutline < 0.5 || (_OutlineDeleteZero > 0.5 && width <= 0.0001))
            o.pos = asfloat(0x7fc00000u).xxxx;
    #endif
    o.screenPos = ComputeScreenPos(o.pos);
    return o;
}

float4 EffectFrag(EffectVaryings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float faceSign = IS_FRONT_VFACE(facing,1.0,-1.0);
    EffectSurface s;
    s.positionWS = i.positionWS;
    s.normalWS = normalize(i.normalWS);
    s.uv01 = i.uv01;
    s.uv23 = i.uv23;
    s.screenPos = i.screenPos;

    #if defined(EFFECT_OUTLINE)
        clip(_EnableOutline-0.5);
        // Keep the body's outward normal when drawing backfaces of the outline shell.
        float4 col = _RenderMode > 0.5 ? EffectEvaluateLayers(s) : 1;
    #else
        clip(_SurfaceEnabled-0.5);
        s.normalWS *= faceSign;
        float2 layer2ViewUvOffset = 0.0;
#if defined(EFFECT_FORWARD_VIEW_UV_OFFSET) && defined(_EFFECT_LAYER2)
        UNITY_BRANCH if (_Layer2Mapping < 0.5 && _RenderMode > 1.5 && any(_Layer2ViewOffset.xy != 0.0))
            layer2ViewUvOffset = EffectViewUvOffset(s.positionWS, normalize(i.normalWS), i.tangentWS, _Layer2ViewOffset.xy);
#endif
        float4 col = EffectEvaluateLayers(s, layer2ViewUvOffset);
    #endif
    EffectClip(col.a);

    Light mainLight = EffectMainLight(s, i.pos);
    float3 lightDir = EffectLightDirection(mainLight);
    float shadow = mainLight.shadowAttenuation;

    #if defined(EFFECT_OUTLINE)
        float4 outline = EFFECT_SAMPLE_ST(_OutlineTex,EffectUV(s,_OutlineUV))*_OutlineColor;
        col.a *= outline.a;
        col.rgb = outline.rgb;
        if(_OutlineShadow > 0) col.rgb = lerp(outline.rgb,EffectToon(outline.rgb,s,lightDir,shadow,1.0),_OutlineShadow);
        if(_OutlineLighting > 0)
        {
            col.rgb *= lerp(1,EffectLightColor(s,i.pos.xy,mainLight),_OutlineLighting);
            #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                // The shell keeps the unextruded surface position and outward normal.
                // Its native shadow lookup never samples another surface's screen shadow.
                EffectAdditionalLighting additional = EffectAdditionalPixelLights(s,i.pos,outline.rgb,1.0,true,false);
                col.rgb += HoLimitAdditionalLight(additional.surface*(_OutlineLighting*_AdditionalLightStrength),_AdditionalLightLimit);
            #endif
        }
    #else
        float3 albedo = col.rgb;
        float3 lightColor = EffectLightColor(s,i.pos.xy,mainLight);
        EffectAdditionalLighting additional = (EffectAdditionalLighting)0;
        #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
            bool matcapLighting = false;
            #if defined(_EFFECT_MATCAP)
                matcapLighting = _UseMatCap > 0.5 && _MatCapBlend > 0 && _MatCapEnableLighting > 0;
            #endif
            // Share one light traversal; MatCap lighting is independent of _Lighting.
            additional = EffectAdditionalPixelLights(s,i.pos,albedo,faceSign,_Lighting > 0,matcapLighting);
        #endif
        col.rgb = EffectToon(albedo,s,lightDir,shadow,faceSign)*lerp(1,lightColor,_Lighting);
        #if defined(_EFFECT_MATCAP) || defined(_EFFECT_RIM)
            EffectApplySurfaceEffects(col.rgb,albedo,col.a,s,lightDir,shadow,lightColor,additional,faceSign);
        #endif
        #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
            // Apply each light to the layered albedo outside the main-light bands.
            if(_Lighting > 0)
                col.rgb += HoLimitAdditionalLight(additional.surface*(_Lighting*_AdditionalLightStrength),_AdditionalLightLimit);
        #endif
    #endif

    if(_RenderMode < 1.5) col.a = 1;
    float fog = InitializeInputDataFog(float4(s.positionWS,1),0);
    // Additive light fades towards black; ordinary fog must be applied before
    // premultiplication so zero coverage cannot reintroduce the fog colour.
    col.rgb = _RenderMode > 3.5 && _RenderMode < 4.5
        ? MixFogColor(col.rgb,float3(0,0,0),fog) : MixFog(col.rgb,fog);
    if(_RenderMode > 2.5 && _RenderMode < 4.5) col.rgb *= col.a;
    return col;
}
