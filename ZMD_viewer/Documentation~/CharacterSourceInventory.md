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
| Lifeng | `chr_0015_lifeng` | Build `20261016_66da2b09`, workspace `lifeng_v1`, seed `15adc972d0f961a9a7f52d62.ab`, UI root PathID `1352880689557939516` | Imported, saved/reopened, seven motions and actual material-preview render validated |
| Ardelia | `chr_0025_ardelia` | Build `20261016_66da2b09`, workspace `ardelia_v1`, seed `59410be96c22b129d2a2f53d.ab`, UI root PathID `-9154211406247000246` | Formal import, saved/reopened registration, 18 motions and seven scene images passed |
| Gilberta | `chr_0013_aglina` | Build `20261016_66da2b09`, workspace `gilberta_v1`, seed `925582514de2d7c012205f3f.ab`, UI root PathID `8766523416076964802` | Imported, saved/reopened, 20 motions and actual scene render validated |
| Ember | `chr_0009_azrila` | Build `20261016_66da2b09`, workspace `ember_v1`, seed `4c7624a87c4e544965ecc5d9.ab`, UI root PathID `4184670875324146912` | Formal import, scene save/reopen, 19 motions and D3D11 material preview passed |
| Rossi | `chr_0028_wulfa` | Build `20261016_66da2b09`, workspace `rossi_v1`, seed `09cb3197871a4462cc55b795.ab`, UI root PathID `3219298152177537347` | Formal import, scene save/reopen, 20 motions and D3D11 material preview passed |
| Akekuri | `chr_0019_karin` | Build `20261016_66da2b09`, workspace `akekuri_v1`, seed `311bab8c2576eda3d901334a.ab`, UI root PathID `-4367567866694065985` | Formal import, scene save/reopen, 20 motions and D3D11 material preview passed |
| Jue | `chr_0032_lizhiyan` | Build `20261016_66da2b09`, workspace `jue_v1`, UI root PathID `5260910679671915083` | Formal import, scene save/reopen, 20 motions and D3D11 material preview passed |

## Captured frame sets

The 33 named EFMI captures from 2026-11-16 are available under `D:\ZMD_unpack\work\live_capture_20261114\xxmi-launcher-staging\portable\EFMI`. All 11 named actors are registered in the Viewer. Endministrator is covered by the separate 2026-11-15 captures `014558`, `014649` and `061736`.

| Display name | Candidate ID | Capture set |
|---|---|---|
| 洁尔佩塔 | `chr_0013_aglina` | `025236`, `025457`, `025546` |
| 洛茜 | `chr_0028_wulfa` | `025629`, `025700`, `025802` |
| 艾尔黛拉 | `chr_0025_ardelia` | `025910`, `025956`, `030028` |
| 莱万汀 | `chr_0016_laevat` | `030116`, `030231`, `030251` |
| 黎风 | `chr_0015_lifeng` | `030325`, `030421`, `030440` |
| 佩丽卡 | `chr_0004_pelica` | `030510`, `030542`, `030602` |
| 赛希 | `chr_0011_seraph` | `030625`, `030702`, `030723` |
| 余烬 | `chr_0009_azrila` | `030809`, `030850`, `030911` |
| 诀 | `chr_0032_lizhiyan` | `030955`, `031040`, `031108` |
| 伊冯 | `chr_0017_yvonne` | `031317`, `031414`, `031455` |
| 秋栗 | `chr_0019_karin` | `031543`, `031607`, `031629` |

## Lifeng source evidence

Lifeng's strict source audit covers 11 renderers, 74,007 vertices and 88,550 triangles. Blender bind-rest verification measured a maximum default deformation of `1.83e-6 m`. The source closure includes 12 materials, 39 original GPU textures and 28 finite, resolved body motions. The Viewer selection includes seven representative UI motions. The original eye-shadow and hair renderers have extra authored material slots sharing their final submesh. A two-channel source BlendShape group is omitted from the strict FBX and is recorded in the source workspace limitations. Captured lighting, camera transport, Overlay/HairT passes, role/Rim shadows, AO/DoF, weapon assembly, MC1, IK/LookAt, VFX timing and pixel parity remain pending.

## Additional candidates

- Ardelia `chr_0025_ardelia` matched its exact UI root across 101 model bundles. The strict audit covers 15 renderers and 74,575 vertices with a `1.29e-6 m` rest skin delta. Its source has 18 material records, 65 original GPU textures and 20 path-audited UI actions. Formal import restored all 15 mesh streams, 18 source slots and 65 native texture payloads. Save/reopen, 18 body motions and seven scene images passed. The report lists seven unsupported fur/VFX texture slots and zero missing textures. Two overview clips animate Funnel_Point_001 without a matching body path, so they remain staged but unpublished. Fur shading and the accessory mount require further review.
- Gilberta `chr_0013_aglina` was identified from all enabled body meshes in isolated captures `025457` and `025546`. The strict FBX covers 10 meshes and 65,291 vertices with a `4.78e-7 m` rest skin error. The formal import restored 10 mesh streams, 14 material slots and 39 original GPU textures. Scene save/reopen, all 20 body motions and eight scene images passed. Eight source VFX texture slots remain unsupported and zero textures are missing. The source VFX renderer is disabled.
- Ember `chr_0009_azrila` was identified from 11 exact source meshes in captures `030850` and `030911`. The strict audit covers 12 renderers and 56,806 vertices, with a maximum bind-rest skin error of `4.81e-7 m`. The formal import restored 12 mesh streams, 14 material slots and 40 original GPU textures. All 19 body motions passed natural playback and skin sampling. In `A_actor_azrila_ui_relax_react`, 579 keys retain the same 0.117 m horizontal translation and approximately 101.88 degree turn in the `Root` Transform and Animator root channels. The native state-machine blend and scene-parent placement still need comparison. Two VFX texture slots remain unsupported, with zero missing textures.
- Rossi `chr_0028_wulfa` was identified from 15 exact source meshes in captures `025700` and `025802`. Its strict source covers 16 meshes and 71,380 vertices, 16 materials, 48 original GPU textures and 20 UI actions. Formal import restored 16 mesh streams, 19 renderer material slots and all 48 texture payloads. Natural playback of all 20 actions passed with skin sampling. The `overview_start_01` clip has no external root-motion transform. Its large pose changes come from the authored `Root/Bip001` animation. Seven source shader slots remain unsupported and zero files are missing. HairT materials retain their individual source depth-write values.
- Akekuri `chr_0019_karin` was identified from 10 meshes across 48 draws in each of three captures. Its strict source covers 10 meshes, 62,503 vertices and a `1.72e-6 m` rest skin delta. It has 13 materials, 32 original GPU textures and 20 UI actions. Formal import, scene save/reopen, natural playback of all 20 actions, and its D3D11 material-preview render passed. Four source shader slots remain unsupported and zero files are missing. No exact overview-camera contract was included in the capture inventory.
- Jue `chr_0032_lizhiyan` matched 12 meshes and 54 draws in capture `031108`. The formal Unity import restored 18 native mesh streams, 20 materials across 22 renderer slots, 51 original GPU textures and 20 UI motions. Blender's FBX import yielded 3,181 `cloth_05` triangles. The source, Unity FBX import and saved Unity mesh each retained 3,182, including two occurrences of the same oriented index triple. The stream audit verifies that multiplicity before restoring vertex attributes. The material report lists 18 unsupported texture slots, including the cloth clear coat mask and effects inputs, with zero missing texture files.

## Perlica source evidence

- Exact `_uimodel` closure 74/74, 12 meshes, 57,204 source vertices and 369 renderer bone bindings. The strict bind-rest FBX preserves eight morph channels and disambiguates one unbound duplicate collider leaf. The offline maximum rest skin delta was `4.88e-7 m`.
- 13 material records, 14 original renderer slots and 38 original GPU textures with 301 mips. The prefab audit restores the omitted second eye-shadow and hair slots. The formal scene reports 93 mapped texture slots, with zero missing files and zero unsupported texture slots.
- Capture `030542` independently confirms two eye-shadow draws and distinct solid and transparent hair draws. Capture `030510` records the standard UI camera at about 22.17 degrees vertical FOV. The two isolated captures use 35 degrees. The Viewer uses its material-preview camera and stage. Captured lighting, screen-space Overlay and HairT assembly, character/Rim shadows, AO/DoF, IK/LookAt, MC1, VFX timing and pixel parity are pending.
- 20 exact UI motions passed the offline path audit. The 19 motions in `PelicaMotionManifest.json` are published. `A_actor_pelica_ui_relax_react` remains in the source inventory because ordinary Viewer playback measured over 20 m of bone and vertex travel. The partial capture/program audit is local at `D:\ZMD_unpack\work\perlica_lifeng_capture_comparison.json`.

## Reference-only projects

`D:\ZMD_unpack\research\EndfieldPerlica` and `D:\ZMD_unpack\research\Perlica-Character-Shader` contain a community/MMD-based Pelica rendering study, including separated face, hair, eye, cloth, skin and common texture examples. They are valuable for channel and feature research, but they are not the game's original FBX/material closure and must not be staged as an official character integration without a separate provenance audit.

## Import gate for a new character

Before adding a Viewer actor, record the character ID, build fingerprint, exact `_uimodel` root and PathID, manifest closure, renderer/material slot list, texture channel map, root-bone binding proof, and a motion manifest with finite curves and a pose-change render check. The model contract audit must report a unique root and equal `bone_pointer_count`/`resolved_bone_count` for every skinned renderer. A widget root such as `P_widget_*` is an attachment and must fail this gate. Keep unresolved capture-only characters in this inventory until those artifacts exist.
