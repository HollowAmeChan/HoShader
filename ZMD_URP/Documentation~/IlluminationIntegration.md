# Character illumination integration — 2026-11-14

The package now has an opt-in original-CP base/direct path. This is an implementation milestone, **not final game-image acceptance**. `EndfieldIlluminationProfile` contains no bundled game profile; the isolated importer creates the local female Endministrator source-static profile. `_NativeIllumination=0`, an absent publisher, or incomplete required evidence leaves the URP study path available. `CanPublish` rejects missing consumer evidence and Auto tint without a resolved original IV input.

## Data and provenance

| Input | Current local preview | Qualification |
| --- | --- | --- |
| CP0..16 | Matching native publisher plus CharInfo priority 30000, mutated upper priority 30001 and actor `volume_overview` | Source-static stack; constructor fallbacks remain individually labeled and explicitly permitted. Weather is unresolved. |
| Actor override | CP0 `(1,1.05,.45,.9)`; CustomTint; separate skin/main colors and tints | Earlier global-only `.9/.8/.8` is superseded for this actor. CP2/3 are exact native CPU AutoTintColor output, not a second HSV conversion. |
| CP11 | Final rendering camera forward, bias `(32,-19)` | Native algorithm uses `max(cameraPitch,32)`, yaw minus 19. Publication is separate for every SRP camera. |
| Environment0 | `(.28772247,.28772247,1,0)` | Current CharInfo phase and matching native environment producer. |
| Exposure XY | `(1,1)` | Manual EV0 **settled target**, not captured transition/adaptation. Final reciprocal exposure is applied once. |
| Directional CustomData1 | `(1,1,1,1.6243868)` | Native helper at source `directIntensityDividePi=2.7475471`, exposure target 1 and documented dialog fallback false. Synthetic `8.631674→3.0954185` is excluded. |
| Scene direction | Explicit URP adapter when not separately identified | Actor camera-follow CP1.w=1 bypasses this input. Native Sun instance remains uncaptured. |
| Cloth cubemap | Original BC6H `T_hdri_reflection_char_01`, 128², six faces × eight mips, 131,232 bytes | All 48 raw slices verified; unchanged face order, no resampling/HDR decode/recompression/generated mips. Other six selected programs have no cube consumer. |
| Skin frame | Explicit actor-rest anatomical adapter | Geometry audit proves renderer +Z faces opposite displayed anatomy. Fixes false back-lit SDF; GPU palette header identity is **still unresolved**. Neither bone zero nor head is labeled native. |
| Shadow RG | R from URP shadow adapter; G neutral by default | `EndfieldExternalInputs.BindNativeShadowMask` accepts a current-camera original-contract producer. Cast shadow R and local/contact visibility G are distinct. |

Source DTOs/native probe evidence stay in `D:/ZMD_unpack/work/cp_palette_recovery/`; isolated `TestResults/Endfield/illumination-*` records selected inputs, SHA and qualifications. They are not distributed with the UPM.

## Consumers

Original ambient/tint/radiance is evaluated once at the main-light entry, separately from URP extra lights. Generic SH and generic environment reflection are not stacked onto it. Body, Face, Cloth/Hair, Iris and Brow preserve different direct/fallback/lift gates; Iris/Brow also differ in saturation and LUT use. Diffuse energy is applied once. CP13.w scales native specular, not Face Highlight or Eye MatCap; Eye CP13.xyz adds separate authored terms.

Face preserves mirrored SDF sampling, SDF.B normal reconstruction, CP16.w and the un-clamped final RD coordinate. Cloth/Hair half-vectors respond to cast shadow before lobe evaluation. Cloth Packed.R/A directly select metallic/smoothness rather than multiplying no-map scalars. Target Cloth02 flips back-face normals. Dry Cloth reflection preserves CP16 yaw, original LOD, rational BRDF and independent shadow/environment/tint factors.

`IlluminationNativeAudit.md` and `EnvironmentNativeAudit.md` identify scalar cut points. Debug 15–19 expose radiance, RD U, direct/cast/fallback gates, diffuse color and probe. Mode17 RGB is scaled by .75 to distinguish valid `(1,0,1)` gates from error magenta.

## Checks and limits

Current production MaterialChecks: **514 assertions / 131 captures**, one run. New six-family illumination fixtures have maximum absolute RGB error `2.98e-8` against the independent CPU cut-point expression. Separate controls test Packed.R/A, no duplicated SH, camera pitch-minimum and incomplete-profile rejection. Counts include state and finite checks, not only independent material equations.

Independent scalar audits cover 23,552 illumination and 29,848 environment assertions, wrong-formula controls and strict DXC. They do not establish game pixels, native light-list order or screen effects. Environment GPU arithmetic and cube persistence have separate reports; their status cannot be inferred from the material-suite total.

The separate environment compute run now passes 98 scalar comparisons across seven predeclared fixtures, maximum absolute error `4.014e-7` at fixed tolerance `1e-4`. It dispatches all five production APIs and verifies output-write tags; it does not claim half integration or cube sampling. A separate Unity process reloaded the BC6H cubemap and verified all 48 stored slices. Player build and runtime checks also pass, including real animated skinned-vertex movement and a captured rendered frame; this is not game-image acceptance.

The hardened publication/manifest suite has now run in Unity: **53 contract checks pass**, including renderer/material-slot MPB precedence, foreign-property preservation, disable/removal cleanup, finite-value negative controls, malformed-cube rejection, and source Cloth02/HairT pass replay. The strict saved-cube check separately reloaded and verified all 48 slices. A fresh Build, 514/131 MaterialChecks, corrected same-native-cube Reference, Player build and eight-camera-frame runtime validation pass. The Player build reports three derivative-in-varying-loop shader warnings in the URP additional-light adapter; these are open compiler diagnostics, not silently counted as a warning-free build.

HGRP Fix comparison includes package, historical Fix defaults and a source-CP experiment, with actual native texture bindings audited per slot. The third phase only assigns properties exposed by that shader; it retains `lightInt=1` and its own face-frame adapter. It is not a matching-globals oracle or game-parity score.

Still open: same-frame game reference/final tone mapping; exact palette producer; live Sun/exposure state; native Overview Default/Ramp/Spec/Rim/Fog lights and cull/order/followers/shadows; remaining CP8/9/14/15/16 consumers; Hair height/depth; weather; character PreDepth/Equal/Greater and eyebrow/overlay identity composition. Visible visor-shadow banding remains an unresolved screen-shadow adapter defect. Existing overlay payloads do not mean their composition is restored.
