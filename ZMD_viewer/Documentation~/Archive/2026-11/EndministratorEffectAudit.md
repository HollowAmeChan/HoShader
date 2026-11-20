# Endministrator effect audit

This is an offline source audit for `chr_0003_endminf`, not a claim of final
render parity. **Current discovery result: all nine recovered state cues resolve
to eight exact authored prefab roots; `missingRuntimeNames=[]`. The formal Viewer
now registers the exact `overview_03` and `overview_04` roots as mutually exclusive
local cues; the remaining recovered states stay source-only interfaces.** The source closure was read from build `20261016_66da2b09` with
`EndfieldPrefabEvidence` and kept outside the repository at:

`D:/ZMD_unpack/work/viewer_endminf_20261116/effect-source-audit-20261116a/`

The evidence report has SHA-256
`2D230376E24B8A0CD81A070856AF8ECB89F7A614B0E5BB0CD16AB6980DEEDB6C` and contains
three independently selected roots, 499 nodes, 1,176 serialized objects and no
evidence extraction failures.

## Initial source sample (not a complete effect closure)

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
| `Base Layer.Relax.SP2` | `P_fxbat_endminf_relax_sp_03_ui` | Empty mount, **not stationary**, follow rotation, finish on exit |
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
shader-time evidence before a cue can run. This audit supplies the source states
and exact prefab identities, but does not supply a
Unity particle migration, HGRP effect shader port, material PPtr closure, actor
attachment basis, or final image comparison. Those are separate gates.

## Historical incomplete closure, 2026-11-16

The original sample loaded only four bundles and had two material objects. It
could not prove the complete renderer/material closure. A new manifest-driven
extraction loaded 102 exact bundles (102 requested / matched, no missing files):

`D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/endminf_overview_fx_closure_v2/`

The resulting `overview-fx-evidence-v2` directory beside the initial audit has
132 nodes, 583 serialized objects, 107 ParticleSystems, four MeshRenderers and
55 materials. The loaded graph has no unresolved PPtr references. The shader
families are VFXBaseV2 (48 materials), LitEffect (4) and VFXRefract (3).
These are source inventories, not claims that their shader variants are ported.

| Loaded exact prefab container | ParticleSystems | Source lifetime | Cue association |
| --- | ---: | ---: | --- |
| `p_fxui_endminm003_overview_02.prefab` | 18 | 10 s | Exact overview cue name |
| `p_fxui_endminm003_overview_03.prefab` | 6 | 10 s | Exact overview cue name |
| `p_fxui_endminm003_overview_04.prefab` | 13 | 10 s | Exact overview cue name |
| `p_fxui_endminm003_overview_05.prefab` | 18 | 9 s, 4.2 s delay | Not referenced by the six recovered body states |
| `p_actor_endminf_ui_overview_01_effect.prefab` | 31 | 9 s; nested settings also present | **Not** the exact `p_fxui_endminm003_overview_01.prefab` container |
| `p_fxbat_endminf_relax_sp_03.prefab` | 21 | 15 s | **Not** the exact `_03_ui.prefab` container |

The last two are related authored resources, but no alias mapping was proven.
They were not substituted for the runtime names. At this stage the exact
overview `_01`, relax `_03_ui` and weapon containers were still missing from the
loaded set. A plaintext VFS string scan is only a candidate finder: compressed bundle
strings can be absent from that scan, so a zero-hit search is not proof of a
missing game asset.

## Exact runtime-name closure

The existing `query_endfield_asset_paths.py` decodes the manifest's Brotli-compressed
UTF-16LE authored paths. A validated pass decoded 371,032 assets and found the
five previously missing prefab paths directly, without a name alias:

| Runtime basename | Exact bundle | Exact GameObject identity |
| --- | --- | --- |
| `P_fxui_endminm003_overview_01` | `d9cb466fbaa9c126062487ab.ab` | `CAB-72044df92f6ff49458941a0aad30ac4d:644358100928130169` |
| `P_fxbat_endminf_relax_sp_03_ui` | `d5771f8aeb7db26d0a7b6267.ab` | `CAB-caa4edd80f53989bc6c87e30360cd607:1788213197451526748` |
| `P_fxui_wpn_overview_start_01` | `b5a501dfff75d6da5b12f5c0.ab` | `CAB-d0b9b89b151ca3cf4866c56c2480d98a:8500756739565981402` |
| `P_fxui_wpn_overview_end_01` | `768df723149891e560c6f651.ab` | `CAB-15eec50df9d193b845bb07b8dea51b94:-5071319619640782493` |
| `P_fxui_wpn_overview_fromEquip_end_01` | `2b0fee3f9f6ea4ddeb160837.ab` | `CAB-8b52b1b0be1f18d2f44ca8574be9450b:-4586364772493817853` |

All paths have the prefix
`assets/beyond/dynamicassets/gameplay/effects/prefabs/` and suffix `.prefab`.
Manifest path hits and their source hash are retained at
`D:/ZMD_unpack/work/viewer_endminf_20261116/exact-runtime-keys-20261116/asset-paths.json`.
The five-root dependency extraction produced 75 / 75 exact bundles, no missing
files, at:

`D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/endminf_exact_fx_closure_v3/`

Loading it together with the previous 102-bundle closure and selecting only the
eight runtime-named roots produced 139 hierarchy-node occurrences, 635 serialized
object records, no extraction failures and no unresolved PPtrs. The report is:

`D:/ZMD_unpack/work/viewer_endminf_20261116/exact-runtime-keys-20261116/full-cue-evidence/prefab-evidence.json`

SHA-256: `46d412b936744ad0997af9caacf383ecf95d8985ae15d084f0f9da3818bec7f2`.

| Exact root | Nodes | ParticleSystem / MeshRenderer | Other native/custom work | Root duration / delay |
| --- | ---: | --- | --- | --- |
| overview `_01` | 58 | 33 / 3 | 6 ParticleSystemForceField, 4 Animator, 3 VFXTrailRenderer, chromatic aberration and radial blur scripts | 9 / 0 s; two nested rock settings are 4 / 0 s |
| overview `_02` | 20 | 18 / 0 | 1 Animator | 10 / 0 s |
| overview `_03` | 8 | 6 / 0 | none beyond EffectSetting | 10 / 0 s |
| overview `_04` | 15 | 13 / 0 | none beyond EffectSetting | 10 / 0 s |
| relax `_03_ui` | 26 | 21 / 1 | 2 Animator | 15 / 1 s |
| weapon `start_01` | 4 | 3 / 0 | weapon mount required | 1.8 / 0.3 s |
| weapon `end_01` | 4 | 3 / 0 | weapon mount required | 1.8 / 2.25 s |
| weapon `fromEquip_end_01` | 4 | 3 / 0 | weapon mount required | 1.8 / 0.36 s |

The exact overview `_01` has more systems and post-effect components than the
earlier similarly named `P_actor` sample. Its root `EffectAnimation` starts the
post-effect clip; its child Animators reference separate transform clips.
Sampling only the root clip would omit those source behaviors. A loaded clip
without a scheduling reference is not automatically played.

## Animation source and migration gates

| Clip | Identity | Serialized stop time | Direct scheduling association |
| --- | --- | ---: | --- |
| `A_fx_endminf_ui_overview_02` | `CAB-72044df92f6ff49458941a0aad30ac4d:8413816528141668220` | 4.6 s | Exact overview `_01` root EffectAnimation start; three custom script bindings |
| `A_fx_endminf_ui_overview_04` | `CAB-72044df92f6ff49458941a0aad30ac4d:-2625895420410042749` | 4.366667 s | Exact overview `_01` child Animator |
| `P_actor_endminf_ui_overview_01` | `CAB-dc377ea17d4893851efe84904ad6c53a:-6417467798903442859` | 4.4666667 s | Related loaded clip; no scheduling reference established from the eight runtime roots |
| `A_actor_endminf_ui_overview_02` | `CAB-1ea5370161ccb9d09538c00dba506ab8:-7994037904239017215` | 5.8833337 s | Exact overview `_01` child Animator transforms |
| `A_fx_endminf_ui_overview_03` | `CAB-e27c3ded749317d6e87d346c3cd1e4c3:8378992340436559080` | 1.5 s | Exact overview `_02` root EffectAnimation start |
| `A_fxbat_endminf_relax_sp_03` | `CAB-d072fb8eb1fdcbb5aac67ee3ddca4fd8:-2484248401026373699` | 6.5 s | Exact relax `_03_ui` root EffectAnimation start |

All three exact-root `EffectAnimation` components have null loop and end clip
pointers. These are actual null source references, not missing start clips.
The exact overview `_01` child `effect_01` has controller
`P_actor_endminf_ui_overview_01`, but that controller references
`A_actor_endminf_ui_overview_02`, not the similarly named `P_actor` clip.
Its child `effect_nanguan` references controller/clip `A_fx_endminf_ui_overview_04`.
The serialized clips contain packed generic curves while their explicit curve
arrays are empty. The JSON retains binding types, storage counts and null fields;
this source inventory does not claim complete curve decoding. Partial exporter
results or null decoded channels must not be accepted as a complete animation.
Several authored sibling names repeat, so `duplicateRelativePaths` is retained
per root rather than silently deduplicating hierarchy nodes by text path.

`EndfieldPrefabEvidence` records authored prefab container paths and exact target
identities. The audit accepts repeated effect-evidence inputs, merges identical
records, rejects conflicting identities / TypeTrees / prefab targets, and records
every source report hash. Non-prefab FBX paths can expose multiple imported
subassets and are not treated as runtime prefab aliases. The reproducible audit is:

```powershell
python ZMD_viewer/Tools~/audit_endministrator_effect_sources.py `
  --model-evidence D:/ZMD_unpack/work/viewer_endminf_20261116/effect-source-audit-20261116a `
  --effect-evidence D:/ZMD_unpack/work/viewer_endminf_20261116/overview-fx-evidence-v2 `
  --effect-evidence D:/ZMD_unpack/work/viewer_endminf_20261116/exact-runtime-keys-20261116/full-cue-evidence `
  --output ZMD_viewer/Documentation~/EndministratorEffectCues.json
```

The resulting v3 JSON retains 11 loaded roots: eight referenced by recovered
body states and three related/unreferenced authored roots. All nine state cues
resolve; both `missingCuePrefabs` and `missingRuntimeNames` are empty. The JSON
is an immutable offline inventory and therefore retains its source-level
`not-staged` / `viewerRegistered=false` fields. The formal scene adapter is tracked
separately in `ZMD_viewer/Editor/EndfieldEndministratorEffectSetup.cs` and stages
only `overview_03` and `overview_04` after validating their exact prefab identities,
19 native particle systems / renderers, source timing and the shared effect Feature.
Relax.SP2 has `isStationaryPosition=0`;
the initial prose/table incorrectly described it as stationary and is corrected.

Next gates are generic/custom curve decoding, nested Animator scheduling,
native particle/force-field/trail migration, LitEffect/VFXRefract and VFXBaseV2 variant review, then
independent source-time/attachment binding and real Viewer/Player image checks. The
installed pair is an explicit local adapter: original spawn-frame basis, global
shader phase, custom post effects and the other recovered state cues remain open.

## Offline inputs for native migration

`Tools~/prepare_endministrator_fx_sources.py` stages the eight exact roots in the
sole ignored project's `Assets/EndfieldLocal/Endministrator/Effects/Original`.
It has been run with byte-for-byte read-back and an identical-content rerun.
The ten files preserve 139 hierarchy-node occurrences, all 131 non-root parent
Transform PPtrs, source sibling order, component pointer tokens, material records
and five directly referenced clip scopes. Duplicate names remain separate source
identities. All nonzero component pointer tokens have exact source targets.
The 87 loaded material records are not a claim that every one is used or rendered.

```powershell
python ZMD_viewer/Tools~/prepare_endministrator_fx_sources.py `
  --effect-evidence D:/ZMD_unpack/work/viewer_endminf_20261116/exact-runtime-keys-20261116/full-cue-evidence `
  --cue-audit ZMD_viewer/Documentation~/EndministratorEffectCues.json `
  --output Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/Endministrator/Effects/Original
```

Scoped channel decoding resolves all targets for relax (4 bindings), overview
`_01` root post effects (3), `effect_01` (9) and `effect_nanguan` (8). One post
property is still unknown. The five activation hashes of overview `_02` do not
match its exact source hierarchy and remain unresolved; they are not rebound to
similarly named nodes. The previously loaded unused `P_actor` clip is not played.
The unscoped extractor was rerun for Seraph: its existing 204 bindings and 260
channels are unchanged, with only extra scope/identity diagnostics added.

This is source staging, not Unity migration or scene installation. The audit's
`migrationStatus` / `viewerRegistered` gates remain unset. Force fields, trails,
custom post effects, source Animator playback policies, material variants and
real Viewer/Player rendering still require their own checks. All source files
and their hashes remain in the local ignored project or unpack workspace.
