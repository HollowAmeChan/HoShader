#ifndef HOSHADER_ENDFIELD_ILLUMINATION_BINDING_INCLUDED
#define HOSHADER_ENDFIELD_ILLUMINATION_BINDING_INCLUDED
#include "EndfieldIllumination.hlsl"
#include "EndfieldEnvironment.hlsl"

struct EndfieldIlluminationDiagnostics
{
    float3 probe;
    float4 ramp;
    float4 gates; // rampU, direct, castShadow, fallback
};

bool EndfieldUsesNativeIllumination()
{
    return _NativeIllumination > 0.5 && _EndfieldIlluminationState.x > 0.5 && _MaterialType < 4.5;
}

EndfieldCharacterParams EndfieldBoundCharacterParams()
{
    EndfieldCharacterParams cp;
    cp.cp0=_EndfieldCharacterParams0; cp.cp1=_EndfieldCharacterParams1;
    cp.cp2=_EndfieldCharacterParams2; cp.cp3=_EndfieldCharacterParams3;
    cp.cp4=_EndfieldCharacterParams4; cp.cp5=_EndfieldCharacterParams5;
    cp.cp6=_EndfieldCharacterParams6; cp.cp7=_EndfieldCharacterParams7;
    cp.cp8=_EndfieldCharacterParams8; cp.cp9=_EndfieldCharacterParams9;
    cp.cp10=_EndfieldCharacterParams10; cp.cp11=_EndfieldCharacterParams11;
    cp.cp12=_EndfieldCharacterParams12; cp.cp13=_EndfieldCharacterParams13;
    cp.cp14=_EndfieldCharacterParams14; cp.cp15=_EndfieldCharacterParams15; cp.cp16=_EndfieldCharacterParams16;
    return cp;
}

EndfieldIlluminationScene EndfieldBoundIlluminationScene(Light urpLight)
{
    EndfieldIlluminationScene scene;
    scene.directionalDirection = _EndfieldSceneDirectionalDirection.xyz;
    scene.directionalColor = _EndfieldSceneDirectionalColor;
    scene.directionalCustomData1 = _EndfieldSceneDirectionalCustomData1;
    scene.directionalCustomData2 = _EndfieldSceneDirectionalCustomData2;
    if (_EndfieldIlluminationState.y < 0.5)
    {
        // Explicit adapter: URP stores intensity inside the light RGB. HG
        // CustomData1 carries RGB and scalar intensity separately.
        float intensity = max(urpLight.color.r, max(urpLight.color.g, urpLight.color.b));
        scene.directionalDirection = -urpLight.direction;
        scene.directionalCustomData1 = float4(urpLight.color/max(intensity,1e-8),intensity);
    }
    else if (_EndfieldIlluminationState.y < 1.5) scene.directionalDirection = -urpLight.direction;
    scene.environmentGlobalParams0 = _EndfieldSceneEnvironment0;
    scene.exposureWithMiscParams = _EndfieldSceneExposure;
    scene.directionalShadowStrength = _EndfieldSceneDirectionalShadowStrength;
    return scene;
}

EndfieldIlluminationResult EndfieldEvaluateNativeMain(EndfieldSurface s,
    EndfieldVaryings input, Light urpLight, float2 screenUV, float externalShadow,
    float3 eyeMatcapNormal, float eyeOutsideIris, out Light resolvedLight,
    out float3 authoredAdditive, out EndfieldIlluminationDiagnostics diagnostic)
{
    bool isFace = _MaterialType > 1.5 && _MaterialType < 2.5;
    bool skinFamily = _MaterialType < 0.5 || isFace;
    bool hairFamily = _MaterialType > 2.5 && _MaterialType < 3.5;
    bool eyeFamily = _MaterialType > 3.5;
    bool irisFamily = eyeFamily && _EyeNative > 0.5;
    EndfieldCharacterParams cp = EndfieldBoundCharacterParams();
    EndfieldIlluminationScene scene = EndfieldBoundIlluminationScene(urpLight);
    EndfieldIlluminationMainLight mainLight = EndfieldResolveIlluminationMainLight(cp,scene,skinFamily);
    resolvedLight = urpLight;
    resolvedLight.direction = mainLight.direction;
    resolvedLight.color = mainLight.color*mainLight.intensity;
    float2 screenMask = float2(lerp(1.0,urpLight.shadowAttenuation,_ReceiveShadows)*externalShadow,1.0);
    if (_EndfieldIlluminationScreenMaskValid > 0.5)
        screenMask = SAMPLE_TEXTURE2D_X(_EndfieldIlluminationScreenShadowMask,sampler_LinearClamp,screenUV).rg;
    float castShadow = EndfieldResolveIlluminationCastShadow(cp,scene,screenMask.r);
    float3 cameraBackward = UNITY_MATRIX_V[2].xyz;
    float3 diffuseNormal = s.diffuseNormal;
    float3 rampLight = eyeFamily ? EndfieldEyePlanarLight(mainLight.direction) : mainLight.direction;
    float grade = hairFamily || !skinFamily && !eyeFamily
        ? EndfieldIlluminationClothHairRampU(cp,diffuseNormal,rampLight,cameraBackward)
        : EndfieldIlluminationBodyRampU(cp,diffuseNormal,rampLight);
    if (isFace)
    {
        float3 x,y,z; EndfieldSkinReferenceAxes(x,y,z);
        float2 sdfUV = EndfieldIlluminationFaceSdfUV(s.uv,mainLight.direction,x,z);
        float4 sdf = SAMPLE_TEXTURE2D_LOD(_SDFLightmap,sampler_LinearClamp,sdfUV,0);
        EndfieldIlluminationFaceRamp faceRamp = EndfieldEvaluateIlluminationFaceRamp(cp,
            mainLight.direction,cameraBackward,x,y,z,s.normal,sdf,s.skinCmm);
        grade = faceRamp.rampU; diffuseNormal = faceRamp.diffuseNormal;
    }
    float4 ramp = _UseDiffRamp > 0.5 ? SAMPLE_TEXTURE2D_LOD(_DiffRampMap,
        sampler_LinearClamp,float2(grade,_RampRow),0) : grade.xxxx;
    float viewRampAlpha = _UseDiffRamp > 0.5 ? SAMPLE_TEXTURE2D_LOD(_DiffRampMap,
        sampler_LinearClamp,float2(dot(diffuseNormal,cameraBackward)*0.5+0.5,_RampRow),0).a
        : dot(diffuseNormal,cameraBackward)*0.5+0.5;
    EndfieldIlluminationGates gates;
    if (isFace) gates = EndfieldIlluminationFaceGates(s.ao,screenMask.g,ramp.a,s.skinCmm,s.skinCameraForwardXZ);
    else if (skinFamily) gates = EndfieldIlluminationBodyGates(s.ao,screenMask.g,ramp.a);
    else if (eyeFamily) gates = EndfieldIlluminationEyeGates(ramp.a,viewRampAlpha);
    else gates = EndfieldIlluminationClothHairGates(s.ao,screenMask.g,ramp.a,viewRampAlpha);
    EndfieldIlluminationMaterial material;
    EndfieldNativeSkinData skin = (EndfieldNativeSkinData)0;
    float energy = hairFamily ? 0.9599999785423279 : 0.9599999785423279*(1.0-s.metallic);
    material.diffuseColor = s.albedo*s.diffuseTint*energy;
    material.shadowColor = EndfieldIlluminationSaturation(s.albedo*_ShadowColorBrightness,_ShadowColorSaturation)*energy;
    if (skinFamily)
    {
        skin = EndfieldNativeSkinMaterial(s,s.skinCmm,isFace,s.skinCameraForwardXZ);
        material.diffuseColor = skin.diffuseColor;
        material.shadowColor = lerp(EndfieldIlluminationSaturation(s.shadowLutAlbedo*_ShadowColorBrightness,
            _ShadowColorSaturation),EndfieldSkinLookup(s.shadowLutAlbedo),_SkinLutStrength)*skin.oneMinusReflectivity;
    }
    else if (eyeFamily && !irisFamily && _SkinLutStrength > 0.5)
        material.shadowColor = EndfieldSkinLookup(s.albedo)*energy;
    material.ramp = ramp;
    float3 probe = hairFamily ? s.diffuseNormal : s.normal;
    if (skinFamily || eyeFamily) probe = EndfieldIlluminationHorizontalNormal(eyeFamily ? s.diffuseNormal : s.normal);
    if (isFace && _EndfieldIlluminationState.z > 0.5)
        probe = EndfieldIlluminationFaceProbeDirection(EndfieldIlluminationHorizontalNormal(input.positionWS-_EndfieldIlluminationPaletteOrigin.xyz),s.normal,s.skinCmm.g);
    EndfieldIlluminationEnvironment autoIV;
    float4 packedIV = skinFamily ? _EndfieldSceneAutoIVSkin : _EndfieldSceneAutoIVMain;
    autoIV.shadowTint = packedIV.rgb; autoIV.intensity = packedIV.w;
    EndfieldIlluminationEnvironment environment = EndfieldResolveIlluminationEnvironment(cp,scene,autoIV,skinFamily);
    EndfieldIlluminationResult result = EndfieldEvaluateIllumination(cp,environment,mainLight,probe,
        castShadow,material,gates,irisFamily);
    diagnostic.probe=probe; diagnostic.ramp=ramp;
    diagnostic.gates=float4(grade,gates.direct,castShadow,gates.fallback);
    authoredAdditive = 0.0.xxx;
    if (skinFamily)
    {
        float3 spec = EndfieldNativeSkinSpecular(s,skin,mainLight.direction,cameraBackward,castShadow)*cp.cp13.w*_SpecularStrength;
        if (isFace)
        {
            float3 x,y,z; EndfieldSkinReferenceAxes(x,y,z);
            spec += EndfieldNativeSkinHighlight(s.uv,s.view,x,y)*_FaceLipStrength;
        }
        authoredAdditive = spec*result.specularRadiance;
    }
    else if (hairFamily)
    {
        half3 hairSpec; half lineMod;
        EndfieldNativeHairLobes(s,mainLight.direction,castShadow,hairSpec,lineMod);
        result.diffuse = EndfieldNativeHairLineDiffuse(result.diffuse,lineMod);
        authoredAdditive = hairSpec*cp.cp13.w*result.specularRadiance*_SpecularStrength;
    }
    else if (eyeFamily)
    {
        float premultiply = lerp(1.0,s.alpha,_NativeAlphaPremultiply);
        result.diffuse *= premultiply;
        if (_EyeNative > 0.5)
        {
            float3 viewNormal = normalize(TransformWorldToViewDir(eyeMatcapNormal));
            float4 matcap = SAMPLE_TEXTURE2D(_EyeMatcap,sampler_LinearClamp,viewNormal.xy*0.5+0.5);
            authoredAdditive = (matcap.rgb*_EyeMatcapColor.a+matcap.a*_EyeMatcapColor.rgb)
                *(1.0-eyeOutsideIris)*_EyeMatcapStrength*result.specularRadiance;
            authoredAdditive += EndfieldIlluminationEyeAdditive(cp,s.albedo,
                eyeOutsideIris*_EyeHighlightColor.rgb*_EyeHighlightStrength,
                s.alpha*_EyeScatteringColor.rgb*_EyeScatteringStrength,premultiply);
        }
    }
    else authoredAdditive = EndfieldSpecular(s,resolvedLight,castShadow)*cp.cp13.w*result.specularRadiance;
    if (!skinFamily && !hairFamily && !eyeFamily && _EndfieldCharacterCubemapValid > 0.5)
    {
        EndfieldEnvironmentSampleQuery query = EndfieldClothEnvironmentQuery(s.normal,s.view,s.roughness,cp.cp16.xy);
        float3 cubeRGB = SAMPLE_TEXTURECUBE_LOD(_EndfieldCharacterCubemap,sampler_LinearClamp,query.direction,query.mip).rgb;
        // Four selected dry Cloth variants have SpecRampIridescentMode=0 and
        // no ClearCoat consumer. Rain/snow upstream inputs remain unbound.
        float3 environmentF0 = lerp((0.03999999910593033*s.reflectivity).xxx,s.albedo,s.metallic);
        authoredAdditive += EndfieldEvaluateClothEnvironment(cp,environment,gates,castShadow,
            s.normal,s.view,s.roughness,environmentF0,cubeRGB);
    }
    return result;
}
#endif
