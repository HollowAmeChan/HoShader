# Endfield character source inventory

This inventory records local evidence for the next body-rendering integrations. It deliberately separates captured reference frames from audited importable source assets. A frame capture alone is not sufficient to register a character in the Viewer: a model, material/texture closure, bone binding, and at least one verified motion are required.

## Existing importable sources

| Character | ID | Local source | Status |
|---|---|---|---|
| Endministrator | `chr_0003_endminf` | `Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/ENDMINF` | Integrated and validated |
| Seraph | `chr_0011_seraph` | `Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/Seraph` | Integrated and validated |
| Laevatain | `chr_0016_laevat` | Build-locked workspace `D:\ZMD_unpack\output\endfield\builds\20261016_66da2b09\character_workspaces\laevatain_v1` | Exact `chr_0016_laevat_uimodel` closure and workspace validation passed; formal import and skinning audit passed |
| Yvonne | `chr_0017_yvonne` | `D:\BaiduNetdiskDownload\女管42和伊冯解包动画\YF\Animator\chr_0017_yvonne_uimodel` and audited `D:\ZMD_unpack\output\endfield\builds\20260711_22ed0593\character_workspaces\yvonne_v1` | Integrated and validated |

## Captured but not importable yet

The following three-frame EFMI sets are available under `D:\ZMD_unpack\work\live_capture_20261114\xxmi-launcher-staging\portable\EFMI`. The captures are useful for material and lighting comparison, but no verified local model/texture/bone/motion closure was found for them during this inventory.

| Display name | Candidate ID | Capture set |
|---|---|---|
| 洁尔佩塔 | unresolved | `025236`, `025457`, `025546` |
| 洛茜 | unresolved | `025629`, `025700`, `025802` |
| 艾尔黛拉 | unresolved | `025910`, `025956`, `030028` |
| 黎风 | `chr_0015_lifeng` | `030325`, `030421`, `030440` |
| 佩丽卡 | `chr_0004_pelica` | `030510`, `030542`, `030602` |
| 余烬 | unresolved | `030809`, `030850`, `030911` |
| 诀 | unresolved | `030955`, `031040`, `031108` |
| 秋栗 | unresolved | `031543`, `031607`, `031629` |

## Reference-only projects

`D:\ZMD_unpack\research\EndfieldPerlica` and `D:\ZMD_unpack\research\Perlica-Character-Shader` contain a community/MMD-based Pelica rendering study, including separated face, hair, eye, cloth, skin and common texture examples. They are valuable for channel and feature research, but they are not the game's original FBX/material closure and must not be staged as an official character integration without a separate provenance audit.

## Import gate for a new character

Before adding a Viewer actor, record the character ID, build fingerprint, exact `_uimodel` root and PathID, manifest closure, renderer/material slot list, texture channel map, root-bone binding proof, and a motion manifest with finite curves and a pose-change render check. The model contract audit must report a unique root and equal `bone_pointer_count`/`resolved_bone_count` for every skinned renderer. A widget root such as `P_widget_*` is an attachment and must fail this gate. Keep unresolved capture-only characters in this inventory until those artifacts exist.
