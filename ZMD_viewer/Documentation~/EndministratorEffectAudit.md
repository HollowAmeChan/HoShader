# Endministrator effect audit

This is an offline source audit for `chr_0003_endminf`, not a claim of final
render parity. The source closure was read from build `20261016_66da2b09` with
`EndfieldPrefabEvidence` and kept outside the repository at:

`D:/ZMD_unpack/work/viewer_endminf_20261116/effect-source-audit-20261116a/`

The evidence report has SHA-256
`2D230376E24B8A0CD81A070856AF8ECB89F7A614B0E5BB0CD16AB6980DEEDB6C` and contains
three independently selected roots, 499 nodes, 1,176 serialized objects and no
evidence extraction failures.

## Source roots

| Root | Nodes | Native components |
| --- | ---: | --- |
| `chr_0003_endminf_uimodel` | 430 | 12 `SkinnedMeshRenderer`, 1 `Animator` |
| `P_actor_endminf_ui_overview_01_effect` | 43 | 31 `ParticleSystem`, 31 `ParticleSystemRenderer`, 3 `MeshRenderer`, 2 `Animator` |
| `P_fxbat_endminf_relax_sp_03` | 26 | 21 `ParticleSystem`, 21 `ParticleSystemRenderer`, 1 `MeshRenderer`, 2 `Animator` |

The overview prefab has an `EffectAnimation` with only
`startAnimationClip=P_actor_endminf_ui_overview_01`; its loop and end clips are
null. The graph also records `A_fx_endminf_ui_overview_02` and
`A_fx_endminf_ui_overview_04` as excluded effect clips. These clips must remain
separate from the body-motion list.

## Recovered state cues

| Original state | Effect | Mount / lifetime contract |
| --- | --- | --- |
| `Base Layer.Overview.FromOveview` | `P_fxui_endminm003_overview_01..04` | Empty mount, stationary, follow rotation, finish on exit |
| `Base Layer.Relax.SP2` | `P_fxbat_endminf_relax_sp_03_ui` | Empty mount, stationary, follow rotation, finish on exit |
| `Base Layer.Weapon.FromOverview` | `P_fxui_wpn_overview_start_01` | `wep_L`, follows rotation, not stationary, persists through transition |
| `Base Layer.Overview.FromWeapon` | `P_fxui_wpn_overview_end_01` | `wep_L`, follows rotation, not stationary, finishes on exit |
| `Base Layer.Weapon.FromEquip` | `P_fxui_wpn_overview_start_01` | `wep_L`, follows rotation, not stationary, persists through transition |
| `Base Layer.Equip.FromWeapon` | `P_fxui_wpn_overview_fromEquip_end_01` | `wep_L`, follows rotation, not stationary, persists through transition |

The empty mount values are source data, not permission to parent every effect to
the actor root. A Viewer adapter must retain the source spawn/follow policy and
use an explicit actor-local basis. The weapon cues remain an interface until the
weapon mesh and exact mount transform are independently staged.

## Viewer boundary

The current Viewer `EndfieldEffectTimeline` is a deterministic local cue
adapter. It requires verified source component, material-variant, attachment and
shader-time evidence before a cue can run. This audit supplies the source state
and prefab identities for the two overview/relax families, but does not supply a
Unity particle migration, HGRP effect shader port, material PPtr closure, actor
attachment basis, or final image comparison. Those are separate gates.

The next safe implementation is therefore an independent Endministrator effect
staging directory and cue manifest. Do not add these roots as permanent children
of the saved character prefab, and do not mark the normal body-motion profile as
effect-complete until the Unity migration and current-camera A/B checks pass.

