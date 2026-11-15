# Native VisibilitySH raster: calibrated state and exact Unity production gate

Checkpoint: 2026-11-15. The retained first Unity raster run passes every packed input-word and half-depth comparison but produces zero SH. Subsequent isolated diagnostics independently calibrate the global D3D11 winding/depth-state translation and recover a working ten-instance procedural submission. Four `precise` qualifiers recover exact original native results in all twelve crossed-stage controls. The isolated Unity candidate and the actual promoted UPM shader/helper now each pass all three fixed rows: every input word, half-depth word and 12,288,000 raw SH FP16 components. This accepts the **controlled fixed-input raster producer**. Live-scene and animated-capsule integration are **not accepted**. The source/data checkpoint in [NativeVisibilitySH.md](NativeVisibilitySH.md) remains a separate, unchanged record.

The six production files are the mechanical original-program migration: the two-pass `EndfieldNativeVisibilitySH.shader`, `EndfieldNativeVisibilitySHRaster.cs`, and four stage includes in `Runtime/Shaders/VisibilitySH`. The helper records the original fullscreen depth minimum followed by ten original-sphere instances. It owns no camera inputs, render targets, clear policy, animated capsule CPU upload or renderer feature. This is not an approximate capsule AO replacement.

## Unchanged comparison contract

The independent native D3D11 raster oracle executes the original event 68/69 DXBC, original 79-vertex / 336-index sphere, exact captured constant-buffer windows and original 256 x 1 Log-SH LUT. The controlled wall fixtures declare their own clear, raster, sampler, blend and depth/stencil states. These explicit oracle settings are not claimed to be recovered runtime state-object descriptions.

Three fixed rows require every raw FP16 SH component to agree: a nonzero wall at z=300 with stencil 0 and clockwise fronts; the same wall with blocking stencil 4; and a nonzero counterclockwise-front control. No tolerance, expected raw surface, original input, capsule/CB byte, or native oracle build changed between Unity fixture v1 and packed-RT v2. The v2 amendment changes only normal upload transport and adds references to the failed attempts and checker identity.

The pre-promotion integrity review verifies 87 referenced file occurrences / 53 unique files and compares all six then-production files byte for byte with `frozen-pre-unity-v1`. Their original bytes remain physically frozen after promotion. The original native oracle audit separately checks 7,168,000 depth words, 7,168,000 stencil pixels and 28,672,000 SH components, including repeatability, stencil blocking and front-orientation sensitivity. That oracle audit does not validate Unity output.

## Retained failed attempts and packed-format transport

The first Unity run, `NativeVisibilitySH-20261115-0823`, stops during packed-normal `Texture2D` creation. It records zero formal depth draws, capsule draws or compared components. Its null-object failure cannot be reported as a shader-draw result.

The separate `VisibilityFormat-20261115-0828` probe records actual support on the RTX 4060 / D3D11 host:

| Unity format | Enum | Sample | Render | Load/store | Original marker mapping proved by that probe |
| --- | ---: | --- | --- | --- | --- |
| `A2B10G10R10_UNormPack32` | 75 | False | True | True | No: `Texture2D` sampling route unavailable |
| `A2R10G10B10_UNormPack32` | 78 | False | False | False | No |

Packed-RT v2 preserves the raw original DXGI word layout: R in bits 0–9, G in bits 10–19, B in bits 20–29 and A in bits 30–31. It uploads the original `uint` words to a structured buffer, unpacks them into a **real `A2B10G10R10_UNormPack32` typed render texture** using a compute UAV, then uses GPU `Load` and repacking to require exact original-word recovery. The production SH shader continues to sample the packed texture; no FP32 normal-texture substitute, swizzle, row reversal, remipping or fitted normal data is used.

Eight fixed markers include isolated R/G/B/A channels and mixed words. Every fixture then checks all 4,096,000 original normal words, all 4,096,000 depth words and all 256 LUT words before its formal draws. `SystemInfo` continues to report `Sample=false`; successful actual creation/binding/readback is recorded separately and does not rewrite the support query.

## Actual Unity packed-RT v2 result

Run: `NativeVisibilitySH-20261115-0834-v2`. The Unity shader compiler reports no shader messages. Three fullscreen depth draws and three ten-instance capsule draws execute. Independent analysis reads the saved raw files again rather than trusting the checker's status alone.

| Measurement | Result |
| --- | --- |
| Fixed packed marker words | 8 / 8 exactly equal |
| Input words, markers plus all three rows | 24,576,776 / 24,576,776 exactly equal |
| Half-resolution D32 depth words | 3,072,000 / 3,072,000 exactly equal |
| SH FP16 components compared | 12,288,000 |
| SH components that fail raw equality | 4,568,933 |
| Nonfinite SH components | 0 |
| Actual nonzero SH pixels | 0 in every row |

| Fixed row | Original nonzero pixels | Actual nonzero pixels | Raw component mismatches | Maximum absolute difference |
| --- | ---: | ---: | ---: | ---: |
| Wall, stencil 0, front CW | 1,023,556 | 0 | 4,094,198 | 7.40625 |
| Wall, stencil 4, front CW | 0 | 0 | 0 | 0 |
| Wall, stencil 0, front CCW | 147,688 | 0 | 474,735 | 0.010223388671875 |

The blocked row matching zero is insufficient to validate Unity stencil behavior while both unblocked rows are also zero. The exact input and half-depth results isolate useful working contracts, but do not accept the sphere VS/PS, constant-buffer binding, instancing, raster/depth state translation or SH integration. The output and complete failed source/checker/fixture snapshots remain available; no expectation was regenerated from the failing Unity output.

## Diagnostic boundary and remaining integration

A separate test-only checker, `EndfieldNativeVisibilityDiagnosticChecks.Run`, generates temporary shaders in the isolated project. Its declared probes are ShaderLab `Greater`/`Less` with known clip depths 0.25/0.75 against clear depth 0.5; a raw `uint4` echo of all 11,520 supplied CB bytes; ten mesh-instance ID markers; original-VS constant-color geometry with cull/depth variations; and original-PS variants that isolate depth/culling. It saves the temporary shader/compute source and raw results, then deletes the temporary assets. These probes do not edit production, the original checker, fixtures, original inputs or expectations. A state change requires probe evidence before a new production revision is considered.

The first diagnostic run, `VisibilityDiagnostic-20261115-0839`, reaches all four depth-comparison probes and records uniform 4 x 4 results with `usesReversedZBuffer=true`:

| ShaderLab comparison | Clip depth | Cleared depth | Actual pass | Direct native D3D comparison would pass |
| --- | ---: | ---: | --- | --- |
| Greater | 0.25 | 0.5 | True | False |
| Less | 0.25 | 0.5 | False | True |
| Greater | 0.75 | 0.5 | False | True |
| Less | 0.75 | 0.5 | True | False |

Thus the literal ShaderLab `Greater` is not equivalent to the oracle's native D3D Greater operation on this host. This is measured state-translation evidence, not a reason to edit an expectation or shader arithmetic. That diagnostic attempt subsequently fails at direct AsyncGPUReadback of the RGBA32-UInt CB echo target, before CB, instance or original-PS results. Its source/report/log remain in `frozen-diagnostic-v1-readback-failure`. The next diagnostic revision changes only diagnostic integer-target transport: GPU `Texture2D<uint4>.Load` flattens channels into an R32-UInt UAV, whose raw-readback path is already exercised in packed-RT v2. It does not replace any production texture format.

The completed second diagnostic, `VisibilityDiagnostic-20261115-0842-v2`, reproduces the four depth results and echoes all 11,520 CB bytes exactly through the integer GPU path. Its temporary shader bytes are identical to the first diagnostic. However, all eight mesh variants remain zero, including the original VS with constant output, culling off and depth comparison Always. Even the simple independent mesh-instance ID shader observes no IDs. Consequently a depth-state change alone has not been shown to fix the missing draw. This result narrows the remaining investigation to the mesh submission/input/metadata path; it does not prove a particular cause. The source/report/log and independent raw audit are retained in `frozen-diagnostic-v2-no-mesh-signal`.

The third diagnostic, `VisibilityDiagnostic-20261115-084639-778-v3`, reads the actual mesh vertex/index GPU buffers back. All 1264 vertex bytes and 672 index bytes equal the original fixture; CPU position and index views also agree. The original submesh reports vertex extent zero because its descriptor was supplied with `DontRecalculateBounds`; the explicit-descriptor control reports vertex extent 79 and bounds extents `(0.5, 0.5, 0.5)`, with unchanged GPU buffer bytes. Both instanced ID draws remain empty. A single `DrawMesh` using the original mesh does produce ID 1. This rules out the descriptor correction as a sufficient instancing fix and directs the next test to Unity's instance submission/variant path. It does not authorize replacing the ten-instance original draw with a loop of single draws.

The fourth diagnostic keeps the temporary shader source byte-identical and compares the same ten-instance geometry through standard `DrawMeshInstanced`, standard instancing with explicit `INSTANCING_ON`, and `DrawMeshInstancedProcedural` with a CPU-known count of ten. The two standard routes remain empty; the procedural route observes IDs 1 through 10 and nonzero original-VS geometry. The original ten-instance operation is retained. It is not replaced by ten separate single draws. Correct submesh vertex metadata alone remains insufficient to fix the standard instanced route.

## Independent API-state calibration

The fifth diagnostic, `VisibilityDiagnostic-20261115-085722-473-v5`, compares constant-pixel output with an independent native D3D11 state matrix while preserving the original VS, vertex/index inputs, captured CBs and analytic depth. All eighteen Unity cases, or 73,728,000 FP16 components, match native results exactly under one global mapping:

| Original native D3D11 state | Calibrated Unity command / ShaderLab state |
| --- | --- |
| `FrontCounterClockwise=false` | `SetInvertCulling(true)` |
| `FrontCounterClockwise=true` | `SetInvertCulling(false)` |
| Depth comparison `Greater` | `ZTest Less` |
| Depth comparison `Less` | `ZTest Greater` |
| Depth comparison `Always` | `ZTest Always` |
| Cull None / Front / Back | Cull Off / Front / Back |

This mapping is measured from the constant-pixel control matrix, not selected by proximity to an SH image. The opposite winding mapping fails 32,634,912 components. These results apply to the actual Linear, reversed-Z Unity / D3D11 test host; they do not claim a universal backend-independent map or recovered game runtime state-object descriptors.

With the procedural route and calibrated state, Unity output is byte-identical to the independent native recompilation of the mechanical HLSL. Both still differ from the original PS DXBC in 468 FP16 components, with maximum absolute difference 0.00390625. Native crossed-stage tests isolate that remaining difference: mechanical VS plus original PS remains exact, whereas original VS plus mechanically recompiled PS reproduces the 468 differences. Packed inputs, original constants, VS arithmetic and state are therefore not adjusted to compensate for a PS compiler difference.

## Four-precise native candidate and actual Unity result

FXC disassembly shows the reconstruction chain originally multiplies `-ndcY` by CB row 25, then multiply-adds `ndcX` with row 24, multiply-adds depth with row 26, adds row 27 and divides. Unqualified recompilation reorders the first multiplication and multiply-add. The isolated candidate constrains this original expression by declaring reconstructed denominator `_119` and world-position values `_120`, `_121`, `_122` as `precise float`. No expression, CB byte or input pixel changes.

All three fixed rows are executed again natively with four crossed pairs each: original/original, original VS/candidate PS, mechanical VS/original PS and mechanical VS/candidate PS. Every run first requires the unchanged original-DXBC baseline to equal its frozen expectation. All twelve pair outputs, totaling 49,152,000 FP16 components, are byte-exact, with no nonfinite values. This includes the nonzero opposite-winding control and the stencil-4 blocked control. The native cross-stage wrapper moves the `SV_Position` field solely to align original signature registers; that native-only field-order amendment is absent from the Unity candidate.

The independent audit checks every original fixture reference, each candidate input against its original row, the complete raw outputs, and pixel-body text equality after removing exactly the four `precise` qualifiers. `frozen-native-precise4-controls-v1` physically retains 115 files / 151,104,079 bytes of code, builds, disassembly, reports and raw output. Native candidate PS DXBC SHA256 is `19A579B13FB838B61A94B2D259218C86D2C93B1F08C356EB89755D597754D07E`; the physical snapshot SHA256 is `B1AC80DE16D9551E867D36A3783346B739AC3A7CE0765CB5531B74B02E9A27EE`.

The first actual candidate attempt, `NativeVisibilityCandidate-20261115-091153-376-v1`, stops before any formal draw because its renamed test helper still enforces the original production shader name. All eight marker words and the first row's original depth/normal/LUT input words are exact; there is no SH result from that attempt. `frozen-unity-candidate-v1-identity-failure` physically preserves the source, manifest, build and failed output rather than overwriting them.

The second actual Unity gate uses a new test-only `EndfieldNativeVisibilityCandidateV2Checks` and separately renamed test helper. It fixes that test-only name guard and declares the original submesh's first vertex 0, vertex count 79 and bounds explicitly, matching the metadata of the already exercised diagnostic route; vertex and index bytes remain unchanged. It generates a temporary shader with the four precise declarations, calibrated `ZTest Less`, and one procedural ten-instance submission. Throughout that candidate run, the original six production files, original checker, original v2 manifest, all original row fields and expectations remain unchanged. Packed marker/full-input transport, all half-depth words and raw SH equality are copied unchanged from the original checker.

Actual run `NativeVisibilityCandidate-20261115-091524-572-v2` exits successfully with no shader compiler messages. Independent analysis rereads every raw file and checks the saved candidate shader/pixel/helper identities, rather than trusting the success flag alone:

| Measurement | Candidate v2 result |
| --- | --- |
| Packed markers plus original input words | 24,576,776 / 24,576,776 exact |
| Original half-depth words | 3,072,000 / 3,072,000 exact |
| SH raw FP16 components | 12,288,000 / 12,288,000 exact |
| SH nonfinite components | 0 |
| Formal depth / ten-instance capsule draws | 3 / 3 |
| Opposite winding and stencil-4 controls | Both exact against their unchanged original expectations |

`unity-candidate-v2-independent-audit-v1.json` has SHA256 `FB25C155AD288ABAD1033FFCFA8CC2429F8DBB3C4B965B4C63B82EB8DF7C4878`. The actual run, source, build and original production bytes are physically retained in `frozen-unity-candidate-v2-exact-v1`: 336 files / 177,196,803 bytes, snapshot SHA256 `E092B185CBDE234590224C9E443CA95AF7D2843A843E9955933C2F33A8C6F7FB`.

## Minimum production promotion and caller state ownership

After that actual candidate passes, only three UPM files are promoted: the sphere PS adds the same four qualifiers; the two-pass shader uses calibrated `ZTest Less`; and the helper records one `DrawMeshInstancedProcedural` with ten instances. The depth VS, depth PS and sphere VS remain unchanged. No expected surface, original input, CB data, LUT, expression or raw-equality threshold changes. The helper also validates the already exercised explicit original submesh extent/bounds and rejects hosts outside the measured reversed-Z D3D11 contract.

`EndfieldNativeVisibilitySHRaster.D3D11InvertCullingForNativeFront(nativeFrontCounterClockwise)` is a pure mapping that returns `!nativeFrontCounterClockwise`. The renderer owns the prior invert state, applies the declared native winding before recording the draw, and restores the state it actually owned afterward. The helper itself never calls `SetInvertCulling`, never assumes the caller's prior state is false, and never resets it. It still owns no camera textures, render targets, clears, stencil provenance or animation/capsule CPU update.

`EndfieldNativeVisibilityFormalChecks.Run` and `visibility-unity-production-formal-v3.json` pin the promoted package shader/helper/includes and the accepted candidate's report/audit/freeze. The three original row objects and every expected raw file remain identical to v2. The checker loads the actual production shader and uses the actual production helper; all packed transport, half-depth and SH comparison functions remain byte-identical to the accepted candidate.

Actual production run `NativeVisibilityFormal-20261115-092046-878-v3` exits 0. Its independently reread raw output matches 24,576,776 input words, 3,072,000 half-depth words and all 12,288,000 SH FP16 components, with zero mismatches/nonfinite values and no compiler messages. All three depth draws and three original ten-instance capsule draws execute. Both nonzero winding rows match their distinct original SH surfaces; the stencil-4 row remains blocked exactly. Therefore production success is not inferred from a matching all-zero image or only from native recompilation.

`unity-production-formal-v3-independent-audit-v1.json` has SHA256 `5BD0DEFE3E8B980171BFA13B43175D59C4EB31AE0E9B41912C70E8339A6BFE70`. `frozen-unity-production-formal-v3-exact-v1` physically retains 353 files / 238,654,847 bytes, including production source, checker/build, actual raw output, and original programs, captured CB windows, sphere, LUT, controlled inputs and expectations. Its snapshot SHA256 is `5CA79BD10BF4C3AB00955D76DFD922D5387010442377E93DA1CFE31B1237715E`.

This raster checkpoint does not close the original dynamic CPU algorithm for bone transforms, foot handling, culling and capsule repacking. The captured ten-capsule CB is one frozen-pose input, not an animated upload implementation. Original captured depth/normal pixels, runtime raster/depth/stencil/sampler descriptions, scene stencil provenance and clear values are still unavailable. HoURP depth/normal ownership, real preview-scene AO, consumer interaction and original-frame appearance remain separate acceptance tasks.

## Reproduction and evidence

All research, original assets, oracle binaries and test projects below remain under ignored `Tests~`; a clean UPM checkout does not ship those original resources. Run these fixed experiments only in the isolated project, using real D3D11 and Linear color space. Historical fixtures intentionally pin the original source bytes and require their matching frozen source snapshot; the current package uses the new formal v3 entry.

```text
Unity entry: HoShader.ZMD.Tests.EndfieldNativeVisibilitySHChecks.Run
-endfieldVisibilityManifest <Research/NativeVisibilitySH_20261115/visibility-unity-fixture-packed-rt-v2.json>
-endfieldVisibilityManifestSha E9C3B0C4352F49E324F6EC5CDEB75EB6036D7A3E5A6DF2C093485277826AF7E1
-endfieldVisibilityOutput <fresh result directory>

Diagnostic entry: HoShader.ZMD.Tests.EndfieldNativeVisibilityDiagnosticChecks.Run
-endfieldVisibilityManifest <the same frozen v2 fixture>
-endfieldVisibilityManifestSha <the same SHA256>
-endfieldVisibilityDiagnosticOutput <fresh diagnostic directory>

Isolated candidate v2 entry: HoShader.ZMD.Tests.EndfieldNativeVisibilityCandidateV2Checks.Run
-endfieldVisibilityManifest <Research/NativeVisibilitySH_20261115/unity-candidate-precise4-v2/visibility-unity-candidate-precise4-v2.json>
-endfieldVisibilityManifestSha E6C5CB7CB60826A17A3A79DC1896510C3431E570631C2191FC49DF0233A50EB5
-endfieldVisibilityOutput <fresh candidate result directory>

Current production formal entry: HoShader.ZMD.Tests.EndfieldNativeVisibilityFormalChecks.Run
-endfieldVisibilityManifest <Research/NativeVisibilitySH_20261115/unity-production-formal-v3/visibility-unity-production-formal-v3.json>
-endfieldVisibilityManifestSha 572BF9FD80EE82EFBF97300B413CBCA9F1047ACF1C1D549B799D38F034B8A569
-endfieldVisibilityOutput <fresh formal result directory>

Independent raw audit:
python Tests~/ZMD_URP/Research/NativeVisibilitySH_20261115/audit_visibility_unity_v2.py
```

The audit deliberately requires a fresh output JSON rather than overwriting an existing record. Its fixed v2 input paths identify the retained failed experiment.

| Local evidence relative to `Tests~/ZMD_URP` | SHA256 |
| --- | --- |
| `Research/NativeVisibilitySH_20261115/visibility-unity-fixture-v1.json` | `EE031B7789D9087DE419F56C70787F7F8994CEE1D3978CE06D2C6355D9FB1164` |
| `Research/NativeVisibilitySH_20261115/visibility-unity-fixture-packed-rt-v2.json` | `E9C3B0C4352F49E324F6EC5CDEB75EB6036D7A3E5A6DF2C093485277826AF7E1` |
| `Editor/EndfieldNativeVisibilitySHChecks.cs` | `9036AE98FAD756B97DB9B8A8AC5543E939F2B82D1129E65CF2461304018BD7D6` |
| `UnityProject/TestResults/NativeVisibilitySH-20261115-0823/native-visibility-sh-checks.json` | `D6FAA1E627E2272AE8541842D1671269311BDBC70FFC7F9D6671F6F93D99C044` |
| `UnityProject/TestResults/VisibilityFormat-20261115-0828/visibility-packed-format-probe.json` | `C363EE44C5A1BCF2C799EF6A7A4B1E5484E18E49D94C35111B2A93840CDF1BB2` |
| `UnityProject/TestResults/NativeVisibilitySH-20261115-0834-v2/native-visibility-sh-checks.json` | `BA4CC499BC769BF69B0651CF744D4A0F7A6C95FBA7233E6937501B9DC2BF6AC9` |
| `Research/NativeVisibilitySH_20261115/frozen-failed-unity-packed-rt-v2/snapshot.json` | `ECE21DF4F70D8D98C02B01CA3606A5BE0CFD5137E23B2067DD685EEEDEE98A85` |

`packed-rt-fixture-review-v1.json` and `unity-packed-rt-v2-independent-audit.json` contain the full file inventories and independent comparisons. `frozen-pre-unity-v1` retains the six mechanical production files plus the original v1 checker/fixture/port report. `frozen-failed-unity-packed-rt-v2` retains the failed packed-RT checker/fixture, raw-result identities and complete Unity log before diagnostic work.

Later evidence is retained separately: `diagnostic-v5-native-state-independent-audit.json`, `frozen-diagnostic-v5-state-calibrated/snapshot.json`, `native-precise4-independent-audit-v1.json`, `frozen-native-precise4-controls-v1/snapshot.json`, both candidate preflight audits and their failed/successful physical freezes, and `unity-production-formal-v3-independent-audit-v1.json`. The production source audit confirms its pixel include is exactly the accepted candidate, its other three stage includes are unchanged, it never writes or resets invert culling, and the actual package path/helper are used by the formal gate. No historical failure record or original expected output is overwritten.
