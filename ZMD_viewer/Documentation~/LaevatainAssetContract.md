# Laevatain asset contract

This contract records the offline staging evidence for `chr_0016_laevat`. It is
an input boundary for a future Viewer integration and does not claim complete
character material or pixel parity.

## Source and staged model

- Staging root: `D:/ZMD_unpack/work/laevatain_20261116/viewer_stage`
- Character id: `chr_0016_laevat`
- Staged root: `P_widget_laevat_01`
- Model: `P_widget_laevat_01_5239089814593039231.fbx`
- Source model: `model_export/P_widget_laevat_01_5239089814593039231.fbx`
- Staged textures: `T_item_widget_laevat_01_D.png`, `_N.png`, `_P.png`
- Staged motion clips: `23` curated `.anim` files
- Stage report: `stage-report.json` (`zmd-laevatain-viewer-staged-assets-v1`)

The staged FBX is named and rooted as a widget asset. It must not be treated as
the full Laevatain body until a body model, skeleton contract, material records,
and a rest-pose comparison are independently audited.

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

## Formal source import candidate

The local unpack workspace also contains a separate complete source set for
`chr_0016_laevat`: `laevat.fbx`, `laevat_hairshadow.fbx`, twelve source
materials, forty-four texture payloads and the same curated twenty-three
original motion clips. These are staged under the ignored viewer project at
`Assets/EndfieldLocal/Laevatain/`. Source material YAML is stored as `.zmdmat`
so Unity does not try to import the reference project's unavailable
`Endfield/Lit` shader; the formal importer reads that evidence and publishes
new `ZMD_URP` materials.

The source set is imported by
`HoShader.ZMD.Viewer.Editor.EndfieldLaevatainFormalImport`.

The importer converts serialized source texture and scalar properties into the
single `HoShader/Endfield/URP/Character` shader, publishes a local prefab and
character definition only after the model/material/motion gates pass, and
keeps the hair-shadow model as a separate `LaevatainHairShadow.prefab` feature
input. The source `Endfield/Lit` shader and reference scene are not copied into
the package. The generated report is
`TestResults/LaevatainIntegration/formal-import.json`.

This is a formal actor candidate until its independent camera, illumination,
punctual-light, AO, DoF, overlay, receiver, role-shadow and floor-shadow
contracts are measured and saved in the one preview scene. A successful import
does not claim original-game pixel parity, native hair-shadow timing, MC1,
IK/LookAt, effect timing or post-processing parity.

The `189` source motions are an inventory, not an assertion that all clips bind
to the staged root. Any published action must have a verified path audit,
Animator state, and a role-specific rest-pose check. Excluded effect objects
and timing remain separate until their prefab, material, curve, and attachment
evidence is available.

## Provenance and use

This contract points at local unpack output and does not redistribute the game
assets through the UPM package. Keep the staged FBX, PNG files, animation clips,
and generated Unity reports under the local ignored project data directory.
Record any future body export or effect extraction as a new source revision;
do not silently merge it with this widget-only evidence.
