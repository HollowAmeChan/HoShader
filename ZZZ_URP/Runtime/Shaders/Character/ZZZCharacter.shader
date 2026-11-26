Shader "Ho/ZZZ/URP/Character"
{
    Properties
    {
        [MainTexture] _MainTex ("Diffuse", 2D) = "white" {}
        [MainColor] _Color ("Tint", Color) = (1,1,1,1)
        _SurfaceType ("Preview Surface: Opaque / Alpha Blend", Float) = 0
        _Cutoff ("Alpha Clip Cutoff", Range(0,1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Toggle] _ZWrite ("Depth Write", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination Blend", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _AlphaSrcBlend ("Source Alpha Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _AlphaDstBlend ("Destination Alpha Blend", Float) = 0

        [Header(FeatureFreeLightingCandidate)]
        _ShadowColor ("Shadow Tone", Color) = (0.7,0.7,0.75,1)
        _ShallowColor ("Transition Tone", Color) = (0.9,0.88,0.88,1)
        _FrontColor ("Lit Tone", Color) = (1,1,1,1)
        _AmbientColor ("Ambient Tint", Color) = (1,1,1,1)
        _AmbientStrength ("Ambient Strength", Range(0,2)) = 0.35
        _ShadowThreshold ("Shadow Threshold", Range(0,1)) = 0.32
        _LightThreshold ("Lit Threshold", Range(0,1)) = 0.72
        _BandSoftness ("Band Softness", Range(0.001,0.5)) = 0.08
        _ReceiveShadow ("Receive URP Main Light Shadow", Range(0,1)) = 1

        [Header(RecoveredLocalMaterialInputs)]
        [Toggle] _UseOverlayTex ("Native Overlay Requested", Float) = 0
        _OverlayTexScale ("Native Overlay UV0 Scale", Float) = 1
        _CharacterOverlayTex ("Qualified External Overlay Input", 2D) = "gray" {}
        [HideInInspector] _ZZZOverlayAvailable ("Overlay Producer Available", Float) = 0
        [Enum(CompleteInput,0,AssetLocalBase,1,AssetLocalThenMatCap,2)] _ZZZBaseColorSourceMode ("Recovered Base Color Source", Float) = 0
        [HideInInspector] _ZZZBaseColorAssetAvailable ("Native Diffuse Asset and Sampler Provided", Float) = 0
        [IntRange] _ZZZBaseColorValueDebug ("Asset Base: 0 Final 1 Source Status 2 Local Color 3 Consumer Color", Range(0,3)) = 0
        [HideInInspector] _ZZZEyeInputs ("Recovered Eye Vertex Lookup", Float) = 0
        [HideInInspector] _ZZZFaceEyeInputs ("Recovered Face Eye Geometry", Float) = 0
        _EyeColorMap ("Native Eye Vertex Color Table", 2D) = "white" {}
        [IntRange] _ZZZEyeDebug ("Eye Debug: 0 Lit 1 Vertex Lookup 2 Diffuse Input", Range(0,2)) = 0
        [IntRange] _ZZZLightingDebug ("Controlled Light Kernels: 0 Lit 1 q 2 W012 3 W345 4 W6 5 Shallow 6 Shadow 7 Spec 8 F0 9 MissingOverlay", Range(0,9)) = 0
        _Glossiness ("Native Glossiness", Float) = 1
        _SpecIntensity ("Native SpecIntensity", Float) = 0.1
        _AlbedoSmoothness ("Native AlbedoSmoothness", Float) = 0.05
        _AlbedoSmoothness2 ("Native AlbedoSmoothness2", Float) = 0.05
        _AlbedoSmoothness3 ("Native AlbedoSmoothness3", Float) = 0.05
        _AlbedoSmoothness4 ("Native AlbedoSmoothness4", Float) = 0.05
        _AlbedoSmoothness5 ("Native AlbedoSmoothness5", Float) = 0.05
        _ToonSpecular ("Native ToonSpecular", Float) = 1
        _ToonSpecular2 ("Native ToonSpecular2", Float) = 1
        _ToonSpecular3 ("Native ToonSpecular3", Float) = 1
        _ToonSpecular4 ("Native ToonSpecular4", Float) = 1
        _ToonSpecular5 ("Native ToonSpecular5", Float) = 1
        _SpecularRange ("Native SpecularRange", Float) = 1
        _SpecularRange2 ("Native SpecularRange2", Float) = 1
        _SpecularRange3 ("Native SpecularRange3", Float) = 1
        _SpecularRange4 ("Native SpecularRange4", Float) = 1
        _SpecularRange5 ("Native SpecularRange5", Float) = 1
        _HighlightShape ("Native HighlightShape", Float) = 0
        _HighlightShape2 ("Native HighlightShape2", Float) = 0
        _HighlightShape3 ("Native HighlightShape3", Float) = 0
        _HighlightShape4 ("Native HighlightShape4", Float) = 0
        _HighlightShape5 ("Native HighlightShape5", Float) = 0
        _ShapeSoftness ("Native ShapeSoftness", Float) = 0.1
        _ShapeSoftness2 ("Native ShapeSoftness2", Float) = 0.1
        _ShapeSoftness3 ("Native ShapeSoftness3", Float) = 0.1
        _ShapeSoftness4 ("Native ShapeSoftness4", Float) = 0.1
        _ShapeSoftness5 ("Native ShapeSoftness5", Float) = 0.1
        _ModelSize ("Native ModelSize", Float) = 1
        _ModelSize2 ("Native ModelSize2", Float) = 1
        _ModelSize3 ("Native ModelSize3", Float) = 1
        _ModelSize4 ("Native ModelSize4", Float) = 1
        _ModelSize5 ("Native ModelSize5", Float) = 1
        _ShallowColor2 ("Native ShallowColor2", Color) = (1,1,1,1)
        _ShallowColor3 ("Native ShallowColor3", Color) = (1,1,1,1)
        _ShallowColor4 ("Native ShallowColor4", Color) = (1,1,1,1)
        _ShallowColor5 ("Native ShallowColor5", Color) = (1,1,1,1)
        _ShadowColor2 ("Native ShadowColor2", Color) = (1,1,1,1)
        _ShadowColor3 ("Native ShadowColor3", Color) = (1,1,1,1)
        _ShadowColor4 ("Native ShadowColor4", Color) = (1,1,1,1)
        _ShadowColor5 ("Native ShadowColor5", Color) = (1,1,1,1)
        [HDR] _SpecularColor ("Native SpecularColor", Color) = (1,1,1,1)
        [HDR] _SpecularColor2 ("Native SpecularColor2", Color) = (1,1,1,1)
        [HDR] _SpecularColor3 ("Native SpecularColor3", Color) = (1,1,1,1)
        [HDR] _SpecularColor4 ("Native SpecularColor4", Color) = (1,1,1,1)
        [HDR] _SpecularColor5 ("Native SpecularColor5", Color) = (1,1,1,1)

        [Header(ExplicitMaterialValues)]
        [Enum(Disabled,0,SuppliedValues,1)] _ZZZStandardValueMode ("Standard Evaluation Source", Float) = 0
        [HideInInspector] _ZZZStandardProvidedMask ("Provided Value Groups", Float) = 0
        [HideInInspector] _ZZZStandardQualifiedMask ("Qualified Native Groups", Float) = 0
        [IntRange] _ZZZStandardValueDebug ("Supplied Value Debug: 0 Color 1 Status 2 Shallow 3 Specular 4 Emission 5 Override", Range(0,5)) = 0
        [HideInInspector] _ZZZStandardPostColorAvailable ("Complete Post Overlay MatCap RGB Provided", Float) = 0
        [HideInInspector] _ZZZStandardHairInputs ("Source Hair Variant", Float) = 0
        [HideInInspector] _ZZZStandardHairHeadProvided ("Hair Head Basis Provided", Float) = 0
        [HideInInspector] _ZZZStandardHairHeadQualified ("Hair Head Basis Qualified", Float) = 0
        [HideInInspector] _ZZZStandardHairHead0 ("Hair Head Basis 0", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardHairHead1 ("Hair Head Basis 1", Vector) = (0,0,0,0)
        _ZZZStandardPostColorMap ("Supplied Complete Input Color", 2D) = "white" {}
        _SkinMatId ("Native SkinMatId", Float) = 0
        _ShadowColorFadeByZ ("Native ShadowColorFadeByZ", Float) = 1
        _ReceiveShadows ("Native ReceiveShadows", Float) = 1
        _Emission ("Native Emission", Float) = 0
        _UseMatCapMask ("Native UseMatCapMask", Float) = 0
        _Override ("Native Override", Float) = 0
        [ZzzPackedChannels(Saturation,0,2,Contrast,0,2)] _DecolorizationContrast ("Native Decolorization Contrast", Vector) = (1,1,0,0)
        [HDR] _OverrideColor ("Native Override Color", Color) = (1,1,1,1)
        [HDR] _EmissionColor ("Native EmissionColor", Color) = (0,0,0,1)
        [HDR] _EmissionColor2 ("Native EmissionColor2", Color) = (0,0,0,1)
        [HDR] _EmissionColor3 ("Native EmissionColor3", Color) = (0,0,0,1)
        [HDR] _EmissionColor4 ("Native EmissionColor4", Color) = (0,0,0,1)
        [HDR] _EmissionColor5 ("Native EmissionColor5", Color) = (0,0,0,1)
        [HideInInspector] _ZZZStandardActorPositionRadius ("ZZZStandardActorPositionRadius", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardActorColor7 ("ZZZStandardActorColor7", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardActor8_13_EntityY_PackedW ("ZZZStandardActor8_13_EntityY_PackedW", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardAvatarMainColor ("ZZZStandardAvatarMainColor", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardAmbientGradientShape ("ZZZStandardAmbientGradientShape", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardAmbientGradientColor ("ZZZStandardAmbientGradientColor", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardCharacterAmbientBlackCanvas ("ZZZStandardCharacterAmbientBlackCanvas", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardLightTonemap ("ZZZStandardLightTonemap", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardShadowState ("ZZZStandardShadowState", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardActorAmbientSkin ("ZZZStandardActorAmbientSkin", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardActorAmbientOther ("ZZZStandardActorAmbientOther", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardPostShallowTint ("ZZZStandardPostShallowTint", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardPostShallowFadeTint ("ZZZStandardPostShallowFadeTint", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardPostShadowTint ("ZZZStandardPostShadowTint", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardPostFrontTint ("ZZZStandardPostFrontTint", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardPostSssTint ("ZZZStandardPostSssTint", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardPostShadowFadeTint ("ZZZStandardPostShadowFadeTint", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardSkinFrontTint ("ZZZStandardSkinFrontTint", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardSkinShallowTint ("ZZZStandardSkinShallowTint", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardSkinShallowFadeTint ("ZZZStandardSkinShallowFadeTint", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardSkinShadowTint ("ZZZStandardSkinShadowTint", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardSkinSssTint ("ZZZStandardSkinSssTint", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZStandardSkinShadowFadeTint ("ZZZStandardSkinShadowFadeTint", Vector) = (0,0,0,0)

        [Header(ExplicitEyeMaterialValues)]
        [Enum(Disabled,0,SuppliedValues,1)] _ZZZEyeValueMode ("Eye Evaluation Source", Float) = 0
        [HideInInspector] _ZZZEyeProvidedMask ("Eye Provided Groups", Float) = 0
        [HideInInspector] _ZZZEyeQualifiedMask ("Eye Qualified Native Groups", Float) = 0
        [HideInInspector] _ZZZEyeLookupAvailable ("Eye Native Vertex Lookup Provided", Float) = 0
        [IntRange] _ZZZEyeValueDebug ("Eye Supplied Debug: 0 Color 1 Status 2 Lookup 3 PostColor 4 Lightmap 5 Routing 6 Straight", Range(0,6)) = 0
        [HideInInspector] _ZZZEyeMiddlePosition ("Eye Middle Position", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogMainLight ("Eye Fog Direction and MainLight Alpha", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeWeatherSaturation ("Eye Scene Weather Saturation", Float) = 0
        [HideInInspector] _ZZZEyeFogRow171 ("Eye Raw Fog Row171", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow172 ("Eye Raw Fog Row172", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow173 ("Eye Raw Fog Row173", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow174 ("Eye Raw Fog Row174", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow175 ("Eye Raw Fog Row175", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow176 ("Eye Raw Fog Row176", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow177 ("Eye Raw Fog Row177", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow178 ("Eye Raw Fog Row178", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow179 ("Eye Raw Fog Row179", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow180 ("Eye Raw Fog Row180", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow181 ("Eye Raw Fog Row181", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow182 ("Eye Raw Fog Row182", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow183 ("Eye Raw Fog Row183", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow184 ("Eye Raw Fog Row184", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow185 ("Eye Raw Fog Row185", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZEyeFogRow186 ("Eye Raw Fog Row186", Vector) = (0,0,0,0)

        [Header(ExplicitVertexAdditionalValues)]
        [Enum(SuppliedMeshStream,0,SuppliedLightRecords,1)] _ZZZVertexAdditionalSourceMode ("Vertex Additional Source", Float) = 0
        [HideInInspector] _ZZZVertexAdditionalProvidedMask ("Vertex Additional Provided Groups", Float) = 0
        [HideInInspector] _ZZZVertexAdditionalQualifiedMask ("Vertex Additional Qualified Native Groups", Float) = 0
        _ZZZVertexAdditionalCount ("Native Additional Float Count", Float) = 0
        _ZZZVertexAdditionalGlobalIntensity ("Native Global Additional Intensity", Float) = 0
        [IntRange] _ZZZVertexAdditionalValueDebug ("Vertex Additional: 0 Final 1 Source Status 2 RGB and Required", Range(0,2)) = 0
        [HideInInspector] _ZZZVertexAdditionalLight0Position ("Additional Light 0 Position", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight0AngularVector ("Additional Light 0 Angular Vector", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight0DistanceAngular ("Additional Light 0 Distance Angular", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight0Color ("Additional Light 0 RGB", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight1Position ("Additional Light 1 Position", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight1AngularVector ("Additional Light 1 Angular Vector", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight1DistanceAngular ("Additional Light 1 Distance Angular", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight1Color ("Additional Light 1 RGB", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight2Position ("Additional Light 2 Position", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight2AngularVector ("Additional Light 2 Angular Vector", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight2DistanceAngular ("Additional Light 2 Distance Angular", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight2Color ("Additional Light 2 RGB", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight3Position ("Additional Light 3 Position", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight3AngularVector ("Additional Light 3 Angular Vector", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight3DistanceAngular ("Additional Light 3 Distance Angular", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZVertexAdditionalLight3Color ("Additional Light 3 RGB", Vector) = (0,0,0,0)

        [Header(ExplicitMatCapStageValues)]
        [Enum(CompletePostColor,0,SuppliedMatCapStage,1)] _ZZZMatCapValueMode ("Standard Upstream Color Source", Float) = 0
        [HideInInspector] _ZZZMatCapProvidedMask ("MatCap Stage Provided Groups", Float) = 0
        [HideInInspector] _ZZZMatCapQualifiedMask ("MatCap Stage Qualified Native Groups", Float) = 0
        [IntRange] _ZZZMatCapValueDebug ("MatCap Stage: 0 Final 1 Status 2 ColorAlpha 3 UVLayerMask 4 Flags 5 Sample 6 Prepared", Range(0,6)) = 0
        [HideInInspector] _ZZZMatCapVariantEnabled ("Explicit MatCap Variant Enabled", Float) = 0
        [HideInInspector] _ZZZMatCapGlobalEnable ("Explicit Character MatCap Enable", Float) = 0
        [HideInInspector] _ZZZMatCapIgnoreTimeScale ("Explicit MatCap Ignore Time Scale", Float) = 0
        [HideInInspector] _ZZZMatCapTimeA ("Explicit MatCap Time A", Float) = 0
        [HideInInspector] _ZZZMatCapTimeB ("Explicit MatCap Time B", Float) = 0
        [HideInInspector] _ZZZMatCapArrayAvailable ("MatCap Array Resource Provided", Float) = 0
        [HideInInspector] _ZZZMatCapSamplerAvailable ("MatCap Array Sampler Provided", Float) = 0
        [HideInInspector] _ZZZMatCapPostOverlayAvailable ("Complete Pre MatCap Color Provided", Float) = 0
        _ZZZMatCapPostOverlayMap ("Supplied Tinted Post Overlay Color Before MatCap", 2D) = "white" {}
        _ZZZMatCapArray ("Supplied MatCap Array", 2DArray) = "" {}
        [HideInInspector] _ZZZMatCapRefractST0 ("Supplied MatCap RefractST Row 0", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapRefractST1 ("Supplied MatCap RefractST Row 1", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapRefractST2 ("Supplied MatCap RefractST Row 2", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapRefractST3 ("Supplied MatCap RefractST Row 3", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapRefractST4 ("Supplied MatCap RefractST Row 4", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapTint0 ("Supplied MatCap Tint Row 0", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapTint1 ("Supplied MatCap Tint Row 1", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapTint2 ("Supplied MatCap Tint Row 2", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapTint3 ("Supplied MatCap Tint Row 3", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapTint4 ("Supplied MatCap Tint Row 4", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapLayerColorAlphaU0 ("Supplied MatCap LayerColorAlphaU Row 0", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapLayerColorAlphaU1 ("Supplied MatCap LayerColorAlphaU Row 1", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapLayerColorAlphaU2 ("Supplied MatCap LayerColorAlphaU Row 2", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapLayerColorAlphaU3 ("Supplied MatCap LayerColorAlphaU Row 3", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapLayerColorAlphaU4 ("Supplied MatCap LayerColorAlphaU Row 4", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapVBlendRefractDepth0 ("Supplied MatCap VBlendRefractDepth Row 0", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapVBlendRefractDepth1 ("Supplied MatCap VBlendRefractDepth Row 1", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapVBlendRefractDepth2 ("Supplied MatCap VBlendRefractDepth Row 2", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapVBlendRefractDepth3 ("Supplied MatCap VBlendRefractDepth Row 3", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZMatCapVBlendRefractDepth4 ("Supplied MatCap VBlendRefractDepth Row 4", Vector) = (0,0,0,0)

        [Header(ExplicitFaceMaterialValues)]
        [Enum(Disabled,0,SuppliedValues,1)] _ZZZFaceValueMode ("Face Evaluation Source", Float) = 0
        [HideInInspector] _ZZZFaceProvidedMask ("Face Provided Groups", Float) = 0
        [HideInInspector] _ZZZFaceQualifiedMask ("Face Qualified Native Groups", Float) = 0
        [HideInInspector] _ZZZFaceSurfaceAvailable ("Face Native Mesh and Lightmap Inputs Provided", Float) = 0
        [IntRange] _ZZZFaceValueDebug ("Face Supplied Debug: 0 Color 1 Status 2 PostColor 3 Lightmap 4 Routing 5 Region 6 Nose 7 Albedo 8 Light 9 Auxiliary", Range(0,9)) = 0
        [HideInInspector] _ZZZFaceHeadRow0 ("Face Head Row 0", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZFaceHeadRow1 ("Face Head Row 1", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZFaceHeadRow2 ("Face Head Row 2", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZFaceMiddlePosition ("Face Middle Position", Vector) = (0,0,0,0)
        [HideInInspector] _ZZZFaceStencilReceiver ("Face Native Stencil Receiver State", Float) = 0
        [HDR] _OutlineColor ("Native Face Outline Color", Color) = (1,0.5,0.5,1)
        [HDR] _OutlineColor2 ("Native Face Outline Color 2", Color) = (1,1,1,1)
        [HDR] _OutlineColor3 ("Native Face Outline Color 3", Color) = (1,0.5,0.5,1)
        _NoseLineHoriDisp ("Native Nose Horizontal Disappearance", Range(0.85,0.98)) = 0.92
        _NoseLineLkDnDisp ("Native Nose Look Down Disappearance", Range(0.5,0.7)) = 0.62

        [Header(OptionalInputsSemanticsUnverified)]
        _LightTex ("Native Light Texture / Normal Candidate", 2D) = "bump" {}
        _UseNormalMap ("Apply Normal Map Candidate", Float) = 0
        _NormalScale ("Normal Scale", Range(0,2)) = 1
        [Enum(Disabled,0,InstalledStandard,1)] _ZZZStandardInputs ("Recovered Standard Surface Inputs", Float) = 0
        _BumpScale ("Native Standard Normal Scale", Range(-5,5)) = 1
        _Metallic ("Native Standard Metallic Scale", Range(0,1)) = 0
        _OtherDataTex ("Native R Material ID / G Metallic / B Specular Mask", 2D) = "white" {}
        _OtherDataTex2 ("Native R Transparency / G Smoothness / B Emission", 2D) = "white" {}
        [Toggle] _DoubleSided ("Native Backface UV3 Selection", Float) = 0
        [Toggle] _SymmetryUV ("Native Encoded Diffuse UV3 Selection", Float) = 0
        _ZZZGlobalMipBias ("Native Sampling Mip Bias", Float) = 0
        [IntRange] _ZZZDebugView ("Surface Debug: 0 Lit 1 Diffuse 2 NTS 3 NWS 4 Bias 5 ID 6 Region 7 Metal 8 Spec 9 Alpha 10 Smooth 11 Emission", Range(0,11)) = 0
        _UseVertexColor ("Apply Vertex Color Candidate", Float) = 0
        _VertexColorStrength ("Vertex Color Strength", Range(0,1)) = 1
        _MatCapMap ("Selected Native MatCap Candidate", 2D) = "white" {}
        _MatCapStrength ("MatCap Candidate Strength", Range(0,1)) = 0.18
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        TEXTURE2D(_LightTex); SAMPLER(sampler_LightTex);
        TEXTURE2D(_MatCapMap); SAMPLER(sampler_MatCapMap);
        TEXTURE2D(_OtherDataTex); SAMPLER(sampler_OtherDataTex);
        TEXTURE2D(_OtherDataTex2); SAMPLER(sampler_OtherDataTex2);
        TEXTURE2D(_EyeColorMap);
        TEXTURE2D(_CharacterOverlayTex);
        TEXTURE2D(_ZZZStandardPostColorMap);
        TEXTURE2D(_ZZZMatCapPostOverlayMap);
        TEXTURE2D_ARRAY(_ZZZMatCapArray); SAMPLER(sampler_ZZZMatCapArray);
        #include "Includes/ZZZStandardSurface.hlsl"
        #include "Includes/ZZZBaseColor.hlsl"
        #include "Includes/ZZZBaseColorMaterialBindings.hlsl"
        #include "Includes/ZZZStandardLighting.hlsl"
        #include "Includes/ZZZFaceEyeSurface.hlsl"
        #include "Includes/ZZZMatCap.hlsl"
        #include "Includes/ZZZExternalLightingInputs.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _LightTex_ST;
            float4 _MatCapMap_ST;
            float4 _Color;
            float4 _ShadowColor;
            float4 _ShallowColor;
            float4 _FrontColor;
            float4 _AmbientColor;
            float _SurfaceType;
            float _Cutoff;
            float _ZWrite;
            float _ReceiveShadow;
            float _AmbientStrength;
            float _ShadowThreshold;
            float _LightThreshold;
            float _BandSoftness;
            float _UseNormalMap;
            float _NormalScale;
            float _UseVertexColor;
            float _VertexColorStrength;
            float _MatCapStrength;
            float _ZZZStandardInputs;
            float _BumpScale;
            float _Metallic;
            float _DoubleSided;
            float _SymmetryUV;
            float _ZZZGlobalMipBias;
            float _ZZZDebugView;
            float _UseOverlayTex, _OverlayTexScale, _ZZZEyeInputs, _ZZZFaceEyeInputs, _ZZZEyeDebug, _ZZZLightingDebug;
            float _ZZZOverlayAvailable;
            float _ZZZBaseColorSourceMode, _ZZZBaseColorAssetAvailable, _ZZZBaseColorValueDebug;
            float _Glossiness;
            float _SpecIntensity;
            float _AlbedoSmoothness;
            float _AlbedoSmoothness2;
            float _AlbedoSmoothness3;
            float _AlbedoSmoothness4;
            float _AlbedoSmoothness5;
            float _ToonSpecular;
            float _ToonSpecular2;
            float _ToonSpecular3;
            float _ToonSpecular4;
            float _ToonSpecular5;
            float _SpecularRange;
            float _SpecularRange2;
            float _SpecularRange3;
            float _SpecularRange4;
            float _SpecularRange5;
            float _HighlightShape;
            float _HighlightShape2;
            float _HighlightShape3;
            float _HighlightShape4;
            float _HighlightShape5;
            float _ShapeSoftness;
            float _ShapeSoftness2;
            float _ShapeSoftness3;
            float _ShapeSoftness4;
            float _ShapeSoftness5;
            float _ModelSize;
            float _ModelSize2;
            float _ModelSize3;
            float _ModelSize4;
            float _ModelSize5;
            float4 _ShallowColor2;
            float4 _ShallowColor3;
            float4 _ShallowColor4;
            float4 _ShallowColor5;
            float4 _ShadowColor2;
            float4 _ShadowColor3;
            float4 _ShadowColor4;
            float4 _ShadowColor5;
            float4 _SpecularColor;
            float4 _SpecularColor2;
            float4 _SpecularColor3;
            float4 _SpecularColor4;
            float4 _SpecularColor5;
            float _ZZZStandardValueMode, _ZZZStandardProvidedMask, _ZZZStandardQualifiedMask, _ZZZStandardValueDebug, _ZZZStandardPostColorAvailable;
            float _ZZZStandardHairInputs, _ZZZStandardHairHeadProvided, _ZZZStandardHairHeadQualified;
            float4 _ZZZStandardHairHead0, _ZZZStandardHairHead1;
            float _SkinMatId;
            float _ShadowColorFadeByZ;
            float _ReceiveShadows;
            float _Emission;
            float _UseMatCapMask;
            float _Override;
            float4 _DecolorizationContrast, _OverrideColor;
            float4 _EmissionColor;
            float4 _EmissionColor2;
            float4 _EmissionColor3;
            float4 _EmissionColor4;
            float4 _EmissionColor5;
            float4 _ZZZStandardActorPositionRadius;
            float4 _ZZZStandardActorColor7;
            float4 _ZZZStandardActor8_13_EntityY_PackedW;
            float4 _ZZZStandardAvatarMainColor;
            float4 _ZZZStandardAmbientGradientShape;
            float4 _ZZZStandardAmbientGradientColor;
            float4 _ZZZStandardCharacterAmbientBlackCanvas;
            float4 _ZZZStandardLightTonemap;
            float4 _ZZZStandardShadowState;
            float4 _ZZZStandardActorAmbientSkin;
            float4 _ZZZStandardActorAmbientOther;
            float4 _ZZZStandardPostShallowTint;
            float4 _ZZZStandardPostShallowFadeTint;
            float4 _ZZZStandardPostShadowTint;
            float4 _ZZZStandardPostFrontTint;
            float4 _ZZZStandardPostSssTint;
            float4 _ZZZStandardPostShadowFadeTint;
            float4 _ZZZStandardSkinFrontTint;
            float4 _ZZZStandardSkinShallowTint;
            float4 _ZZZStandardSkinShallowFadeTint;
            float4 _ZZZStandardSkinShadowTint;
            float4 _ZZZStandardSkinSssTint;
            float4 _ZZZStandardSkinShadowFadeTint;
            float _ZZZEyeValueMode, _ZZZEyeProvidedMask, _ZZZEyeQualifiedMask, _ZZZEyeValueDebug;
            float _ZZZEyeLookupAvailable, _ZZZEyeWeatherSaturation;
            float4 _ZZZEyeMiddlePosition, _ZZZEyeFogMainLight;
            float4 _ZZZEyeFogRow171, _ZZZEyeFogRow172, _ZZZEyeFogRow173, _ZZZEyeFogRow174;
            float4 _ZZZEyeFogRow175, _ZZZEyeFogRow176, _ZZZEyeFogRow177, _ZZZEyeFogRow178;
            float4 _ZZZEyeFogRow179, _ZZZEyeFogRow180, _ZZZEyeFogRow181, _ZZZEyeFogRow182;
            float4 _ZZZEyeFogRow183, _ZZZEyeFogRow184, _ZZZEyeFogRow185, _ZZZEyeFogRow186;
            float _ZZZFaceValueMode, _ZZZFaceProvidedMask, _ZZZFaceQualifiedMask, _ZZZFaceValueDebug;
            float _ZZZFaceSurfaceAvailable, _ZZZFaceStencilReceiver;
            float4 _ZZZFaceHeadRow0, _ZZZFaceHeadRow1, _ZZZFaceHeadRow2, _ZZZFaceMiddlePosition;
            float4 _OutlineColor, _OutlineColor2, _OutlineColor3;
            float _NoseLineHoriDisp, _NoseLineLkDnDisp;
            float _ZZZVertexAdditionalSourceMode, _ZZZVertexAdditionalProvidedMask, _ZZZVertexAdditionalQualifiedMask;
            float _ZZZVertexAdditionalCount, _ZZZVertexAdditionalGlobalIntensity, _ZZZVertexAdditionalValueDebug;
            float4 _ZZZVertexAdditionalLight0Position, _ZZZVertexAdditionalLight0AngularVector, _ZZZVertexAdditionalLight0DistanceAngular, _ZZZVertexAdditionalLight0Color;
            float4 _ZZZVertexAdditionalLight1Position, _ZZZVertexAdditionalLight1AngularVector, _ZZZVertexAdditionalLight1DistanceAngular, _ZZZVertexAdditionalLight1Color;
            float4 _ZZZVertexAdditionalLight2Position, _ZZZVertexAdditionalLight2AngularVector, _ZZZVertexAdditionalLight2DistanceAngular, _ZZZVertexAdditionalLight2Color;
            float4 _ZZZVertexAdditionalLight3Position, _ZZZVertexAdditionalLight3AngularVector, _ZZZVertexAdditionalLight3DistanceAngular, _ZZZVertexAdditionalLight3Color;
            float _ZZZMatCapValueMode, _ZZZMatCapProvidedMask, _ZZZMatCapQualifiedMask, _ZZZMatCapValueDebug;
            float _ZZZMatCapVariantEnabled, _ZZZMatCapGlobalEnable, _ZZZMatCapIgnoreTimeScale;
            float _ZZZMatCapTimeA, _ZZZMatCapTimeB;
            float _ZZZMatCapArrayAvailable, _ZZZMatCapSamplerAvailable, _ZZZMatCapPostOverlayAvailable;
            float4 _ZZZMatCapRefractST0, _ZZZMatCapRefractST1, _ZZZMatCapRefractST2, _ZZZMatCapRefractST3, _ZZZMatCapRefractST4;
            float4 _ZZZMatCapTint0, _ZZZMatCapTint1, _ZZZMatCapTint2, _ZZZMatCapTint3, _ZZZMatCapTint4;
            float4 _ZZZMatCapLayerColorAlphaU0, _ZZZMatCapLayerColorAlphaU1, _ZZZMatCapLayerColorAlphaU2, _ZZZMatCapLayerColorAlphaU3, _ZZZMatCapLayerColorAlphaU4;
            float4 _ZZZMatCapVBlendRefractDepth0, _ZZZMatCapVBlendRefractDepth1, _ZZZMatCapVBlendRefractDepth2, _ZZZMatCapVBlendRefractDepth3, _ZZZMatCapVBlendRefractDepth4;
        CBUFFER_END
        #define ZZZ_STANDARD_BINDINGS_MATERIAL_UNIFORMS
        #include "Includes/ZZZStandardMaterialBindings.hlsl"
        #define ZZZ_MATCAP_BINDINGS_MATERIAL_UNIFORMS
        #include "Includes/ZZZMatCapMaterialBindings.hlsl"
        #define ZZZ_EYE_BINDINGS_MATERIAL_UNIFORMS
        #include "Includes/ZZZEyeMaterialBindings.hlsl"
        #define ZZZ_FACE_BINDINGS_MATERIAL_UNIFORMS
        #include "Includes/ZZZFaceMaterialBindings.hlsl"
        #define ZZZ_VERTEX_ADDITIONAL_BINDINGS_MATERIAL_UNIFORMS
        #include "Includes/ZZZVertexAdditionalMaterialBindings.hlsl"

        // Shared preview surface policy, not a claim of native pass/blend-state parity.
        // Non-Standard callers prepare the ST-transformed UV in their vertex stage.
        float4 ZZZSampleDiffuseCandidate(float2 uv, float2 uv3, bool frontFace)
        {
            if (_ZZZStandardInputs > 0.5)
            {
                ZZZStandardUVs selected = ZZZSelectStandardUVs(uv, uv3, frontFace, _DoubleSided, _SymmetryUV);
                return SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, selected.diffuse, _ZZZGlobalMipBias) * _Color;
            }
            if (_ZZZFaceEyeInputs > 0.5 || _ZZZEyeInputs > 0.5)
                return SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, uv, _ZZZGlobalMipBias) * float4(_Color.rgb, 1.0);
            return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * _Color;
        }

        ZZZCharacterOverlayInput ZZZReadOverlayInput(float2 primaryUV)
        {
            ZZZCharacterOverlayInput overlay = ZZZCreateUnavailableOverlay();
            if (_ZZZOverlayAvailable > 0.5)
            {
                overlay.available = 1u;
                overlay.sample = SAMPLE_TEXTURE2D_BIAS(_CharacterOverlayTex, sampler_MainTex,
                    ZZZCharacterOverlayUV(primaryUV, _OverlayTexScale), _ZZZGlobalMipBias).rgb;
            }
            return overlay;
        }

        ZZZAssetBaseColorResult ZZZReadAssetLocalBaseColor(float4 rawDiffuse, float2 rawUV0, bool standardFamily)
        {
            uint width, height;
            _MainTex.GetDimensions(width, height);
            uint assetAvailable = _ZZZBaseColorAssetAvailable > 0.5 && width > 0u && height > 0u ? 1u : 0u;
            ZZZCharacterOverlayInput overlay = ZZZCreateUnavailableOverlay();
            // The original off branch has no Overlay value dependency even
            // though native DXBC emits an unused sample before its movc.
            if (_UseOverlayTex > 0.5) overlay = ZZZReadOverlayInput(rawUV0);
            return ZZZEvaluateAssetBaseColor(rawDiffuse, _Color.rgb, _UseOverlayTex, overlay,
                assetAvailable, _ZZZBaseColorSourceMode, standardFamily, (uint)_ZZZMatCapProvidedMask,
                _ZZZMatCapVariantEnabled, _ZZZMatCapGlobalEnable);
        }

        float4 ZZZAssetBaseSourceStatus(ZZZAssetBaseColorResult local, uint consumerBaseMissing)
        {
            return float4(_ZZZBaseColorSourceMode, (float)local.missingInputs,
                consumerBaseMissing != 0u ? 1.0 : 0.0, _ZZZBaseColorAssetAvailable > 0.5 ? 1.0 : 0.0);
        }

        float4 ZZZVertexTintCandidate(float4 color)
        {
            return lerp(1.0.xxxx, color, saturate(_UseVertexColor * _VertexColorStrength));
        }

        float4 ZZZEyeLookupInVertex(float red)
        {
            if (_ZZZEyeInputs > 0.5)
                return ZZZDecodeEyeLookup(LOAD_TEXTURE2D_LOD(_EyeColorMap, ZZZEyeLookupCoordinate(red), 0));
            return 1.0.xxxx;
        }

        void ZZZClipSurfaceCandidate(float2 uv, float2 uv3, bool frontFace, float4 color, float4 eyeLookup)
        {
            // Native Eye has no ShadowCaster/DepthOnly/DepthNormals pass. Keep
            // accidentally enabled auxiliary passes from writing Eye depth.
            if (_ZZZEyeInputs > 0.5) clip(-1.0);
            if (_SurfaceType > 0.5 && _SurfaceType < 1.5)
                clip(ZZZSampleDiffuseCandidate(uv, uv3, frontFace).a * eyeLookup.a * ZZZVertexTintCandidate(color).a - _Cutoff);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLitCandidate"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend], [_AlphaSrcBlend] [_AlphaDstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CharacterVertex
            #pragma fragment CharacterFragment
            #pragma shader_feature_local_fragment _ _MATCAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 uv3 : TEXCOORD3;
                float3 suppliedAdditionalLight : TEXCOORD5;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float4 color : TEXCOORD4;
                float4 shadowCoord : TEXCOORD5;
                float4 fogAdditionalState : TEXCOORD6; // Original half fog, missing, unqualified, invalid.
                float2 uv3 : TEXCOORD7;
                float3 bitangentWS : TEXCOORD8;
                float4 eyeLookup : TEXCOORD9;
                float3 standardControls : TEXCOORD10;
                float4 suppliedAdditionalLight : TEXCOORD11; // RGB and required input-group mask.
                float4 eyeRouting : TEXCOORD12;
                float3 eyeReceiverValidity : TEXCOORD13;
                float4 faceRegionView : TEXCOORD14; // VS decoded region, VS camera-minus-position.
            };

            Varyings CharacterVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = normalize(normal.normalWS);
                output.tangentWS = float4(normalize(normal.tangentWS), input.tangentOS.w * GetOddNegativeScale());
                output.bitangentWS = cross(output.normalWS, output.tangentWS.xyz) * output.tangentWS.w;
                output.uv = _ZZZStandardInputs > 0.5 || _ZZZFaceEyeInputs > 0.5 || _ZZZEyeInputs > 0.5 ? input.uv : TRANSFORM_TEX(input.uv, _MainTex);
                output.uv3 = input.uv3;
                output.color = input.color;
                output.shadowCoord = TransformWorldToShadowCoord(position.positionWS);
                half fogFactor = ComputeFogFactor(position.positionCS.z);
                output.fogAdditionalState = float4(fogFactor, 0.0, 0.0, 0.0);
                output.standardControls = ZZZReadStandardVertexControls(input.color);
                ZZZVertexAdditionalVertexBindings additional = ZZZReadVertexAdditionalBindings(position.positionWS,
                    input.suppliedAdditionalLight);
                output.suppliedAdditionalLight = additional.colorRequired;
                output.fogAdditionalState.yzw = additional.failureState;
                if (_ZZZEyeInputs > 0.5 && _ZZZEyeValueMode != 0.0)
                {
                    ZZZEyeVertexBindings eye = ZZZReadEyeVertexBindings(input.color, input.uv, input.uv3,
                        GetObjectToWorldMatrix(), GetWorldToObjectMatrix());
                    output.eyeRouting = eye.routing;
                    uint lookupWidth, lookupHeight;
                    _EyeColorMap.GetDimensions(lookupWidth, lookupHeight);
                    bool lookupAvailable = _ZZZEyeLookupAvailable > 0.5 && lookupWidth == 16u && lookupHeight == 16u;
                    output.eyeReceiverValidity = float3(eye.receiverValidity, lookupAvailable ? 1.0 : 0.0);
                    // Mode0 retains its candidate lookup path. Supplied mode
                    // requires the explicit flag and actual native table extent.
                    output.eyeLookup = lookupAvailable ? ZZZEyeLookupInVertex(input.color.r) : 0.0.xxxx;
                }
                else output.eyeLookup = ZZZEyeLookupInVertex(input.color.r);
                if (_ZZZFaceEyeInputs > 0.5 && _ZZZEyeInputs <= 0.5 && _ZZZFaceValueMode != 0.0)
                {
                    ZZZFaceVertexBindings faceValues = ZZZReadFaceVertexBindings(input.color, input.uv, input.uv3,
                        GetObjectToWorldMatrix(), GetWorldToObjectMatrix());
                    // Face and Eye are mutually exclusive material families and
                    // can share these varying slots without re-decoding in PS.
                    output.eyeRouting = faceValues.routing;
                    output.eyeReceiverValidity.xy = faceValues.receiverValidity;
                    output.faceRegionView = float4(faceValues.regionCode, GetCameraPositionWS() - position.positionWS);
                }
                return output;
            }

            float4 CharacterFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                if (_ZZZVertexAdditionalValueDebug > 0.5 && _ZZZVertexAdditionalValueDebug < 1.5)
                    return float4(_ZZZVertexAdditionalSourceMode, round(input.fogAdditionalState.y),
                        round(input.fogAdditionalState.z), input.fogAdditionalState.w > 0.0 ? 128.0 : 0.0);
                if (_ZZZVertexAdditionalValueDebug > 1.5) return input.suppliedAdditionalLight;
                if (_ZZZFaceEyeInputs > 0.5 && _ZZZEyeInputs <= 0.5 && _ZZZFaceValueMode != 0.0)
                {
                    // Supplied Face returns before every candidate vertex tint,
                    // normal map, clip, MatCap, URP light and URP fog operation.
                    float4 rawDiffuse = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, input.uv, _ZZZGlobalMipBias);
                    ZZZFaceFragmentBindings supplied;
                    supplied.diagnosticTintedAlbedo = rawDiffuse.rgb * _Color.rgb;
                    supplied.tintedPostOverlayAlbedo = supplied.diagnosticTintedAlbedo;
                    supplied.baseColorMissingInputs = 1u;
                    ZZZAssetBaseColorResult assetBase = (ZZZAssetBaseColorResult)0;
                    assetBase.color = supplied.diagnosticTintedAlbedo;
                    assetBase.originalDiffuseAlpha = rawDiffuse.a;
                    if (_ZZZBaseColorSourceMode != 0.0)
                    {
                        assetBase = ZZZReadAssetLocalBaseColor(rawDiffuse, input.uv, false);
                        supplied.tintedPostOverlayAlbedo = assetBase.color;
                        supplied.baseColorMissingInputs = assetBase.missingInputs;
                    }
                    else if (_ZZZStandardPostColorAvailable > 0.5)
                    {
                        // Shared complete map means tinted post-overlay RGB for
                        // Face, before nose shading. Its alpha/MatCap are unused.
                        supplied.tintedPostOverlayAlbedo = SAMPLE_TEXTURE2D_BIAS(_ZZZStandardPostColorMap,
                            sampler_MainTex, input.uv, _ZZZGlobalMipBias).rgb;
                        supplied.baseColorMissingInputs = 0u;
                    }
                    if (_ZZZBaseColorValueDebug > 0.5 && _ZZZBaseColorValueDebug < 1.5)
                        return ZZZAssetBaseSourceStatus(assetBase, supplied.baseColorMissingInputs);
                    if (_ZZZBaseColorValueDebug > 1.5 && _ZZZBaseColorValueDebug < 2.5)
                        return float4(assetBase.color, rawDiffuse.a);
                    if (_ZZZBaseColorValueDebug > 2.5)
                        return float4(supplied.tintedPostOverlayAlbedo, rawDiffuse.a);
                    supplied.diffuseAlpha = rawDiffuse.a;
                    supplied.lightmap = ZZZDecodeFaceEyeLightmap(
                        SAMPLE_TEXTURE2D_BIAS(_LightTex, sampler_MainTex, float2(input.eyeRouting.x, input.uv.y), _ZZZGlobalMipBias),
                        SAMPLE_TEXTURE2D_BIAS(_LightTex, sampler_MainTex, input.uv, _ZZZGlobalMipBias),
                        input.eyeRouting.z, input.eyeRouting.w);
                    supplied.regionCode = input.faceRegionView.x;
                    supplied.vertexAlpha = input.color.a;
                    supplied.signedLightAngle = input.eyeRouting.y;
                    supplied.vertexReceiver = input.eyeReceiverValidity.x;
                    supplied.interpolatedAngleValid = input.eyeReceiverValidity.y;
                    supplied.surfaceAvailable = _ZZZFaceSurfaceAvailable > 0.5 ? 1u : 0u;
                    supplied.interpolatedNormal = input.normalWS;
                    supplied.interpolatedView = input.faceRegionView.yzw;
                    supplied.positionWS = input.positionWS;
                    supplied.cameraPosition = GetCameraPositionWS();
                    supplied.interpolatedAdditionalLight = input.suppliedAdditionalLight.xyz;
                    ZZZFaceCompositionSources faceSources = ZZZReadFaceCompositionSources(supplied);
                    uint faceQualified = (uint)_ZZZFaceQualifiedMask;
                    ZZZApplyVertexAdditionalAvailability(input.fogAdditionalState.yzw, ZZZ_FACE_ADDITIONAL_AVAILABLE,
                        faceSources.availableMask, faceQualified);
                    ZZZFaceBoundResult evaluated = ZZZEvaluateFaceBoundValues(supplied,
                        ZZZReadFaceMaterialInputs(supplied), faceSources, _ZZZFaceValueMode, faceQualified);
                    if (_ZZZFaceValueDebug > 0.5 && _ZZZFaceValueDebug < 1.5)
                        return float4((float)evaluated.missingSupplied, (float)evaluated.unqualifiedNative,
                            (float)evaluated.evaluatedSupplied, (float)evaluated.material.missingInputs);
                    if (_ZZZFaceValueDebug > 1.5 && _ZZZFaceValueDebug < 2.5)
                        return float4(supplied.tintedPostOverlayAlbedo, supplied.diffuseAlpha);
                    if (_ZZZFaceValueDebug > 2.5 && _ZZZFaceValueDebug < 3.5)
                        return float4(supplied.lightmap.threshold, supplied.lightmap.lighting, supplied.lightmap.blend, supplied.vertexReceiver);
                    if (_ZZZFaceValueDebug > 3.5 && _ZZZFaceValueDebug < 4.5)
                        return float4(supplied.signedLightAngle, input.eyeRouting.x, input.eyeRouting.w, input.eyeRouting.z);
                    if (_ZZZFaceValueDebug > 4.5 && _ZZZFaceValueDebug < 5.5)
                        return float4(supplied.regionCode, supplied.vertexAlpha,
                            (float)evaluated.material.region, (float)evaluated.material.skinBranch);
                    if (_ZZZFaceValueDebug > 5.5 && _ZZZFaceValueDebug < 6.5) return float4(evaluated.material.noseFactor, 1.0);
                    if (_ZZZFaceValueDebug > 6.5 && _ZZZFaceValueDebug < 7.5) return float4(evaluated.material.albedo, 1.0);
                    if (_ZZZFaceValueDebug > 7.5 && _ZZZFaceValueDebug < 8.5) return float4(evaluated.material.composedLight, 1.0);
                    if (_ZZZFaceValueDebug > 8.5) return evaluated.material.target1;
                    return evaluated.material.target0;
                }
                if (_ZZZEyeInputs > 0.5 && _ZZZEyeValueMode != 0.0)
                {
                    // This independent path returns before candidate tint,
                    // normal mapping, alpha clip, URP light or URP fog executes.
                    float4 rawDiffuse = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, input.uv, _ZZZGlobalMipBias);
                    ZZZEyeFragmentBindings supplied;
                    supplied.diagnosticDiffuse = float4(rawDiffuse.rgb * _Color.rgb, rawDiffuse.a);
                    supplied.tintedPostOverlayDiffuse = supplied.diagnosticDiffuse;
                    supplied.baseColorMissingInputs = 1u;
                    ZZZAssetBaseColorResult assetBase = (ZZZAssetBaseColorResult)0;
                    assetBase.color = supplied.diagnosticDiffuse.rgb;
                    assetBase.originalDiffuseAlpha = rawDiffuse.a;
                    if (_ZZZBaseColorSourceMode != 0.0)
                    {
                        assetBase = ZZZReadAssetLocalBaseColor(rawDiffuse, input.uv, false);
                        supplied.tintedPostOverlayDiffuse.rgb = assetBase.color;
                        supplied.baseColorMissingInputs = assetBase.missingInputs;
                    }
                    else if (_ZZZStandardPostColorAvailable > 0.5)
                    {
                        // Shared explicit map means complete tinted post-overlay
                        // RGB for Eye, before LUT. Map alpha and MatCap are unused.
                        supplied.tintedPostOverlayDiffuse.rgb = SAMPLE_TEXTURE2D_BIAS(_ZZZStandardPostColorMap,
                            sampler_MainTex, input.uv, _ZZZGlobalMipBias).rgb;
                        supplied.baseColorMissingInputs = 0u;
                    }
                    if (_ZZZBaseColorValueDebug > 0.5 && _ZZZBaseColorValueDebug < 1.5)
                        return ZZZAssetBaseSourceStatus(assetBase, supplied.baseColorMissingInputs);
                    if (_ZZZBaseColorValueDebug > 1.5 && _ZZZBaseColorValueDebug < 2.5)
                        return float4(assetBase.color, rawDiffuse.a);
                    if (_ZZZBaseColorValueDebug > 2.5)
                        return supplied.tintedPostOverlayDiffuse;
                    supplied.interpolatedVertexLookup = input.eyeLookup;
                    supplied.lightmap = ZZZDecodeFaceEyeLightmap(
                        SAMPLE_TEXTURE2D_BIAS(_LightTex, sampler_MainTex, float2(input.eyeRouting.x, input.uv.y), _ZZZGlobalMipBias),
                        SAMPLE_TEXTURE2D_BIAS(_LightTex, sampler_MainTex, input.uv, _ZZZGlobalMipBias),
                        input.eyeRouting.z, input.eyeRouting.w);
                    supplied.signedLightAngle = input.eyeRouting.y;
                    supplied.vertexReceiver = input.eyeReceiverValidity.x;
                    supplied.interpolatedAngleValid = input.eyeReceiverValidity.y;
                    supplied.vertexLookupAvailable = input.eyeReceiverValidity.z > 0.5 ? 1u : 0u;
                    supplied.interpolatedNormal = input.normalWS;
                    supplied.positionWS = input.positionWS;
                    supplied.cameraPosition = GetCameraPositionWS();
                    supplied.interpolatedAdditionalLight = input.suppliedAdditionalLight.xyz;
                    ZZZEyeCompositionSources eyeSources = ZZZReadEyeCompositionSources(supplied);
                    uint eyeQualified = (uint)_ZZZEyeQualifiedMask;
                    ZZZApplyVertexAdditionalAvailability(input.fogAdditionalState.yzw, ZZZ_EYE_ADDITIONAL_AVAILABLE,
                        eyeSources.availableMask, eyeQualified);
                    ZZZEyeBoundResult evaluated = ZZZEvaluateEyeBoundValues(supplied,
                        ZZZReadEyeMaterialInputs(supplied), eyeSources, _ZZZEyeValueMode, eyeQualified);
                    if (_ZZZEyeValueDebug > 0.5 && _ZZZEyeValueDebug < 1.5)
                        return float4((float)evaluated.missingSupplied, (float)evaluated.unqualifiedNative,
                            (float)evaluated.evaluatedSupplied, (float)evaluated.material.missingInputs);
                    if (_ZZZEyeValueDebug > 1.5 && _ZZZEyeValueDebug < 2.5) return input.eyeLookup;
                    if (_ZZZEyeValueDebug > 2.5 && _ZZZEyeValueDebug < 3.5) return supplied.tintedPostOverlayDiffuse;
                    if (_ZZZEyeValueDebug > 3.5 && _ZZZEyeValueDebug < 4.5)
                        return float4(supplied.lightmap.threshold, supplied.lightmap.lighting, supplied.lightmap.blend, supplied.vertexReceiver);
                    if (_ZZZEyeValueDebug > 4.5 && _ZZZEyeValueDebug < 5.5)
                        return float4(supplied.signedLightAngle, input.eyeRouting.x, input.eyeRouting.w, input.eyeRouting.z);
                    if (_ZZZEyeValueDebug > 5.5)
                        return float4(evaluated.material.straightColor, evaluated.material.target0.a);
                    return evaluated.material.target0;
                }
                float3 normalWS = normalize(input.normalWS);
                if (_ZZZFaceEyeInputs > 0.5 || _ZZZEyeInputs > 0.5) normalWS = ZZZFaceEyeGeometricNormal(input.normalWS);
                else if (!IS_FRONT_VFACE(face, true, false)) normalWS = -normalWS;
                bool frontFace = IS_FRONT_VFACE(face, true, false);
                ZZZStandardUVs nativeUVs = ZZZSelectStandardUVs(input.uv, input.uv3, frontFace,
                    _DoubleSided, _SymmetryUV);
                float3 nativeLight = 0.5;
                float3 nativeNormalTS = float3(0, 0, 1);
                ZZZStandardPackedData nativePacked = (ZZZStandardPackedData)0;
                if (_ZZZStandardInputs > 0.5)
                {
                    nativeLight = SAMPLE_TEXTURE2D_BIAS(_LightTex, sampler_MainTex, nativeUVs.data, _ZZZGlobalMipBias).rgb;
                    nativeNormalTS = ZZZDecodeStandardNormalTS(nativeLight, _BumpScale, frontFace);
                    normalWS = ZZZStandardNormalToWorld(nativeNormalTS, input.normalWS, input.tangentWS.xyz, input.bitangentWS);
                    nativePacked = ZZZDecodeStandardPackedData(
                        SAMPLE_TEXTURE2D_BIAS(_OtherDataTex, sampler_MainTex, nativeUVs.data, _ZZZGlobalMipBias).rgb,
                        SAMPLE_TEXTURE2D_BIAS(_OtherDataTex2, sampler_MainTex, nativeUVs.data, _ZZZGlobalMipBias).rgb,
                        _Metallic);
                }
                else if (_UseNormalMap > 0.5)
                {
                    float3 tangentWS = normalize(input.tangentWS.xyz);
                    float3 bitangentWS = normalize(cross(normalWS, tangentWS) * input.tangentWS.w);
                    float3 tangentNormal = UnpackNormalScale(
                        SAMPLE_TEXTURE2D(_LightTex, sampler_LightTex, TRANSFORM_TEX(input.uv, _LightTex)), _NormalScale);
                    normalWS = normalize(tangentNormal.x * tangentWS + tangentNormal.y * bitangentWS + tangentNormal.z * normalWS);
                }

                float4 baseSample = ZZZSampleDiffuseCandidate(input.uv, input.uv3, frontFace);
                float3 diagnosticTintedAlbedo = baseSample.rgb;
                ZZZCharacterBaseColorResult baseColor = ZZZEvaluateCharacterBaseColor(
                    baseSample.rgb, 1.0.xxx, _UseOverlayTex, ZZZReadOverlayInput(input.uv));
                baseSample.rgb = baseColor.color;
                if (_ZZZEyeInputs > 0.5)
                {
                    if (_ZZZEyeDebug > 0.5 && _ZZZEyeDebug < 1.5) return input.eyeLookup;
                    baseSample = ZZZApplyEyeLookup(baseSample, input.eyeLookup);
                    if (_ZZZEyeDebug > 1.5) return baseSample;
                }
                float4 vertexTint = ZZZVertexTintCandidate(input.color);
                float3 albedo = baseSample.rgb * vertexTint.rgb;
                float alpha = baseSample.a * vertexTint.a;
                bool suppliedStandard = _ZZZStandardInputs > 0.5
                    && _ZZZStandardValueMode > 0.5 && _ZZZStandardValueMode < 1.5;
                if (!suppliedStandard && _SurfaceType > 0.5 && _SurfaceType < 1.5) clip(alpha - _Cutoff);

                if (_ZZZStandardInputs > 0.5 && _ZZZDebugView > 0.5)
                {
                    if (_ZZZDebugView < 1.5) return float4(albedo, 1);
                    if (_ZZZDebugView < 2.5) return float4(nativeNormalTS * 0.5 + 0.5, 1);
                    if (_ZZZDebugView < 3.5) return float4(normalWS * 0.5 + 0.5, 1);
                    float value = _ZZZDebugView < 4.5 ? ZZZStandardDiffuseBias(nativeLight) * 0.5 + 0.5
                        : _ZZZDebugView < 5.5 ? nativePacked.materialID
                        : _ZZZDebugView < 6.5 ? (float)nativePacked.region / 4.0
                        : _ZZZDebugView < 7.5 ? nativePacked.metallic
                        : _ZZZDebugView < 8.5 ? nativePacked.specularMask
                        : _ZZZDebugView < 9.5 ? nativePacked.transparency
                        : _ZZZDebugView < 10.5 ? nativePacked.smoothness : nativePacked.emissionMask;
                    return float4(value, value, value, 1);
                }

                if (_ZZZStandardInputs > 0.5 && _ZZZStandardValueMode > 0.5 && _ZZZStandardValueMode < 1.5)
                {
                    ZZZStandardFragmentBindings supplied = (ZZZStandardFragmentBindings)0;
                    supplied.diagnosticTintedAlbedo = diagnosticTintedAlbedo;
                    supplied.postOverlayMatcapAlbedo = baseSample.rgb;
                    // A complete post-effect color is a separate explicit input.
                    // The current pre-MatCap diffuse cannot qualify this group.
                    supplied.baseColorMissingInputs = 1u;
                    ZZZAssetBaseColorResult assetBase = (ZZZAssetBaseColorResult)0;
                    assetBase.color = diagnosticTintedAlbedo;
                    assetBase.originalDiffuseAlpha = 1.0;
                    if (_ZZZBaseColorSourceMode != 0.0)
                    {
                        float4 rawAssetDiffuse = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex,
                            nativeUVs.diffuse, _ZZZGlobalMipBias);
                        assetBase = ZZZReadAssetLocalBaseColor(rawAssetDiffuse, input.uv, true);
                        supplied.postOverlayMatcapAlbedo = assetBase.color;
                        supplied.baseColorMissingInputs = assetBase.missingInputs;
                    }
                    else if (_ZZZStandardPostColorAvailable > 0.5)
                    {
                        supplied.postOverlayMatcapAlbedo = SAMPLE_TEXTURE2D_BIAS(_ZZZStandardPostColorMap,
                            sampler_MainTex, nativeUVs.diffuse, _ZZZGlobalMipBias).rgb;
                        supplied.baseColorMissingInputs = 0u;
                    }
                    supplied.recoveredNormalWS = normalWS;
                    supplied.interpolatedGeometricNormal = input.normalWS;
                    supplied.positionWS = input.positionWS;
                    supplied.cameraPositionWS = GetCameraPositionWS();
                    supplied.packed = nativePacked;
                    supplied.diffuseBias = ZZZStandardDiffuseBias(nativeLight);
                    supplied.interpolatedControls = input.standardControls;
                    supplied.interpolatedAdditionalLight = input.suppliedAdditionalLight.xyz;
                    ZZZStandardSourceBindings standardSources = ZZZReadStandardSourceBindings();
                    // Asset-local Standard mode1 depends on the separately
                    // declared native MatCap-off state. Old complete-map base
                    // qualification cannot qualify that new upstream source.
                    if (ZZZAssetLocalBaseMode(_ZZZBaseColorSourceMode)
                        && (((uint)_ZZZMatCapQualifiedMask & 1u) == 0u))
                        standardSources.qualifiedMask &= ~32u;
                    bool assetMatCap = ZZZAssetLocalMatCapMode(_ZZZBaseColorSourceMode);
                    if ((_ZZZBaseColorSourceMode == 0.0 && _ZZZMatCapValueMode != 0.0) || assetMatCap)
                    {
                        ZZZMatCapFragmentBindings stageFragment;
                        stageFragment.diagnosticTintedAlbedo = diagnosticTintedAlbedo;
                        stageFragment.postOverlayAlbedo = diagnosticTintedAlbedo;
                        stageFragment.postOverlayMissingInputs = 1u;
                        if (assetMatCap)
                        {
                            stageFragment.postOverlayAlbedo = assetBase.color;
                            stageFragment.postOverlayMissingInputs = assetBase.missingInputs;
                        }
                        else if (_ZZZMatCapPostOverlayAvailable > 0.5)
                        {
                            stageFragment.postOverlayAlbedo = SAMPLE_TEXTURE2D_BIAS(_ZZZMatCapPostOverlayMap,
                                sampler_MainTex, nativeUVs.diffuse, _ZZZGlobalMipBias).rgb;
                            stageFragment.postOverlayMissingInputs = 0u;
                        }
                        stageFragment.materialRegion = nativePacked.region;
                        stageFragment.auxiliarySample = float3(nativePacked.transparency,
                            nativePacked.smoothness, nativePacked.emissionMask);
                        stageFragment.normalWS = normalWS;
                        stageFragment.rawUV0 = input.uv;
                        stageFragment.cameraPositionWS = GetCameraPositionWS();
                        stageFragment.positionWS = input.positionWS;
                        uint arrayWidth, arrayHeight, arrayDepth, arrayMipCount;
                        _ZZZMatCapArray.GetDimensions(0u, arrayWidth, arrayHeight, arrayDepth, arrayMipCount);
                        ZZZMatCapStageInputs stageInputs;
                        if (assetMatCap)
                        {
                            // SourceMode2 explicitly selects this evaluator;
                            // no synthetic post-map availability or second mode
                            // switch is required, and provided group1 is not ORed.
                            ZZZMatCapSourceBindings stageSources = ZZZReadMatCapSourceBindings(UNITY_MATRIX_V);
                            stageSources.valueMode = 1.0;
                            stageInputs = ZZZPackMatCapStageInputs(stageFragment, stageSources);
                        }
                        else stageInputs = ZZZReadMatCapStageInputs(stageFragment, UNITY_MATRIX_V);
                        ZZZMatCapBoundPreparation prepared = ZZZPrepareBoundMatCapStage(
                            stageInputs, ZZZReadMatCapStageTables(),
                            ZZZReadMatCapArrayBindings(arrayWidth, arrayHeight, arrayDepth, arrayMipCount));
                        float4 sampledMatCap = 0.0;
                        if (prepared.shouldSample != 0u)
                        {
                            // Native implicit LOD and this array's own sampler.
                            // No diffuse bias, fixed LOD or 2D substitution.
                            sampledMatCap = SAMPLE_TEXTURE2D_ARRAY(_ZZZMatCapArray, sampler_ZZZMatCapArray,
                                prepared.stage.uv, prepared.stage.layer);
                        }
                        ZZZMatCapStageResult stage = ZZZFinishBoundMatCapStage(prepared,
                            sampledMatCap, prepared.shouldSample);
                        ZZZMatCapStandardBaseBindings baseBindings = ZZZBindMatCapStageToStandardBase(stage,
                            standardSources.providedMask, standardSources.qualifiedMask);
                        standardSources.providedMask = baseBindings.providedMask;
                        standardSources.qualifiedMask = baseBindings.qualifiedMask;
                        supplied.baseColorMissingInputs = baseBindings.baseColorMissingInputs;
                        supplied.postOverlayMatcapAlbedo = stage.color;
                        if (_ZZZMatCapValueDebug > 0.5 && _ZZZMatCapValueDebug < 1.5)
                            return float4((float)stage.requiredMask, (float)stage.missingSupplied,
                                (float)stage.unqualifiedNative, (float)stage.invalidDomain);
                        if (_ZZZMatCapValueDebug > 1.5 && _ZZZMatCapValueDebug < 2.5)
                            return float4(stage.color, stage.effectiveTransparency);
                        if (_ZZZMatCapValueDebug > 2.5 && _ZZZMatCapValueDebug < 3.5)
                            return float4(stage.uv, stage.layer, stage.matcapMask);
                        if (_ZZZMatCapValueDebug > 3.5 && _ZZZMatCapValueDebug < 4.5)
                            return float4(stage.emissionMask, (float)stage.evaluatedSupplied,
                                (float)stage.sampleRequired, (float)stage.applied);
                        if (_ZZZMatCapValueDebug > 4.5 && _ZZZMatCapValueDebug < 5.5)
                            return sampledMatCap;
                        if (_ZZZMatCapValueDebug > 5.5)
                            return float4(prepared.stage.postOverlayAlbedo, (float)prepared.stage.ready);
                    }
                    if (_ZZZBaseColorValueDebug > 0.5 && _ZZZBaseColorValueDebug < 1.5)
                        return ZZZAssetBaseSourceStatus(assetBase, supplied.baseColorMissingInputs);
                    if (_ZZZBaseColorValueDebug > 1.5 && _ZZZBaseColorValueDebug < 2.5)
                        return float4(assetBase.color, assetBase.originalDiffuseAlpha);
                    if (_ZZZBaseColorValueDebug > 2.5)
                        return float4(supplied.postOverlayMatcapAlbedo, assetBase.originalDiffuseAlpha);
                    if (_ZZZStandardValueDebug > 1.5)
                    {
                        ZZZStandardRegionBindings selected = ZZZReadStandardRegionBindings(nativePacked.region);
                        if (_ZZZStandardValueDebug < 2.5) return float4(selected.shallow, 1);
                        if (_ZZZStandardValueDebug < 3.5) return float4(selected.specular, 1);
                        if (_ZZZStandardValueDebug < 4.5) return float4(selected.emission, 1);
                        return _OverrideColor;
                    }
                    ZZZApplyVertexAdditionalAvailability(input.fogAdditionalState.yzw, ZZZ_STANDARD_ADDITIONAL_AVAILABLE,
                        standardSources.providedMask, standardSources.qualifiedMask);
                    ZZZStandardBoundResult evaluated = ZZZEvaluateStandardBoundValues(supplied,
                        ZZZReadStandardRegionBindings(nativePacked.region), ZZZReadStandardSharedBindings(), standardSources);
                    bool hair = _ZZZStandardHairInputs > 0.5;
                    uint missingHead = hair && _ZZZStandardHairHeadProvided <= 0.5 ? 64u : 0u;
                    uint unqualifiedHead = hair && (_ZZZStandardHairHeadProvided <= 0.5 || _ZZZStandardHairHeadQualified <= 0.5) ? 64u : 0u;
                    if (_ZZZStandardValueDebug > 0.5)
                        return float4((float)(evaluated.missingSupplied | missingHead), (float)(evaluated.unqualifiedNative | unqualifiedHead),
                            missingHead == 0u ? (float)evaluated.evaluatedSupplied : 0.0, 1);
                    if (missingHead != 0u || evaluated.evaluatedSupplied == 0u) return float4(diagnosticTintedAlbedo, 1);
                    float3 hairView = GetCameraPositionWS() - input.positionWS;
                    hairView *= rsqrt(max(1.17549435e-38, dot(hairView, hairView)));
                    float outputAlpha = hair ? ZZZCalculateHairMatCapTransparency(nativePacked.transparency,
                        hairView, _ZZZStandardHairHead0.xyz, _ZZZStandardHairHead1.xyz) : 1.0;
                    return float4(evaluated.material.color, outputAlpha);
                }

                Light mainLight = GetMainLight(input.shadowCoord);
                // Controlled URP light diagnostics exercise the recovered local kernels.
                // They do not mark the native actor/global light producers available.
                if (_ZZZStandardInputs > 0.5 && _ZZZLightingDebug > 0.5)
                {
                    uint region = nativePacked.region;
                    float smoothness = ZZZSelectStandardRegionScalar(region,
                        float4(_AlbedoSmoothness, _AlbedoSmoothness2, _AlbedoSmoothness3, _AlbedoSmoothness4), _AlbedoSmoothness5);
                    float coordinate = ZZZStandardDiffuseCoordinate(ZZZStandardDiffuseBias(nativeLight),
                        ZZZStandardCorrectedNdotL(normalWS, mainLight.direction, input.standardControls.y));
                    ZZZStandardDiffuseRampWeights weights = ZZZStandardDiffuseRamp(coordinate, smoothness);
                    if (_ZZZLightingDebug < 1.5) return float4((coordinate / 6.0 + 0.5).xxx, 1);
                    if (_ZZZLightingDebug < 2.5) return float4(weights.lower.xyz, 1);
                    if (_ZZZLightingDebug < 3.5) return float4(weights.lower.w, weights.upper.xy, 1);
                    if (_ZZZLightingDebug < 4.5) return float4(weights.upper.zzz, 1);
                    float3 shallow = ZZZSelectStandardRegionColor(region, _ShallowColor.rgb, _ShallowColor2.rgb,
                        _ShallowColor3.rgb, _ShallowColor4.rgb, _ShallowColor5.rgb);
                    float3 shadow = ZZZSelectStandardRegionColor(region, _ShadowColor.rgb, _ShadowColor2.rgb,
                        _ShadowColor3.rgb, _ShadowColor4.rgb, _ShadowColor5.rgb);
                    if (_ZZZLightingDebug < 5.5) return float4(shallow, 1);
                    if (_ZZZLightingDebug < 6.5) return float4(shadow, 1);
                    float shape = ZZZSelectStandardRegionScalar(region, float4(_HighlightShape, _HighlightShape2, _HighlightShape3, _HighlightShape4), _HighlightShape5);
                    float softness = ZZZSelectStandardRegionScalar(region, float4(_ShapeSoftness, _ShapeSoftness2, _ShapeSoftness3, _ShapeSoftness4), _ShapeSoftness5);
                    float range = ZZZSelectStandardRegionScalar(region, float4(_SpecularRange, _SpecularRange2, _SpecularRange3, _SpecularRange4), _SpecularRange5);
                    float toon = ZZZSelectStandardRegionScalar(region, float4(_ToonSpecular, _ToonSpecular2, _ToonSpecular3, _ToonSpecular4), _ToonSpecular5);
                    float modelSize = ZZZSelectStandardRegionScalar(region, float4(_ModelSize, _ModelSize2, _ModelSize3, _ModelSize4), _ModelSize5);
                    float3 specularColor = ZZZSelectStandardRegionColor(region, _SpecularColor.rgb, _SpecularColor2.rgb,
                        _SpecularColor3.rgb, _SpecularColor4.rgb, _SpecularColor5.rgb);
                    ZZZStandardSpecularResult specular = ZZZStandardSpecular(albedo, nativePacked.metallic,
                        nativePacked.specularMask, nativePacked.smoothness, _Glossiness, normalWS,
                        GetWorldSpaceNormalizeViewDir(input.positionWS), mainLight.direction, coordinate,
                        shape, softness, range, toon, modelSize, _SpecIntensity, specularColor);
                    if (_ZZZLightingDebug < 7.5) return float4(specular.color, 1);
                    if (_ZZZLightingDebug < 8.5) return float4(specular.reflectance, 1);
                    return float4((float)baseColor.missingInputs, 0, 0, 1);
                }
                float ndotl = saturate(dot(normalWS, mainLight.direction));
                float shadowVisibility = lerp(1.0, mainLight.shadowAttenuation, saturate(_ReceiveShadow));
                float illumination = ndotl * shadowVisibility;
                float shadowBand = smoothstep(_ShadowThreshold - _BandSoftness, _ShadowThreshold + _BandSoftness, illumination);
                float litBand = smoothstep(_LightThreshold - _BandSoftness, _LightThreshold + _BandSoftness, illumination);
                float3 tone = lerp(_ShadowColor.rgb, _ShallowColor.rgb, shadowBand);
                tone = lerp(tone, _FrontColor.rgb, litBand);
                float3 ambient = SampleSH(normalWS) * _AmbientColor.rgb * _AmbientStrength;
                float3 color = albedo * (tone * mainLight.color * mainLight.distanceAttenuation + ambient);

                #if defined(_MATCAP_ON)
                    float3 normalVS = normalize(TransformWorldToViewDir(normalWS));
                    float2 matcapUV = normalVS.xy * 0.5 + 0.5;
                    float3 matcap = SAMPLE_TEXTURE2D(_MatCapMap, sampler_MatCapMap, matcapUV).rgb;
                    color = lerp(color, color * matcap, saturate(_MatCapStrength));
                #endif

                color = MixFog(color, (half)input.fogAdditionalState.x);
                if (_ZZZEyeInputs > 0.5) return float4(color * alpha, alpha);
                return half4(color, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; float2 uv3:TEXCOORD3; float4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float2 uv3:TEXCOORD1; float4 eyeLookup:TEXCOORD2; float4 color:COLOR; };
            float3 ApplyShadowBiasCandidate(float3 positionWS, float3 normalWS, float3 lightDirectionWS)
            {
                float invNdotL = 1.0 - saturate(dot(lightDirectionWS, normalWS));
                positionWS += lightDirectionWS * _ShadowBias.x;
                positionWS += normalWS * (_ShadowBias.y * invNdotL);
                return positionWS;
            }
            Varyings ShadowVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 lightDirectionWS = _LightDirection;
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    lightDirectionWS = normalize(_LightPosition - positionWS);
                #endif
                positionWS = ApplyShadowBiasCandidate(positionWS, normalWS, lightDirectionWS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionCS = ApplyShadowClamping(output.positionCS);
                output.uv = _ZZZStandardInputs > 0.5 || _ZZZFaceEyeInputs > 0.5 || _ZZZEyeInputs > 0.5 ? input.uv : TRANSFORM_TEX(input.uv, _MainTex);
                output.uv3 = input.uv3;
                output.color = input.color;
                output.eyeLookup = ZZZEyeLookupInVertex(input.color.r);
                return output;
            }
            half4 ShadowFragment(Varyings input, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                ZZZClipSurfaceCandidate(input.uv, input.uv3, IS_FRONT_VFACE(face, true, false), input.color, input.eyeLookup);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; float2 uv3:TEXCOORD3; float4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float2 uv3:TEXCOORD1; float4 eyeLookup:TEXCOORD2; float4 color:COLOR; };
            Varyings DepthVertex(Attributes input)
            {
                Varyings output; output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = _ZZZStandardInputs > 0.5 || _ZZZFaceEyeInputs > 0.5 || _ZZZEyeInputs > 0.5 ? input.uv : TRANSFORM_TEX(input.uv, _MainTex);
                output.uv3 = input.uv3;
                output.color = input.color;
                output.eyeLookup = ZZZEyeLookupInVertex(input.color.r);
                return output;
            }
            half4 DepthFragment(Varyings input, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                ZZZClipSurfaceCandidate(input.uv, input.uv3, IS_FRONT_VFACE(face, true, false), input.color, input.eyeLookup);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 tangentOS:TANGENT; float2 uv:TEXCOORD0; float2 uv3:TEXCOORD3; float4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; float2 uv:TEXCOORD1; float2 uv3:TEXCOORD2; float3 tangentWS:TEXCOORD3; float3 bitangentWS:TEXCOORD4; float4 eyeLookup:TEXCOORD5; float4 color:COLOR; };
            Varyings DepthNormalsVertex(Attributes input)
            {
                Varyings output; output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                output.tangentWS = normalize(TransformObjectToWorldDir(input.tangentOS.xyz));
                output.bitangentWS = cross(output.normalWS, output.tangentWS) * (input.tangentOS.w * GetOddNegativeScale());
                output.uv = _ZZZStandardInputs > 0.5 || _ZZZFaceEyeInputs > 0.5 || _ZZZEyeInputs > 0.5 ? input.uv : TRANSFORM_TEX(input.uv, _MainTex);
                output.uv3 = input.uv3;
                output.color = input.color;
                output.eyeLookup = ZZZEyeLookupInVertex(input.color.r);
                return output;
            }
            float4 DepthNormalsFragment(Varyings input, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                bool frontFace = IS_FRONT_VFACE(face, true, false);
                ZZZClipSurfaceCandidate(input.uv, input.uv3, frontFace, input.color, input.eyeLookup);
                float3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                if (_ZZZStandardInputs > 0.5)
                {
                    ZZZStandardUVs nativeUVs = ZZZSelectStandardUVs(input.uv, input.uv3, frontFace,
                        _DoubleSided, _SymmetryUV);
                    float3 normalTS = ZZZDecodeStandardNormalTS(
                        SAMPLE_TEXTURE2D_BIAS(_LightTex, sampler_MainTex, nativeUVs.data, _ZZZGlobalMipBias).rgb,
                        _BumpScale, frontFace);
                    normalWS = ZZZStandardNormalToWorld(normalTS, input.normalWS, input.tangentWS, input.bitangentWS);
                }
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                    return half4(packedNormalWS, 0.0);
                #else
                    return float4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
