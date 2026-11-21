# Endfield character source inventory

This inventory records local evidence for the next body-rendering integrations. It deliberately separates captured reference frames from audited importable source assets. A frame capture alone is not sufficient to register a character in the Viewer: a model, material/texture closure, bone binding, and at least one verified motion are required.

## Existing importable sources

| Character | ID | Local source | Status |
|---|---|---|---|
| Endministrator | `chr_0003_endminf` | `Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/ENDMINF` | Integrated and validated |
| Seraph | `chr_0011_seraph` | `Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/Seraph` | Integrated and validated |
| Laevatain | `chr_0016_laevat` | Build-locked workspace `D:\ZMD_unpack\output\endfield\builds\20261016_66da2b09\character_workspaces\laevatain_v1` | Exact `chr_0016_laevat_uimodel` closure and workspace validation passed; formal import and skinning audit passed |
| Yvonne | `chr_0017_yvonne` | `D:\BaiduNetdiskDownload\女管42和伊冯解包动画\YF\Animator\chr_0017_yvonne_uimodel` and audited `D:\ZMD_unpack\output\endfield\builds\20260711_22ed0593\character_workspaces\yvonne_v1` | Integrated and validated |
| Perlica | `chr_0004_pelica` | Build `20261016_66da2b09`, workspace `pelica_v1`, seed `e696a7130c9cf6a1a26cc5ba.ab`, UI root PathID `-6727969293054765245` | Integrated with the formal model, original texture bytes and curated UI motions |

## Captured and awaiting integration

The following three-frame EFMI sets are available under `D:\ZMD_unpack\work\live_capture_20261114\xxmi-launcher-staging\portable\EFMI`.

| Display name | Candidate ID | Capture set |
|---|---|---|
| 洁尔佩塔 | unresolved | `025236`, `025457`, `025546` |
| 洛茜 | unresolved | `025629`, `025700`, `025802` |
| 艾尔黛拉 | `chr_0025_ardelia` | `025910`, `025956`, `030028` |
| 黎风 | `chr_0015_lifeng` | `030325`, `030421`, `030440` |
| 余烬 | unresolved | `030809`, `030850`, `030911` |
| 诀 | unresolved | `030955`, `031040`, `031108` |
| 秋栗 | unresolved | `031543`, `031607`, `031629` |

## Perlica source evidence

- Exact `_uimodel` closure 74/74, 12 meshes, 57,204 source vertices and 369 renderer bone bindings. The strict bind-rest FBX preserves eight morph channels and disambiguates one unbound duplicate collider leaf. The offline maximum rest skin delta was `4.88e-7 m`.
- 13 material records, 14 original renderer slots and 38 original GPU textures with 301 mips. The prefab audit restores the omitted second eye-shadow and hair slots. The formal scene reports 93 mapped texture slots, with zero missing files and zero unsupported texture slots.
- Capture `030542` independently confirms two eye-shadow draws and distinct solid and transparent hair draws. Capture `030510` records the standard UI camera at about 22.17 degrees vertical FOV. The two isolated captures use 35 degrees. The Viewer uses its material-preview camera and stage. Captured lighting, screen-space Overlay and HairT assembly, character/Rim shadows, AO/DoF, IK/LookAt, MC1, VFX timing and pixel parity are pending.
- 20 exact UI motions passed the offline path audit. The 19 motions in `PelicaMotionManifest.json` are published. `A_actor_pelica_ui_relax_react` remains in the source inventory because ordinary Viewer playback measured over 20 m of bone and vertex travel. The partial capture/program audit is local at `D:\ZMD_unpack\work\perlica_lifeng_capture_comparison.json`.

## Reference-only projects

`D:\ZMD_unpack\research\EndfieldPerlica` and `D:\ZMD_unpack\research\Perlica-Character-Shader` contain a community/MMD-based Pelica rendering study, including separated face, hair, eye, cloth, skin and common texture examples. They are valuable for channel and feature research, but they are not the game's original FBX/material closure and must not be staged as an official character integration without a separate provenance audit.

## Import gate for a new character

Before adding a Viewer actor, record the character ID, build fingerprint, exact `_uimodel` root and PathID, manifest closure, renderer/material slot list, texture channel map, root-bone binding proof, and a motion manifest with finite curves and a pose-change render check. The model contract audit must report a unique root and equal `bone_pointer_count`/`resolved_bone_count` for every skinned renderer. A widget root such as `P_widget_*` is an attachment and must fail this gate. Keep unresolved capture-only characters in this inventory until those artifacts exist.
