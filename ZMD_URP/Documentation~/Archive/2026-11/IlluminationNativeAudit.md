# Native character illumination cut points

`Runtime/Shaders/EndfieldIllumination.hlsl` independently expresses the selected build-2026 material programs' base/direct illumination, ambient/tint composition, specular radiance factor and Face SDF/ramp arithmetic. It is a standalone arithmetic include. It does not bind globals, sample textures, replace the URP adapter by itself, recover a live frame, or claim final material parity.

The current female Endministrator source hierarchy resolves `ShadowTintControl=1` (CustomTint). In this branch the selected programs **bypass IV/VisibilitySH sampling** and consume CP2/CP3 plus the explicit environment/exposure factor. Missing IV resources therefore do not prevent this branch from being evaluated faithfully. The actor-specific layered evidence is `D:/ZMD_unpack/work/cp_palette_recovery/endmin_overview_source_profile.json` / `.md`; the earlier global-only CharInfo candidates are not female Endministrator final values. Source/provisional/unresolved labels in that DTO must survive publication. Camera-follow CP11.xyz still depends on the final camera state.

## Authority and exact cut points

All source line references below refer to `D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/SymbolHLSL/`, rather than the older community Fix shader. CP names are established by the matching symbols sidecars; CPU publisher meanings are independently established by `D:/ZMD_unpack/work/cp_palette_recovery/character_params_current_publisher.json` / `.md` and current GameAssembly SHA-256 `66DA2B09485A86875DE1165F16847CB98446C90CD6D42637496DB59A20141BDD`.

| Material program | Source sections used | Preserved distinction |
| --- | --- | --- |
| `M_actor_endminf_body_01.pixel.symbols.hlsl` | 360, 377–681; 1112–1185; 1207–1209 | CP3/CP4 skin tint/color; original BaseMap.A and screen.G gate; no view-RD alpha in this base composition |
| `M_actor_endminf_cloth_01.pixel.symbols.hlsl` | 1096–1175; 1208–1211 | CP2/CP5; P.B and screen.G; view-RD alpha participates in fallback/lift/specular gate |
| `M_actor_endminf_hair_01.pixel.symbols.hlsl` | 355–359; 1187–1269; 1321–1357 | CP2/CP5; P.B, not BaseMap.A; native Line modifies the radiance-weighted diffuse before native specular is added |
| `M_actor_endminf_face_01.pixel.symbols.hlsl` | 393–421; 706–710; 872–885; 934–985; 1026–1029 | CP3/CP4; CMM.B/CMM.G plus palette-camera gate modify screen.G; CMM.G separately modifies shadow lift; Highlight is outside CP13.w |
| `M_actor_endminf_iris_01.pixel.symbols.hlsl` | 391, 407–710; 726–806; 817–820; 856–858 | CP2/CP5; no P/Base/screen.G AO gate; fallback has no generic 1.2 saturation; MatCap is outside CP13.w; CP13.xyz adds authored eye terms |
| `M_actor_endminf_brow_01.pixel.symbols.hlsl` | 355–359; 679–685; 751–753 | CP2/CP5 and Eye gates, but ShadowLUT and generic 1.2 fallback saturation remain; this is not the Iris variant |

The retained `directionalColor` and `directionalCustomData2` inputs have no consumer in these selected base/direct sections. The selected section reads **DirectionalLightCustomData1.rgb/w**. Multiplying `DirectionalLightColor` into the result would introduce an unsupported second light color. CP0.x is retained in the full CP struct but has no consumer in these selected pixel-section cut points. CP8/9, CP14/15 and the remaining CP16 rim/reflection operations are separate consumers and are not silently treated as implemented by the existence of their struct members.

## API and input ownership

| Type | Fields and contract |
| --- | --- |
| `EndfieldCharacterParams` | `float4 cp0` through `cp16`, exactly one original published vector per slot; no constructor or scene defaults are supplied |
| `EndfieldIlluminationScene` | Original with-light `directionalDirection`; retained `directionalColor`; `directionalCustomData1/2`; `environmentGlobalParams0`; `exposureWithMiscParams`; `directionalShadowStrength` |
| `EndfieldIlluminationEnvironment` | `shadowTint`, `intensity`. Auto input is the original resolved IV/VisibilitySH result after environment/exposure.x scaling, not raw SH and not a substitute `SampleSH(normal)` color |
| `EndfieldIlluminationMainLight` | Resolved toward-light `direction`, selected `color`, selected scalar `intensity` |
| `EndfieldIlluminationMaterial` | `diffuseColor`, `shadowColor`, `ramp` (original RGBA RD sample). Both colors already include native diffuse energy exactly once: Skin/Cloth/Eye `.96*(1-metallic)`, Hair `.96`. Eye source lines 712–718 explicitly retain this energy even though Eye has no generic GGX specular. `shadowColor` is before CP0.z |
| `EndfieldIlluminationGates` | `direct`, `fallback`, `lift`; use the appropriate family constructor rather than filling a generic AO approximation |
| `EndfieldIlluminationResult` | `radiance`, `diffuseColor`, `diffuse`, `specularRadiance`, `specularAmbientFactor` |
| `EndfieldIlluminationFaceRamp` | `rampU`, native SDF/CMM-mixed `diffuseNormal`, `lightFrontXZ`, `wrappedFront`, `sdfSigned`, `geometrySigned`; reference columns are original palette columns, not an inferred orthonormal head frame |

Call sequence:

```hlsl
bool skinFamily = isBody || isFace;
EndfieldIlluminationMainLight light =
    EndfieldResolveIlluminationMainLight(cp, scene, skinFamily);
EndfieldIlluminationEnvironment environment =
    EndfieldResolveIlluminationEnvironment(cp, scene, resolvedAutoIV, skinFamily);
float castShadow = EndfieldResolveIlluminationCastShadow(cp, scene, screenR);
// Select BodyGates / ClothHairGates / FaceGates / EyeGates explicitly.
EndfieldIlluminationResult illumination = EndfieldEvaluateIllumination(
    cp, environment, light, originalProbeDirection, castShadow,
    nativeMaterial, familyGates, isIrisVariant);
```

`resolvedAutoIV` is read only when `CP1.y < .5`. CustomTint uses `(skin ? CP3.rgb : CP2.rgb)` and `lerp(EnvironmentGlobalParams0.x,1,CP12.w)*ExposureWithMiscParams.x`. CP2/CP3 already hold CPU `AutoTintColor` output; do not apply HSV normalization again. No missing auto-IV data is read in CustomTint mode.

Main direction is `lerp(-DirectionalLightDirection,CP11.xyz,CP1.w)`, without an added normalization. Main RGB is `lerp(DirectionalLightCustomData1.rgb,skin ? CP4.rgb : CP5.rgb,CP12.y)`. Scalar intensity is `lerp(DirectionalLightCustomData1.w,CP5.w,CP12.w)`. The custom-color override switch and ignore-scene-env switch are different inputs. Cast shadow is first `1+DirectionalShadowStrength*(screenR-1)`, then interpolated toward one by CP1.z; it is not multiplied by the local screen.G gate.

`EndfieldIlluminationHorizontalNormal` preserves source y=`2^-14` before normalization. Face probe direction instead normalizes the CMM.G interpolation between the original palette-origin radial direction and that horizontal geometric normal. `EndfieldIlluminationFaceProbeDirection` requires that radial direction explicitly; it does not infer a head, rootBone, object origin or substitute reference frame.

## Shared composition with family-specific gates

Let `a` be `gates.direct`, `f` be `gates.fallback`, `l` be `gates.lift`, `s` be cast shadow, `e` be environment intensity, `t` be resolved shadow tint, `C`/`I` be main color/intensity, and `Y()` use the exact source luminance vector `(.2126729041,.7151522040,.0721750036)`.

The ambient scalar is `A=saturate(dot(probeDirection,CP6.xyz)+CP7.x)*CP7.y+CP7.z`. Tinting produces `T=A*lerp(t,1,a*CP1.y)`. The shadow radiance is `lerp(min(e*.3500000238418579+.6499999761581421,1.5),clamp(e,1.25,1.75),CP1.x)*T*CP0.w`. The lit radiance is `(T*clamp(e,0,1.5)*lerp(1,C,CP12.y)+lerp(Y(C*I),C*I,a))*CP0.y`. Final radiance interpolates shadow→lit using `s`. These ambient and direct terms are already combined; adding an extra URP SH term would change the source model.

Material composition separately starts with `S=shadowColor*CP0.z`; deep shadow is `saturation(S*.65,1.2)`, then lifted toward `S` by `l` and toward native `diffuseColor` by `a`. RD chroma is `max(RD.rgb)-min(RD.rgb)` and multiplies the color by `lerp(1,RD.rgb,chroma)`; its luma recovery is clamped to `[0,1.5]`, with denominator floor `.001`. The cast-shadow fallback interpolates `S` toward the `1.2`-saturated native diffuse by `f`, except that **Iris** uses native diffuse without that saturation. Brow retains the saturation. Cast shadow then selects fallback versus the RD-corrected color. `result.diffuse` is this color multiplied by the resolved radiance. The final `EndfieldEvaluateIllumination` argument is `irisVariant`, not a general Eye-family flag; Brow must pass `false`.

| Family gate constructor | `a` | `f` | `l` |
| --- | --- | --- | --- |
| `BodyGates(BaseMap.A,screenG,RD.a)` | `min(RD.a,min(BaseMap.A,screenG))` | `BaseMap.A*screenG` | `saturate(f+RD.a)` |
| `ClothHairGates(P.B,screenG,RD.a,viewRD.a)` | `min(RD.a,min(P.B,screenG))` | `viewRD.a*P.B*screenG` | `saturate(f+RD.a)` |
| `FaceGates(materialAO,screenG,RD.a,CMM,cameraForwardXZ)` | `min(RD.a,min(AO,localShadow))` | `AO*localShadow` | `saturate(AO*lerp(1,localShadow,CMM.G)+RD.a)` |
| `EyeGates(RD.a,viewRD.a)` | `min(RD.a,1)` | `viewRD.a` | `saturate(RD.a+viewRD.a)` |

For Face, `q=saturate((cameraForwardXZ-.75)*-2)` and `cameraGate=q*q*(3-2*q)`. `localShadow=lerp(1,screenG,max(CMM.B*cameraGate,CMM.G))`. **CMM.B is the source `_517`; CMM.A is not used by this gate.** The camera projection has the same palette-identity boundary as the Skin reference frame.

Specular's ambient gate is `g=lerp(f,a,s)`, with factor `lerp(CP0.z,1,g)*(g*.5+.5)`. `specularRadiance` includes this factor and resolved radiance, but **does not include CP13.w**. Native Body/Face/Cloth/Hair specular uses `CP13.w`; Face Highlight and Eye MatCap use the unscaled specular radiance. Hair Line acts on `result.diffuse`, before adding native specular. `EndfieldIlluminationEyeAdditive` implements the separate `(baseAlbedo*CP13.x+authoredHighlight*CP13.y+authoredScattering*CP13.z)*premultiply` term; those inputs already include the eye's material mask/color.

`EndfieldIlluminationBodyRampU` implements the selected Body's unwrapped normal/light coordinate plus CP11.w×CP12.x. `EndfieldIlluminationClothHairRampU` implements the original camera-wrap increment, camera elevation fade, CP12.x wrap suppression and range bias. It uses the original negative dot of horizontal light and camera-backward directions. It does not use an invented material wrap multiplier. Eye's authored planar-normal coordinate remains an explicit upstream RD sample producer. `EndfieldApplyIlluminationExposure` multiplies by ExposureWithMiscParams.y once, after all relevant original material contributions; Exposure.x is not a substitute for it.

`EndfieldIlluminationFaceSdfUV` preserves Face 886–893's strict positive-side comparison: zero selects mirrored U. `EndfieldEvaluateIlluminationFaceRamp` preserves the original palette-column scale/handedness, SDF.B-derived native diffuse normal, CMM.G normal interpolation, camera-wrap terms, CP16.w×CP1.w, CP11.w×CP12.x, and the source smooth/ceil/abs SDF construction. The final `rampU` is deliberately **not saturated** before the linear-clamp RD sampler; a fixed fixture reaches `1.0499999997206033`. The caller must sample the original SDF at the helper's UV and supply its original RGBA; these helpers do not close palette identity or texture binding.

The selected Iris program enables authored iris/MatCap terms, while the selected Brow program uses `_DIFF_RAMP_ON`/`_SHADOW_LUT_TEX`, no iris highlight or MatCap, and the skin LUT shadow path at Brow 679–685. Both retain `.96*(1-metallic)` diffuse energy. Iris's CP13.xyz term must receive raw `BaseMap.rgb*BaseColor.rgb`, its authored highlight/scattering colors and the original alpha-premultiply factor. It is not multiplied by diffuse energy, BrightTint, radiance or CP13.w. These details are separate from Brow's ShadowLUT/fallback distinction.

## Independent verification

Validation tools and artifacts are isolated outside Unity package scanning under `D:/ZMD_unpack/work/illumination_port_validation/`:

| Evidence | Result |
| --- | --- |
| `validate_illumination.py`, `cpu-algebra.json` | **23,552 checks PASS**, 512 seeded samples per each of Body/Cloth/Hair/Face/Iris/Brow. The script interprets the actual package HLSL function expressions using float32 literals and float64 arithmetic, then compares against directly parsed original scalar assignments. Absolute threshold fixed at `1e-10`; maximum error `8.881784197001252e-16`. Includes family gates, radiance, diffuse composition, specular factor/radiance, Body/Cloth-Hair RD coordinates, exact Face SDF UV/ramp/native normal, exposure and Iris additive terms. These are CPU algebra assertions, not 23,552 independent GPU probes |
| Four deliberate equation mutants | All rejected: Face B→A gate difference `.576`; missing Hair view-RD alpha `.256`; generic Iris fallback saturation `.0070245132`; missing CP0.w environment shadow multiplier `.241753343`. Mutants change only the interpreter's temporary in-memory function copy, never package files |
| `compile_illumination.hlsl`, `run_dxc.py`, `dxc-compile.json` | **DXC PASS**, all public APIs reachable from a dynamic-family `cs_6_0` wrapper; `-WX -Ges -O3`, empty diagnostics. DXC DLL `1.9(4988-4efa3dc8)`, compiler commit `4efa3dc84`. No GPU dispatch or Unity invocation |
| `generate_gpu_fixture_expectations.py`, `gpu-fixture-expectations.json` | Eight source-derived expectation rows, including six CustomTint families, poisoned Auto-IV input, unclamped Face `rampU` and raw Eye additive. This is a fixture handoff, **not a GPU PASS**. Fixed prospective tolerances: float `1e-4`, half integration `1e-3` |
| Package include SHA-256 | `35182480b07c915774bb460e800a578ea2808089174e838335c7062a528b1caa` |

The JSON records the actual source-file byte hashes, package hash and DXC wrapper/output hashes. The scalar references come from the original selected programs, not the package implementation. CPU evaluation does not model float32 rounding at every GPU operation, GPU derivatives, texture sampling, import state or a native Unity variant, so this evidence does not replace the parent's Unity/GPU integration and controlled-image regression.

## Remaining boundaries

The original CP profile publisher, scene directional `CustomData1` values, exact screen.R/G producers and final exposure state must be supplied and checked by the integration layer. Auto mode still requires original IV resources, VisibilitySH composition and its resolved tint/peak output; no default IV color is manufactured. CustomTint removes that Auto-mode dependency but does not recover unrelated material effects.

This include does not close palette identity, Face SDF texture/palette integration, CP8/9 auto rims, CP14/15 Face rim, weather, additional-light accumulation/filtering, special clear coat, overlays, feature producers, image minification, animation deformation or same-frame game-image comparison. CP16.xy Cloth environment rotation and the distinct environment energy contract are independently expressed in `EndfieldEnvironment.hlsl` and audited in `EnvironmentNativeAudit.md`; their existence does not supply the original cubemap identity or prove their Unity integration. Those are distinct acceptance items. No Unity, Player, Build or GPU process was started for this isolated implementation and audit.
