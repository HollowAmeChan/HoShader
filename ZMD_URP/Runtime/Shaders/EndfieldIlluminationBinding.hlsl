#ifndef HOSHADER_ENDFIELD_ILLUMINATION_BINDING_INCLUDED
#define HOSHADER_ENDFIELD_ILLUMINATION_BINDING_INCLUDED
#include "EndfieldIllumination.hlsl"
#include "EndfieldEnvironment.hlsl"
#include "EndfieldPunctualBinding.hlsl"
#include "EndfieldSecondarySpecular.hlsl"
#include "EndfieldNativeMainComposition.hlsl"
#if defined(_CHARACTER_FUR)
#include "EndfieldCharacterSpotShadowFilter.hlsl"
#include "EndfieldCharacterFurRoleShadow.hlsl"
float4x4 _EndfieldTransparentSpotWorldToShadow[ENDFIELD_MAX_PUNCTUAL_LIGHTS];
float4 _EndfieldTransparentSpotPositionBias[ENDFIELD_MAX_PUNCTUAL_LIGHTS];
float4 _EndfieldTransparentSpotBiasFade[ENDFIELD_MAX_PUNCTUAL_LIGHTS];
float4 _EndfieldTransparentSpotTile[ENDFIELD_MAX_PUNCTUAL_LIGHTS];
#endif

struct EndfieldIlluminationDiagnostics
{
    float3 probe;
    float4 ramp;
    float4 gates; // rampU, direct, castShadow, fallback
    float3 environmentF0;
    float2 specRampUV;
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

float3 EndfieldEvaluateBoundSecondarySpecular(EndfieldSurface s,EndfieldVaryings input,
    EndfieldCharacterParams cp,float3 diffuseNormal,float3 nativeDiffuseColor,
    float2 screenUV,float screenShadowG,float faceMainSdfRedGreenSum,
    float sourceRimTintEnabled,float3 sourceAutoRimOffset)
{
    bool face=_MaterialType>1.5&&_MaterialType<2.5;
    bool hair=_MaterialType>2.5&&_MaterialType<3.5;
    bool hairT=hair&&_Surface>0.5;
    bool sourceHair=hair&&!hairT&&_NativeHairRimSource>0.5;
    bool transparentGeometryShadow=hairT;
    #if defined(_CHARACTER_FUR)
    transparentGeometryShadow=true;
    #endif
    if(_MaterialType>3.5)return 0.0;
    float3 color=0.0;
    if(face&&any(cp.cp14.rgb!=0.0)&&cp.cp14.w!=0.0)
    {
        float gate=EndfieldSecondaryFaceRimGate(cp.cp15.z,faceMainSdfRedGreenSum,s.skinCmm.g);
        color+=EndfieldSecondaryFaceRimColor(cp.cp14,gate,nativeDiffuseColor);
    }
    // Do not evaluate undefined zero-direction math for an authored disabled
    // term. Missing per-renderer palette/depth/shadow is not a white fallback.
    if(!any(cp.cp8.rgb!=0.0)||cp.cp8.w==0.0||_SkinNativeReferenceFrameEnabled<0.5)return color;
    if(!transparentGeometryShadow&&_EndfieldIlluminationScreenMaskValid<0.5)return color;
    float eligibility=screenShadowG;
    if(transparentGeometryShadow)
    {
        #if defined(_CHARACTER_FUR)
        // The caller supplies the continuous, geometry-local original Role9.
        // Never replace it with the opaque/HairT RG8 screen product.
        eligibility=screenShadowG;
        #else
        // The full HairT resolve already supplies source _3703 as its G.
        // Retain the legacy independent role-atlas endpoint when no full
        // HairT producer exists. Neither route aliases opaque raw screen G.
        if(_EndfieldHairTShadowInputsValid>0.5)eligibility=screenShadowG;
        else
        {
            if(_EndfieldSecondaryCharacterShadowValid<0.5)return color;
            eligibility=SAMPLE_TEXTURE2D_X(_EndfieldSecondaryCharacterShadow,sampler_LinearClamp,screenUV).r;
        }
        #endif
    }
    else if(sourceHair)
    {
        if(_EndfieldNativeHairRimValid<0.5||_EndfieldIlluminationState.z<0.5)return color;
    }
    else if(hair&&_EndfieldPunctualResources.y<0.5)return color;
    float3 rimDirection=EndfieldSecondaryAutoRimDirection(cp.cp9.xy,cp.cp15.w,
        UNITY_MATRIX_V[0].xyz,UNITY_MATRIX_V[1].xyz,UNITY_MATRIX_V[2].xyz);
    float gate;
    if(face)gate=EndfieldSecondaryFaceAutoRimGate(s.view,diffuseNormal,UNITY_MATRIX_V[2].xyz,
        rimDirection,s.skinCameraForwardXZ,s.skinCmm.a,cp.cp9.w);
    else if(hair&&!hairT)
    {
        float2 uv=EndfieldSecondaryHairAutoRimDepthUV(screenUV,mul((float3x3)UNITY_MATRIX_V,diffuseNormal).xy,
            sourceHair?_EndfieldNativeHairRimScreen:_EndfieldPunctualScreenParams,cp.cp9.w);
        if(sourceHair)
        {
            float depth=SAMPLE_TEXTURE2D_X_LOD(_EndfieldNativeHairRimDepth,sampler_PointClamp,uv,0).r;
            // Current ordinary Forward adapter: -ViewZ is algebraically the
            // source raw v0.w operand. Do not take another reciprocal.
            gate=EndfieldForwardHairRimDepthGate(depth,_EndfieldNativeHairRimZBufferParams,
                -TransformWorldToView(input.positionWS).z);
        }
        else
        {
            float depth=SAMPLE_TEXTURE2D_X_LOD(_EndfieldPunctualCameraDepth,sampler_PointClamp,uv,0).r;
            gate=EndfieldSecondaryHairAutoRimDepthGate(LinearEyeDepth(depth,_EndfieldPunctualDepthZBufferParams),rcp(input.positionCS.w));
        }
    }
    else gate=EndfieldSecondaryAutoRimViewGate(s.view,diffuseNormal,cp.cp9.w);
    float2 radialXZ=input.positionWS.xz-_SkinNativeReferenceFrameOrigin.xz;
    float3 radial=float3(radialXZ.x,0.00006103515625,radialXZ.y);
    radial*=rsqrt(dot(radial,radial));
    if(sourceHair)radial=EndfieldForwardHairRimSourceRadial(input.positionWS,
        _EndfieldIlluminationPaletteOrigin.xyz,(float3x3)_EndfieldNativeHairRimWorldToSource,
        (float3x3)_EndfieldNativeHairRimSourceToWorld);
    if(face)color+=EndfieldSecondaryFaceAutoRimColor(cp.cp8,cp.cp9,cp.cp16.z,s.skinCmm.g,
        diffuseNormal,rimDirection,radial,s.ao,eligibility,gate,nativeDiffuseColor);
    else if(sourceRimTintEnabled>0.5)
    {
        float sourceEligibility=min(eligibility,min(s.ao,saturate(dot(radial,rimDirection)+1.0)));
        float normalLight=saturate(dot(rimDirection,diffuseNormal));
        float3 tint=EndfieldNativeRimTintApply(sourceAutoRimOffset,cp.cp9.z,0.25);
        color+=(sourceEligibility*((gate*cp.cp8.rgb)*cp.cp8.w))*(normalLight*tint);
    }
    else color+=EndfieldSecondaryAutoRimColor(cp.cp8,cp.cp9,diffuseNormal,rimDirection,
        radial,s.ao,eligibility,gate,nativeDiffuseColor);
    return color;
}

EndfieldIlluminationResult EndfieldEvaluateNativeMain(EndfieldSurface s,
    EndfieldVaryings input, Light urpLight, float2 screenUV, float externalShadow,
    float3 eyeMatcapNormal, float eyeOutsideIris, out Light resolvedLight,
    out float3 authoredAdditive, out float3 postMainAdditive,
    out EndfieldIlluminationDiagnostics diagnostic,
    out EndfieldPunctualMaterialContext punctual)
{
    punctual = (EndfieldPunctualMaterialContext)0;
    diagnostic = (EndfieldIlluminationDiagnostics)0;
    bool isFace = _MaterialType > 1.5 && _MaterialType < 2.5;
    bool skinFamily = _MaterialType < 0.5 || isFace;
    bool hairFamily = _MaterialType > 2.5 && _MaterialType < 3.5;
    bool hairT = hairFamily && _Surface > 0.5;
    bool transparentGeometryShadow = hairT;
    #if defined(_CHARACTER_FUR)
    transparentGeometryShadow = true;
    #endif
    bool eyeFamily = _MaterialType > 3.5;
    bool irisFamily = eyeFamily && _EyeNative > 0.5;
    EndfieldCharacterParams cp = EndfieldBoundCharacterParams();
    EndfieldIlluminationScene scene = EndfieldBoundIlluminationScene(urpLight);
    EndfieldIlluminationMainLight mainLight = EndfieldResolveIlluminationMainLight(cp,scene,skinFamily);
    resolvedLight = urpLight;
    resolvedLight.direction = mainLight.direction;
    resolvedLight.color = mainLight.color*mainLight.intensity;
    float2 screenMask = float2(lerp(1.0,urpLight.shadowAttenuation,_ReceiveShadows)*externalShadow,1.0);
    bool forcedScene = _EndfieldForcedSceneShadow.x > 0.5;
    if (!transparentGeometryShadow && forcedScene)
        // Source opaque Resolve's forced branch: min(Params2.z,1), then the
        // producer's strength. Forward deliberately applies strength again.
        // This replaces only the provisional URP R adapter, never role G.
        screenMask.r = mad(scene.directionalShadowStrength,
            min(_EndfieldForcedSceneShadow.y,1.0)-1.0,1.0);
    if (!transparentGeometryShadow && _EndfieldIlluminationScreenMaskValid > 0.5)
        // The native opaque consumers use Load at the current SV_Position,
        // not a normalized-UV filtered sample. Allocation may exceed viewport.
        screenMask = LOAD_TEXTURE2D_X(_EndfieldIlluminationScreenShadowMask,uint2(input.positionCS.xy)).rg;
    float castShadow = EndfieldResolveIlluminationCastShadow(cp,scene,screenMask.r);
    if (transparentGeometryShadow)
    {
        #if defined(_CHARACTER_FUR)
        if (forcedScene)
        {
            screenMask.r=mad(scene.directionalShadowStrength,_EndfieldForcedSceneShadow.y-1.0,1.0);
            castShadow=lerp(screenMask.r,1.0,cp.cp1.z);
        }
        screenMask.g=EndfieldFurRoleStrengthened(input.positionWS,s.geometricNormal,uint2(input.positionCS.xy));
        #else
        if (_EndfieldHairTShadowInputsValid > 0.5)
        {
            // Original HairT 1502-1504: unlike opaque RG, BOTH resolved
            // channels have already received directional shadow strength.
            // Only scene R is blended toward one by CP1.z, exactly once.
            screenMask=LOAD_TEXTURE2D_X(_EndfieldHairTShadowInputs,uint2(input.positionCS.xy)).rg;
            castShadow=lerp(screenMask.r,1.0,cp.cp1.z);
        }
        else
        {
            if (forcedScene)
            {
                // HairT resolves raw Params2.z internally (without opaque
                // Resolve's min), strengthens once, then applies CP1.z only.
                screenMask.r = mad(scene.directionalShadowStrength,
                    _EndfieldForcedSceneShadow.y-1.0,1.0);
                castShadow = lerp(screenMask.r,1.0,cp.cp1.z);
            }
            if (_EndfieldSecondaryCharacterShadowValid > 0.5)
            {
                // Independent source-strengthened role result, whether the
                // scene side came from URP or the explicit forced branch.
                screenMask.g=SAMPLE_TEXTURE2D_X(_EndfieldSecondaryCharacterShadow,sampler_LinearClamp,screenUV).r;
            }
        }
        // Otherwise retain the declared URP scene/no-role-shadow adapter.
        // Missing original atlases are not evidence of native equivalence.
        #endif
    }
    float3 cameraBackward = UNITY_MATRIX_V[2].xyz;
    float3 diffuseNormal = s.diffuseNormal;
    float3 rampLight = mainLight.direction;
    if (eyeFamily)
    {
        float3 referenceX,referenceY,referenceZ;
        EndfieldSkinReferenceAxes(referenceX,referenceY,referenceZ);
        rampLight=EndfieldEyeNativePlanarLight(mainLight.direction,referenceX,referenceY,referenceZ);
    }
    float grade = hairFamily || !skinFamily && !eyeFamily
        ? EndfieldIlluminationClothHairRampU(cp,diffuseNormal,rampLight,cameraBackward)
        : EndfieldIlluminationBodyRampU(cp,diffuseNormal,rampLight);
    #if defined(_CHARACTER_FUR)
    grade = EndfieldIlluminationFurRampU(cp,diffuseNormal,rampLight,cameraBackward,s.furDiffuseLift);
    if (_FurNoise != 0.0)
    {
        // Reuse coverage's t14.R; AO and a second UV/sample are not this input.
        // The dry captured instance has no terrain/snow modification to TT.
        float normalLight = EndfieldFurNoiseMainNoL(_FurTTIntensity,s.furNoiseSampleR,_FurNoise,
            s.furLayer,diffuseNormal,rampLight,cameraBackward);
        grade = EndfieldIlluminationClothHairRampFromNoL(cp,normalLight,rampLight,cameraBackward);
    }
    #endif
    float faceMainDirectionSdfAlpha = 0.0;
    float faceMainDirectionSdfRedGreenSum = 0.0;
    if (isFace)
    {
        float3 x,y,z; EndfieldSkinReferenceAxes(x,y,z);
        float2 sdfUV = EndfieldIlluminationFaceSdfUV(s.uv,mainLight.direction,x,z);
        float4 sdf = SAMPLE_TEXTURE2D_LOD(_SDFLightmap,sampler_LinearClamp,sdfUV,0);
        faceMainDirectionSdfAlpha = sdf.a;
        faceMainDirectionSdfRedGreenSum = sdf.r+sdf.g;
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
    bool sourceRimTint=_NativeRimTintSource>0.5&&hairFamily&&!hairT;
    #if defined(_CHARACTER_FUR)
    // This selected original program has no active Packed input. Its raw
    // authored metallic scalar is not the generic surface's saturated value.
    sourceRimTint=_NativeRimTintSource>0.5&&_UsePackedMap<0.5;
    #endif
    float energy = hairFamily ? 0.9599999785423279 : 0.9599999785423279*(1.0-s.metallic);
    #if defined(_CHARACTER_FUR)
    if(sourceRimTint)energy=EndfieldNativeRimTintEnergy(_Metallic);
    #endif
    float3 prelight=s.albedo*s.diffuseTint;
    float3 sourceNprOffset=sourceRimTint?EndfieldNativeRimTintOffset(prelight,energy,0.5):0.0;
    float3 sourceAutoOffset=sourceRimTint?EndfieldNativeRimTintOffset(prelight,energy,0.25):0.0;
    material.diffuseColor = s.albedo*s.diffuseTint*energy;
    material.shadowColor = EndfieldIlluminationSaturation(s.albedo*_ShadowColorBrightness,_ShadowColorSaturation)*energy;
    #if defined(_SILK_STOCKINGS)
    if(!skinFamily&&!hairFamily&&!eyeFamily)material.shadowColor=s.silkShadowAlbedo*energy;
    #else
    if (!skinFamily && !hairFamily && !eyeFamily && _SkinLutStrength > 0.5)
        // Dry Cloth _SHADOW_LUT_TEX looks up the tinted base before diffuse energy scaling.
        material.shadowColor = EndfieldClothShadowLookup(s.shadowLutAlbedo)*energy;
    #endif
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
    // Capture the original BEFORE-radiance material cut points. Hair's later
    // line modulation must not overwrite sourceMainDiffuseColor.
    punctual.lightNormal=diffuseNormal;
    punctual.specularNormal=s.normal;
    punctual.rimNormal=diffuseNormal;
    punctual.geometricNormal=s.geometricNormal;
    punctual.viewDirection=s.view;
    punctual.cameraBackward=cameraBackward;
    punctual.sourceMainDiffuseColor=result.diffuseColor;
    punctual.nativeDiffuseColor=material.diffuseColor;
    punctual.nativeRimTintEnabled=sourceRimTint?1.0:0.0;
    punctual.nativeRimTintPrelight=prelight;punctual.nativeRimTintEnergy=energy;
    punctual.nativeRimTintOffset=sourceRimTint?sourceNprOffset:material.diffuseColor-0.5;
    punctual.nativeAutoRimTintOffset=sourceRimTint?sourceAutoOffset:material.diffuseColor-0.25;
    punctual.nativeShadowColor=material.shadowColor;
    punctual.saturatedSpecularNormalView=saturate(dot(s.normal,s.view));
    punctual.roughness=s.roughness;
    punctual.metallic=s.metallic;
    punctual.castShadow=castShadow;
    punctual.alphaPremultiply=lerp(1.0,s.alpha,_NativeAlphaPremultiply);
    punctual.faceCmmGreen=s.skinCmm.g;
    punctual.faceCmmAlpha=s.skinCmm.a;
    punctual.faceMainDirectionSdfAlpha=faceMainDirectionSdfAlpha;
    punctual.faceCameraForwardXZ=s.skinCameraForwardXZ;
    if(isFace)
    {
        float3 radial=EndfieldIlluminationHorizontalNormal(input.positionWS-_EndfieldIlluminationPaletteOrigin.xyz);
        punctual.faceDefaultNormal=EndfieldPunctualFaceDefaultNormal(radial.xz,diffuseNormal,s.skinCmm.g);
    }
    punctual.screenUV=screenUV;
    punctual.nativeScreenParams=_EndfieldPunctualResources.y>0.5?_EndfieldPunctualScreenParams:_ScreenParams;
    // Ordinary Forward's -ViewZ is the algebraic adapter for the original
    // raw v0.w. This is not evidence about a translated SV_Position value.
    punctual.fragmentLinearEyeDepth=-TransformWorldToView(input.positionWS).z;
    punctual.hairSourceRim=hairFamily&&!hairT&&_NativeHairRimSource>0.5?1.0:0.0;
    punctual.hairSourceInputsValid=punctual.hairSourceRim>0.5
        &&_EndfieldNativeHairRimValid>0.5&&_EndfieldIlluminationState.z>0.5?1.0:0.0;
    if(punctual.hairSourceInputsValid>0.5)
    {
        punctual.nativeScreenParams=_EndfieldNativeHairRimScreen;
        punctual.hairSourceRadialWS=EndfieldForwardHairRimSourceRadial(input.positionWS,
            _EndfieldIlluminationPaletteOrigin.xyz,(float3x3)_EndfieldNativeHairRimWorldToSource,
            (float3x3)_EndfieldNativeHairRimSourceToWorld);
    }
    diagnostic.probe=probe; diagnostic.ramp=ramp;
    diagnostic.gates=float4(grade,gates.direct,castShadow,gates.fallback);
    authoredAdditive = 0.0.xxx;
    postMainAdditive = 0.0.xxx;
    float3 clearCoatF0 = 0.0;
    if (skinFamily)
    {
        punctual.sourceMainSpecularColor=skin.specularF0;
        float3 spec = EndfieldNativeSkinSpecular(s,skin,mainLight.direction,cameraBackward,castShadow)*cp.cp13.w*_SpecularStrength;
        if (isFace)
        {
            spec += s.skinHighlight*_FaceLipStrength;
        }
        authoredAdditive = spec*result.specularRadiance;
    }
    else if (hairFamily)
    {
        EndfieldNativeHairPrimaryFrame(s,punctual.hairShiftedPrimaryTangent,punctual.hairNativeEdgeFade);
        punctual.hairReflectivity=s.reflectivity;
        // Selected dry source material state; rain/snow producers remain unbound.
        punctual.hairWeatherSpecularScale=1.0;
        punctual.hairAnisotropyIntensity=_AnisotropyIntensity;
        punctual.hairRimDiffuseNormalViewXY=mul((float3x3)UNITY_MATRIX_V,diffuseNormal).xy;
        half3 hairSpec; half lineMod;
        EndfieldNativeHairLobes(s,mainLight.direction,castShadow,hairSpec,lineMod);
        // Dry source Hair/HairT premultiplies line diffuse only. Native
        // strand specular remains outside this material alpha factor.
        result.diffuse = EndfieldNativeHairLineDiffuse(result.diffuse,lineMod)
            *lerp(1.0,s.alpha,_NativeAlphaPremultiply);
        authoredAdditive = hairSpec*cp.cp13.w*result.specularRadiance*_SpecularStrength;
    }
    else if (eyeFamily)
    {
        float premultiply = lerp(1.0,s.alpha,_NativeAlphaPremultiply);
        result.diffuse *= premultiply;
        if (_EyeNative > 0.5)
        {
            float3 viewNormal = normalize(TransformWorldToViewDir(eyeMatcapNormal));
            float4 matcap = ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_EyeMatcap,sampler_LinearClamp,viewNormal.xy*0.5+0.5);
            authoredAdditive = (matcap.rgb*_EyeMatcapColor.a+matcap.a*_EyeMatcapColor.rgb)
                *(1.0-eyeOutsideIris)*_EyeMatcapStrength*result.specularRadiance;
            // Original CP13.xyz is after the main-color transform. MatCap
            // remains in authoredAdditive, inside that transform.
            postMainAdditive += EndfieldIlluminationEyeAdditive(cp,s.albedo,
                eyeOutsideIris*_EyeHighlightColor.rgb*_EyeHighlightStrength,
                s.alpha*_EyeScatteringColor.rgb*_EyeScatteringStrength,premultiply);
        }
    }
    else
    {
        // Selected dry Cloth applies source AlphaPremultiply to main
        // diffuse before S; its main specular is independent of that factor.
        result.diffuse *= lerp(1.0,s.alpha,_NativeAlphaPremultiply);
        float3 diffuseTransmission;
        authoredAdditive = EndfieldSpecular(s,resolvedLight,castShadow,true,punctual.sourceMainSpecularColor,
            diagnostic.environmentF0,diagnostic.specRampUV,
            clearCoatF0,diffuseTransmission)*cp.cp13.w*result.specularRadiance;
        result.diffuse *= diffuseTransmission;
        #if defined(_CLEARCOAT)
        if (s.clearCoatMask > 0.001)
        {
            float3 coatNormal = EndfieldClearCoatNormal(s);
            float coatNormalView = saturate(dot(coatNormal,s.view));
            float coatRoughness = 1.0 - _ClearCoatSmoothness;
            float coatAlpha = max(coatRoughness * coatRoughness, 0.0078125);
            punctual.clearCoat.normal = coatNormal;
            punctual.clearCoat.f0 = clearCoatF0;
            punctual.clearCoat.alphaSq = coatAlpha * coatAlpha;
            punctual.clearCoat.visibility = 0.5 / (mad(coatNormalView, 2.0, coatAlpha) + 0.0001);
            punctual.clearCoat.mask = s.clearCoatMask;
        }
        #endif
    }
    if (!skinFamily && !hairFamily && !eyeFamily && _EndfieldCharacterCubemapValid > 0.5)
    {
        EndfieldEnvironmentSampleQuery query = EndfieldClothEnvironmentQuery(s.normal,s.view,s.roughness,cp.cp16.xy);
        float3 cubeRGB = SAMPLE_TEXTURECUBE_LOD(_EndfieldCharacterCubemap,sampler_LinearClamp,query.direction,query.mip).rgb;
        // The direct cloth calculation retains the original sampled RS and
        // the independent source mode for this environment F0 cutpoint.
        float3 environmentF0 = diagnostic.environmentF0;
        postMainAdditive += EndfieldEvaluateClothEnvironment(cp,environment,gates,castShadow,
            s.normal,s.view,s.roughness,environmentF0,cubeRGB);
        #if defined(_CLEARCOAT)
        if (s.clearCoatMask > 0.001)
        {
            float3 coatNormal = EndfieldClearCoatNormal(s);
            float coatRoughness = 1.0 - _ClearCoatSmoothness;
            EndfieldEnvironmentSampleQuery coatQuery = EndfieldClothEnvironmentQuery(
                coatNormal,s.view,coatRoughness,cp.cp16.xy);
            float3 coatCubeRGB = SAMPLE_TEXTURECUBE_LOD(_EndfieldCharacterCubemap,sampler_LinearClamp,
                coatQuery.direction,coatQuery.mip).rgb;
            postMainAdditive += s.clearCoatMask * EndfieldEvaluateClothEnvironment(
                cp,environment,gates,castShadow,coatNormal,s.view,coatRoughness,clearCoatF0,coatCubeRGB);
        }
        #endif
    }
    // These source additions occur AFTER the brightness-dependent main-color
    // saturation. Keep them separate even when the current CP state is zero.
    postMainAdditive += EndfieldEvaluateBoundSecondarySpecular(s,input,cp,diffuseNormal,
        material.diffuseColor,screenUV,screenMask.g,faceMainDirectionSdfRedGreenSum,
        sourceRimTint?1.0:0.0,sourceAutoOffset);
    if (!isFace && cp.cp1.y >= 0.5)
    {
        // Source default rim is after main-color composition. Eye uses its
        // raw energy-scaled base, before iris highlight/scattering tint, and
        // has no AO/G minimum. Hair uses the split diffuse normal and its
        // own opaque/HairT role G. Auto IV still needs original probe data.
        float3 rimDiffuse=eyeFamily?s.albedo*energy:material.diffuseColor;
        float3 rimNormal=hairFamily?diffuseNormal:s.normal;
        postMainAdditive += EndfieldNativeCustomTintDefaultRim(rimDiffuse,
            rimNormal,s.view,mainLight.direction,mainLight.color*mainLight.intensity,
            cameraBackward,castShadow,cp.cp12.x,eyeFamily?1.0:s.ao,eyeFamily?1.0:screenMask.g);
    }
    return result;
}

uint EndfieldBoundPunctualFamily()
{
    if(_MaterialType<0.5)return ENDFIELD_PUNCTUAL_FAMILY_BODY;
    if(_MaterialType<1.5)return ENDFIELD_PUNCTUAL_FAMILY_CLOTH;
    if(_MaterialType<2.5)return ENDFIELD_PUNCTUAL_FAMILY_FACE;
    if(_MaterialType<3.5)return _Surface>0.5?ENDFIELD_PUNCTUAL_FAMILY_HAIRT:ENDFIELD_PUNCTUAL_FAMILY_HAIR;
    return _EyeNative>0.5?ENDFIELD_PUNCTUAL_FAMILY_IRIS:ENDFIELD_PUNCTUAL_FAMILY_BROW;
}

float3 EndfieldApplyBoundPunctual(EndfieldPunctualMaterialContext material,float3 positionWS,float3 color)
{
    if(_EndfieldPunctualState.x<0.5)return color;
    uint family=EndfieldBoundPunctualFamily();
    uint count=(uint)min(_EndfieldPunctualState.y,(float)ENDFIELD_MAX_PUNCTUAL_LIGHTS);
    UNITY_LOOP for(uint index=0u;index<count;index++)
    {
        uint offset=index*8u;
        EndfieldPunctualPackedLight packed;
        packed.record0=_EndfieldPunctualRecords[offset];
        packed.record1=_EndfieldPunctualRecords[offset+1u];
        packed.record2=_EndfieldPunctualRecords[offset+2u];
        packed.record3=_EndfieldPunctualRecords[offset+3u];
        packed.record4=_EndfieldPunctualRecords[offset+4u];
        packed.record5=_EndfieldPunctualRecords[offset+5u];
        packed.record6=_EndfieldPunctualRecords[offset+6u];
        packed.record7=_EndfieldPunctualRecords[offset+7u];
        float4 metadata=_EndfieldPunctualMetadata[index];
        // Numeric enum transport avoids constant-buffer subnormal FTZ. Only
        // now reconstruct the original packed NPR bits for the source helpers.
        uint type=(uint)metadata.z;
        packed.record3.w=asfloat(type);
        // This transport explicitly supports no-OBB, no-tube, no-cookie source
        // emitters. Geometry sees the original no-cookie consumer value 1.
        EndfieldPunctualGeometry geometry=EndfieldResolvePunctualGeometry(packed,
            positionWS,_EndfieldCharacterParams12.z,1.0);
        if(EndfieldPunctualActiveAttenuation(geometry.attenuation)==0.0)continue;
        bool needsShadow=metadata.x>0.5&&(type==1u
            ||type==3u&&!EndfieldPunctualIsEyeFamily(family));
        float shadow=1.0;
        if(needsShadow)
        {
            // Missing producers are visible limitations, never an implicit
            // unshadowed Rim. The other ten source lamps remain available.
            if(_EndfieldPunctualResources.x<0.5||metadata.y<0.0||metadata.y>=_EndfieldPunctualResources.z)continue;
            #if defined(_CHARACTER_FUR)
            // Transparent fur evaluates visibility at its own carrier geometry,
            // not at the opaque surface reconstructed behind that pixel.
            uint slice=(uint)metadata.y;
            if(_EndfieldPunctualResources.w>0.5)
                shadow=EndfieldCurrentSpotVisibility(positionWS,material.geometricNormal,
                    _EndfieldTransparentSpotWorldToShadow[slice],_EndfieldTransparentSpotPositionBias[slice],
                    float4(1.0/6144.0,1.0/4096.0,6144.0,4096.0),
                    _EndfieldTransparentSpotBiasFade[slice],_EndfieldTransparentSpotTile[slice]);
            #else
            shadow=SAMPLE_TEXTURE2D_ARRAY_LOD(_EndfieldPunctualShadowVisibility,
                sampler_LinearClamp,material.screenUV,metadata.y,0).r;
            #endif
        }
        else if(type==3u&&family==ENDFIELD_PUNCTUAL_FAMILY_HAIR
            &&material.hairSourceInputsValid>0.5&&_EndfieldNativeHairRimRadialEnabled>0.5)
            shadow=EndfieldForwardHairRimEligibility(material.hairSourceRadialWS,geometry.direction);
        EndfieldPunctualLight light=EndfieldBindResolvedPunctualLight(packed,geometry,shadow);
        EndfieldPunctualMaterialQuery query;
        if(!EndfieldQueryPunctualMaterial(light,type,family,material,query))continue;
        EndfieldPunctualMaterialSamples samples=(EndfieldPunctualMaterialSamples)0;
        if((query.requiredSamples&ENDFIELD_PUNCTUAL_SAMPLE_HAIR_RS)!=0u&&_UseSpecRamp>0.5)
        {
            samples.hairSpecRampRGB=SAMPLE_TEXTURE2D_LOD(_SpecRampMap,sampler_LinearClamp,query.hairPrimary.rampUV,0).rgb;
            samples.validSamples|=ENDFIELD_PUNCTUAL_SAMPLE_HAIR_RS;
        }
        if((query.requiredSamples&ENDFIELD_PUNCTUAL_SAMPLE_HAIR_DEPTH)!=0u)
        {
            if(material.hairSourceRim>0.5)
            {
                if(material.hairSourceInputsValid>0.5)
                {
                    float rawDepth=SAMPLE_TEXTURE2D_X_LOD(_EndfieldNativeHairRimDepth,sampler_PointClamp,query.hairRimDepthUV,0).r;
                    samples.hairRimLinearEyeDepth=rcp(mad(_EndfieldNativeHairRimZBufferParams.z,rawDepth,_EndfieldNativeHairRimZBufferParams.w));
                    samples.validSamples|=ENDFIELD_PUNCTUAL_SAMPLE_HAIR_DEPTH;
                }
            }
            else if(_EndfieldPunctualResources.y>0.5)
            {
                float rawDepth=SAMPLE_TEXTURE2D_X_LOD(_EndfieldPunctualCameraDepth,sampler_PointClamp,query.hairRimDepthUV,0).r;
                samples.hairRimLinearEyeDepth=LinearEyeDepth(rawDepth,_EndfieldPunctualDepthZBufferParams);
                samples.validSamples|=ENDFIELD_PUNCTUAL_SAMPLE_HAIR_DEPTH;
            }
        }
        EndfieldTryApplyPunctualMaterial(light,type,family,material,samples,color);
    }
    return color;
}
#endif
