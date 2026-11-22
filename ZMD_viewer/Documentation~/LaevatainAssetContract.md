# Laevatain asset contract

This contract records the build-locked offline source for `chr_0016_laevat`.
The earlier widget-only staging is retained as historical evidence below and is
not a character import source.

## Build-locked character workspace

- Build: `20261016_66da2b09`
- Workspace: `D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/character_workspaces/laevatain_v1`
- Profile: `D:/ZMD_unpack/profiles/endfield/characters/laevatain.20261016_66da2b09.json`
- Exact root: `chr_0016_laevat_uimodel`, PathID `2646101520071399814`
- Source root bundle: `04125ffda34b37f5019a34ad.ab`; manifest dependency closure: `85` bundles
- Model export: `13` skinned meshes, `77,730` vertices, `92,881` faces, `437` bone bindings, `469` hierarchy nodes
- Renderer contract: every source bone pointer resolves (`437/437`); Humanoid sidecar reports `22` valid human bones
- Material closure: `15` material records, `46` exported textures, `12` exact Base Color connections
- Character actions: `200` exported clips, `3` effect clips excluded, unknown paths `0`, non-finite values `0`
- Contract report: `reports/model_contract_audit.json`
- Workspace manifest: `workspace.json`

The extraction is reproducible from the current installed build. The manifest
header changed between the older 20260711 build and the current 20261016 build,
but the exact `chr_0016_laevat_uimodel` dependency set remained `85/85`
bundles; the workspace records the current fingerprint rather than silently
mixing build revisions.

## Material refresh

The material-only refresh restores 15 ordered slots on 13 renderers. HairT and
the second eye-shadow draw share their renderer's last submesh. The published
materials preserve the source HairT queue `2985`, hair LineMap transform
`(9.3, 1, -0.32, 0)`, iris MatCap, and cloth emission. Unity verified 50
original Texture2D payloads and the saved bindings.

Run `EndfieldLaevatainFormalImport.ImportMaterialsBatch` in the existing Viewer
project with its source renderer-slot and texture manifests. See
`TestResults/LaevatainIntegration/material-import.json` for target coverage.

### Capture 2 rendering

Capture 030231 supplies the CharacterParams, direction, exposure,
reflection cube and all nine binned local lights. Hair67 PS b3 light 2
is a tube of length 1. The other point-type records have their tube
path disabled. The Viewer retains the six native reference bones for
shader inputs separately from the imported mesh skinning.

Cloth01 ForwardLit program `c0f7a88e2f1ea53a` samples the 1024 x 32
shadow LUT in its dry-cloth variant. Native D3D11 inspection in the
original scene verified nine published lights, 32038 changed HDR
pixels when switching to captured illumination, and 15 changed pixels
on the Cloth01 LUT toggle. See
`TestResults/material-captured-native-lighting-gpu-v2.log`.

Eye Overlay draws 81 and 82 use stencil 4 and 20 at effective queue 2900.
Both are installed in the Viewer before HairT. A frontal D3D11 check
measured 188 and 585 changed pixels on the individual layer toggles.
See `TestResults/material-laevatain-eye-overlay-gpu.log`.

The dedicated Viewer camera renderer draws HairT and its outline at
2985, then the hair shadow PreDepth and multiply at 2990. It returns the
updated depth to URP before Cloth03 at 3000. Original material slots
are shared with the standard renderer. The late metadata gate accounts
for the verified Viewer producers. Original auxiliary draw 77's
metadata remains unresolved. The D3D11 hair-card toggle changes 2512
pixels in `TestResults/material-laevatain-late-hair-overlay-gpu.log`.

HairT outline draw 85 uses the captured global mip bias and writes
`saturate(2 * BaseMap.a * BaseColor.a)` for the transparent surface.
The D3D11 pass returns 0.4 and 1.0 for controlled alpha inputs 0.2
and 0.5. The production material is enabled. The three saved-pose
inspection angles produced no measurable outline-alpha difference.
The native outline's shadow-dependent RGB remains open. See
`TestResults/material-laevatain-outline-alpha-oracle.log`.

The role atlas uses source draws 14–23. Cloth03 takes the dithered
alpha caster, the other nine slots write ordinary depth, and HairT
uses one receiver draw. Capture 2 has no cast-shadow punctual lamps.
The original-scene D3D11 test reports 17160 changed HDR pixels in
`TestResults/material-laevatain-role-lifeng-light-gpu.log`.

## Historical widget staging

- Staging root: `D:/ZMD_unpack/work/laevatain_20261116/viewer_stage`
- Character id: `chr_0016_laevat`
- Staged root: `P_widget_laevat_01`
- Model: `P_widget_laevat_01_5239089814593039231.fbx`
- Source model: `model_export/P_widget_laevat_01_5239089814593039231.fbx`
- Staged textures: `T_item_widget_laevat_01_D.png`, `_N.png`, `_P.png`
- Staged motion clips: `23` curated `.anim` files
- Stage report: `stage-report.json` (`zmd-laevatain-viewer-staged-assets-v1`)

The staged FBX is named and rooted as a widget asset. It is not the Laevatain
body and is excluded from the formal Viewer source. This distinction is the
reason the previous previews showed incorrect skinning.

## Animation evidence

The source export contains `189` resolved motions from `181` animation
hierarchy packages. The selected Viewer set contains `23` standalone UI and
interaction clips from `laevatain_viewer_motion_manifest.json`; every selected
clip reports `unknown_paths: 0`. The source export report is the authority for
the complete inventory; the staged folder is only the curated import boundary.

Selected groups are:

- overview: start, loop, and transitions to equip, skill, upgrade, and weapon
- equip, skill, upgrade, and weapon loops plus return transitions
- relax: loop, special, and idle-to-relax
- UI team idle
- interaction: sit start, loop, special, and end

Clip files remain in the ignored unpack workspace until Unity import, binding,
and playback checks succeed. Their source hashes are recorded in `stage-report.json`.

## Material and runtime boundary

The staging report proves three widget textures, not the complete HGRP material
input set. The Viewer must use the single `ZMD_URP` material contract and keep
unresolved slots explicit. Do not infer body, hair, face, eye, overlay, VFX,
MC1, IK, Timeline, root-motion, or effect-animation support from this stage.

## Formal source import boundary

The formal Viewer importer consumes the build-locked workspace FBX and
`material_properties.json`, not `P_widget_laevat_01` and not the GooBlender
research FBX. The staging script copies the audited texture payload and motion
subset into the ignored test project; the importer publishes the single
`ZMD_URP` material contract.

The source set is staged by
`HoShader.ZMD.Viewer.Tools~/Stage-CharacterWorkspace.ps1` and imported by
`HoShader.ZMD.Viewer.Editor.EndfieldLaevatainFormalImport`.

The importer converts serialized source texture and scalar properties into the
single `HoShader/Endfield/URP/Character` shader, publishes a local prefab and
character definition only after the workspace, model, material and motion gates
pass, and derives `LaevatainHairShadow.prefab` from the audited body mesh as a
feature input. The source `Endfield/Lit` shader and reference scene are not
copied into the package. The historical generated report was
`TestResults/LaevatainIntegration/formal-import.json`; local per-run reports were
removed on 2026-11-19, while this contract retains the source and import boundary.

### Verified mesh extraction path

The model FBX is the strict bind-repaired export of the exact
`chr_0016_laevat_uimodel` closure. Before publication, the importer keeps the
FBX mesh readable, imports authored normals/tangents, disables vertex welding,
and consumes `NativeMeshStreams/native-mesh-streams.json`. That sidecar is
generated by `D:/ZMD_unpack/tools/EndfieldMeshStreams` directly from the
resolved Unity `Mesh` arrays; it preserves source vertex ordinals, UV0-UV7,
indices, packed `NORMAL.x` tangent words, and the no-packed-word tangent
fallback. `EndfieldOriginalMeshStreams` requires every oriented source triangle
to correspond to the imported mesh before cloning the restored mesh asset. The
current closure passes this gate for all `13/13` renderers, including the
`S_actor_laevat_hair_01_lod0` stream. The generated mesh assets and sidecar are
local ignored test-project data and are not distributed through the UPM.

This is a formal actor candidate until its independent camera, illumination,
punctual-light, AO, DoF, overlay, receiver, role-shadow and floor-shadow
contracts are measured and saved in the one preview scene. A successful import
does not claim original-game pixel parity, native hair-shadow timing, MC1,
IK/LookAt, effect timing or post-processing parity.

The current workspace's `200` source motions are an inventory, not an
assertion that every runtime effect or IK controller is reconstructed. Any
published action must have a verified path audit, Animator state, and a
role-specific rest-pose check. Excluded effect objects and timing remain
separate until their prefab, material, curve, and attachment evidence is
available.

## Provenance and use

This contract points at local unpack output and does not redistribute the game
assets through the UPM package. Keep the staged FBX, PNG files, animation clips,
and generated Unity reports under the local ignored project data directory.
Record any future body export or effect extraction as a new source revision;
do not silently merge it with this widget-only evidence.
