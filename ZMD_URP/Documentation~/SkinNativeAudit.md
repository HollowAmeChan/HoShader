# Native Skin material equation audit

Updated 2026-11-14. This note records the independently expressed material-local subset in `Runtime/Shaders/EndfieldSkin.hlsl`. Recovery, implementation, offline compilation, GPU validation and final visual parity remain separate states. This module alone does not establish final game parity.

## Evidence and precedence

The authority is build `20261016_66da2b09`, with recovered symbolized pixel programs under:

`D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/SymbolHLSL/`

| Program | Relevant source lines | Cross-check |
| --- | --- | --- |
| `M_actor_endminf_face_01.pixel.symbols.hlsl` | 344–367: base and emotion; 381–399: CMM and reference frame; 712–722: rim/specular mask; 852–864: diffuse/F0/roughness; 879–882: shadow input; 986–1029: native half-vector/NDF/highlight/composition | `HGRP_CharacterNPR_Skin_Fix.shader` 234–315, 506–530, 687–701 |
| `M_actor_endminf_body_01.pixel.symbols.hlsl` | 682–687: body rim; 1091–1103: diffuse/F0/roughness; 1112–1126: light/shadow input; 1186–1209: native half-vector/NDF | `HGRP_CharacterNPR_Skin_Fix.shader` 280–327, 506–530 |

The comparison shader is at `D:/Unity_Fork/解包/FractalMiner_tmp/Assets/Project/EndField/HGRP/HGRP_CharacterNPR_Skin_Fix.shader`. It helps explain the material equations but does not override the current original program. In particular, its `3V + L + 2*cameraModified` half-vector is only the `castShadow = 1` case of the current release equation.

The target original body has `_Smoothness=.258`, `_Specular=.454`; face has `.5` and `1`. Both have `_Metallic=0`, `_SkinRimOffScale=.7`, `_FaceRimOffScale=1`, `_SDFRimColor=(.7607843,.5529412,.45490196,1)`. The face has `_EmotionIndex=0`, `_EmotionBlend=0`, `_HighlightMapVector=(.03,0,0,0)` and the `_EMOTION_MAP`/`_HIGHLIGHT_MAP` keywords. The body does not have either face keyword. Both serialize `_SkinRimOff=1`, but that field does not bypass rim tint in these actual selected pixel programs; it must not be interpreted as an active toggle merely from its name.

## Implemented equations

### CMM and albedo rim

The original `_SDFMask` is the face CMM input. Its channels have distinct roles:

The release face samples it with `SampleBias(s_linear_clamp_sampler, uv, _GlobalMipBias)` at pixel-program line 381. Native Skin therefore uses one implicit-derivative, linear-clamp sample, shared by `s.skinCmm` and the SDF/geometric blend's CMM.G. It must not use a fixed LOD 0 or inherit the resource's Repeat wrap mode. The original CMM resource is linear BC7, 256×256, bilinear, with nine mip levels; its serialized texture `mipMapBias=0` is a separate resource setting and does not establish the runtime global bias.

The original `_GlobalMipBias` symbol maps to `ShaderVariablesGlobal_raw[26].x`. A reliable original runtime value/default has not been recovered from the material/resource sidecars. The current adapter uses URP's `SAMPLE_TEXTURE2D`, whose `Core.hlsl` already applies the URP `_GlobalMipBias.x` on supported platforms; no second bias is added. This identifies the active producer and keeps implicit mip selection, but does **not** claim the URP value equals the game's missing global constant. Recovering/publishing that original frame-global value remains an integration gap.

The local native path now preserves original BC/RGBA payloads and complete authored mip chains, rather than regenerating them from decoded PNGs. All 39 textures/324 mips pass byte/hash/format/sRGB verification, including independent-process reload as detailed below. PNGs remain inspection copies; an explicitly used PNG fallback does not inherit that result. Exact content preservation is verified for this local build, while actual runtime mip selection and a minification/sampler-boundary image comparison remain separate from the constant-CMM fixtures.

| Channel | Implemented material-local use | Other original consumers |
| --- | --- | --- |
| R | Multiplies the original albedo-rim amount | Weather and runtime skin terms also consume related masks; a generic arbitrary SSS term is not equivalent |
| G | Blends the rim camera gate toward one and multiplies `_Specular` before dielectric F0 | Blends SDF and geometric shading, plus other controller-dependent terms |
| B | Blends `_FaceRimOffScale` toward `_SkinRimOffScale` | Controller-dependent face attenuation also uses B |
| A | No independent material-local additive rim is inferred | Used by the CP8/9 face skin-specular branch; that runtime branch is not supplied by this module |

Let `cv` be camera-backward projected into the original reference X/Z columns and normalized in XZ. For the face:

```text
cameraGate = saturate(cv.z + .5)
rimModifier = lerp(cameraGate, 1, CMM.G) * CMM.R
rimOffScale = lerp(FaceRimOffScale, SkinRimOffScale, CMM.B)
specularScale = Specular * CMM.G
```

For the body, `rimModifier=1`, `rimOffScale=SkinRimOffScale`, and `specularScale=Specular`. Both paths use:

```text
rim = saturate((1 - (.85*saturate(N·V) + .15)) * rimModifier * rimOffScale)
rimAlbedo = albedo * lerp(1, SDFRimColor.rgb, rim)
oneMinusReflectivity = .96 * (1 - metallic)
diffuseColor = rimAlbedo * oneMinusReflectivity
specularF0 = lerp(.04 * specularScale, rimAlbedo, metallic)
```

This is an albedo tint shared by native bright and dark composition, not an added screen-space rim or an emission stripe. The native dielectric factor is `.04`, the diffuse energy factor is `.96`, and the original F0 does not include a generic `_SpecColor` multiplier.

The original LUT input is the post-Emotion albedo **before** this rim tint. `s.shadowLutAlbedo` retains that value even when the diffuse surface uses `rimAlbedo`. The shadow branch therefore keeps the same LUT index when `_SDFRimColor` changes; a bright branch can still visibly apply that tint. The GPU regression exercises the real diffuse accumulator rather than the direct LUT debug view.

### Normal reconstruction boundary

The selected original body program samples `_BumpMap` and reconstructs tangent XY as `(R*A,G)*2-1`. It computes Z from the unscaled XY, then scales only XY by `_BumpScale` before the tangent-to-world normalization. This decode and order are implemented in `EndfieldNormalTS`. Current native assets preserve the source BC5 linear channels directly; a Normal Map importer must not swizzle a decoded-PNG fallback. Native body BC5 supplies implicit alpha one (the older decoded PNG has alpha 255), so the target texture alone cannot detect accidentally omitting R×A; the nonflat RGBAFloat fixture below now verifies that factor independently.

The selected face program does not fetch `_BumpMap`; it starts from the source mesh normal. Its material has an empty normal slot and no `_NORMALMAP` keyword. `EndfieldOriginalMaterials.Apply` sets `_BumpScale=0` for either absent normal keyword or empty slot; native `EndfieldNormalTS` then returns `(0,0,1)` before its sampled RGBA affects reconstruction. Thus the imported face's texture default is explicitly neutralized, rather than an identified product defect. The source DTO's `_BumpScale=1` is intentionally overridden by that keyword/slot contract. The latest recorded run verifies a fresh actual DTO import on independently tilted geometry, along with nonflat body alpha/scale and zero-scale fixtures. It does not establish all animated TBN or game-image behavior.

### Native NDF and shadow-dependent half-vector

`castShadow` is explicit because it is not a material constant. The original value is:

```text
directionalShadow = 1 + DirectionalShadowParams.x * (ScreenSpaceShadowMask.R - 1)
a = lerp(directionalShadow, 1, CharacterParams1.z)
cameraModified = normalize(cameraBackward.x, lerp(.5, adjustedLight.y, a), cameraBackward.z)
H = normalize(V*(a+2) + adjustedLight*a + 2*cameraModified)
alpha = max((1-Smoothness)^2, .0078125)
alphaSq = alpha^2
denom = ((N·H)*alphaSq - N·H)*(N·H) + 1
D = alphaSq / denom^2
lobe = clamp(D*.5/(2*saturate(N·V) + alpha + .0001) - 2^-14, 0, 20)
nativeSpecular = specularF0 * lobe
```

The release conditional `denom^2 != alphaSq ? alphaSq/denom^2 : 1` is retained. Intermediate calculations are `float`, including the near-mirror denominator. Perceptual roughness must reach zero before the native `.0078125` alpha floor; a preceding generic `.05` roughness clamp changes the original.

There is no generic Schlick Fresnel, PI division, NdotL multiplier or Smith visibility factor added to this lobe. The original light/ambient composition and `CharacterParams13.w` multiply it outside the material equation. URP visibility/radiance may be used by a documented adapter, but its output is not evidence that the unavailable original runtime values were recovered.

### Highlight

The full source is a view-shifted RGB texture sample:

```text
offset = (dot(V, referenceX), dot(V, referenceY)) * HighlightMapVector.xy
highlight = HighlightMap(uv + offset).rgb
```

The implementation uses the existing `_FaceLipMap` slot as the original `_HighlightMap` consumer and reuses `sampler_BaseMap`, matching the source repeat sampler without adding another sampler register. Both X and Y offsets and all three RGB channels are retained. It is gated by the real `_HIGHLIGHT_MAP` keyword. There is no invented front-facing smoothstep, normal/half-vector power, color tint or lip-only red-channel mask. The original outer ambient/diffuse radiance factor remains the caller's responsibility.

The material-local Highlight sample enters the main-light accumulator only. The additional-light paths pass `allowSkinHighlight=false`, including both additional loops; adding a point light must not add another copy of this sample. The current outer factor is explicitly a URP RD-alpha/radiance adapter, not a reconstruction of unavailable original CP/IV illumination.

### Emotion

The real `_EMOTION_MAP` keyword gates a 2x2 atlas. For original indices 0, 1, 2, 3 the cell offsets are `(0,0)`, `(.5,0)`, `(0,.5)`, `(.5,.5)`, respectively. Source signed fractional behavior is retained rather than clamping/remapping indices:

```text
halfIndex = EmotionIndex*.5
atlasUV = uv*.5 + (signedFrac(halfIndex), floor(halfIndex)*.5)
emotion = EmotionMap(atlasUV)
albedo = lerp(BaseMap.rgb*BaseColor.rgb, emotion.rgb, emotion.a*EmotionBlend)
```

Atlas RGB replaces the already tinted base RGB; BaseColor must not multiply it again. BaseMap alpha remains the original alpha/occlusion input. The recovered face currently has EmotionBlend zero, so a static target preview alone cannot validate nonzero atlas composition or runtime expression control.

## Integration contract

Include `EndfieldSkin.hlsl` after `EndfieldSurface` is defined. It requires `_SDFRimColor`, `_SkinRimOffScale`, `_FaceRimOffScale`, `_HighlightMapVector`, `_EmotionIndex`, `_EmotionBlend`, `_EmotionMap`, `_FaceLipMap` and `sampler_BaseMap` to be declared in the shared input file. Keep native `_EMOTION_MAP` and `_HIGHLIGHT_MAP` variants.

| Entry | Contract |
| --- | --- |
| `EndfieldNativeSkinCmm(uv)` | One implicit-mip linear-clamp sample shared by all native face CMM consumers; current mip-bias producer is the documented URP adapter |
| `EndfieldNativeSkinEmotionAlbedo(uv, baseAlbedo)` | Call after base RGB is multiplied by BaseColor and before LUT/rim evaluation; do not change BaseMap alpha |
| `EndfieldNativeSkinCameraForwardXZ(cameraBackward, referenceX, referenceZ)` | Returns original normalized XZ camera-forward coordinate; preserve source column lengths and handedness |
| `EndfieldNativeSkinMaterial(s, cmm, isFace, cameraForwardXZ)` | Returns rimAlbedo, native diffuseColor, F0, energy factor and rim amount; do not apply metallic/diffuse energy twice |
| `EndfieldNativeSkinNdf(s, adjustedLight, cameraBackward, castShadow)` | Returns the native capped lobe with an explicit runtime shadow argument |
| `EndfieldNativeSkinSpecular(s, material, adjustedLight, cameraBackward, castShadow)` | Returns native F0 times lobe; original CP13.w/ambient-radiance factor remains outside |
| `EndfieldNativeSkinHighlight(uv, V, referenceX, referenceY)` | Returns keyword-gated shifted RGB sample, without arbitrary attenuation |

In the original skinned path the reference columns come from `_VertexSkinMatrices`, selected through the draw's skinning-palette reference. They must not be guessed from an FBX head, rootBone or bones[0]. An object-column fallback is an explicit adapter, not verified identification of that native reference. The animated head basis used for the separate SDF adapter is not silently reused here.

The module does not implement or guess CharacterParams0/1/3/4/5/6/7/8/9/11/12/13/14/15/16 values, IV/irradiance volumes, exposure, original screen masks, shadow/depth draw chains, weather, CP8/9 skin-specular, CP14/15 secondary-specular, runtime emotion indexing, original light overrides, or full native ambient/diffuse composition. Source equations exist for many of these terms; their integration still requires real producer data. The normal/default-resource and original-mip limitations above and the unidentified palette frame remain explicit.

## Offline module validation

- Standalone DXC `ps_6_0` compilation succeeded for all four `_EMOTION_MAP`/`_HIGHLIGHT_MAP` keyword combinations. The harness invokes every entry and uses a minimal surface/input contract; it is not a Unity pass or target-platform variant validation.
- A deterministic 20,000-sample CPU algebra audit independently rearranged the recovered SSA and module equations in float64. Maximum error: camera XZ `3.33e-16`, rim amount `3.33e-16`, rim albedo `2.78e-16`, diffuse `2.22e-16`, F0 `3.33e-16`, NDF `4.76e-13`. This checks the equation rewrite, not shader execution or image parity.
- Sanity values: body grazing rim at scale `.5` is `.425`; CMM.R zero suppresses face albedo rim; face CMM.G `.25` with Specular `.5` and metallic zero produces dielectric F0 `.005`; metallic `.2` gives diffuse factor `.768`; emotion base `(.1,.2,.3)`, atlas `(.8,.5,.4)`, alpha `.5`, blend `.2` gives `(.17,.23,.31)`.
- Exactly-zero reference-XZ and half-vector inputs have a finite guard. These degenerate inputs are undefined in portions of the original program; the guard does not establish a recovered native fallback.
- These offline checks do not establish Unity execution or final image parity. The later controlled GPU run separately verifies local normal/default behavior and equations below; real rig animation, original runtime inputs and same-frame game comparison remain separate acceptance gates.

The isolated offline harness and CPU script are at `D:/ZMD_unpack/tmp/endfield_skin_native_check/`, outside the Unity-scanned UPM tree.

## Recorded controlled GPU validation, 2026-11-14

The parent agent ran the updated isolated `EndfieldMaterialChecks` harness once on Unity 6000.3.15f1, Direct3D 11, NVIDIA GeForce RTX 4060, Linear color space, with zero custom renderer features. The latest report is `Tests~/ZMD_URP/UnityProject/TestResults/MaterialChecks/material-checks.json` (11:36:44 local). It passes 476 assertions across 122 captures: **244 before/after keyword-property state invariants, 122 finite-pixel checks, and 110 other functional/numeric/render-state/compiler checks**. This is not 476 independent material equations. All 122 observations have exactly one render request and no warm-up/retry. Skin contributes 43 captures and 41 named functional/numeric/import assertions: 39 Native Skin checks and two Original Face checks.

| Controlled Skin evidence | Recorded result | Scope |
| --- | --- | --- |
| Body aligned/oblique NDF and native dielectric F0 | Maximum RGB errors `2.46e-7` / `1.60e-7` | Independent scalar release equation under fixture light/camera |
| Shadow-dependent half-vector at `a=.4` | RGB error `6.15e-8` | Native half-vector plus the explicitly declared URP outer factor |
| Zero perceptual roughness/cap, `.96` diffuse and one metallic factor | Finite and absolute errors at most `2.98e-8` | Does not validate full game environment energy |
| Face CMM G/F0, R rim gate, B scale and camera gate | Absolute errors at most `1.23e-7` | Constant CMMs do not test actual runtime mip selection/minification |
| Emotion keyword off, all four atlas cells and blend zero | Absolute errors at most `2.98e-8` | Material-local UV and composition, not runtime expression controller |
| Highlight full RGB, X/Y/XY offsets and keyword off | Maximum lookup RGB error `8.87e-4`; keyword-off output zero | Explicit reference columns retain scale; the original palette identity is not recovered |
| Highlight RD-alpha outer-factor fixture | RGB error `3.89e-4` for declared factor `.574` | Current URP adapter, not original CP validation |
| Actual shadow accumulator uses post-Emotion/pre-rim LUT index | 80a and 80b both RGB `(.54314518,.60883063,.74263012)`; white→red rim difference zero; absolute LUT error `5.20e-5` | Nonconstant 32-cube identity strip verifies the integration, not a constant lookup |
| Active-rim positive control | 80c RGB `(.2688,.19872,.30912)`; error `2.98e-8` | Confirms preceding LUT invariance was not caused by a disabled rim |
| Additional Highlight in PerVertex / PerPixel / Forward+ | Each native diffuse control gains `.65496284` luminance from the point light; Highlight remains exactly `(.25,.5,.75)` with point off/on, difference and absolute errors zero | Confirms active additional lighting without repeating the main-light sample |

The state trace also isolates the prior harness defect. In captures 44/47/81/87, the source starts with its intended keyword absent and Toggle scalar one; `new Material(source)` produces a snapshot with that Toggle keyword enabled while leaving the source unchanged. The corrected harness aligns scalars only for compilation, restores the intended scalar-one/keyword-off state, and records it unchanged through the first draw. Corresponding on probes use the expected real keyword. No product-shader change or second draw is used to hide the earlier failure. The 198-check/104-capture failed report, PNGs and exact old harness source remain at `Tests~/ZMD_URP/Research/MaterialChecksArchive/20261114-snapshot-compilepass-first-failure/`.

Material mapping/instantiation and texture preservation are separate evidence. The 11:39 scene audit retains 14 material rows with zero missing fields and no unmatched requests: nine original-input instances, two not instantiated, two retained overlays with disabled renderers and one disabled unsupported VFX renderer. All 39 texture rows use original GPU payloads, including the formerly unavailable eyeshadow BC7 payload. The latest Face normal fixture actually binds native BC7 sRGB BaseMap/Emotion assets and a BC7 linear Highlight asset. The face's `_HIGHLIGHT_MAP` `partial` classification describes a keyword/runtime boundary; texture, XY vector, RGB sample, `_SDFRimColor` and Emotion consumers are implemented. Neither texture coverage nor local fixture success supplies full CP/IV/palette/feature producers or same-frame game image parity.

## Absolute normal regressions, GPU verified

The following three independent first-draw fixtures are now included in the passing 476-assertion/122-capture report. Their references and `.001` threshold were fixed before that GPU run; no threshold adjustment or second draw was used.

| Capture | Source/fixture | Independent absolute expectation | Recorded result |
| --- | --- | --- | --- |
| `98-skin-native-body-normal-alpha-and-scale` | Linear RGBAFloat `(.875,.25,.125,.75)`, `_BumpScale=.5`, known tangent `+X`, bitangent `+Y`, geometry `-Z`; source body PS 319–324, 338–346 | Raw XY=`(5/16,-1/2)`, unscaled Z=`sqrt(167)/16`; after XY scaling/normalization, WS=`(5,-8,-sqrt(668))/sqrt(757)`. Encoded float64 RGB=`(.5908640455231018,.3546175271630372,.0303111010221920)` | GPU RGB `(.5908640623,.3546175361,.0303110778)`, max error `2.235e-8` |
| `99-skin-native-body-normal-zero-scale` | Same nonflat texture, change only `_BumpScale` to zero | WS=`(0,0,-1)`, encoded `(.5,.5,0)`; additionally require visible difference from capture 98 so the mapped normal is proven active | Exact RGB `(.5,.5,0)`, error `0`; active-normal difference check passes |
| `100-skin-native-original-face-empty-normal-import` | Fresh `Apply` of actual `M_actor_endminf_face_01` DTO; assert absent `_NORMALMAP`, source/target empty BumpMap, importer-produced `_BumpScale=0`, RawRG/native Face. Mesh has independently tilted geometry `(3/5,0,-4/5)` | Encoded `(.8,.5,.1)`. The fixture never manually sets imported BumpScale; its import audit is isolated under `MaterialChecks/OriginalFaceNormalImport/` | Source BumpScale `1`→imported `0`, all import-state checks pass; GPU error `7.45e-9` |

The RGB threshold is `.001`, chosen before the GPU run: two worst-case binary16 ULP in encoded-normal channels near `.5..1` equal `.0009765625`, with the remainder allowing float32/readback rounding. Measurements use the Float render target directly, without PNG quantization. Omitting R×A moves the first fixture's expected RGB by `.20913595`; reconstructing Z after XY scale moves it by `.02038247`, both far outside tolerance. Expected world vectors and encoded RGB are computed in float64 from the closed form and stored in `normalReferences`; each capture also records BumpScale/encoding/family and its BumpMap binding. No shader change, warm-up render, retry or discarded first draw is part of these fixtures.

## Original texture-content preservation, independently verified

`EndfieldOriginalTexturePayloads.cs` imports the original GPU bytes with `LoadRawTextureData`, then `Apply(false,false)` without mip regeneration or recompression. The source manifest `unity_texture_payloads.json` and `TestResults/TexturePayloads/original-texture-payload-import.json` record **39 textures, 324 authored mips and 56,188,400 bytes**, with BC5×4, BC7×28 and RGBA32×7. Payload and per-mip hashes, sizes, native format, sRGB and mip count all match. `T_actor_common_eyeshadow_02_M`, previously absent only from PNG export, is recovered as BC7 with six mips/1,392 bytes and SHA-256 `90F826DF7FFBDC640DBB7FD625E2AD49047275B7438B8CE2909193F457A58B99`.

The first Unity process records `ZMD_NATIVE_TEXTURES count=39 authoredMips=324` in `UnityProject/texture-payload-prepare.log`. A separate second process reloads the saved `.asset` files and records `ZMD_NATIVE_TEXTURE_SAVED_VERIFY PASS count=39` in `UnityProject/texture-payload-saved.log`; it checks raw payload SHA/size, dimensions, format, sRGB and mip count after reload. This verifies persistence of the complete original texture content in the local Unity path. PNGs are inspection copies there, not the shading source. The optional PNG-only fallback remains explicitly lower fidelity.

This closes the byte-preservation/import gap for this build and platform. It does not identify the original global mip bias, skinning-palette association, dynamic TBN, CP/IV lighting, screen/depth producers or same-frame game-image sampling and composition.
