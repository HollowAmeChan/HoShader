# Whole original Iris pixel-program parity audit

Updated 2026-11-14. This records **Iris20 v2: 20/20 PASS** and a separate **EyeFrame8: 8/8 PASS** after correcting native raw-palette planar-light composition. A later **IrisOrdering20: 20/20 PASS** reuses the original Iris20 rows and additionally rejects an actual GPU CP13/main reorder. These fixed report/source snapshots are distinct. All rows use material type 4 (Iris), the complete unchanged selected original Iris PS, explicit synthetic resources and raw PS-input varyings. The principal production comparison uses a temporary raw-varying vertex adapter followed by the unchanged production `EndfieldFragment` source. Four default-input Iris20 controls additionally use the actual unmodified production vertex entry point. This distinction is part of the result, not a claim of arbitrary production-vertex or original-model coverage.

Iris20's maximum absolute RGBA error is `4.76837158203125e-7`, with maximum reported component-relative error `2.534526970521256e-7`. Corrected EyeFrame8's maxima are `1.1920928955078125e-7` and `1.80594838639081e-7`. Iris20's one required omitted-main-composition GPU negative is rejected by `0.0578303337097168`. These controlled consumer results do not establish an original game frame, complete Iris variants, a live animation/skinning producer or final character-interface scene parity.

## Evidence identity and retained chronology

The three earlier production reports record Unity `6000.3.15f1`, NVIDIA GeForce RTX 4060, Direct3D11 and Linear color space. Iris20 ran `2026-11-14T08:43:40.0334659Z`–`08:43:54.5754834Z`; EyeFrame8 first ran `08:51:00.5639004Z`–`08:51:09.7485211Z` with 2/8 PASS, then `08:54:22.0525848Z`–`08:54:32.8769363Z` with 8/8 PASS. The passing reports have `passed=true` and empty `error`. Original bytecode/resources and generated outputs stay in ignored local research/test directories, outside the UPM distribution.

| Evidence | Local path | SHA-256 |
| --- | --- | --- |
| Iris20 production report | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\20261114T084340049Z\native-material-replay-checks.json` | `2BC5A98AD4A2A248E9EEA35A15930B35A21426C67C82004C6E460854BC905C0F` |
| Iris20 frozen original-output manifest | `D:\ZMD_unpack\work\native_dxbc_replay\iris-matrix-20261114-v2\iris-consumer-matrix-fixtures.json` | `79A16BFA5BD73647618C3E8444AC30DA93A6785CF591D62FBCF4ED1AEC17E1AA` |
| Iris20 original generation/facing/varying report | `D:\ZMD_unpack\work\native_dxbc_replay\iris-matrix-20261114-v2\iris-matrix-results.json` | `C61E68652806DA0843AF522649EE548BE108079D92688C7A589A1B0C124D7396` |
| Iris20 independent source/resource audit | `D:\ZMD_unpack\work\native_dxbc_replay\iris-matrix-20261114-v2\iris-independent-audit-commitcheck.json` | `66DE470C7679E9934F6422066453D11806C8A1BA469C40854DFA33B19A38A5F0` |
| EyeFrame8 original-output manifest | `D:\ZMD_unpack\work\native_dxbc_replay\eye-reference-frame-20261114-v2\eye-frame-consumer-fixtures.json` | `0B84FAD217D7667A5AA8B02CEC5F23D12DC1261145A6178FC28AFA546D6EEE41` |
| EyeFrame8 original generation/seven-MRT report | `D:\ZMD_unpack\work\native_dxbc_replay\eye-reference-frame-20261114-v2\eye-frame-results.json` | `2ED628CE992BFEB7EDBA3ED87A2CDBBBB69D2C30B5D1B5BB7FA1D0583C5AF949` |
| EyeFrame8 independent original byte audit | `D:\ZMD_unpack\work\native_dxbc_replay\eye-reference-frame-20261114-v2\eye-frame-independent-audit.json` | `6EC6B701C87280F5CB1127257BDED61BC456881D23957ADC00C9087BD6269533` |
| EyeFrame8 first failed production report | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\20261114T085100574Z\native-material-replay-checks.json` | `F12925A18FEEEE3DAE61A5A15E57AE2F257A884FD8C88F03FCC14B9A04CC9F03` |
| EyeFrame8 corrected production report | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\20261114T085422062Z\native-material-replay-checks.json` | `9487091FD85952D7B93F7D3144025DDEA96F3FCDDAA1F59416C90843ECDE3A4C` |
| CPU-only document evidence read-back | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\WholeIrisEvidenceReadback_20261114.json` | `A9136414830B15D4B190B8A9779978351A3782D22E700F347EFFECC760FCA21D` |

Every material oracle executes original `M_actor_endminf_iris_01`, native entry 30 / parameter entry 4, pixel DXBC SHA-256 `2FED357C703E0C981455A06D6E4E809CDB519AEBCA2838365137FDD5C8944B1E`. The exact-symbol HLSL interpretation identity is `73848ED1F1C3E4F76A392E0C045B67D5E57FA6F038B7AB2785D5D4B973FF7D35`; that text is not the executed oracle. The original replay executable is `E847B83DC8A2C54BCAA53D4352C67CDEA2D4AB794D8F532ADB3297239BB262B4`. All material native reports record `originalPixelShaderUnchanged=true`, validated varying signature and one original draw. Native keywords are `HG_ENABLE_PER_OBJECT_MV`, `HG_ENABLE_SCREEN_SPACE_SHADOW_MASK`, `SRP_INSTANCING_ON`, `_DIFF_RAMP_ON`, `_EYE_HIGHLIGHT`, `_MATCAP_ON`.

The test-runner source snapshot recorded by the three earlier production reports is `FE7DEFE4171EFADFAA89AAD5EA137BB8FE0AB78C70F448750D566BFD19324000`. This is the runner identity recorded by those executions, not a statement that later test-infrastructure edits still have that hash. The original expected values are unchanged complete-DXBC hardware output, never a CPU copy of the production formulas, a recompiled decompilation or a fitted image.

## Independent CPU read-back

This audit started no Unity, Player, D3D or GPU execution. It re-read the existing reports and actual bytes using `Tests~/ZMD_URP/Research/audit_iris_document_evidence_20261114.py`, SHA-256 `F25589264DB8E87B3CCB6F3FD5B6294EFA6023F7F21D971FB256DBD384320ED9`. The read-back JSON linked above records its checks and the separate source snapshots.

| Rechecked original/production record | Iris20 | Corrected EyeFrame8 | Result |
| --- | ---: | ---: | --- |
| Manifest row input, native report, pixel and RT0 hash links | 20 rows | 8 rows | File identities match both original manifests and production observations |
| Original constant-buffer bindings | 160 | 64 | Inline values repacked to little-endian float32 match byte count and SHA-256 |
| Original texture bindings | 260 | 104 | Actual file hash/length and declared rowPitch × height × depth match |
| Original typed-buffer bindings | 60 | 24 | Actual files match recorded byte count/SHA-256 |
| Original material RT0/RT1 files | 40 | 16 | Finite, correct hashes; RT0 uniform 16 × 16 RGBA32F; exact float32 center identity |
| Production texture-upload records | 80 | 32 | Source hashes match actual files |
| Production EXRs | 145 | 56 | Uncompressed FLOAT RGBA, 17 × 17; every component finite and decoded center equals the corresponding report field |
| Raw-varying GPU read-backs | 80 (20 × 4) | 32 (8 × 4) | Exact reported normal/tangent/UV-depth/position identity, all errors 0 |
| Actual unmodified production-vertex controls | 4 | 0 | Four selected default inputs match original expected exactly; no such control is claimed for EyeFrame8 |

The 145 Iris20 EXRs comprise 20 each color/facing/normal, 80 raw-varying, four unmodified-vertex and one omitted-S output. Their sorted filename/hash identity-list SHA-256 is `83D63C62257644AEBCB7F20032FBE73BA856F70E9D68131A8842AD6F46444877`. EyeFrame8's 56 EXRs comprise eight each color/facing/normal plus 32 raw-varying, with identity-list SHA-256 `B08B774B249D0CBAC0CDCF1AE6FB550AB4182868C2114761D8F560D5B2D0F50A`. The digest format is UTF-8 `<filename>\t<uppercase SHA-256>\n`, sorted by filename with trailing newline; these are identity digests, not spatial original-versus-production error metrics.

The failed EyeFrame8 run's 56 EXRs were also decoded and verified against its retained observations, all finite. Their original expected/input/report/pixel/RT0 and four raw-varying identities match the corrected run in every row. The expected manifest and tolerances are unchanged. Independently of production, 12 original three-MRT varying calibrations plus eight original seven-MRT frame calibrations were re-read: 160 CB bindings, 260 texture bindings, 60 typed-buffer bindings and 92 raw target files all match their hashes/bytes. The separate original-calibration shader outputs are not substituted for the original material PS expected color.

## Explicit fragment-input adapter and vertex boundary

The original material oracle uses a synthetic fullscreen vertex shader that emits each manifest's constant raw N/T, UV and world/material position. The UPM test clone retains the normal production `EndfieldFragment` source, but replaces the vertex entry point with an adapter that calls `EndfieldVertex`, fixes clip Z/W to 1 and overrides `normalWS`, `tangentWS`, `uv` and `positionWS` with the manifest float32 inputs. A wrapper exposes the four raw-varying debug returns or dispatches to `EndfieldFragment` at mode zero. The adapter is isolated test infrastructure; it is not shipped as the character's vertex stage.

For each row, the declared float32 varying values are checked against the unique literal assignments in the hashed original synthetic VS text. Four separate production GPU read-backs then verify raw N, raw T including W magnitude/sign, UV plus clip Z/W, and material position. All 112 read-back observations across the two passing suites have zero error. This avoids silently comparing raw original nonunit/nonorthogonal inputs with per-vertex-normalized UPM inputs. It establishes the tested fragment-input contract, not original model VS/skinning equivalence or arbitrary interpolated gradients.

Exactly four Iris20 rows have default N `(0,0,-1)`, T `(1,0,0,1)`, UV `(0.5,0.5)` and position `(0,0,2)`: `unit-front`, `unit-back`, `base-tintalpha0`, `base-tintalpha-hdr`. Each has a separate single draw using the real unmodified production vertex and fragment entry points; each recorded and decoded RGBA error is 0. These four controls do not extend that vertex result to nonunit/fractional-W/nonorthogonal rows, off-center UVs or the noncentral EyeFrame8 position. EyeFrame8 has no default-input row and no unmodified-vertex control.

The 12 original Iris varying calibrations directly observe N/facing, T, UV and position Z across the selected unique frames. The later seven-MRT calibration additionally directly observes all three original CB2 frame float4 columns and all three position components. Production's four raw-varying read-backs do not directly return its uploaded palette columns; that binding is inspected in the runner and tested through the active full-fragment results below. No direct production-palette read-back is implied.

## Controlled material/sampling contract

The environment is Dry native CustomTint, explicit GPU-linear CB values, no punctual lights, no Auto IV and source fog bypass. CP12.x=1 disables the default rim in these selected inputs. The actual UPM material consumer and native-property block are configured from the original resource/CB contract; no Inspector color conversion is substituted for raw original linear float4 values. Native alpha-premultiply is not activated in these suites, and expected output alpha is always 1. The varied base-tint alpha still affects Iris scattering/CP13 authored color, distinct from opaque Skin raw-AO semantics; this is not nontrivial output-alpha/premultiplication coverage.

Three frozen nonconstant one-mip float32 textures are active:

| Original binding | Extent / source sampler | SHA-256 |
| --- | --- | --- |
| t11 `_DiffRampMap` | 4 × 1, linear clamp, explicit LOD0 | `633D4CB5964162EB41CA96F2774C5F795C6E90721C829ECD629C74BB12E022E5` |
| t13 `_BaseMap` | 4 × 4, linear repeat | `F0510543CA38E383D1F16A43CF24C4D02441BC8C906347EEF197CC0F20A15A9C` |
| t14 `_MatcapTex` | 4 × 4, linear clamp | `4EC7445A6B59992431F87B05D503768B621B590D25352FB2AA58F74434F7C58E` |

Production preserves raw rows in linear RGBAFloat with bilinear filtering and no mip generation. Whole original RT0 is constant because all material varyings are constant, while texture contents themselves are nonconstant. Sampling tests therefore exercise meaningful different texture addresses but do not model real-screen derivatives, minification, compression or authored mip chains. The camera/target contract remains perspective, origin/identity camera, FOV 60°, aspect 1, HDR on, post/AA/dither off; production is 17 × 17 with center on the controlled view axis versus a uniform original 16 × 16. EyeFrame8's overridden material position is independently synthetic relative to raster clip position, exactly as in its original synthetic VS.

Each row has synchronous compilation before its one formal color draw, one facing-oracle draw and one normal-diagnostic draw. Raw-varying and vertex controls have separately reported draw counters and are not counted as retries/warm-up of the color draw. Only center RGBA is compared for color parity. All targets are scanned for nonfinite values, without claiming full-image spatial equality. The all-component fixed gate is:

```text
maxAbsoluteError = max(abs(actual.rgba - expected.rgba))
tolerance = 2e-5 + 2e-5 * max(abs(expected.rgba))
pass = maxAbsoluteError <= tolerance && nonfiniteComponents == 0
```

## Iris20 v2 observations

All rows pass their fixed tolerance and facing/raw-input checks.

| Case | Facing | Maximum absolute RGBA error |
| --- | --- | --- |
| `unit-front` | Front | 0 |
| `unit-back` | Back | 0 |
| `inside-unit` | Front | 5.960464478e-08 |
| `outside-highlight` | Front | 1.788139343e-07 |
| `inside-repeat` | Front | 5.960464478e-08 |
| `tangent-length2` | Front | 5.960464478e-08 |
| `normal-length2` | Front | 5.960464478e-08 |
| `both-length2` | Front | 5.960464478e-08 |
| `nonorthogonal` | Front | 0 |
| `nonorthogonal-negative-hand` | Front | 5.960464478e-08 |
| `nonorthogonal-quarter-hand` | Front | 0 |
| `nonorthogonal-negative-fractional-hand` | Front | 5.960464478e-08 |
| `parallax-off` | Front | 5.960464478e-08 |
| `matcap-rgba-alpha0` | Front | 5.960464478e-08 |
| `matcap-rgba-alpha1` | Front | 5.960464478e-08 |
| `base-tintalpha0` | Front | 0 |
| `base-tintalpha-hdr` | Front | 0 |
| `cp13-post-main` | Front | 4.768371582e-07 |
| `hdr-exposure` | Front | 0 |
| `partial-shadow` | Front | 0 |

The matrix includes raw normal/tangent scaling, nonorthogonality, positive/negative fractional tangent W, off-center/repeated UVs, parallax off, separate Matcap texture-RGB/material-alpha and texture-alpha/material-RGB paths, tinted base alpha, colored CP13 post-main output, HDR exposure and strengthened partial shadow. These are selected nonconstant-resource cases, not an exhaustive product.

The single required `cp13-post-main` negative replaces the unique native main-composition return with identity in a temporary production clone and performs one additional GPU draw. Its actual error `0.0578303337097168` exceeds `max(0.001,tolerance*100)` and remains finite, so omission of S is rejected. Despite the case name, this is an **omitted-S negative**, not an actual CP13-reordering mutation. The correct CP13 post-S cut is separately audited in source; this run must not be claimed to reject every wrong CP13 placement on GPU.

## EyeFrame8 original formula and independent source-cut check

The original non-skinned CB2 fallback loads raw float4 columns 0–2 without independently normalizing or inverting them. Scalar CB2[19] has flag mask `16` (`0x10`) clear in all eight cases. Source Iris lines 736–755 evaluate, using raw native light L and palette columns X/Y/Z:

```text
local = (dot(L,X), dot(L,Y), dot(L,Z))
local *= rsqrt(max(dot(local,local), FLT_MIN))
projected = X*local.x + Z*local.z
planarLight = projected * rsqrt(max(dot(projected,projected), FLT_MIN))
```

`FLT_MIN=1.1754943508222875e-38`. This is dot-column projection and reprojection of local X/Z. It is not inverse-object transformation. No local-Y epsilon is introduced. Tilted X/Z columns can produce nonzero **world Y**, which must be retained; the `rawWorldXZ` JSON label names local-X/Z reprojection, not a command to clear world Y. Identity frame plus exactly vertical light yields zero projected vector, zero planar light and ramp U=0.5; the source does not invent a direction there.

The original generator `D:\ZMD_unpack\tools\EndfieldNativeShaderReplay\prepare_eye_frame_replay.py`, SHA-256 `423B507CC79827A26AF1A0A684AEFEE7C02802B6EFE4D6801083CB0D03685FDF`, starts from the frozen Iris20 v2 `nonorthogonal` input and unchanged nonconstant resources. Each original frame has one complete unchanged-material PS draw and a separate seven-MRT observation draw of columns X/Y/Z, raw N/facing, raw tangent, UV/position XY and position Z/flag. All raw frame/varying outputs match submitted float32 bytes exactly. These calibrated original frame changes precede, and are independent of, the production planar-light fix.

The document read-back additionally re-evaluates the original assignment cut using **actual per-row CB values**, not the generator's hardcoded Matcap seed. Every row's `_MatcapNormalScale=CB6[17].y` is `0.8999999761581421`, exactly the mapped `_EyeMatcapNormalScale` and `.9f` seed. The complete material CB6 remains bit-identical to the frozen source input; t11/t13/t14 resource descriptors/files are unchanged and nonconstant. All eight recomputed local/normalized local/reprojected light/lighting N/ramp U fields match their recorded source cuts within `1e-14`. This is a CPU source-cut cross-check, not another full-shader hardware comparison or a replacement for original expected color.

| Original output pair | Raw float32-center maximum RGB difference |
| --- | --- |
| `identity` vs `tilt-z40` | 0.013871133327484131 |
| `identity` vs `tilt-x35` | 0.003605961799621582 |
| `identity` vs `nonuniform-scale` | 0.064816415309906006 |
| `identity` vs `skew` | 0.060625553131103516 |
| `identity-vertical` vs `skew-vertical` | 0.032720804214477539 |

All five differences are active. The pure Y-yaw control preserves the local XZ plane and is bit-identical to the identity output. These controls distinguish a frame-sensitive problem from an inactive constant-texture or identical-output test.

## EyeFrame8 retained failure and corrected results

The first run passes only `identity` and `yaw-y40-control`; six other cases fail. Its runner, manifest, original input/report/pixel/RT0 hashes, expected RGBA and raw-varying read-backs are preserved exactly in the corrected run. Only the two source-snapshot files listed later differ. The current native path calls `EndfieldEyeNativePlanarLight` with raw `EndfieldSkinReferenceAxes`, implementing the source dot-column/FLT_MIN contract above. The retained compatibility `EndfieldEyePlanarLight` inverse-object/Y-epsilon helper is not the native binding used by this result.

| Case | First maximum RGBA error | Corrected maximum RGBA error |
| --- | --- | --- |
| `identity` | 0 | 0 |
| `tilt-z40` | 0.01387113333 | 2.980232239e-08 |
| `tilt-x35` | 0.0036059618 | 0 |
| `nonuniform-scale` | 0.06481641531 | 1.192092896e-07 |
| `skew` | 0.06062555313 | 0 |
| `skew-vertical` | 0.03032317758 | 5.960464478e-08 |
| `identity-vertical` | 0.01495760679 | 0 |
| `yaw-y40-control` | 0 | 0 |

The six first failures have valid zero-error raw-varying calibration, so they are not presented as failure to transport the requested N/T/UV/position adapter. Corrected EyeFrame8 passes all eight selected fragment/frame combinations with the original expected values. It does not validate a live runtime palette/skinning producer, another program variant or arbitrary material/texture combinations.

## Later Iris20 regression and actual CP13 ordering negative

A separate later run executes the same original 20 rows at `2026-11-14T09:08:23.7730808Z`–`09:08:48.7803061Z`: `NativeMaterialReplayChecks/20261114T090823787Z/native-material-replay-checks.json`, SHA-256 `2205B530D5CD98B6474529AE5955678046C6B6047F5A6DC44FE9356E80DF2A8E`. It passes 20/20, maximum absolute `4.76837158203125e-7` and relative `2.534526970521256e-7`. Its runner is `825BC4BF79552F077FEB7A86AF71106DCB723A93525EF7AD2E691AF09F4199E4`; Unity/device/API/color-space match the earlier records.

The derived manifest is `D:\ZMD_unpack\work\native_dxbc_replay\iris-ordering-negatives-20261114\iris-ordering-consumer-negative-fixtures.json`, SHA-256 `5277C418E961E945CE4C930C03228AE7352FE4B2FEDEDDD28F3453E68D19429E`. Independently removing only `requirePostMainReorderingNegative` makes every derived row exactly equal to its frozen Iris20 source row. All 20 original expected/input/report/pixel/RT0 values and tolerances match; there is no regenerated expected color.

In `cp13-post-main`, a temporary source mutant changes the main delta to `S(mainColor+nativePostMainAdditive)-mainColor-nativePostMainAdditive`; the unchanged final summation then cancels those subtracted terms, actually evaluating the wrong `S(main+post)` order. It performs one additional GPU draw. The reported and independently decoded float32 error is **`0.03397965431213379`**, `postMainReorderingRejected=true`, exceeding the fixed `max(0.001,tolerance*100)` rejection gate. This is an actual CP13-associated ordering negative, distinct from the earlier omitted-S result. The retained omitted-S negative still rejects by `0.0578303337097168`. Other post-main family terms remain outside this named mutation coverage.

Independent CPU read-back additionally verifies this run’s 160 CB bindings, 260 textures, 60 typed buffers, 40 original raw targets, 80 upload records and **146 production EXRs**. Those EXRs are the earlier suite’s 145 outputs plus one reordered-post-main image; all finite and decoded centers equal their report values. Identity-list SHA-256 is `4733471D623176792C2F0E9CB3B304AE9BF4E369084FB16843324FB9D79E04F6`. Its 80 raw-varying observations have zero error and the same four default-input unmodified-production-vertex controls pass exactly. It is therefore a new Iris20 regression at the later snapshot, not an automatic relabeling of the first run.

Relative to the first Iris20 snapshot, only `EndfieldEye.hlsl`, `EndfieldIlluminationBinding.hlsl` and `EndfieldHair.hlsl` differ. Eye and illumination hashes match the corrected EyeFrame8 values listed below; the Hair source is `A6EC2BFF60CA64E2D76F0B7426E7B2373A4F1F8D4001786A19B88CBE91972E06`. The other 16 hashes are unchanged. This later suite does not itself rerun the eight nonidentity EyeFrame rows or establish default-rim coverage: CP12.x remains 1 and native alpha-premultiply remains 0.

## Recorded production source snapshots

Iris20 and the first EyeFrame8 run have the same 19 hashes below. Corrected EyeFrame8 differs only in `EndfieldEye.hlsl` and `EndfieldIlluminationBinding.hlsl`, whose later hashes are shown separately. These identify the runs; listing all includes does not imply every material family executes. Iris20's 20/20 and its four real-vertex controls belong to the earlier snapshot and are not silently reclassified as a regression run of the later planar-light snapshot.

| File in `Runtime/Shaders` | Iris20 / first EyeFrame8 SHA-256 |
| --- | --- |
| `EndfieldCharacter.shader` | `C43044E59603C23F407D9AB855C0A59D0CBA08AFBF8F88FEFE588767690B7361` |
| `EndfieldEnvironment.hlsl` | `05937100E4A1B3F9A4E3F373F0AC5764E757A2F056A19694E7D74A90FD26C51B` |
| `EndfieldEye.hlsl` | `64A733F88F86DF472DD2C659089F59DC5E202BDA206640D9FD9C9C75905A4768` |
| `EndfieldGeometry.hlsl` | `3BF6829FFC67A2D61E98705F197C601437A40D1B60A6CBD1CB91F41E726AFF2A` |
| `EndfieldHair.hlsl` | `82F4DE2B5CA1D3CBDF6B97EA79F295A50DC44565F09CC224D46ED0853708B0B7` |
| `EndfieldHairCore.hlsl` | `2C1879F603B508807498D8D9B5C4C570D0760CAA8315C8CAB06C911DB0CCD02D` |
| `EndfieldIllumination.hlsl` | `35182480B07C915774BB460E800A578EA2808089174E838335C7062A528B1CAA` |
| `EndfieldIlluminationBinding.hlsl` | `9EA599EE8181641CE311C861B744FE57FFAC3FA41888B5E58945B8E491586855` |
| `EndfieldInput.hlsl` | `920A173F0212BBB7C82D63794C3234ECA8FCBC795988CE512CE478A4FD5BAF90` |
| `EndfieldLighting.hlsl` | `2EA728454C46CE924FD87F22FBACFD915EAB88F4CCF72A954E8D351F8D41BDD6` |
| `EndfieldNativeMainComposition.hlsl` | `3289A4FFC17EE842B1BF29F44F5F7EB826539A13C29EB861AF49CB2F2D261983` |
| `EndfieldNativeNormalCore.hlsl` | `495F631AF4F75C0A4EE1B6BA99ADE5F846DDD99F89E8766F26B4D91819834BFA` |
| `EndfieldOutline.hlsl` | `2426A9F8A1B4AD5CDB71B2ED2788FD1FF0E4D6F01E3FC4DBB23DFA2FA67EF8F6` |
| `EndfieldPunctual.hlsl` | `C1647036448BB416AD6CE01221DFD86AB07706F346BD345132FC21A2E4F002D3` |
| `EndfieldPunctualAttenuation.hlsl` | `DEB0AE30651938B376560530315C88C47448201142C09B8023416F7F2960502F` |
| `EndfieldPunctualBinding.hlsl` | `EDC0F060C72548227EBFFC91B76F77C4674476E313687B69E7443F49A6B1FA8D` |
| `EndfieldPunctualDiffuse.hlsl` | `31D013E4529E7C217DD804D0145F4B3CDD20CBF651F6B9BB1F3B691E609CFF65` |
| `EndfieldSecondarySpecular.hlsl` | `A1EA2D9B95AD4C70C2B97DAB44ECCFA613AF4FCC6D6DB8AAE7D346A54BA7A111` |
| `EndfieldSkin.hlsl` | `2A91C6E7F84174741EFE75408DFE550EFE7355B91B475B3390E1D75AC5B06014` |

| Changed file | Corrected EyeFrame8 SHA-256 |
| --- | --- |
| `EndfieldEye.hlsl` | `0C9EB43A22A7C1605FBBD544E51D895CB6520C85C30E082E4782BFE4BB7E3DD6` |
| `EndfieldIlluminationBinding.hlsl` | `822090DE516F5220A84ECBA1AF4FB63E60DE37EB1E8B8B9BE93C5B3747656FCB` |

## Reproduction and remaining boundary

Reproduction requires the isolated local test project and original bytecode/resource evidence. The following are instructions, not additional executions by this audit:

```powershell
& D:/Unity_Fork/HoShader/ZMD_URP/Tools~/Preview.ps1 `
  -Action NativeMaterialChecks `
  -NativeMaterialManifest D:/ZMD_unpack/work/native_dxbc_replay/iris-matrix-20261114-v2/iris-consumer-matrix-fixtures.json

& D:/Unity_Fork/HoShader/ZMD_URP/Tools~/Preview.ps1 `
  -Action NativeMaterialChecks `
  -NativeMaterialManifest D:/ZMD_unpack/work/native_dxbc_replay/eye-reference-frame-20261114-v2/eye-frame-consumer-fixtures.json
```

The result concerns one selected complete original Iris PS under explicit raw-varying, raw-frame, nonconstant one-mip synthetic resources and controlled CP/light state. Original model skinning/VS, actual interpolant gradients, runtime-frame variant selection, texture compression/mips/minification/global bias, live reference-frame/light/shadow producers, Auto IV, nonzero default rim, punctual lights, weather/wetness, original fog, output-alpha/premultiplication variants, outlines, post composition and animated character-interface scene equality remain outside these results. The feature/material ledgers retain those open tasks. The tested fragment and four default production-vertex controls are evidence toward material parity, not acceptance of complete rendering fidelity.
