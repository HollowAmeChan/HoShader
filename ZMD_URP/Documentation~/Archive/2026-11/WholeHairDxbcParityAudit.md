# Whole original Hair pixel-program parity audit

Updated 2026-11-14. The final fixed Hair47 report passes **47/47** complete original Hair PS comparisons. Maximum absolute RGBA error is `1.1920928955078125e-7`; maximum reported component-relative error is `2.0119117039030243e-7`. The one required omitted-main-composition GPU negative is rejected by `0.046566009521484375`. Earlier 0/47 and 42/47 runs remain part of this evidence, with their original inputs and failures retained.

These are selected dry opaque Hair, material type 3, native entry 220 / parameter entry 46, under explicit synthetic resources and float32 PS-input varyings. The main production comparison uses an isolated raw-varying vertex adapter followed by the unchanged production fragment source. Exactly 38 default-input rows additionally use the real unmodified production vertex entry point. HairT, original model VS/skinning, weather and a final animated character-interface frame are outside this result.

## Evidence identity and execution chronology

All three Unity reports record Unity `6000.3.15f1`, NVIDIA GeForce RTX 4060, Direct3D11 and Linear color space. The complete original material oracle executes pixel DXBC `B84F4D70BA795ADA599A0F78CA4F60C6D1EFA39F2974E293D2D694E7222E5CEE`, 67,836 bytes. Its exact-symbol HLSL identity is `DC14FA7160B15F60E757AB6F15EB713655C580580D41CC57408F0FD9B80EA3CF`; this text is interpretation evidence, not the executed expected-output oracle. Original replay executable identity is `10AD0791576773ED9C3F3AB2F9AA875E8ECC2F48FC76C15458AF33CEA765851A`. Every material report records one original draw, unchanged original pixel program and independently validated varying signature.

| Stage | Execution UTC | PASS | Maximum absolute error | Production report SHA-256 |
| --- | --- | ---: | ---: | --- |
| Wrong screen-mask slot | `2026-11-14T08:55:54.3333462Z`–`2026-11-14T08:56:28.0826373Z` | 0/47 | `1.0525826215744019` | `9A8AB54053375C0152D77D1A476FC24ADCC565E5F7DAF13BCE370407C965B299` |
| Correct slot; normalized lobe tangent | `2026-11-14T09:01:08.3595670Z`–`2026-11-14T09:01:29.9633966Z` | 42/47 | `0.0056848227977752686` | `ECC745DC63477D36CFF62D1674124EBCE1881644E4FABB2D7BE4F6F3FBC25E17` |
| Correct slot; raw lobe tangent | `2026-11-14T09:03:29.5039699Z`–`2026-11-14T09:04:00.8925690Z` | 47/47 | `1.1920928955078125e-07` | `3632014E51F63E5DE63A6C323671C15FEE61BF3CAF7E7F6A2C3BA363CCB58938` |

Report paths are `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\<stamp>\native-material-replay-checks.json`, using stamps `20261114T085554361Z`, `20261114T090108385Z` and `20261114T090329527Z` respectively.

| Evidence | Local path | SHA-256 |
| --- | --- | --- |
| v3 original-output manifest | `D:\ZMD_unpack\work\native_dxbc_replay\hair-matrix-20261114-v3\hair-consumer-matrix-fixtures.json` | `F888F66B19CBEA44D35844FDFC0F07A8A79BD18EDFE413DBBEF5DA1AE9BBF219` |
| v4 original-output manifest | `D:\ZMD_unpack\work\native_dxbc_replay\hair-matrix-20261114-v4\hair-consumer-matrix-fixtures.json` | `95A64B4D3500F80F55C406661AF5B8FA02B2DC99B4CCD7A6613DF8FB14F2F7A7` |
| v4 original generation/calibration report | `D:\ZMD_unpack\work\native_dxbc_replay\hair-matrix-20261114-v4\hair-matrix-results.json` | `559E29BE8100914B76B3D4D24348B348FDE5E727D702A7C4C70272A188FB7630` |
| v4 independent original audit | `D:\ZMD_unpack\work\native_dxbc_replay\hair-matrix-20261114-v4\hair-independent-audit-commitcheck.json` | `1AF97D56BEB6D449E5475F7FC9999D0B977547E8EDD7E5485FB2BC0BF92911D1` |
| CPU-only document evidence read-back | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\WholeHairEvidenceReadback_20261114.json` | `5E34C7479D618FB17A0A3151B69CC2EE0B72E67B6BAAC424E4E66324D048F21E` |
| CPU-only read-back script | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\audit_hair_document_evidence_20261114.py` | `C76CD8BCCC5E623212BCBD11FA01C76B178788A1034175EADADA8E98B17E3429` |

The v3 and v4 manifests have different file identities because they name separate frozen directories. Independent byte read-back verifies all 47 original constant-buffer values, resource bytes/dimensions/formats, sampler declarations and synthetic VS text are identical; the expected centers and every RT0 hash are also identical. The original `expected` RGBA, pixel/raw-output identities, raw production varying observations and tolerances remain identical across all three Unity reports. No expected output was fitted to production. The second and final runs use the same v4 manifest and runner SHA.

Native keywords are `HG_ENABLE_PER_OBJECT_MV`, `HG_ENABLE_SCREEN_SPACE_SHADOW_MASK`, `SRP_INSTANCING_ON`, `_DIFF_RAMP_ON`, `_METALLICSPECGLOSSMAP`, `_NORMALMAP`, `_SPECULAR_LINE`, `_SPECULAR_NORMALMAP`, `_SPEC_RAMP_ON`. `_STROKE_ON` is absent. `_AnisotropyDirX` is fixed to authored raw material row14.y = 0; it has no falsely inferred exact-symbol alias.

## Independent CPU read-back

This audit starts no Unity, Player, D3D or GPU. It reads existing reports, raw resource bytes and all generated EXRs using the script identified above.

| Rechecked record | Per Unity run | All three retained runs | Result |
| --- | ---: | ---: | --- |
| Original row input/report/pixel/RT0 chains | 47 | 141 | Actual file hashes match manifests and production observations |
| Constant-buffer bindings | 376 | 1128 | Repacked little-endian float32 values match original byte count and SHA-256 |
| Texture bindings | 846 | 2538 | Actual bytes/hash and rowPitch × height × depth match |
| Typed-buffer bindings | 141 | 423 | Actual bytes/hash match |
| Original material RT0/RT1 files | 94 | 282 | All finite; uniform 16 × 16 RGBA32F, exact float32 center |
| Production texture-upload records | 329 | 987 | Actual source hash/length matches recorded upload |
| Production EXRs | 368 | 1104 | Every component finite, uncompressed FLOAT RGBA, 17 × 17; decoded center equals report field |
| Raw-varying production observations | 188 | 564 | All normal/tangent/UV-depth/position errors 0 |
| Unmodified production-vertex controls | 38 | 114 | Final run passes all 38; retained earlier errors are not suppressed |

Each run has 47 each color/facing/normal EXRs, 188 raw-varying EXRs, 38 unmodified-vertex EXRs and one omitted-S EXR. Sorted `<filename>\t<uppercase SHA-256>\n` UTF-8 identity-list digests are:

| Stage | EXR identity-list SHA-256 |
| --- | --- |
| WrongScreenSlot | `67B2042618179D7F61524AAB02DE8C10B5C5AFD659F89830257777953052CA8B` |
| NormalizedTangent | `4528C52E40A40966901FABD2D3AFED039ADFC6ADA8AA6CD4B875A5E7F90E53B8` |
| Hair47 | `B1FA35E81FFA540F5A45DF72120A83669D6907AFFB2936F0D62335F1D98BAEAD` |

These file-identity digests are not full-image spatial original-versus-production metrics. The acceptance comparison records center error; original RT0 uniformity is independently checked.

The separate original calibrations comprise **11 three-MRT raw-varying cases** and **12 sampler cases**. Their existing bytes were independently re-read: 184 CB bindings, 414 textures, 69 typed buffers and 45 raw targets; all finite/hash/center checks pass. The original varying calibrations directly expose raw N plus facing, raw T including W, and UV plus position Z. They do not directly expose the full original material position or palette columns. The sampler records exercise Base/Line Repeat and DiffRamp/SpecRamp Clamp under the declared raw float32 single-mip textures; largest measured sampler discrepancy is `2.2351741790771484e-8`. These are separate controlled calibration pixel programs, not substitutes for the unchanged material oracle.

## Explicit fragment adapter and actual vertex controls

The original material replay uses a synthetic fullscreen VS that emits the row’s literal raw N/T/UV/material position. The production test clone calls the normal `EndfieldVertex`, fixes clip Z/W to 1 and overrides `normalWS`, `tangentWS`, `uv` and `positionWS`. Its wrapper exposes four raw-return modes or calls the unchanged `EndfieldFragment` source at mode zero. Every row’s literals are independently matched to its hashed original synthetic VS. Four actual GPU returns per row preserve raw N/T length, tangent W magnitude/sign, UV/depth and position exactly. This establishes the exercised fragment-input transport, not the original game’s VS/skinning producer.

The 38 additional unmodified-vertex controls are precisely the rows with raw N `(0,0,-1)`, raw T `(1,0,0,1)`, UV `(0.5,0.5)` and position `(0,0,2)`. Each is compiled and drawn separately through the real production vertex entry point; the final maximum error is `1.1920928955078125e-07`. The nine rows without that control are `offcenter`, `repeat`, `tangent-length2`, `normal-length2`, `both-length2`, `nonorthogonal`, `negative-hand`, `quarter-hand`, `line-transform`. Do not extend default-input vertex coverage to those varying gradients or to the original character model.

## Complete retained 47-row result

The fixed absolute tolerance is `3.9999998989515007e-5` in all rows; no threshold changed during repair. `Slot` means the first wrong-screen-slot run; `Tangent` is the corrected-slot run before raw-tangent repair. Every final row also passes independent facing calibration, synchronous compilation before its single formal color draw and finite-output checks.

| Case | Explicit exercised contract | Slot error | Tangent error | Final error |
| --- | --- | ---: | ---: | ---: |
| `unit-front` | authored material baseline | `0.18315225839614868` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `unit-back` | backface diffuse only, spec normal unchanged | `0.0825730636715889` | `7.450580596923828e-09` | `7.450580596923828e-09` |
| `backflip-quarter` | fractional diffuse facing factor-.5 | `0.09381916373968124` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `backflip-threequarter` | fractional diffuse facing factor+.5 | `0.18564334511756897` | `2.9802322387695312e-08` | `2.9802322387695312e-08` |
| `offcenter` | nonconstant Base/Line | `0.193756565451622` | `2.9802322387695312e-08` | `2.9802322387695312e-08` |
| `repeat` | Base/Line repeat | `0.193756565451622` | `2.9802322387695312e-08` | `2.9802322387695312e-08` |
| `tangent-length2` | raw tangent in normals and lobe frame | `0.18467561900615692` | `0.00035762786865234375` | `1.4901161193847656e-08` |
| `normal-length2` | raw normal before TBN combination | `0.18316805362701416` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `both-length2` | raw N/T scale | `0.18474113941192627` | `0.00037029385566711426` | `1.4901161193847656e-08` |
| `nonorthogonal` | nonunit/nonorthogonal TBN and lobe input | `0.18560762703418732` | `0.005275651812553406` | `2.9802322387695312e-08` |
| `negative-hand` | negative raw tangent.w | `0.1865347921848297` | `0.0056848227977752686` | `1.4901161193847656e-08` |
| `quarter-hand` | fractional raw tangent.w | `0.18157173693180084` | `0.005142763257026672` | `2.9802322387695312e-08` |
| `packed-r0` | single-channel P.R control | `0.1831425428390503` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `packed-r1` | single-channel P.R control | `0.18316030502319336` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `packed-g0` | single-channel P.G control | `0.1927507221698761` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `packed-g1` | single-channel P.G control | `0.17655065655708313` | `0.0` | `0.0` |
| `packed-b0` | single-channel P.B control | `0.016228891909122467` | `0.0` | `0.0` |
| `packed-b1` | single-channel P.B control | `0.25011584162712097` | `2.9802322387695312e-08` | `2.9802322387695312e-08` |
| `packed-a0` | single-channel P.A control | `0.18224677443504333` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `packed-a1` | single-channel P.A control | `0.18337863683700562` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `hn-diffuse-flat` | HN.RG diffuse only | `0.18315225839614868` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `hn-specular-flat` | HN.BA specular only | `0.18196110427379608` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `diffuse-scale-quarter` | independent diffuse normal scale | `0.18315225839614868` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `specular-scale-quarter` | independent specular normal scale | `0.182124525308609` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `primary-off` | secondary lobe isolated | `0.18314777314662933` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `secondary-off` | primary lobe isolated | `0.18224677443504333` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `line-off` | line numerical gate; keyword stays on | `0.19275514781475067` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `line-procedural` | procedural line low frac | `0.16897894442081451` | `0.0` | `0.0` |
| `line-procedural-high` | procedural line high frac | `0.19295179843902588` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `line-transform` | nonconstant Line ST and repeat | `0.1877102553844452` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `alpha-premul-off` | alpha unchanged opaque without premultiply | `0.18315225839614868` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `alpha-premul-on` | premultiply affects diffuse only | `0.032255616039037704` | `3.725290298461914e-09` | `3.725290298461914e-09` |
| `alpha-premul-zero` | zero diffuse alpha retains specular | `0.0012943046167492867` | `0.0` | `0.0` |
| `alpha-premul-hdr` | unsaturated sampled alpha times tint above1 | `0.34128186106681824` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `hdr-saturation` | HDR main S plus independent exposureX/Y | `1.0525826215744019` | `1.1920928955078125e-07` | `1.1920928955078125e-07` |
| `screen-r0` | cast shadow R0 | `0.15179762244224548` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `screen-r1` | cast shadow R1 | `0.4187968969345093` | `5.960464477539063e-08` | `5.960464477539063e-08` |
| `screen-g0` | material AO G0 | `0.016228891909122467` | `0.0` | `0.0` |
| `screen-g1` | material AO G1 | `0.2199256420135498` | `2.9802322387695312e-08` | `2.9802322387695312e-08` |
| `partial-shadow` | partial shadow strength and nonunit light | `0.26172077655792236` | `2.9802322387695312e-08` | `2.9802322387695312e-08` |
| `default-rim-off` | dark near-horizontal diffuse default rim; CP8zero | `0.00843717809766531` | `9.313225746154785e-10` | `9.313225746154785e-10` |
| `default-rim-on` | dark near-horizontal diffuse default rim; CP8zero | `0.026287179440259933` | `1.862645149230957e-09` | `1.862645149230957e-09` |
| `diffuse-slope-baseline` | active RD slope diffuse normal baseline | `0.20217695832252502` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `diffuse-slope-flat` | active RD slope diffuse normal flat | `0.20769086480140686` | `2.9802322387695312e-08` | `2.9802322387695312e-08` |
| `diffuse-slope-scale-quarter` | active RD slope diffuse normal scale-quarter | `0.20842432975769043` | `0.0` | `0.0` |
| `primary-active-on` | observable primary lobe, tangent-only frame P.R1, shift0 | `0.18132109940052032` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |
| `primary-active-off` | observable primary lobe, tangent-only frame P.R1, shift0 | `0.18003880977630615` | `1.4901161193847656e-08` | `1.4901161193847656e-08` |

## Two failure levels and their distinct causes

The first report fails all 47 rows. Its upload records contain **slot 4** for the screen mask in every row: they actually upload the 1 × 1 all-zero `_PunctualLightShadowTexV2`, SHA `374708FFF7719DD5979EC875D56CD2286F6D3CF7EC317A3B25632AAB28EC37BB`, expanded to the target size. The original Hair program’s `_ScreenSpaceShadowMask` is **t5**, whereas the earlier Body/Eye mapping was t4. This is a test adapter binding defect. All 19 recorded production-source hashes are identical between the first and second runs. The retained runner identity changes from `05461BCEB2A7586757A3DB7AC659C718C76A44AAD7B6350A7F34A8F7D23971F9` to `825BC4BF79552F077FEB7A86AF71106DCB723A93525EF7AD2E691AF09F4199E4`. Corrected records upload t5 `_ScreenSpaceShadowMask`, 16 × 16 source extended to 17 × 17, preserving its declared constant contents.

After that correction, five rows still fail: `tangent-length2`, `both-length2`, `nonorthogonal`, `negative-hand` and `quarter-hand`. Their raw-varying observations already have error 0, so the residual failure is after the input transport. The native anisotropy blend consumes the raw interpolated tangent at its original length; the earlier surface setup retained a normalized tangent for lobe-frame construction. The repair in `EndfieldNativeHairSetup` assigns `s.tangent=input.tangentWS.xyz`, preserving raw W separately; normalization remains on the source’s resulting shifted strand. Only `EndfieldHair.hlsl` changes between the second and final recorded production snapshots: `82F4DE2B5CA1D3CBDF6B97EA79F295A50DC44565F09CC224D46ED0853708B0B7` → `A6EC2BFF60CA64E2D76F0B7426E7B2373A4F1F8D4001786A19B88CBE91972E06`. Same runner, manifest, expected bytes and threshold then pass 47/47.

This history separates an infrastructure defect from a production fragment-consumer defect. It does not claim that nonunit original-model interpolation has now been validated through the real vertex producer.

## Material composition established by this matrix

The selected dry source uses separate HN.RG diffuse and HN.BA specular normals; its raw-basis combination and source fractional back-face factor must be preserved. P.R selects the native anisotropy frame and does not enter a metallic workflow; P.G supplies reflectivity, P.B material AO and P.A lobe intensity. The nonconstant Base/Line/DiffRamp/SpecRamp and the additional slope/primary-active controls make the named normal, sampler and lobe effects observable. In particular, `hn-diffuse-flat` and `diffuse-scale-quarter` are identical at the original baseline; the later three `diffuse-slope-*` cases, rather than those inactive baseline pairs, exercise diffuse-normal response. Baseline `primary-off` changes only `4.500150680541992e-6`; the `primary-active-on/off` pair gives an observable original difference `0.0012943744659423828`.

For dry Hair, let `P=lerp(1,baseAlpha,_AlphaPremultiply)`, `D` be line-modulated lit diffuse and `H` the native two-lobe specular times CP13.w and native specular radiance. The selected main input is `C=D*P+H`; `S(C)` uses the source luminance/chroma operation recorded in `NativeMainCompositionAudit.md`. Default rim and CP8 follow S; exposure/fog follow later. The four alpha controls cover premultiply disabled, enabled, zero tint alpha with nonzero retained specular, and sampled alpha × tint greater than 1. They do not establish every blend mode, transparent framebuffer operation or HairT variant.

`hdr-saturation` actually GPU-renders an omitted-S production clone and rejects it by `0.046566009521484375`. There is no required post-main-reordering GPU mutant in this Hair matrix. The `default-rim-on/off` pair isolates a nonzero CustomTint default rim with CP8 zero, raw material P.B / opaque screen G and the **split diffuse** normal; it is a dim pair. Consequently, this matrix does not independently reject moving an active Hair default rim inside simultaneously active S. The original Body7 ordering result is a separate family-specific result, not a Hair reorder proof.

CustomTint (`CP1.y=1`, white `CP2`) is explicit. CP8 remains zero in all 47 rows; CP12.w=1 bypasses native fog; dry weather, no punctual lights and no IV are fixed contracts. Rain/snow are upstream consumers that modify albedo, shadow/normal and pre-S terms, not an independently completed glitter feature. `_SPECULAR_LINE` remains a fixed selected keyword: its numerical gate/procedural/value/transform paths vary, but a different compiled line-disabled variant is not claimed.

## Final recorded production-source snapshot

These 19 identities belong to the final 09:03:29Z run; they are not an automatic claim that every later edit was re-run under this matrix.

| Production shader source | SHA-256 |
| --- | --- |
| `EndfieldCharacter.shader` | `C43044E59603C23F407D9AB855C0A59D0CBA08AFBF8F88FEFE588767690B7361` |
| `EndfieldEnvironment.hlsl` | `05937100E4A1B3F9A4E3F373F0AC5764E757A2F056A19694E7D74A90FD26C51B` |
| `EndfieldEye.hlsl` | `0C9EB43A22A7C1605FBBD544E51D895CB6520C85C30E082E4782BFE4BB7E3DD6` |
| `EndfieldGeometry.hlsl` | `3BF6829FFC67A2D61E98705F197C601437A40D1B60A6CBD1CB91F41E726AFF2A` |
| `EndfieldHair.hlsl` | `A6EC2BFF60CA64E2D76F0B7426E7B2373A4F1F8D4001786A19B88CBE91972E06` |
| `EndfieldHairCore.hlsl` | `2C1879F603B508807498D8D9B5C4C570D0760CAA8315C8CAB06C911DB0CCD02D` |
| `EndfieldIllumination.hlsl` | `35182480B07C915774BB460E800A578EA2808089174E838335C7062A528B1CAA` |
| `EndfieldIlluminationBinding.hlsl` | `822090DE516F5220A84ECBA1AF4FB63E60DE37EB1E8B8B9BE93C5B3747656FCB` |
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

## Remaining acceptance boundaries

This audit verifies the named selected opaque Hair PS consumer, resources and transport. It does not complete native HairT Stroke, CP8 depth-rim or actual camera-depth/linear-depth producers; Auto IV’s directional irradiance; rain/snow; live CP/light/role-shadow production; original compressed textures/mips/minification/implicit-gradient behavior; original model VS/skinning; arbitrary mesh interpolation; VFX/fog variants; framebuffer transparency; or a same-state original-versus-preview frame. The final native interface scene, animated female Endministrator, all material families/variants and matched lighting/postprocessing remain separate work and must not be accepted on the strength of 47 controlled pixels.

Original extracted programs, copyrighted model/texture assets, test projects and images stay in ignored isolated research/test directories, outside the UPM package distribution.
