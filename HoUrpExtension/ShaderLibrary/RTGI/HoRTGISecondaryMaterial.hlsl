// Numeric secondary surfaces. No material-package includes or lighting layers.
#include "HoRTGISecondaryInputs.hlsl"
#include "HoRTGISecondaryTension.hlsl"
#include "HoRTGISecondaryNormals.hlsl"
#include "../../Runtime/RayTracing/Scene/Shaders/HoRTCutoutAlpha.hlsl"

[shader("anyhit")]
void HoRTGIAlphaHit(inout HoRTGISecondarySurface payload : SV_RayPayload,HoGIAttributes attributes : SV_IntersectionAttributes)
{
    if(_HoRTGICutout<.5)return;
    uint3 tri=UnityRayTracingFetchTriangleIndices(PrimitiveIndex());
    float3 weights=float3(1-attributes.barycentrics.x-attributes.barycentrics.y,attributes.barycentrics);
    if(HoRTEvaluateCutoutAlpha(HoGIUV(tri,weights,kVertexAttributeTexCoord0))<_Cutoff)IgnoreHit();
}

void HoGIPBR(float2 uv,inout HoRTGISecondarySurface surface)
{
    surface.metallic=saturate(_Metallic);surface.reflectance=saturate(_Reflectance);
    float smoothness=saturate(_Smoothness);
    if(_HoRTPBRMode>1.5)
    {
        float4 packed=_PBRMap.SampleLevel(sampler_MainTex,HoGITransformUV(uv,_PBRMap_ST),0);
        if(_HoRTMaterialFamily==2)packed=_PBRMap.SampleLevel(sampler_PBRMap,HoGITransformUV(uv,_PBRMap_ST),0);
        surface.metallic=saturate(packed.r*_HoRTMetallicMapScale);
        surface.reflectance*=saturate(packed.g);smoothness=saturate(packed.a*_HoRTSmoothnessMapScale);
    }
    else if(_HoRTPBRMode>.5)
    {
        if(_HoRTPBRFlags.y>.5)
        {
            float value=_HoRTMaterialFamily==2?_MetallicGlossMap.SampleLevel(sampler_MetallicGlossMap,HoGITransformUV(uv,_MetallicGlossMap_ST),0).r
                :_MetallicGlossMap.SampleLevel(sampler_MainTex,HoGITransformUV(uv,_MetallicGlossMap_ST),0).r;
            surface.metallic=saturate(_HoRTMetallicMapScale*value);
        }
        if(_HoRTPBRFlags.z>.5)
        {
            float value=_HoRTMaterialFamily==2?_ReflectanceTex.SampleLevel(sampler_ReflectanceTex,HoGITransformUV(uv,_ReflectanceTex_ST),0).r
                :_ReflectanceTex.SampleLevel(sampler_MainTex,HoGITransformUV(uv,_ReflectanceTex_ST),0).r;
            surface.reflectance*=saturate(value);
        }
        if(_HoRTPBRFlags.w>.5)
        {
            float value=_HoRTMaterialFamily==2||_HoRTMaterialFamily==5||_HoRTMaterialFamily==6?_SmoothnessTex.SampleLevel(sampler_SmoothnessTex,HoGITransformUV(uv,_SmoothnessTex_ST),0).r
                :_SmoothnessTex.SampleLevel(sampler_MainTex,HoGITransformUV(uv,_SmoothnessTex_ST),0).r;
            smoothness=saturate(_HoRTSmoothnessMapScale*value);
        }
    }
    surface.perceptualRoughness=1-smoothness;
}

float3 HoGIEmission(float2 uv,float3 albedo)
{
    if(_HoRTEmissionMode<.5)return 0;
    if(_HoRTEmissionMode<1.5)
        return max(0,(_HoRTMaterialFamily==3?_EmissionMap.SampleLevel(sampler_MainTex,HoGITransformUV(uv,_EmissionMap_ST),0)
            :_EmissionMap.SampleLevel(sampler_EmissionMap,HoGITransformUV(uv,_EmissionMap_ST),0)).rgb*_EmissionColor.rgb);
    float4 emission=_EmissionMap.SampleLevel(sampler_EmissionMap,HoGITransformUV(uv,_EmissionMap_ST),0)*_EmissionColor;
    return max(0,emission.rgb*lerp(1,albedo,saturate(_EmissionMainStrength))*emission.a);
}

[shader("closesthit")]
void HoRTGIClosestHit(inout HoRTGISecondarySurface payload : SV_RayPayload,HoGIAttributes attributes : SV_IntersectionAttributes)
{
    bool visibilityOnly=payload.status==HO_RTGI_VISIBILITY_QUERY;
    payload=(HoRTGISecondarySurface)0;payload.distance=RayTCurrent();payload.status=2;
    if(visibilityOnly||_HoRTGISecondarySupported<.5)return;
    uint3 tri=UnityRayTracingFetchTriangleIndices(PrimitiveIndex());
    float3 weights=float3(1-attributes.barycentrics.x-attributes.barycentrics.y,attributes.barycentrics);
    float3 p0=UnityRayTracingFetchVertexAttribute3(tri.x,kVertexAttributePosition);
    float3 p1=UnityRayTracingFetchVertexAttribute3(tri.y,kVertexAttributePosition);
    float3 p2=UnityRayTracingFetchVertexAttribute3(tri.z,kVertexAttributePosition);
    float3 edge1=mul((float3x3)ObjectToWorld3x4(),p1-p0),edge2=mul((float3x3)ObjectToWorld3x4(),p2-p0);
    float3 geo=HoGISafeNormal(cross(edge1,edge2),float3(0,1,0));
    if(dot(geo,WorldRayDirection())>0)geo=-geo;
    float face=HitKind()==HIT_KIND_TRIANGLE_FRONT_FACE?1:-1;
    float2 uv=HoGIUV(tri,weights,kVertexAttributeTexCoord0);
    float3 color=_MainTex.SampleLevel(sampler_MainTex,HoGITransformUV(uv,_MainTex_ST),0).rgb;
    if(_HoRTMaterialFamily>2.5&&_HoRTMaterialFamily<3.5)
    {
        float3 hsv=RgbToHsv(max(color,0));hsv.x=frac(hsv.x+_HoRTColorAdjustment.x);
        hsv.y=saturate(hsv.y*_HoRTColorAdjustment.y);hsv.z*=max(_HoRTColorAdjustment.z,0);
        color=PositivePow(max(HsvToRgb(hsv),0),rcp(max(_HoRTColorAdjustment.w,.001)));
    }
    float4 tension=HoGIReadTension(tri,weights);
    payload.baseColor=HoGITensionAlbedo(color*_Color.rgb,uv,tension);
    float3 n;
    {
        HoGISpecializedFrame frame=HoGIGetSpecializedFrame(tri,weights,face);
        n=frame.fallback;
        if(frame.mapped&&_HoRTNormalEnabled>.5)
        {
            float3 normalTS=UnpackNormalScale(_BumpMap.SampleLevel(sampler_BumpMap,HoGITransformUV(uv,_BumpMap_ST),0),_BumpScale);
            normalTS=HoGITensionNormal(normalTS,uv,tension);
            n=HoGISafeNormal(mul(normalTS,float3x3(frame.tangent,frame.bitangent,frame.normal)),frame.fallback);
        }
        n*=frame.facing;
    }
    payload.normalWS=n;payload.geometricNormalWS=geo;
    HoGIPBR(uv,payload);
    payload.emission=HoGIEmission(uv,payload.baseColor);payload.status=1;
}
