# 08 P0/P1 Comparison Contract

技术 ID：`PIPE-WUWA-COMPARE-001`。本合同定义固定抓帧与 Unity Forward intermediate 的对照方式。报告必须区分算法 parity、MRT approximate visual comparison 和最终游戏视觉；不能把 JPEG MRT 导出上的误差指标称为 lossless pixel parity。

## Reference identity

每次对照以以下不可拆分的身份键索引：

```text
gameBuild / captureSession / fullbody-or-closeup / drawId / VS hash / PS hash
```

材质 draw 映射：

| Slot | fullbody | closeup | PS hash | 分支 |
|---|---:|---:|---|---|
| Bangs | 134 | 27 | `65e8d9f9fda1f87b` | Hair |
| Hair | 133 | 26 | `65e8d9f9fda1f87b` | Hair |
| Face | 129 | 22 | `ff25136a3f587aef` | Face |
| Up | 136 | 29 | `9e859bf355d88069` | Body |
| Down | 137 | 30 | `9589cc1405d5ae8d` | Body |
| Cloth | 128 | 21 | `fd532c6982c312a9` | Body |
| Eye | 127 | 19 | `8d816b58e6790376` | Eye |

Do not identify a resource by its short hash alone. The capture contains collisions (for example, `5e84f229` occurs on multiple MRT outputs and epochs); retain draw, output index, stage, VS/PS hash and file SHA256 together.

WWMI references are under `D:\\WUWA_unpack\\captures\\unknown\\20261120-character-preview\\raw`. In the fullbody capture, `o0/o1/o2/o3/o5/o6` are exported as 1920×1080 JPEG and `o4` as DDS. The JPEGs are useful native MRT visualization evidence but are lossy. Record their exact file SHA256 and JPEG status; never set a strict float-parity gate from them. Prefer a separately captured lossless source if one becomes available.

## Pose and camera lock

| Variant | Capture mesh | Camera position (Unity component-local) | Vertical FOV | Aspect |
|---|---|---|---:|---:|
| Fullbody | `Suoming_CapturedFullbody.asset` | `(-0.662840609, 0.86125, 3.638146162)` | 29.39495336 | 16:9 |
| Closeup | `Suoming_CapturedCloseup.asset` | `(-0.046966575, 0.66546875, 1.344961455)` | 21.61861009 | 16:9 |

The importer applies each draw's skinning CB and available VB6 deformation, keeps the already component-local VB0 basis, and converts UE component coordinates to Unity local with `A=(-x,z,y)`. The cb2 Rz92 rotation belongs to the native world/camera path and is not applied to the baked static mesh. Render with the matching reference camera, full 1920×1080 viewport and no UI reservation/crop. Log mesh asset SHA256, camera position/forward/up/FOV/aspect, Unity version, URP version, graphics API, color space, render target format, and material payload hashes. Do not use the animated canonical mesh for capture-pose parity.

Closeup has a distinct draw197 consumer identity (`VS f6743d3285320348`, `PS f2325ad189ffb800`) and an `o0` JPEG snapshot, while its draw197 MRT input set is sparse (only `ps-t0` DDS is present in this export). Until that writer/consumer pair and its missing MRT inputs are matched, closeup renders remain **geometry/camera checks only**, not P1 material pass results. `p0_reference_manifest.py` records both fullbody and closeup consumer identities separately.

## Channel mapping

Compare a Unity intermediate to the corresponding native output, never to the combined final screenshot unless the comparison explicitly targets the final display stage.

| Native output | P0/P1 Unity value | Comparison preparation |
|---|---|---|
| `o0 / MRT0` | `WuwaRecoveredToonData.emission` | Compare only after matching output transfer/encoding. JPEG reference means approximate-only. |
| `o1 / MRT1.xyz` | native octahedral normal in `xy`, material shadow in `z` | Compare `xy` against the Forward normal debug view's `rg` and `z` against its `r` scalar view; decode octahedral normal for angular error. Do not compare the packed MRT as ordinary RGB. |
| `o1 / MRT1.z` | `materialShadow` | Compare as scalar with matching quantization/transfer. |
| `o2 / MRT2.rgb` | `sqrt(saturate(subsurfaceColor))` | The writer stores square-root encoded color. Do not compare the pre-sqrt helper field directly. |
| `o2 / MRT2.w` | toon/material ID | Compare as decoded integer/category, not RGB error. |
| `o3 / MRT3.rgb` | `baseColor` / material response | Body, Hair/Face and Eye must retain their branch-specific output semantics. |
| `o4 / MRT4` | variant-specific auxiliary | Compare only after the exact channel contract is documented. |
| `o5 / MRT5` | captured depth output | Require matching depth linearization/projection before numeric comparison. |
| `o6 / MRT6` | rim/AO/classification metadata | Compare decoded fields independently; the captured dry-path `o6.rgb` debug contract is `(ToonRimWidth,240/255,0)` for non-eye slots and zero for Eye; do not treat packed `o6.w` bytes as color. |

The implemented `native-*.exr/png` checks are Unity-only intermediates. They prove actual GPU execution and finite values, not correspondence to original MRT pixels. A report must state `referenceAvailable=false` for an output rather than fill missing reference data with zero/white.

## Registration and masks

1. Start with the saved exact camera and capture-baked mesh; no image warp is allowed for a parity claim.
2. Generate foreground masks independently from geometry/depth. Record native and Unity masks and their IoU before computing channel metrics.
3. Report both full-frame IoU and eroded-interior IoU. The eroded mask prevents antialiasing/silhouette-edge displacement from dominating material-color metrics.
4. If registration requires translation/scale/warp, preserve the unregistered result and label the adjusted result `diagnostic-only`; it cannot pass the fixed-camera gate.
5. Keep native coordinate orientation, top/bottom convention, UV flip and texture transfer function explicit. No per-image auto exposure, histogram match, color balance or contrast stretch is allowed before metrics.

## Metrics and gates

Every channel report includes valid pixel count, mask IoU, MAE, RMSE, p50/p95/p99/max absolute error, PSNR where defined, and a difference heatmap. For normals, additionally report mean/p95 angular error in degrees and vector length error. For IDs/masks, report exact-match rate and per-class confusion counts. Report channels and regions separately; a whole-frame average cannot hide a failed face or eye region.

**Algorithm gate (A):** compare helper outputs with deterministic CPU reconstruction or a native shader replay using the same float inputs. Freeze fixtures and tolerance before running. A pass here does not imply sampling, caller, Viewer or game-frame parity.

**Lossless intermediate gate (I/V partial):** only allowed when the reference pixels are lossless, linearization/quantization are known, transforms match, and exact pose/camera identity is confirmed. Tolerance is specified per channel from storage quantization and GPU precision; missing any precondition yields `not-comparable`, not pass.

**JPEG MRT gate (V approximate):** use the metrics and heatmap to rank/focus differences. Status is `approximate-only`; no universal MAE/PSNR threshold can convert it to lossless parity because JPEG quality/transfer and native exporter conversion are not the shader's quantization contract.

**Final frame gate:** requires the complete producer/consumer chain, matching display transform/exposure, same viewport/camera/pose and a user capture. P0/P1 cannot claim this gate.

## Report record

Store one JSON manifest per run under the ignored local report directory, plus immutable image paths and hashes. Required fields:

```json
{
  "schema": "hoshader.wuwa.compare.v1",
  "status": "not-comparable | approximate-only | algorithm-pass | lossless-intermediate-pass | fail",
  "scope": "P0-pose | P0-mrt | P1-material | final-frame",
  "identity": {"build": "3.8.0-resource3.8.12", "capture": "...", "variant": "fullbody", "draw": 136, "vs": "...", "ps": "..."},
  "pose": {"meshSha256": "...", "bakeSource": "per-draw-cb4-vb6"},
  "camera": {"position": [0,0,0], "forward": [0,0,-1], "up": [0,1,0], "verticalFov": 29.39495336, "aspect": 1.77777778, "viewport": [1920,1080]},
  "runtime": {"unity": "6000.3.15f1", "urp": "17.3.0", "api": "D3D11", "colorSpace": "...", "targetFormat": "..."},
  "reference": {"path": "...", "sha256": "...", "encoding": "jpeg-lossy", "available": true},
  "render": {"path": "...", "sha256": "...", "encoding": "exr-linear", "available": true},
  "registration": {"resampled": false, "maskIou": null, "erodedMaskIou": null},
  "channels": {"o3.rgb": {"validPixels": 0, "mae": null, "rmse": null, "p95Abs": null, "psnr": null, "tolerance": null, "status": "not-comparable"}},
  "limitations": ["Native reference is JPEG; numeric output is approximate-only"]
}
```

The sample's zero values are placeholders, not results. Do not store guessed values. `status` is derived from the weakest applicable gate and must not be manually promoted by an attractive screenshot.

`p1_approximate_report.py` now embeds the same contract for each run: the locked fullbody camera/viewport, baked mesh SHA256, P0 comparison and P0 reference-manifest SHA256, native VS/PS/output identity, and candidate/reference dimensions and SHA256. Each slot also records approximate channel entries for `o1.normal`, `o1.shadow`, `o2.subsurface`, `o3.baseColor` and `o6.metadata`; `o1` metrics select the matching packed channels instead of averaging unrelated RGB components and include octa-decoded mean/p95 angular error. `o6.metadata` compares the captured dry-path RGB metadata while leaving packed `o6.w` classification/AO decode as a separate pending contract. These entries retain their native output identity and debug-view hashes while explicitly remaining approximate. Their registration mask is the conservative incremental delta between adjacent native draw snapshots, which avoids comparing an isolated Unity slot against the entire accumulated native character. Missing artifacts remain `available: false`; the report stays `approximate-only` when the native source is JPEG.

Fullbody draw 127 is a known mixed-domain exception: its Eye pixel snapshot also contains a weapon-shaped primitive, while the seven-slot Unity capture contains only the eye shell. The PS hash is still recorded as an identity clue, but the fullbody Eye record is `not-comparable` until the weapon geometry/material is imported or the draw is split by a native object-level capture. Closeup draw 19 is eye-only in the current evidence.

Each channel entry now carries the candidate PNG, linear EXR, and `.linear.json` readback summary. `registration.comparisonPixels` is the exact native incremental-delta mask used for that channel's metrics. `nativePixels` and `candidatePixels` remain silhouette counts used for IoU diagnostics.

The WWMI folder has no native EXR, PNG, or float MRT export for these draws. The available native outputs are JPEG for `o0/o1/o2/o3/o5/o6`, DDS for `o4`, and DDS or JPEG for draw197 consumer inputs. The raw `.buf` streams remain lossless geometry, constant-buffer, and resource evidence. Fullbody draw127 and closeup draw19 share the same base `IB` and `VB0..VB4` hashes, while `VB6` and the per-draw VS constants differ. The fullbody Eye registration currently measures 17,182 native mask pixels against 692 candidate pixels with IoU 0.0403. Closeup draw19 reaches approximately 0.75 IoU. This difference is retained as evidence of an accumulated or mixed native draw domain and keeps fullbody Eye out of numeric parity ranking.

## Current next step

P0 first render each of the seven mapped fullbody draws at the locked 1920×1080 camera and preserve per-channel Unity float EXR plus mask. Confirm orientation, silhouette IoU and capture JPEG quality metadata. The current run is recorded at `D:\\WUWA_unpack\\work\\viewer-validation\\p0-capture-comparison.json`; the resource identity is `p0-reference-manifest.json`. `WuwaP1SlotRenderCheck` emits isolated `p1-fullbody-<slot>-material/subsurface/shadow/normal/ramp.*` outputs. `WuwaP1AccumulatedRenderCheck` emits fullbody and closeup `*-accumulated.*` outputs in native draw order (127, 128, 129, 133, 134, 136, 137 for fullbody; 19, 21, 22, 26, 27, 29, 30 for closeup), which are the candidate domain used by the per-channel report when available. `p1_approximate_report.py` produces `p1-approximate-material-report.json` for fullbody and `p1-closeup-approximate-material-report.json` for closeup; both remain diagnostic-only JPEG rankings using a native incremental registration mask. Closeup is not promoted to material parity because its draw197 MRT inputs are incomplete.
