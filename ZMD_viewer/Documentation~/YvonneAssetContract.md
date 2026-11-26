# Yvonne asset contract

This contract records the offline source audit for `chr_0017_yvonne` from build
`20260711_22ed0593`. It is the input boundary for the Viewer integration; it is
not a claim of pixel parity with the original game.

## Source and model

- Workspace: `D:/ZMD_unpack/output/endfield/builds/20260711_22ed0593/character_workspaces/yvonne_v1`
- Model: `assets/model/chr_0017_yvonne_uimodel_9040000568069456470.fbx`
- Avatar: `SK_actor_yvonne_01Avatar` (`22` human bones, `24` skeleton nodes)
- Model material records: `14` (the manifest's `12` excludes the two overlay records)
- Exported model textures: `40`
- Attachment: `widget_01`, root `Att_widget_yvonne_postmodel`, one materialized renderer

## Material input inventory

The material-only refresh reads 37 original Texture2D payloads with their
authored mips and sampler settings. The source slot manifest restores 14
ordered material slots on 12 renderers, including the second hair and
eye-shadow draws. Hair and HairT use LineMap scale `(7.18, 1)`, offset
`(-0.9, 0)`. The source HairT queue is `2985`.

Run `EndfieldYvonneFormalImport.RefreshMaterials` in the existing Viewer
project after staging. The saved-material report is
`TestResults/YvonneIntegration/formal-import.materials.json`.

### Capture 2 rendering

The October 3D showcase capture (031414) draws the eye-white and iris
shadow layers at 93 and 94 with stencil references 4 and 20. Their raw
queues are -1, which resolves to 2900 in the source Overlay shader. Draws
95 and 96 draw the hair shadow PreDepth and multiply at queue 2910. HairT
follows at queue 2985. The Viewer D3D11 scene verifies three multiply
draws, one PreDepth draw, and one iris stencil draw. In the frontal
inspection view the three layers change 368, 806, and 2839 HDR pixels
respectively. An opaque foreground suppresses their contributions.

The same capture supplies CP0-16, directional and environment values,
the shared CharInfo reflection cube, and nine binned punctual light
records. The material preview publishes those inputs on Yvonne's
renderers and uses the captured Head_Local, Spine1, and Pelvis reference
frames. The Viewer's active camera and current skinning supply geometry.
Render evidence is recorded locally in
`TestResults/material-yvonne-overlay-lighting-gpu.log`.

The original project also verifies capture 2's body caster selection
and projections. Cloth03 uses the stochastic alpha caster for the role
atlas and is excluded from the Rim atlas at native light index 3,
shadow record 944. The two atlases execute eight and seven body slots
respectively, with one HairT receiver and one resolved Rim light.
The GPU check records 14391 changed HDR pixels in
`TestResults/material-yvonne-captured-body-shadow-gpu.log`. Replaying
the captured widget and the two auxiliary spot instances shows their
projected geometry misses all atlas sample centers in capture 2.
Capture 3 has a visible widget and requires its own material check.

The capture 2 Cloth01 and Cloth03 mesh data was identified in build
`20261016_66da2b09`. Both native streams match the corresponding draw
77 and 100 positions, triangle indices, and active skin weights.
Cloth01 has 35754 vertices, 123678 indices and 120 binding slots.
Slot 60 adds the existing `Bip001_R_UpperArm_tz_minus` bone. Cloth03
retains 1871 vertices, 8622 indices and 36 binding slots with source
position and topology changes. Both use their October bindposes.
The capture probe reads these from the local combined source manifest.
The Viewer production prefab still uses its saved geometry.

Cloth03 ForwardLit program `9c7e7b7df24d3228` adds a punctual
clear-coat lobe to Default, Ramp and Spec local lights. The original
scene's D3D11 comparison isolates the coat and punctual toggles and
records 373 differential HDR pixels in
`TestResults/material-captured-native-lighting-gpu-v2.log`. The captured
rain and snow branches are inactive in this frame.

The source records use these shader families:

| Family | Records | Resolved source inputs |
| --- | ---: | --- |
| `HGRP/CharacterNPR_Skin` | body, face | BaseMap, BumpMap, DiffRampMap, ShadowLutTex; face also EmotionMap, HighlightMap, OutlineMask, SDFLightmap, SDFMask |
| `HGRP/CharacterNPR_Eye` | brow, iris | BaseMap, DiffRampMap; iris also MatcapTex |
| `HGRP/CharacterNPR` | four cloth records | BaseMap, BumpMap, DiffRampMap, EmissionMap, MetallicGlossMap, OutlineMask, ShadowLutTex, SpecRampMap; cloth 03 also ClearCoatMask |
| `HGRP/CharacterNPR_Hair` | two hair records | BaseMap, DiffRampMap, LineMap, MetallicGlossMap, OutlineMask, ShadowLutTex, SpecRampMap, SplitNormalMap, StrokeMap |
| `HGRP/CharacterNPR_OverlayShadow` | eye shadow, eye white shadow, hair shadow | BaseMap on the first two; hair shadow has no resolved texture |
| `HGRP/CharacterNPR_VFX` | top-potential effect | BlendTex, DisturbTex1, MainTex, MaskTex |

The material records also expose unresolved or defaulted slots such as
`_AnimationTexture`, `_DissolveTex`, erosion maps, fur maps, face decal,
parallax, puppet pattern, silk stockings, VFX special maps and vertex animation
noise. These remain explicit interfaces in the ZMD material mapping and must
not be silently replaced with guessed textures.

The formal importer records every non-empty texture slot in its report. The
verified aliases are `_NormalMap`/`_SplitNormalMap` -> `_BumpMap`,
`_DiffuseRampTex`/`_RampTex` -> `_DiffRampMap`,
`_SpecularRampTex`/`_SpecRampTex` -> `_SpecRampMap`, and
`_MatCap`/`_MatcapTex` -> `_EyeMatcap`. `_ShadowLutTex` maps to the fixed
`_SkinShadowLUT` slot for every family that supplies the source texture,
including cloth and hair. The reconstructed shader consumes the slot through
`_SkinLutStrength` for these material families. Missing files,
unsupported slots, and successful mappings are serialized separately in
`formal-import.json`.

The v2 importer also restores source-backed scalar/color controls where the
package has a fixed consumer: base/emission/rim/outline/eye colors, diffuse
and specular ramp gates, packed P-channel use, skin LUT weight, normal scale,
roughness/reflectivity, outline mask, face emotion/highlight gates, hair split
normal/line/stroke gates, and iris native/MatCap/highlight controls. It resets
the saved material to shader defaults before applying those values, so a
removed source property cannot persist from an earlier import.

## Animation and attachments

- `326` clips exported; `5` `EffectAnimation` clips (`A_fx_*`/`P_*`) excluded.
- Path audit: `0` unknown paths and `0` non-finite values.
- Useful first Viewer set: `ui_overview_start_01`, `ui_overview_start_loop`,
  `ui_relax_loop`, `ui_relax_sp_01`, `ui_relax_sp_02`, overview/equip/skill/
  weapon transitions, `gacha`, and the four `uiteam_idle` clips.
- Widget clips are separate: `A_item_widget_yvonne_ui_relax_*`,
  `A_item_widget_yvonne_ui_relax_react`, `A_item_widget_yvonne_ui_disappear_01`,
  plus `A_widget_yvonne_01_ui_displayoff_01` and `A_widget_yvonne_01_ui_relax_sp_02`.
- Runtime audit found `10` `MagicaBoneCloth`, `10` `MagicaCapsuleCollider`, and
  `2` FinalIK `LookAtIK` components. Character-scoped unresolved references: `0`.

## Integration boundary

The exported clips contain main-skeleton, Humanoid-muscle and basic
twist/helper-bone data. MC1 dynamics, IK/LookAt solving, Timeline orchestration,
root-motion application and excluded effect-animation timing remain separate
runtime inputs. A Yvonne preview must therefore expose attachment and feature
interfaces and record which inputs are active in each evidence run.

## Formal material-preview import

`HoShader.ZMD.Viewer.Editor.EndfieldYvonneFormalImport` consumes the staged
`model.fbx`, `material_properties.json`, exported `Textures/` payload and the
selected `RawMotions/` clips. It publishes one `YvonneFormal.prefab`, a
reproducible Generic Avatar, a local AnimatorController and the existing
`Yvonne.asset` definition. FBX material aliases are explicit, and an import
fails when any renderer slot cannot be resolved to one of the fourteen audited
records. The `M_fx_yvonne_toppotential_01` renderer is disabled in this body
preview while its material and texture contract remain recorded for the later
effect pass.

### Verified mesh extraction path

The formal importer uses the strict bind-repaired export of the exact
`chr_0017_yvonne_uimodel` closure. It keeps the FBX mesh readable, imports
authored normals/tangents, disables vertex welding, and consumes the local
`NativeMeshStreams/native-mesh-streams.json` sidecar generated by
`D:/ZMD_unpack/tools/EndfieldMeshStreams` from the original serialized Unity
`Mesh` arrays. The sidecar preserves vertex ordinals, all authored UV channels,
indices, packed `NORMAL.x` tangent words, and the authored tangent fallback for
the brow mesh whose source has no packed word. Publication requires exact
oriented triangle correspondence before `EndfieldOriginalMeshStreams` clones
the restored mesh assets. The current closure passes this gate for all `12/12`
renderers, including the long-hair mesh. These sidecar binaries and generated
mesh assets remain local ignored test-project data and are not shipped in the
UPM.
