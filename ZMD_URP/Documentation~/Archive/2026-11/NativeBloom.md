# Native Bloom compute: historical isolated controls

> Historical baseline record, preserved with its original measurements and source hashes. The current production precision fix, accepted 17-stage chains, fresh display comparison, and six-case regression are documented in [Native Bloom chain checkpoint](NativeBloomChain.md). The scheduler recommendation below predates the implemented `EndfieldNativeBloomGraph` and is retained as design history.

Audit date: 2026-11-15. The production `EndfieldNativeBloom.compute` has passed **six isolated controlled-input comparisons** against unchanged recovered original compute DXBC on Unity 6000.3.15f1, D3D11, Linear color space, NVIDIA GeForce RTX 4060. An independent offline audit recomputed the saved raw results and expected values. This closes those six controls, not the captured 17-dispatch chain or original game-frame rendering.

The three R11 output cases match the original packed bytes exactly. FP32 prefilter is also byte-identical; FP32 downsample and upsample pass the fixed numerical tolerance but are **not bit exact**.

## Production surface and original identities

[Production compute](../../../Runtime/Shaders/EndfieldNativeBloom.compute) exposes three separate kernels. No URP Bloom implementation is substituted. The recovered exact-symbol HLSL preserves the original per-kernel CB layouts/registers, sample coordinates, coefficients, `mad` chains, 8×8×1 thread groups, shared-memory/half packing, and boundary conditions. Entry-point names and the Unity texture-owned sampler binding name are transport adaptations.

| Package entry | Original program / kernel / variant | Original DXBC SHA256 |
| --- | --- | --- |
| `KPrefilterHighQuality` | `BloomPrefilterCS / KMain / 11`, `HIGH_QUALITY` | `39388F8E94375515FE28888AE11B9263B485141BD7ACBD90540265D42C70B9A7` |
| `KDownsample` | `BloomBlurCS / KDownsample / 0`, no keywords | `13D9669C80934A2EA22EE30509CBEB06A3B04AF0EC947A10F6C0C343B02EBDAB` |
| `KUpsampleHighQuality` | `BloomUpsampleCS / KMain / 1`, `HIGH_QUALITY` | `9FCA13C52E51E35DA8A52533228E82B78D151C2C0EE3A5C3F689EA8D2933C3E4` |

The original DXBC and recovered working sources remain in the ignored unpack workspace. Their source directory is `D:/ZMD_unpack/work/charinfo_post_recovery/post-compute-raw/ExactSymbolCS`. No original bytecode or raw texture payload is added to the package by this validation.

## Preserved failures and corrections

### Original DXBC without RDEF

The first oracle validation refused prefilter CB bindings: reflected resources were empty, while explicit b0/b1 were supplied. It failed before GPU creation. All three original programs contain `ISGN`, `OSGN`, and `SHEX`, with no `RDEF`; the initial strict executor only obtained resource bindings from RDEF reflection.

The independently frozen Compute Oracle now permits a narrowly checked fallback only for a container without RDEF and with the matching unique shader-code chunk. It disassembles the **same hash-verified original bytes**, reads a strict whitelist of SHEX declarations, verifies closed CB/SRV/sampler/UAV slot sets and minimum CB extents, and cross-checks the thread group. Internal group-shared declarations are not treated as external resources. It neither patches DXBC nor inserts RDEF nor recompiles the original program.

The report labels this route `SHEXDeclarationsViaD3DDisassemble`, marks generated binding names as synthetic, and records shader-code-chunk, declaration, and disassembly hashes. Eighteen SHEX validation controls and 34 earlier strict-validation controls passed. A new self-compiled calibration deliberately stripped RDEF, preserved its SHEX payload, and exercised this fallback; all three 13×9 format outputs matched the previous calibration bytes and expected values. Those calibration shaders are explicitly separate from original game programs.

The original refusal is retained under `Research/NativeBloom_20261115/fixtures-v1/prefilter-even-f32/validate.stdout.txt`. The old tool source/binaries and old evidence were preserved when the new tool was frozen.

### Unity R11 Texture2D sample gate

The first Unity run, `NativeBloom-20261115-063559`, completed FP32 and FP16 calibration but stopped at `SRV format unsupported: R11G11B10_Float`, with **zero formal Bloom dispatches**. It already used the correct `GraphicsFormat.B10G11R11_UFloatPack32`; changing a legacy TextureFormat name was not the solution.

On this actual Unity/device combination, the recorded R11 capability queries are `Sample=false`, `Render=true`, `LoadStore=true`. The Texture2D constructor has the same Sample validation gate. The corrected checker therefore creates an actual R11 RenderTexture UAV/SRV, uploads original packed uint data through an independent exact-value helper, reads that R11 resource back, and requires **every packed byte to equal the input before binding the same resource as SRV**. It does not bind an FP32 texture in its place. An unpreservable payload or substituted format fails visibly.

Four such uploads passed: one calibration input, one downsample input, and the two upsample inputs. Upload helper dispatches are counted separately from the six formal producer dispatches. These helpers solve file-backed test transport; an ordinary GPU Bloom chain should pass its existing R11 outputs directly to the next stage, without per-frame CPU upload/readback helpers.

## Comparison contract and results

[EndfieldNativeBloomChecks.cs](../../../../Tests~/ZMD_URP/Editor/EndfieldNativeBloomChecks.cs) first runs an independent `SV_DispatchThreadID` marker on 13×9 targets in FP32, FP16, and R11. It checks predetermined asymmetric coordinates and known raw uploads at fixed `[y*width+x]` positions. All **1,287 calibration components** independently audited with zero error. There is no image fit, vertical flip, transpose, or result-dependent orientation choice.

Formal tests bind original raw CB bytes through Constant ComputeBuffers, explicit controlled LinearClamp sampling, exact SRV/UAV formats, and declared dispatch counts. Readback uses AsyncGPUReadback without a destination-format conversion. R11 retains its packed uint32 evidence and is decoded to exactly three diagnostic components, with no invented alpha.

The predeclared scalar test is `abs(actual - expected) <= 2e-5 + 2e-5 * abs(expected)`, using the checker’s float32 constants. Nonfinite output fails. R11 additionally requires identical packed raw bytes, so a quantization-step difference cannot pass merely through a scalar tolerance.

| Controlled case | Output | Components | Maximum absolute error | Changed components / raw texels | Packed/raw identical |
| --- | --- | ---: | ---: | ---: | --- |
| Prefilter even | 16×8 FP32 RGBA | 512 | `0` | `0 / 0` | Yes |
| Prefilter odd | 13×9 R11 RGB | 351 | `0` | `0 / 0` | Yes |
| Downsample even | 16×8 FP32 RGBA | 512 | `1.1920928955078125e-7` | `3 / 3` | No |
| Downsample odd | 13×9 R11 RGB | 351 | `0` | `0 / 0` | Yes |
| Upsample even | 16×8 FP32 RGBA | 512 | `3.5762786865234375e-7` | `127 / 80` | No |
| Upsample odd | 13×9 R11 RGB | 351 | `0` | `0 / 0` | Yes |

All **2,589 formal components** are finite and within the fixed tolerance. The downsample FP32 result differs in three raw bytes; upsample differs in 128 raw bytes. These measured differences are preserved, not relabeled as byte equality. Their particular compiler/arithmetic cause is not established by this audit.

Controls cover threshold/soft-knee and luminance weighting, NaN/Inf/negative sanitation, FP16 input, non-half-representable and half-subnormal inputs, odd/even overdispatch, original shared-memory half packing, bicubic sampling, both `_Params.y=0` interpolation and `_Params.y=1` addition, and R11 storage. They are small declared controls, not exhaustive input-space coverage.

The independent offline script verifies saved raw data against original oracle outputs, diagnostic decodes, all-component CSVs, upload bytes, 51 manifest file references, and 13 frozen oracle files. It performed no new GPU execution. The successful Unity run completed at `2026-11-14T22:42:45.0095797Z` (`2026-11-15 06:42:45 +08:00`).

## Captured reference graph and CB contract

The following is the **observed fixed graph** for `FrameAnalysis-2026-11-15-014558`, reproduced from the separately frozen [live post binding audit](LivePostBindings.md). `D0` is prefilter; `D1…D8` are downsample outputs; `U7…U0` are upsample outputs. All 17 outputs are single-mip, single-sample, non-sRGB `R11G11B10_FLOAT`. HDR is the captured 2560×1600 `R16G16B16A16_FLOAT` source also bound to Uber352 t0.

| Event | Output | Kernel | t0 / low | t1 / high | Output extent | Dispatch X×Y×Z |
| ---: | --- | --- | --- | --- | --- | --- |
| 120 | D0 | Prefilter HQ | HDR | — | 1280×800 | 161×101×1 |
| 121 | D1 | Downsample | D0 | — | 640×400 | 81×51×1 |
| 122 | D2 | Downsample | D1 | — | 320×200 | 41×26×1 |
| 123 | D3 | Downsample | D2 | — | 160×100 | 21×13×1 |
| 124 | D4 | Downsample | D3 | — | 80×50 | 11×7×1 |
| 125 | D5 | Downsample | D4 | — | 40×25 | 6×4×1 |
| 126 | D6 | Downsample | D5 | — | 20×13 | 3×2×1 |
| 127 | D7 | Downsample | D6 | — | 10×6 | 2×1×1 |
| 128 | D8 | Downsample | D7 | — | 5×3 | 1×1×1 |
| 129 | U7 | Upsample HQ | D8 | D7 | 10×6 | 2×1×1 |
| 130 | U6 | Upsample HQ | U7 | D6 | 20×13 | 3×2×1 |
| 131 | U5 | Upsample HQ | U6 | D5 | 40×25 | 6×4×1 |
| 132 | U4 | Upsample HQ | U5 | D4 | 80×50 | 11×7×1 |
| 133 | U3 | Upsample HQ | U4 | D3 | 160×100 | 21×13×1 |
| 134 | U2 | Upsample HQ | U3 | D2 | 320×200 | 41×26×1 |
| 135 | U1 | Upsample HQ | U2 | D1 | 640×400 | 81×51×1 |
| 136 | U0 | Upsample HQ | U1 | D0 | 1280×800 | 161×101×1 |

`U0` is the actual resource later bound to Uber352 t1. Every stage has a distinct output resource in this capture; no stage aliases its output with a currently bound input. The offline audit also re-read the physical CB windows and verified their frozen hashes.

| Kernel | Minimal declared CB extent | Read semantics |
| --- | --- | --- |
| Prefilter HQ | `CB0UBO` b0: 448 bytes; `CB1UBO` b1: 32 bytes | b0 c0 = full HDR `_ScreenSize`; b0 c27.x = exposure. b1 c0 = output `_TexelSize`; b1 c1 = `_BloomThreshold`. |
| Downsample | `CB0UBO` b0: 16 bytes | c0 = output `_TexelSize`. Its z/w remain reciprocal **output** dimensions as captured; do not replace them with input reciprocals. |
| Upsample HQ | `CB0UBO` b0: 48 bytes | c0 = `_Params`; c1 = low input `_BloomBicubicParams`; c2 = output `_TexelSize`. |

The full physical captured windows are larger: prefilter b0 is 3328 bytes, all other Bloom CB windows are 256 bytes. The shader’s declared/read extent must not be confused with that allocator window. Unread trailing lanes are not additional semantic parameters.

For these frames, exposure.x is `1`; threshold is `(0.5225216150283813, 0.2612507939338684, 0.5225416421890259, 0.9568615555763245)`; every upsample `_Params` is `(0.7699999809265137, 0, 0, 0)`. The source setting `0.8` is not the captured scatter input. Captured upsample uses the interpolation branch; the addition branch is a separate controlled test. Preserve captured float32 bytes for a fixed-reference replay rather than rounding decimal values.

Prefilter thresholds sampled HDR before its exposure multiplication. Do not pre-expose its source and then apply exposure again. Each captured dispatch dimension is `floor(outputDimension/8)+1`, including an extra group for dimensions divisible by eight. Preserve original inclusive/strict masks and downsample barriers; do not introduce early exits into the original shared-memory program.

## Minimal next scheduler: recommendation, not implemented here

1. Start with an explicitly named fixed 2560×1600 captured-reference route and the table above. Own the compute instance and its 17 exact-format RTs within one preview/display session. Their total R11 storage is 10,922,620 bytes; the first implementation does not need aliasing. Fail on format substitution. A general resolution/mip rounding policy remains separate work: the observed `25 → 13 → 6` heights must not be replaced by an assumed iterative floor/ceil rule.
2. Keep stage-specific raw CB buffers alive and immutable until consumption finishes: prefilter b0/b1, eight downsample b0 buffers, and eight upsample b0 buffers. Record ordered CB/texture binding and dispatch commands together; the installed Unity API supports `CommandBuffer.SetComputeConstantBufferParam`. Do not rewrite one shared CB repeatedly before submitting a queue of dispatches that still reference it.
3. Execute prefilter, D1…D8, then U7…U0 in order, using the exact low/high graph and R11 storage at every boundary. A produced RenderTexture becomes the next SRV directly. The file-upload helper is test-only transport and is not part of this runtime graph. Keep a resource’s input and output views distinct within a dispatch.
4. Return U0 and bind it to the existing native352 consumer’s Bloom input, alongside the same HDR source used by prefilter. Keep captured consumer strength/tint, LUT, exposure, and encoded-output transport in their own established contracts. Missing Bloom must not silently become a black texture while retaining native352 strength: that changes the native base-scene contribution.
5. Before accepting that integration, execute the unchanged original DXBC across all 17 stages on a declared controlled HDR payload, preserving each R11 output as the next stage’s input. Compare every Unity stage against that independent chain, then check the native352 consumer. Six isolated kernel passes do not establish accumulated chain or final image equality.

## Remaining authority boundaries

- The two frozen game frames contain resource descriptors and CB data but **no original HDR, Bloom, LUT, or final texture pixel payloads**. This work cannot compare against absent game pixels.
- Serialized sampler state ID 85 and the logged sampler handle do not establish its original D3D11 creation descriptor. Tests use controlled `MinMagMipLinear/Clamp` sampling. Exact controlled results do not prove the game used that descriptor.
- The active equal-priority LUT/environment winner, general runtime exposure producer, dynamic resolution policy, full 17-stage numerical chain, and final material/game-frame appearance remain outside this acceptance.

## Frozen local evidence

These links reference ignored local artifacts. A clean package checkout does not include them. External oracle evidence is under `D:/ZMD_unpack/tools/EndfieldNativeComputeReplay`; its original bytecode was never modified.

| Evidence | SHA256 |
| --- | --- |
| [Production compute](../../../Runtime/Shaders/EndfieldNativeBloom.compute) | `65670B94E6C75EBA98659FDFFBD8E5159F04F784BC47C59609E955A6644B5F42` |
| [Checker source audited with matching current isolated-project copy](../../../../Tests~/ZMD_URP/Editor/EndfieldNativeBloomChecks.cs) | `73906215FB76F9448D578462319DAC601B733CD90C2EE0B6676E704FACF8041B` |
| [Six-case fixture manifest](../../../../Tests~/ZMD_URP/Research/NativeBloom_20261115/fixtures-v2/native-bloom-fixtures.json) | `559ADBFF258B2F0C576B2B9F58C59C709FBD4A125DB28ADDE1A9D8200035CAA2` |
| [Successful Unity report](../../../../Tests~/ZMD_URP/UnityProject/TestResults/NativeBloomR11-20261115-0640/native-bloom-checks.json) | `CDFA8C817C1B578FA75A2E112BF9C9A89F291FA1683CA1C24BF411744E6C7D99` |
| [Independent offline raw/expected audit](../../../../Tests~/ZMD_URP/Research/NativeBloom_20261115/UnityPassAudit-0640-v1/native-bloom-unity-pass-audit.json) | `087C88239B6460D642A2AAB2939ADD93D9C4E135E44DE51599208D8C2C6C0B06` |
| [Read-only audit script](../../../../Tests~/ZMD_URP/Research/NativeBloom_20261115/audit_native_bloom_unity_pass.py) | `84A8B261338B7FE0867D6B3D2AC2423691322750D125B20BD7E19D57503B6993` |
| [Fixture preparation script](../../../../Tests~/ZMD_URP/Research/NativeBloom_20261115/prepare_native_bloom.py) | `94F938DFDDB69ED3645E2DDF241E5F61371F95C0380A81FDDF1393054EEC37C8` |
| [First no-RDEF oracle refusal](../../../../Tests~/ZMD_URP/Research/NativeBloom_20261115/fixtures-v1/prefilter-even-f32/validate.stdout.txt) | `34D966449820ED1E95AA6920EAC31C5991877B56BA6E766BB4BA0A3EF443D159` |
| [First Unity R11 Sample-gate failure](../../../../Tests~/ZMD_URP/UnityProject/TestResults/NativeBloom-20261115-063559/native-bloom-checks.json) | `2353077DDEEC7C504C6E362F1035ECDA7498A1D9106EF0A94018B7941C865069` |
| Oracle managed DLL, `bin/Release/net10.0-windows/EndfieldNativeComputeReplay.dll` | `F9153B2FF697B049B38BF9BDB0EED41644566513113AA7A3AE9653D25EA7FF14` |
| Oracle apphost EXE, same directory | `BA71EC2A7A73793DB8BE94C58CC8853980818DC11B0BE04026421E5D3E03AF9E` |
| Oracle `evidence/tool-build-identity-shex-v1.json` | `F333B690F2C13F5BC8E97EC264873C535AF03DE20EE27580B93D22DA911CE437` |
| Oracle `evidence/calibration-v3-shex/calibration-report.json` | `300635CF41FA3ABC024BA9898B78B6F6A181851CE05801E307AAA4A26ECB322B` |

The audit script refuses to overwrite an existing audit directory. Reproduction uses a fresh `--output` below the designated research directory. Its generated UTC timestamp changes a reproduced audit’s own hash; input/result hashes and numerical findings should remain unchanged.
