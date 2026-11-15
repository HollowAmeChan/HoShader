# Native Bloom: precise chain and display checkpoint

Audit date: 2026-11-15. The production `EndfieldNativeBloom.compute` and `EndfieldNativeBloomGraph` passed the observed fixed 17-dispatch Bloom chain against unchanged original DXBC on two separately frozen current-camera inputs. Every R11 intermediate and both native352 FP32 controls were byte-identical. The fresh display session's two saved sets of 17 R11 stages and two encoded FP32 outputs were also compared directly against newly executed original DXBC, with zero changed bytes. All runs used Unity 6000.3.15f1, D3D11, Linear color space, and NVIDIA GeForce RTX 4060.

These are controlled, input-specific numerical results. Original game HDR/Bloom/LUT/final pixel payloads, the original sampler creation descriptor, the active equal-priority LUT winner, DoF/TAA/history, and final game-frame appearance are not established. Both LUT candidates are tested separately; their successful comparisons do not select a winner. Presentation RGBA8 surfaces are identity/extent evidence here, not a comparison against an original game UNORM target.

The earlier kernel measurements, original no-RDEF refusal, R11 sample-gate failure, captured size/CB table, and original program identities remain in [the historical isolated-control record](NativeBloom.md). No prior failed attempt, original expectation, or original bytecode was overwritten.

## Fixed contracts and production graph

[EndfieldNativeBloomGraph](../../../Runtime/EndfieldNativeBloomGraph.cs) owns a private compute instance, immutable per-stage raw CB buffers, and distinct exact-format R11 RenderTextures. A caller supplies the explicit stage dimensions, dispatches, CB bytes, and prior-producer edges. `Record` queues the bindings and dispatches in stage order. Produced R11 resources remain resident and become subsequent SRVs directly. No file-upload helper participates in the runtime graph.

The accepted spec is the observed 2560×1600 reference: D0…D8, U7…U0, all output surfaces `R11G11B10_FLOAT`, total R11 storage 10,922,620 bytes. Its size sequence and captured `floor(outputDimension/8)+1` dispatches are explicit. The observed heights `25 → 13 → 6` do not define a general resize policy. Raw CB prefixes remain prefilter b0/b1 448/32 bytes, downsample b0 16 bytes, and upsample b0 48 bytes, preserving float/integer bit patterns.

The graph checks D3D11 compute, 8×8×1 kernel groups, kernel arity, earlier-producer edges, exact output formats, and distinct SRV/UAV resources. Its source and intermediate textures use declared controlled bilinear/clamp/no-anisotropy sampling. The graph remains alive until submitted commands/readbacks complete. General dynamic resolution and unsupported platform behavior are outside the accepted fixed contract.

The independent original executor runs one unchanged compute program per process. It reads the actual packed R11 output and uploads those same bytes in the same R11 format for the next original dispatch. Unity retains its R11 resources on the GPU. Both paths therefore preserve identical storage boundaries while using independent execution infrastructure. Original352 receives the same FP16 HDR source used by prefilter, each path's final U0, the frozen captured CBs, and one explicitly named LUT candidate in an FP32 comparison target.

## Preserved numerical failure and minimal precision correction

The first full numerical Unity run matched stages 0…14 exactly. U1 first differed at 299 blue components/598 bytes, then U0 differed at 3,840 components/7,670 bytes. The maximum difference was one R11 storage step, `0.000244140625`, and both native352 consumers failed. Because both actual inputs to U1 were already exact, that dispatch could be isolated without changing upstream data.

The unchanged original stage15 DXBC, executed with those exact R11 inputs and captured 48-byte CB, produced `0.012695311568677425` (`0x3C4FFFFF`) at the 299 affected positions in a diagnostic FP32 UAV. The ordinary recompiled path produced `0.0126953125` (`0x3C500000`), exactly one FP32 ULP higher. A separate typed-store probe observed these adjacent FP32 values storing into different blue R11 codes on this device. This is a measured path-specific result, not a general R11 conversion-rounding claim.

Separate diagnostic standard, IEEE-strict, and `precise` recompilations isolated arithmetic reassociation. The minimal successful edit preserves the entire recovered final RHS and assigns it through one `precise float4 _EndfieldStage15PreciseOutput` before the original UAV store. It changes no expression, coefficient, sample, coordinate, CB, branch, input, expectation, or tolerance. The annotation affects the upsample kernel at all eight upsample stages; the variable name records the first isolated discrepancy.

An actual Unity probe first reproduced the old 299-component failure, then executed the temporary minimal clone against the original stage15 reference in both real R11 and FP32 targets. Both clone outputs were entirely byte-identical. Reversing that single store replacement restores the historical source exactly. Production was then changed to those exact GPU-proven clone bytes, SHA256 `796A4FEFD473E65F432F885AC28856A9654E5FD1BB2FEC57755008D175E33898`.

The old-source v3 fixture amendment changes only production-compute identity and adds the previous-manifest/precision-proof pointers. Every old input, CB, original program, expected surface, and tolerance remains unchanged. The historical precision probe itself intentionally pins the old source and is retained as evidence; it must not be silently rerun against the new baseline.

Two earlier pre-dispatch chain failures also remain preserved. Mutable source paths in the original oracle build identity were resolved with ten byte-identical historical Git blobs and three retained binaries, without rebuilding the original executor. Unity JsonUtility's empty-object representation of explicit `constant1: null` is accepted only for default/empty second-CB objects in the fixed hash-verified spec's stages that declare none; a nondefault binding is still rejected.

## Accepted source families and complete raw comparisons

| Source family | Stored FP16 source SHA256 | Provenance |
| --- | --- | --- |
| Initial fixed-camera chain | `D72B41DAFD8F7DD99F2DDCAAF3E96F4DBC7B84039BDC112B58DF074A9B2A6D52` | Current preview camera at declared unjittered pose, two explicit unshadowed Rim-light overrides, stored half readback shared by both paths. |
| Fresh Bloom display | `3B491C170E1ABDD1B04B7B813019BC7FE397FAF40A960FB36DC215B4E1F4DCC9` | Fresh display-camera source, explicit integer-load FP32-to-FP16 GPU transport; independent newly executed original chain. |

The fresh display source differs from the initial source. Its generated manifest is preserved as a new source family and is not described as an old manifest that changed only compute. The independent display report explicitly records that distinction.

| Comparison | Saved results checked | Components | Changed raw bytes | Maximum absolute error |
| --- | ---: | ---: | ---: | ---: |
| Initial-source R11 chain | 17 | 8,191,965 | `0` | `0` |
| Initial-source native352 FP32, both LUT candidates | 2 | 32,768,000 | `0` | `0` |
| Fresh display R11, both saved candidate runs | 34 | 16,383,930 | `0` | `0` |
| Fresh display encoded FP32, both LUT candidates | 2 | 32,768,000 | `0` | `0` |

The initial-source Unity report completed at `2026-11-14T23:33:24.4870381Z` (`2026-11-15 07:33:24 +08:00`). Its independent raw audit re-evaluated all 19 complete surfaces, saved XOR and difference data, first-difference CSVs, two independent orientation markers, three exact FP16 source/LUT uploads, 148 manifest/spec references, and all 13 historical oracle build files. No image alignment, flip, transpose, fit, or result-dependent orientation was used. R11 acceptance requires exact packed raw bytes, in addition to the unchanged fixed scalar comparison rule.

The fresh display Unity run records restored camera/setup state, unchanged source/implementation files, the same HDR input across both candidates, and matching intermediate chains across them. Its input transport calibration checks 221 texels. Independent offline validation then re-read 187 references, eight implementation identities, their isolated Editor copies, source-info provenance, and the original replay contracts. A new original execution performed 17 CS dispatches and two native352 draws on the fresh source. Direct comparison covers 152,917,240 saved bytes and 49,151,930 diagnostic components across 36 surfaces. All are exact; no additional Unity rerun or new expected-data fit was needed.

The fresh final U0 is `C74297C049CEFEEF00D92EE20C8046AEADD4B19F267DF9757A6242630516847A`. Native352 encoded output hashes are `DCA180120A5998E301F680AFC0BCBDD7DB6B30FF49A1EEF41912B6A68B8E1BCB` for `CharInfo_Env` and `B2EA566536E642A665FB18B76ACA2B27441DEDD1E29F7193669252A3F8274759` for `Env_Migrated_CharInfo_Volume`.

## Precise-production six-case regression

The frozen six-case checker and original fixtures were not changed. A new manifest only updates the precise-production identity and adds the preserved amendment proof. The successful regression completed at `2026-11-14T23:34:19.6095388Z` (`2026-11-15 07:34:19 +08:00`). Its independent audit checks all 2,589 formal components and every component CSV, 1,287 calibration components, four exact R11 uploads, the unchanged checker/isolated copy, the source inverse, and the 13-file historical oracle mapping.

| Controlled case | Components | Changed components / raw bytes | Maximum absolute error | Raw identical |
| --- | ---: | ---: | ---: | --- |
| Prefilter even FP32 | 512 | `0 / 0` | `0` | Yes |
| Prefilter odd R11 | 351 | `0 / 0` | `0` | Yes |
| Downsample even FP32 | 512 | `3 / 3` | `1.1920928955078125e-7` | No |
| Downsample odd R11 | 351 | `0 / 0` | `0` | Yes |
| Upsample even FP32 | 512 | `0 / 0` | `0` | Yes |
| Upsample odd R11 | 351 | `0 / 0` | `0` | Yes |

The FP32 upsample control is now exact, versus the preserved earlier 127 changed components/128 bytes. FP32 downsample retains the same three changed components/bytes within `abs(actual - expected) <= 2e-5 + 2e-5 * abs(expected)`, using the original float32 constants. It is not relabeled bit-exact. No tolerance was relaxed, and no downsample production edit was made by this checkpoint. The small controls do not exhaust all possible inputs or devices.

## Frozen local evidence

These links point to ignored local artifacts; a clean package checkout does not contain them. Original programs and replay executors remain in the unpack/research workspaces. The artifacts are source-specific and must be reproduced into fresh paths.

| Evidence | SHA256 |
| --- | --- |
| [Current production compute](../../../Runtime/Shaders/EndfieldNativeBloom.compute) | `796A4FEFD473E65F432F885AC28856A9654E5FD1BB2FEC57755008D175E33898` |
| [Production graph](../../../Runtime/EndfieldNativeBloomGraph.cs) | `E0287AAF8E275347DC2A772C7A002058F2B8701B80B459A0CDB4FFCF3CAF6B38` |
| [Captured fixed spec](../../../../Tests~/ZMD_URP/Research/NativeBloomChain_20261115/captured-2560x1600-spec.json) | `E647E71BF8F3E89874285F0A273FDD29FE935033B5BDDA7FDF962B6FB0F35EB1` |
| [Initial-source precise v3 fixture](../../../../Tests~/ZMD_URP/Research/NativeBloomChain_20261115/fixtures-camera065825-v1/native-bloom-chain-fixtures-precise-output-v3.json) | `678D63A8E907634934537B9877F687B203E271C24E9AFD483E26E83DE91175D2` |
| [Initial-source successful Unity chain](../../../../Tests~/ZMD_URP/UnityProject/TestResults/NativeBloomChainPrecise-20261115-0740/native-bloom-chain-checks.json) | `FB434391472657FB6AACC3614CC0CE2EECE0B88622E156168C5A3EF8C12215D3` |
| [Initial-source independent raw audit](../../../../Tests~/ZMD_URP/Research/NativeBloomChain_20261115/unity-chain-offline-audit-0740-v1.json) | `87047C9519D347A00368924E6C43B68C97C99A9264AA45657EE3865F63E696DD` |
| [Chain checker snapshot used for that run](../../../../Tests~/ZMD_URP/Research/NativeBloomChain_20261115/StaticCompileV4/EndfieldNativeBloomChainChecks.source.cs) | `60C559DBABAA8EB40060E6AFE1AD7E7963FC93D912EABE0C0E3C5B79DA863DA3` |
| [Preserved numerical failure](../../../../Tests~/ZMD_URP/UnityProject/TestResults/NativeBloomChainNullSchema-20261115-0718/native-bloom-chain-checks.json) | `EC4085100F6CEBDA0F189EA746E0BC5AF9E1610FC51C6138136A98097E0F593A` |
| [Stage15 original-DXBC isolation](../../../../Tests~/ZMD_URP/Research/NativeBloomChain_20261115/Stage15Isolation-v1/stage15-isolation.json) | `61CC1208BA565799DD4F2A05D79443606393E5C9AB90B9CA36D7F134A4212CAE` |
| [Actual Unity minimal-precision probe](../../../../Tests~/ZMD_URP/UnityProject/TestResults/NativeBloomPrecision-20261115-0728/native-bloom-precision-probe.json) | `38B644D3BAE31A4D9D306E582DB8C9ADCCB40F93E21B58F87136D4ABF2639E06` |
| [Independent precision-probe audit](../../../../Tests~/ZMD_URP/Research/NativeBloomChain_20261115/unity-precision-probe-independent-audit-0728-v1.json) | `011887BD7178EB656C180B39710F7188E6B6D14D3867DB861901DA462EA196F1` |
| [Frozen output-only precision proof](../../../../Tests~/ZMD_URP/Research/NativeBloomChain_20261115/production-output-only-precision-proof-v1.json) | `079A733F0D3F894097406D18984044C1B69269F19393D0FCF746ECFCA9DBDF1A` |
| [Six-case precise v3 fixture](../../../../Tests~/ZMD_URP/Research/NativeBloomChain_20261115/native-bloom-six-controls-precise-output-v3.json) | `6B9EE74F98C9344F96553AAAC99355F51918EDB6E98E12D8F1AE6878EF7ADD62` |
| [Precise six-case Unity report](../../../../Tests~/ZMD_URP/UnityProject/TestResults/NativeBloomSixPrecise-20261115-0744/native-bloom-checks.json) | `FAF6687AD711DF3D1F398C0276C555E954E1E4712F99021F7B7D960DFDF6F4CA` |
| [Independent precise six-case audit](../../../../Tests~/ZMD_URP/Research/NativeBloomChain_20261115/six-precise-independent-audit-0744-v1.json) | `C2ABD373EF05D2E07B6CE08BADD3D5CC5C4EEDE0EE13E8221A6BF5B6DA4F3B58` |
| [Fresh display Unity report](../../../../Tests~/ZMD_URP/UnityProject/TestResults/NativeBloomDisplay-20261115-0748/native-bloom-display-checks.json) | `86609669A2E8E2A1292593F4CD6A3ABCBC4A453CDD4F16143C680F68C4007A9C` |
| [Fresh-source new original fixture](../../../../Tests~/ZMD_URP/Research/NativeBloomChain_20261115/fixtures-display0748-v1/native-bloom-chain-fixtures.json) | `7AC7999665DF90DF27BF810EC5FB5375F06F5AF72222AAA5621C1718BBBC1E72` |
| [Fresh-source original-chain offline audit](../../../../Tests~/ZMD_URP/Research/NativeBloomChain_20261115/original-display0748-offline-audit-v1.json) | `63A59F896773AFB864BD2C908C16068B581D0C472D9BD9A9191FCFEE002FF358` |
| [Fresh-display independent original-DXBC comparison](../../../../Tests~/ZMD_URP/Research/NativeBloomChain_20261115/display-original-dxbc-independent-audit-0748-v1.json) | `3D8FFF64E9A210DEC37F20DF15AF3D679E3A0EFAC2C88A45CE036A0F559C365A` |
| [Independent six/display audit script](../../../../Tests~/ZMD_URP/Research/NativeBloomChain_20261115/audit_precise_checkpoint.py) | `D8A3A969F699A85527DC0A00102C4A0BEE79CF343FCCB6C119846979FA64B1D8` |
| [Historical original-oracle build-file mapping](../../../../Tests~/ZMD_URP/Research/NativeBloomChain_20261115/HistoricalComputeOracleSnapshot/historical-build-map.json) | `C4F2651C443452C53A22C603096B2D2D7AFCE56A5546421FB57A4488F09F8CAC` |

## Reproduction boundaries

`EndfieldNativeBloomChainInput.cs` is the historical initial-source preparation entry point. `EndfieldNativeBloomPrecisionChecks.cs` is the preserved pre-fix diagnostic: it intentionally pins the old `65670B94...` production compute and the original stage15 isolation fixture. It is not a current production regression entry point and must not have its hashes changed to make it run on the corrected production source. Current regressions use `NativeBloomChainChecks` with the matching precise-output fixture and `NativeBloomChecks` with its independently frozen six controls.

`prepare_native_bloom_chain.py prepare --spec <fixed spec> --source <new stored RGBA16F> --source-sha256 <explicit SHA256> --source-report <source-info.json> --output <fresh research directory>` executes the 17 unchanged original CS programs and two original352 controls. It requires a finite 2560×1600 RGBA16F source and a passing preparation report. Preserve the generated manifest as a distinct source family.

`audit_native_bloom_chain.py --manifest <fixture> --unity-report <matching chain report> --output <fresh audit JSON>` rechecks a matching chain run. For a fresh display that already saved every intermediate, run the original generator, then `audit_native_bloom_chain.py --manifest <new fixture> --output <fresh original audit JSON>`, followed by `audit_precise_checkpoint.py display --report <saved display report> --manifest <new fixture> --original-audit <original audit JSON> --output <fresh comparison JSON>`. This directly compares saved outputs without relaunching Unity. `audit_precise_checkpoint.py six --report <precise six-case report> --manifest <precise six-case fixture> --output <fresh audit JSON>` reproduces the six-case file audit.

The independent audits start neither Unity nor the game and perform no new GPU work. The original generator is a separate, declared D3D11 execution step. All audit scripts refuse to overwrite their result path. Timestamped reproductions change the audit's own hash, while the referenced source/output identities and numerical findings should remain stable for the same frozen files. A later source, camera, material, sampler, CB, program, compiler, device, or display change needs new provenance and evidence.
