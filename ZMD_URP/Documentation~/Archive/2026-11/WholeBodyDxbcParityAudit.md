# Whole original Body pixel-program parity audit

Updated 2026-11-14. This records a historical 40-case controlled comparison of an unchanged original Body pixel program executed by D3D11 against the production UPM `ForwardLit` pass, plus a later seven-case joint-active ordering/raw-AO comparison. All 40 + 7 observations have `materialType=0` (Body). They retain separate report timestamps, manifests and production snapshots below. Face observations are recorded separately in `WholeFaceDxbcParityAudit.md` and are not counted here.

The historical 40-case maximum absolute RGBA error is `2.384185791015625e-7`; its maximum reported component-relative error is `1.832301563808869e-7`. All 40 cases pass their fixed tolerance and independently measured raster-facing checks. Six applicable GPU negative controls reject omission of the native main-color composition. The later seven-case comparison passes with maximum absolute RGBA error `5.960464477539063e-8` and adds actual GPU rejection of incorrect post-main reordering and tint-alpha AO. This is a controlled material-consumer result, not complete material-family coverage, an original-model vertex-program comparison, a captured game frame, or final preview-scene parity.

## Evidence identity

The production comparison ran from `2026-11-14T07:57:29.7065622Z` to `2026-11-14T07:57:35.4001075Z`, using Unity `6000.3.15f1`, NVIDIA GeForce RTX 4060, Direct3D11 and Linear color space. Its report has `passed=true` and an empty `error`.

All evidence below remains in ignored local research/test directories. Original game bytecode, resources and generated image outputs are not part of the distributable UPM.

| Evidence | Local path | SHA-256 |
| --- | --- | --- |
| Production comparison report | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeBodyReplayChecks\20261114T075729715Z\native-body-replay-checks.json` | `8E3DF94FD2C5F3F8962E2E7F56FD06FDCD3750E1A6ED3C5B81E34CCA7B5DBD3A` |
| 40-case original-output manifest | `D:\ZMD_unpack\work\native_dxbc_replay\body-matrix-20261114-v2\body-consumer-matrix-fixtures.json` | `F7F5D4650F6CD878FA872CE5BD6EB4E5AFD21A50B07F45CC5E78EC9312EDC1F3` |
| Original matrix-generation report | `D:\ZMD_unpack\work\native_dxbc_replay\body-matrix-20261114-v2\body-matrix-results.json` | `40691A863096DF6DD4A2D3E8AF10BB534B789B36C98CB585F1984E008FB01880` |
| Independent original-raster facing report | `D:\ZMD_unpack\work\native_dxbc_replay\body-facing-results.json` | `670302734C024B272C91FE12583F59FFB3A9662DE26350F457F4BFF038B563D0` |
| Original matrix seed | `D:\ZMD_unpack\work\native_dxbc_replay\body-original-front-ccw1.json` | `3AF240879C34622F3B16FF479BDE6C05E58F1D2F444F1B2C2941BC50D9771528` |
| Direct-DXBC runner | `D:\ZMD_unpack\tools\EndfieldNativeShaderReplay\bin\Release\net10.0-windows\EndfieldNativeShaderReplay.exe` | `E847B83DC8A2C54BCAA53D4352C67CDEA2D4AB794D8F532ADB3297239BB262B4` |
| Earlier frozen four-case manifest | `D:\ZMD_unpack\work\native_dxbc_replay\body-consumer-fixtures.json` | `D497A20D860CA66522ED7CAB8779700B26036023213E81AF2D900E91CBE76375` |

Every row uses the same complete original `M_actor_endminf_body_01` pixel DXBC, SHA-256 `08D1D1A9D4DA95D1212BFA1C076C801DBF24CEE45964A03E63F4DE92F81F117A` (63,512 bytes). The native reports record `originalPixelShaderUnchanged=true`, `varyingSignatureValidated=true`, `passed=true` and one original draw each. Expected RGB comes from that hardware execution, not a second copy of the production formula, the target luminance, or an image fitted by eye.

## Rechecked inputs, resources and output bytes

The audit independently re-read all 40 manifest rows and corresponding production observations in order, verified names and hash linkage, and recomputed the following identities from the files rather than only trusting JSON assertions:

| Check | Rechecked bindings / records | Result |
| --- | ---: | --- |
| Original input JSON, original replay report and RT0 raw file | 40 each | All SHA-256 values equal the manifest and production observation |
| Original pixel DXBC | 40 references to one program | File hash, `DXBC` header and recorded original-program identity match |
| Original constant buffers | 320 | Inline values repacked as little-endian float32 reproduce each buffer byte count and SHA-256; 41 distinct buffer-content hashes |
| Original texture resources | 600 bindings | Actual files reproduce each byte count and SHA-256; 51 distinct path/hash identities |
| Original typed-buffer resources | 120 bindings | Actual files from the input buffer bindings reproduce byte counts and SHA-256; three resource paths |
| Original raw render targets | 80 (RT0 and RT1 for 40 cases) | All file hashes match; all float components finite |
| Original RT0 extent and center | 40 | Each is a uniform 16 × 16 RGBA32F target; every pixel equals the first pixel byte-for-byte; center equals `expectedCenter` after float32 conversion and equals production-report `expected` exactly |
| Facing-chain child targets | 10 | Input/report hashes and raw-target hashes match both calibration states, original front/back cases and original HDR cases |
| Production shader/include snapshot | 19 | Report identities match the historical snapshot below; equality to then-current files was checked in the original forty-case audit |

The production runner itself verifies each row's input/report/RT0 hashes, the unchanged original pixel-program identity, texture-file hashes, raw-center identity and constant RT0 contract before drawing. The additional constant-buffer and typed-buffer byte checks above are this document audit's independent read-back; they are not claimed as extra checks implemented in the production runner.

The existing 126 production-side EXRs were also decoded directly, without rerendering: 40 color, 40 facing-oracle, 40 normal-diagnostic and six omitted-composition outputs. All are 17 × 17 uncompressed scanline FLOAT RGBA files, all components are finite, and their center values equal the corresponding report fields exactly. Their sorted identity-list SHA-256 is `6577D7E2CF73EDF65DC8D4686940CD99908FBB606C267757C9B1B0B898FC2E39`. This digest is computed from UTF-8 lines `<filename>\t<uppercase file SHA-256>\n`, sorted by filename, with a trailing newline. It identifies the local image set; it is not a whole-image original-versus-production error metric.

## Controlled input contract and comparison method

The original PS is complete and unchanged, but the vertex program is deliberately synthetic. All 40 source inputs use the same vertex-HLSL text, SHA-256 `36788B47CD82054C8A71184A38440E27F72DE67226B7F699DA398569FB5412E0`, with constant material position `(0,0,2)`, normal `(0,0,-1)`, tangent `(1,0,0,1)` and UV `(0.5,0.5)`. No claim is made for the original model VS, skinning, interpolant gradients or original vertex fetch.

The fixed material/scene contract is Dry; native CustomTint (`CP1.y=1`); `CP8=0`; no punctual lights; source fog bypassed with `CP12.w=1`; and `CP12.x=1` except the six separately named default-rim controls. Cases change constant texture content and explicit material/constant-buffer values, while retaining the TBN/varying contract. The production side maps these source values into the actual shader material and native illumination property block. It uses float32 linear constant textures, not a re-created original UV/mip sampling workload.

The production fixture is an ordinary URP forward renderer with a perspective camera at the origin, identity rotation, 60-degree FOV and aspect 1, observing a quad at Z=2. HDR is enabled; post processing, anti-aliasing and dithering are disabled. The production target is 17 × 17, so its center is on the controlled view axis; the native original target is a uniform 16 × 16 output. Only the center RGBA is compared for color parity. Full targets are scanned for nonfinite values; full production-image spatial equality is not asserted.

The runner synchronously compiles `ForwardLit` before the first formal color draw and records `compiledBeforeFirstDraw=true` for every row. Every row has exactly one formal production-color draw and one independent production-facing-oracle draw; there is no color warm-up, retry, averaging or selection of a later successful color sample. Each row also has one normal-diagnostic draw, used only to localize differences. Six rows have one additional negative-control draw. The diagnostic draws are not substituted for the full-color result and are not included in the report's `productionDraws` counter.

For each case, the pass condition uses all four components:

```text
maxAbsoluteError = max(abs(actual.rgba - expected.rgba))
tolerance = 2e-5 + 2e-5 * max(abs(expected.rgba))
pass = maxAbsoluteError <= tolerance && nonfiniteComponents == 0
```

The constants and evaluation are float32. The recorded relative error is `max(delta[c] / max(1e-8, abs(expected[c])))`; it is a diagnostic, not a separate relative-error pass gate. All 40 expected alpha values are 1, so these cases do not establish nontrivial alpha/premultiply parity.

## Independently measured raster facing

The original fullscreen-triangle clip positions are `(-1,-1,1,1)`, `(3,-1,1,1)` and `(-1,3,1,1)`. Under the D3D top-left viewport they become `(0,16)`, `(32,16)` and `(0,-16)`. Culling is disabled. The separate original-raster calibration PS returns the hardware front-face flag and the unmodified input normal Z. Its pixel-input semantic/index/system-value/component/register/mask signature was checked against the original Body PS for both explicit rasterizer states.

| Original rasterizer `FrontCounterClockwise` | Measured `SV_IsFrontFace` | Raw input normal Z | Result with `_BackFaceNormalFlip=0` |
| --- | --- | ---: | --- |
| `false` | Back | -1 | Body facing transform yields +Z |
| `true` | Front | -1 | Body keeps -Z |

Both calibration runs use generated calibration-PS SHA-256 `2A9FD191F067281013743A85A70AC4A569DA089275BEEB6EC7A87AFA1236E204`. Production then independently renders a facing oracle for each of the 40 cases. Its measured flag matches the manifest in every row and its calibration G is exactly 0.25. Facing is not inferred from a normal diagnostic or from the original second render target.

Original Body RT1 X/Y encode current-minus-previous projected motion using the source signed fourth-root mapping; Z is constant 1 and W selects the source material/lighting classification (0.7 or 0.4). RT1 is not a normal target. The often observed `(0.5,0.5,1,0.4)` therefore cannot establish surface normal or raster-facing identity.

## Forty observed cases

All rows below pass, have zero nonfinite components, pass facing calibration and complete synchronous compilation before the first formal color draw. The final column is the actual maximum RGBA error of a GPU-rendered negative control that omits the native main-color operation; `n/a` means the brightness/chroma gate did not require that control, not that an unexecuted negative control passed.

| Case | Facing | Maximum absolute RGBA error | Omitted-composition negative error |
| --- | --- | ---: | ---: |
| `baseline-front` | Front | 2.98023224e-08 | n/a |
| `baseline-back` | Back | 2.98023224e-08 | n/a |
| `cp0-low-direct` | Front | 5.96046448e-08 | n/a |
| `tint-warm-front` | Front | 2.98023224e-08 | n/a |
| `tint-cool-back` | Back | 0 | n/a |
| `cp7-z-quarter` | Front | 0 | n/a |
| `cp7-z-hdr` | Back | 1.1920929e-07 | 0.0224763155 |
| `direction-nonunit-front` | Front | 2.98023224e-08 | n/a |
| `direction-nonunit-back` | Back | 5.96046448e-08 | n/a |
| `cp13-specular-off` | Front | 2.98023224e-08 | n/a |
| `cp13-specular-hdr` | Back | 0 | n/a |
| `exposure-low-high` | Front | 1.1920929e-07 | n/a |
| `exposure-high-low` | Back | 1.49011612e-08 | n/a |
| `shadow-strength-zero` | Front | 5.96046448e-08 | n/a |
| `shadow-strength-partial` | Back | 5.96046448e-08 | n/a |
| `shadow-red-zero` | Front | 7.4505806e-09 | n/a |
| `ramp-nongray-blue` | Front | 5.96046448e-08 | n/a |
| `ramp-nongray-orange` | Back | 5.96046448e-08 | n/a |
| `albedo-hdr-bright` | Front | 2.38418579e-07 | 0.308296531 |
| `metallic-one` | Back | 0 | 0.282063961 |
| `smoothness-one` | Front | 2.98023224e-08 | n/a |
| `smoothness-zero` | Back | 2.98023224e-08 | n/a |
| `normal-ra-product` | Front | 0 | n/a |
| `normal-scaled-back` | Back | 2.98023224e-08 | n/a |
| `backface-flip-quarter` | Back | 2.98023224e-08 | n/a |
| `backface-flip-threequarter` | Back | 2.98023224e-08 | n/a |
| `saturation-unit-calibration` | Front | 2.98023224e-08 | n/a |
| `saturation-zero-calibration` | Front | 2.98023224e-08 | n/a |
| `saturation-near-0p499` | Front | 5.96046448e-08 | n/a |
| `saturation-near-0p5` | Front | 5.96046448e-08 | n/a |
| `saturation-near-0p501` | Front | 5.96046448e-08 | n/a |
| `saturation-near-0p999` | Front | 2.38418579e-07 | 0.227794766 |
| `saturation-near-1p0` | Front | 2.38418579e-07 | 0.228937507 |
| `saturation-near-1p001` | Front | 0 | 0.229166627 |
| `rim-positive-enabled` | Back | 1.49011612e-08 | n/a |
| `rim-positive-disabled` | Back | 7.4505806e-09 | n/a |
| `rim-negative-enabled` | Back | 1.49011612e-08 | n/a |
| `rim-negative-disabled` | Back | 7.4505806e-09 | n/a |
| `rim-positive-halfshadow-enabled` | Back | 0 | n/a |
| `rim-positive-halfshadow-disabled` | Back | 0 | n/a |

This covers controlled variations of direct-light intensity, native tint, CP7 scale, non-unit directional input, CP13 specular scale, exposure, directional-shadow strength, screen-shadow R, non-gray ramps, HDR albedo, metallic and smoothness endpoints, RA-product normal unpacking, bump scale and fractional back-face-flip scalars (0.25 and 0.75). It is a selected matrix, not an exhaustive Cartesian product of those dimensions.

### Main-color activation and saturation boundaries

The six threshold inputs are selected using original-GPU zero/unit luminance calibration: zero `0.13626817368307242`, unit `0.23720756583219793`, slope `0.1009393921491255`. That affine calibration retains the fixed indirect contribution when choosing CP0.y. The expected RGB still comes from independently executing the unchanged original PS, not from substituting target luminance into the UPM equation.

| Case target | Measured original-output RGB luminance |
| ---: | ---: |
| 0.499 | 0.49900000228662345 |
| 0.5 | 0.4999999920606357 |
| 0.501 | 0.5009999782214929 |
| 0.999 | 0.999000046494912 |
| 1.0 | 1.0000000598778143 |
| 1.001 | 1.0010000374864019 |

The negative-control gate is original expected luminance > 0.7 and RGB chroma > 0.2. For each required case, a temporary copy of the production shader changes exactly `return mad(saturation, mainColor - luminance, luminance);` into identity and changes the temporary shader name. No production source is mutated. All six resulting renders remain finite and exceed `max(0.001, tolerance*100)`, so all six are rejected. The mutation establishes that these passing bright cases are sensitive to the omitted operation; it does not test every possible erroneous reordering.

### Nonzero CustomTint default rim

The last six cases form **three pairs**, each differing only in CP12.x (0 enabled, 1 disabled). They exercise reconstructed near-horizontal material normals with positive/negative X and screen-shadow R of 1 or 0.5. The underlying vertex TBN/varyings remain fixed. The following deltas are recomputed by subtracting the two hashed raw float32 RT0 centers, rather than subtracting the rounded JSON display decimals:

| Pair | Original enabled-minus-disabled R | G | B | Alpha |
| --- | ---: | ---: | ---: | ---: |
| `rim-positive` | 0.07140001282095909 | 0.07140001282095909 | 0.07140000909566879 | 0 |
| `rim-negative` | 0.0713999830186367 | 0.0713999830186367 | 0.0713999792933464 | 0 |
| `rim-positive-halfshadow` | 0.035700008273124695 | 0.0357000008225441 | 0.035700008273124695 | 0 |

Every individual enabled and disabled production result passes the original complete-PS comparison. This demonstrates nonzero CustomTint default-rim output and the exercised sign/shadow controls. It does not validate the Auto IV default-rim branch. These historical rim cases have output luminance approximately 0.0446–0.1321, below the main-color operation's 0.5 activation point. Therefore this 40-case matrix alone does not independently reject moving a nonzero post-main term across an active main-color operation. The later seven-case comparison below closes that specific joint-active ordering gap with a GPU-rendered incorrect-order control; the original 40-case observations and snapshot remain unchanged.

## Additional joint-active ordering and raw-AO controls

The later strict comparison ran from `2026-11-14T08:34:50.7353395Z` to `2026-11-14T08:35:12.6909860Z`, using the same Unity `6000.3.15f1`, RTX 4060, Direct3D11 and Linear environment. Its schema is `endfield-native-material-whole-ps-v2`, with `passed=true`, empty `error` and seven passing Body observations. It uses the same complete original Body DXBC identity and constant-varying vertex HLSL identity as the historical 40-case run; it is a new selected matrix, not a revision of those 40 expected values.

| Evidence | Local path | SHA-256 |
| --- | --- | --- |
| Seven-case production comparison | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeBodyReplayChecks\20261114T083450742Z\native-body-replay-checks.json` | `79CF41A02446867A394FD5DBB55288C4449F2C6559EE8F58031D44E465861F0F` |
| Explicit original-output / production-negative manifest | `D:\ZMD_unpack\work\native_dxbc_replay\body-ordering-negatives-20261114\body-ordering-consumer-negative-fixtures.json` | `392FD0DBE7B5E0133E6045CFC3C5CE075769338F3A891427F255DEB6C9C1D419` |
| Frozen seven-case source manifest | `D:\ZMD_unpack\work\native_dxbc_replay\body-ordering-20261114-v2\body-ordering-consumer-fixtures.json` | `7A69AD283E89961FCF4483EAD9F6EE43373E5861E79181F14929A5230118621E` |
| Original generation / ordering report | `D:\ZMD_unpack\work\native_dxbc_replay\body-ordering-20261114-v2\body-ordering-results.json` | `D3A98C9BA373B2D09F7723441D7B1F92D4612F5F468B20F87B05D37AC238FBE1` |
| Strict original ordering/input/resource audit | `D:\ZMD_unpack\work\native_dxbc_replay\body-ordering-20261114-v2\body-ordering-independent-audit.json` | `0BD1364FAF42EF13768BBADAE0E87E840E98A2D6319737CC1DA25476BA5D7A43` |
| Augmented negative-contract independent audit | `D:\ZMD_unpack\work\native_dxbc_replay\body-ordering-negatives-20261114\body-ordering-negative-independent-audit.json` | `FE2462B157131318DC6BE8EE9513DB823F9341948B920E895F1DD0F62FE962DF` |
| CPU-only document evidence read-back | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\WholeFaceBodyOrderingReadback_20261114.json` | `2778BB5E73305DF76AB542C9B74806481FD9ACAC735BEC93E150FEFC1086A579` |

The strict original audit records nine original cases (two brightness-calibration cases and seven consumer cases), 18,432 finite MRT components, 17 exact authored-material aliases and one-variable CB-pair verification. The augmented manifest preserves **every pre-existing original consumer field** from its frozen source manifest; only explicit negative-required flags and original wrong-input sensitivity metadata are added. The document read-back rechecked that preservation, all seven original input/report/RT0 hash links, 56 constant-buffer bindings, 105 texture bindings, 21 typed-buffer bindings and 14 original raw targets. RT0 is uniform 16 × 16 RGBA32F, finite, and its center equals both manifest float32 and production `expected` exactly.

All seven cases have independent facing calibration, synchronous compilation before their single formal color draw, one color draw and one facing-oracle draw, with zero nonfinite components. The same all-RGBA tolerance formula documented above is retained. Maximum reported component-relative error is `1.2149942563155491e-7`. All expected alpha values remain 1. The exact selected results are:

| Case | Maximum absolute RGBA error | Omitted-S GPU error | Reordered-post-main GPU error | Tint-alpha AO GPU error |
| --- | ---: | ---: | ---: | ---: |
| `s-inactive-post-off` | 1.4901161193847656e-8 | n/a | n/a | n/a |
| `s-inactive-post-on` | 1.4901161193847656e-8 | n/a | n/a | n/a |
| `s-active-post-off` | 5.960464477539063e-8 | 0.3879880905151367 | n/a | n/a |
| `s-active-post-on` | 5.960464477539063e-8 | 0.3879880905151367 | 0.028101682662963867 | n/a |
| `rawao-tintalpha-0` | 5.960464477539063e-8 | 0.3879880905151367 | n/a | 1.6871092319488525 |
| `rawao-tintalpha-0p6` | 5.960464477539063e-8 | 0.3879880905151367 | n/a | 0.6212079524993896 |
| `rawao-tintalpha-1` | 5.960464477539063e-8 | 0.3879880905151367 | n/a | n/a |

Each executed negative is a single additional draw of a temporary exact production-shader copy, changes one unique formula cut point plus the temporary shader name, remains finite and exceeds `max(0.001,tolerance*100)`. Every required negative is rejected. `n/a` means no required/executed control at that row. No production source is mutated by the controls and no native expected value is replaced.

For the ordering control, the correct main delta `S(mainColor)-mainColor` is replaced with `S(mainColor+nativePostMainAdditive)-mainColor-nativePostMainAdditive`, causing the final output to evaluate the wrong `S(main+post)` order. The selected active-on original output luminance is `1.1999999462125146` and the source saturation factor is 1.25, with nonzero CustomTint default rim. Original raw post-on-minus-off deltas are `(0.16421997547149658,0.01784999668598175,0.05712002515792847,0)` for inactive S and `(0.16422009468078613,0.017849981784820557,0.05712008476257324,0)` for active S; their maximum difference is `1.1920928955078125e-7`. The observed wrong-order **GPU** error `0.028101682662963867` now independently rejects the tested reorder. The earlier manifest CPU sensitivity projection `0.02810170181692051` remains only a planning estimate, not an original expected value or a substitute for this GPU rejection.

For raw AO, the selected source program uses raw `_BaseMap.a=0.7` independently of `_BaseColor.a`. The original complete PS outputs are bit-identical across tint alpha 0, 0.6 and 1 (and the active-post-on reference). The negative changes `lerp(1.0h,baseSample.a,_OcclusionStrength)` back to `lerp(1.0h,base.a,_OcclusionStrength)`, incorrectly multiplying raw AO by tint alpha. Its two actual production-clone GPU errors are `1.6871092319488525` and `0.6212079524993896`. The independent original audit's separately drawn wrong-input sensitivity errors are related source checks, not production-mutant results; the two are not conflated. These observations establish opaque raw-AO independence for this selected program, not general output-alpha or premultiplication parity.

The 29 existing production EXRs (seven each color/facing/normal, five omitted-S, one reordered-post-main and two tint-alpha AO) were independently decoded: all are 17 × 17 uncompressed FLOAT RGBA, all components finite and every center equals its recorded observation exactly. Their sorted filename/hash identity-list SHA-256 is `FCB8510B8E0156AB9748F96FDA77156F6DBC86AAB43F9C30E60575D26E4B39DD`. The 63 texture-upload source hashes were also rechecked. These are CPU read-backs of existing outputs, not rerenders or whole-image comparison claims.

The later report records 19 production source hashes, five of which differ from the historical 40-case snapshot below; the other 14 are identical. All 19 later hashes are retained in the report and document read-back. The differing files are:

| File in `Runtime/Shaders` | Seven-case snapshot SHA-256 |
| --- | --- |
| `EndfieldEye.hlsl` | `64A733F88F86DF472DD2C659089F59DC5E202BDA206640D9FD9C9C75905A4768` |
| `EndfieldIlluminationBinding.hlsl` | `9EA599EE8181641CE311C861B744FE57FFAC3FA41888B5E58945B8E491586855` |
| `EndfieldInput.hlsl` | `920A173F0212BBB7C82D63794C3234ECA8FCBC795988CE512CE478A4FD5BAF90` |
| `EndfieldLighting.hlsl` | `2EA728454C46CE924FD87F22FBACFD915EAB88F4CCF72A954E8D351F8D41BDD6` |
| `EndfieldNativeMainComposition.hlsl` | `3289A4FFC17EE842B1BF29F44F5F7EB826539A13C29EB861AF49CB2F2D261983` |

This closes the specific joint-active CustomTint Body default-rim ordering and tinted-alpha AO gaps. It does not extend the controlled contract to Auto IV, another material family, weather, arbitrary post-main terms or a real character frame.

## Historical forty-case production source snapshot

These are the 19 hashes recorded by the production report before creating the temporary negative-control copy. They identify that run, rather than silently tracking future production edits. Listing all includes does not imply that every material family or every function in them executed in these Body fixtures.

| File in `Runtime/Shaders` | SHA-256 |
| --- | --- |
| `EndfieldCharacter.shader` | `C43044E59603C23F407D9AB855C0A59D0CBA08AFBF8F88FEFE588767690B7361` |
| `EndfieldEnvironment.hlsl` | `05937100E4A1B3F9A4E3F373F0AC5764E757A2F056A19694E7D74A90FD26C51B` |
| `EndfieldEye.hlsl` | `4F7B310D0D584A74C9B14E09AF0F05A9CA180D870E3D89993716547F652AC899` |
| `EndfieldGeometry.hlsl` | `3BF6829FFC67A2D61E98705F197C601437A40D1B60A6CBD1CB91F41E726AFF2A` |
| `EndfieldHair.hlsl` | `82F4DE2B5CA1D3CBDF6B97EA79F295A50DC44565F09CC224D46ED0853708B0B7` |
| `EndfieldHairCore.hlsl` | `2C1879F603B508807498D8D9B5C4C570D0760CAA8315C8CAB06C911DB0CCD02D` |
| `EndfieldIllumination.hlsl` | `35182480B07C915774BB460E800A578EA2808089174E838335C7062A528B1CAA` |
| `EndfieldIlluminationBinding.hlsl` | `BF252B3005B708A346D507F42A2A1BAA97A834C766AA2A3FC66A4A1AC43E67DC` |
| `EndfieldInput.hlsl` | `C5EDD1BC56A397DC9CF84BD03B1409914D1AB14AE28B049A26A121F1D4D3E1CB` |
| `EndfieldLighting.hlsl` | `C80A5728B9E6303EBCAE783FA7ABE001AF13D29A7B3FF2823C8559604920339E` |
| `EndfieldNativeMainComposition.hlsl` | `DE3C2916DC166506FEB8CED7E51DDBEFEB58C552524326396EF453B5DF3FD0E5` |
| `EndfieldNativeNormalCore.hlsl` | `495F631AF4F75C0A4EE1B6BA99ADE5F846DDD99F89E8766F26B4D91819834BFA` |
| `EndfieldOutline.hlsl` | `2426A9F8A1B4AD5CDB71B2ED2788FD1FF0E4D6F01E3FC4DBB23DFA2FA67EF8F6` |
| `EndfieldPunctual.hlsl` | `C1647036448BB416AD6CE01221DFD86AB07706F346BD345132FC21A2E4F002D3` |
| `EndfieldPunctualAttenuation.hlsl` | `DEB0AE30651938B376560530315C88C47448201142C09B8023416F7F2960502F` |
| `EndfieldPunctualBinding.hlsl` | `EDC0F060C72548227EBFFC91B76F77C4674476E313687B69E7443F49A6B1FA8D` |
| `EndfieldPunctualDiffuse.hlsl` | `31D013E4529E7C217DD804D0145F4B3CDD20CBF651F6B9BB1F3B691E609CFF65` |
| `EndfieldSecondarySpecular.hlsl` | `A1EA2D9B95AD4C70C2B97DAB44ECCFA613AF4FCC6D6DB8AAE7D346A54BA7A111` |
| `EndfieldSkin.hlsl` | `2A91C6E7F84174741EFE75408DFE550EFE7355B91B475B3390E1D75AC5B06014` |

## Reproduction and remaining boundary

The current entry point uses `NativeMaterialChecks`; `NativeBodyChecks` remains a compatibility alias. The C# class is still named `EndfieldNativeBodyReplayChecks`. Reproduction requires the isolated preview project and local original-DXBC evidence; it is deliberately not a distributable game-asset sample.

```powershell
& D:/Unity_Fork/HoShader/ZMD_URP/Tools~/Preview.ps1 `
  -Action NativeMaterialChecks `
  -NativeMaterialManifest D:/ZMD_unpack/work/native_dxbc_replay/body-matrix-20261114-v2/body-consumer-matrix-fixtures.json

& D:/Unity_Fork/HoShader/ZMD_URP/Tools~/Preview.ps1 `
  -Action NativeMaterialChecks `
  -NativeMaterialManifest D:/ZMD_unpack/work/native_dxbc_replay/body-ordering-negatives-20261114/body-ordering-consumer-negative-fixtures.json
```

This document audit only re-read existing files and outputs; it did not start Unity or rerun a GPU test. The original-PS matrix generation and production comparison above are the separately recorded executions.

The result applies to the selected dry Body program under these explicit constant-resource CustomTint contracts. Other Face/Cloth/Hair/Iris programs and variants, original model/animation/skinning and nonconstant Body texture sampling remain outside this Body result. The separate Face20/Face16 comparisons are documented in `WholeFaceDxbcParityAudit.md`. These Body comparisons do not validate Auto IV, CP8/CP14 nonzero secondary branches, punctual producers/consumers, weather/wetness, source fog, real screen-shadow generation, depth-dependent effects, outlining, output-alpha/premultiplication variants, post-processing composition, or final character-interface scene equality. The material/feature ledgers remain the authority for those outstanding tasks. Passing these selected matrices is evidence for the exercised Body consumer, not acceptance of the user's complete-rendering objective.
