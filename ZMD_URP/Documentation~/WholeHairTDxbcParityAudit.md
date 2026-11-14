# Whole original HairT pixel-program parity audit

Updated 2026-11-14. The fixed HairT20 comparison passes **20/20** complete selected original HairT PS cases versus production `ForwardLit` fragment output. Maximum absolute RGBA error is `1.1920928955078125e-7`; maximum reported component-relative error is `2.1772626723759458e-7`. All 80 raw-varying observations have zero error. Seventeen default-input cases additionally pass through the unmodified production vertex entry point, maximum absolute error `1.7881393432617188e-7`.

The source is transparent HairT (`_SurfaceType=1`), native entry 226 / parameter entry 49, under controlled dry CustomTint, explicit resources and raw float32 CB. The test material preserves `_Surface=1` and restores **Blend One/Zero** after material-utility validation to measure raw unblended RGBA, including zero and greater-than-one alpha. This establishes the named fragment consumer cases; it does not establish framebuffer transparency, render ordering, original model VS/skinning or final scene parity. No omitted-S or post-main-reordering GPU negative is required or executed by this matrix.

## Frozen evidence identities

The final Unity report ran `2026-11-14T09:23:06.1530783Z`–`09:23:20.2863495Z` on Unity `6000.3.15f1`, NVIDIA GeForce RTX 4060, Direct3D11 and Linear color space. It has `passed=true`, empty error, synchronous compilation before each first formal color draw, independent facing calibration and zero nonfinite output components in every row.

| Evidence | Local path | SHA-256 |
| --- | --- | --- |
| HairT20 production report | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\20261114T092306173Z\native-material-replay-checks.json` | `FC279696C846857E7F7C6EA0E150736B5E43A11E10C1743E566B9A27F7D03C2E` |
| Frozen original-output manifest | `D:\ZMD_unpack\work\native_dxbc_replay\hairt-matrix-20261114-v2\hairt-consumer-matrix-fixtures.json` | `4967EA6282905DDA3B78828037891F1EBE804C76771C5FA34C20B043ED2D748F` |
| Original generation/calibration report | `D:\ZMD_unpack\work\native_dxbc_replay\hairt-matrix-20261114-v2\hairt-matrix-results.json` | `3A64F7BFE7E30C93FDBA1518B0B45D668ABBF0A1A4475ADB109153210086380D` |
| Independent original audit | `D:\ZMD_unpack\work\native_dxbc_replay\hairt-matrix-20261114-v2\hairt-independent-audit-final.json` | `D990F1A6E54FBD3AB04EDAA52FF02B250AB55BE154B514FD77BFF4BA9C75BF7F` |
| Exact source-shadow prefix | `D:\ZMD_unpack\work\native_dxbc_replay\hairt-matrix-20261114-v2\shared\exact-shadow-prefix.hlsl.txt` | `C06005FCAA536D8521E91E9F8E94E11A8D93EC0C04DF368CFCC5264CCD2775FD` |
| Separately controlled shadow-calibration HLSL | `D:\ZMD_unpack\work\native_dxbc_replay\hairt-matrix-20261114-v2\shared\controlled-shadow-calibration.hlsl` | `EB455C01828C189812CD0727ABD51EDD8F9B549CEEC1781F1E9A61A1CD726B8A` |
| CPU-only document evidence read-back | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\WholeHairTEvidenceReadback_20261114.json` | `3321EFA058C71539D7AB69BD672596D8C416FFA52E75C73999EBDEEC825EC45F` |
| CPU-only read-back script | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\audit_hairt_document_evidence_20261114.py` | `EB5C182BF38090996949FF9F2ED3E3E2938A75234C7473D550B5052144FCDEE4` |

The executed original pixel DXBC is `3C4801003B96B35FAEB31FFC4961213D984921F98D2DAE908D0511A43C438542`, 77,544 bytes, at the selected `HGRP_CharacterNPR_Hair` release program. Exact-symbol HLSL identity is `3F06812EC6A56DB6DA2A98E1A7FC04EE4CD19C969AB9CE5A8912AF3233EB36E6`; that decompilation is source interpretation, not the expected color oracle. Original material expected values come from unchanged complete DXBC hardware execution, recorded `originalPixelShaderUnchanged=true`, one formal original draw, validated varying signature and the hashed 16 × 16 raw RT0. Original replay executable identity is `10AD0791576773ED9C3F3AB2F9AA875E8ECC2F48FC76C15458AF33CEA765851A`.

The final Unity runner source identity is `B97D0F3A64D4BCF53E51AE9B614A33241C5B73DE6DCEC51D8AD0DC310C650F3E`. This identifies that execution, not every subsequent test-only schema edit. All 19 production shader identities are recorded below; they are the same as the selected final Hair47 snapshot. Original extracted programs, assets and generated evidence remain in ignored research/test directories outside UPM distribution.

Native keywords are `HG_ENABLE_PER_OBJECT_MV`, `HG_ENABLE_SCREEN_SPACE_SHADOW_MASK`, `SRP_INSTANCING_ON`, `_ALPHABLEND_ON`, `_DIFF_RAMP_ON`, `_METALLICSPECGLOSSMAP`, `_NORMALMAP`, `_SPECULAR_LINE`, `_SPECULAR_NORMALMAP`, `_SPEC_RAMP_ON`. `_STROKE_ON` is absent. Numerical line controls do not imply coverage of every separately compiled line/Stroke variant.

## Independent CPU evidence read-back

This audit starts no Unity, Player, D3D or GPU. The script above independently reads frozen reports, actual raw files and all existing EXRs, repacks CB values, checks exact source aliases/binding sizes/native sampler layout, and restores the source prefix after undoing only declared controlled-signature edits.

| Existing record rechecked | Count | Result |
| --- | ---: | --- |
| Original material input/report/pixel/RT0 chains | 20 | Actual hashes match manifest and production observations |
| Original material CB bindings | 160 | Little-endian float32 repack exactly matches byte count/hash |
| Original material texture bindings | 400 | Actual file bytes/hash and declared dimensions/row pitch match |
| Original material typed-buffer bindings | 60 | Actual bytes/hash match |
| Original material RT0/RT1 files | 40 | All finite, uniform 16 × 16 RGBA32F; exact float32 center |
| Source-shadow controlled calibrations | 20 × 2 MRT | Separate controlled programs; same original VS, CB, sampler and resource bytes |
| Original varying controlled calibrations | 5 × 3 MRT | Raw N/facing, raw T including W, UV plus position Z |
| Original sampling controlled calibrations | 6 × 1 MRT | Recorded raw sampling centers match; maximum error `1.4901161193847656e-8` |
| All calibration CB / texture / typed / raw bindings | 248 / 620 / 93 / 61 | All bytes/hash/finite/center checks pass |
| Production texture-upload records | 140 | Actual source hash/length matches, including 20 resolved-shadow raw uploads |
| Production EXRs | 157 | Uncompressed FLOAT RGBA, 17 × 17; every component finite; every decoded center equals its recorded field |

The 157 EXRs comprise 20 each formal color/facing/normal, 80 raw-varying returns and 17 unmodified-vertex outputs; no negative-control EXR is present. Their sorted filename/hash identity-list SHA-256 is `5590E907099B5E46D474EAD8136AD0265645AAB7592C5D5D29788BBD9E718DAD`, using UTF-8 `<filename>\t<uppercase SHA-256>\n` with trailing newline. This is file identity, not a whole-image spatial original-versus-production metric. The acceptance comparison records center error, while original fixed-varying MRT uniformity is independently verified.

## Source shadow calibration is separate from the material oracle

HairT does not consume opaque Hair’s `_ScreenSpaceShadowMask`. The original selected source resolves distinct role and scene terms before material gates:

```text
roleG = _3703 = 1 + directionalStrength * (roleRaw - 1)
sceneR = _3707 = 1 + directionalStrength * (sceneRaw - 1)
castShadow = _3713 = sceneR + CP1.z * (1 - sceneR)
```

The separate calibration retains the exact decompiled source prefix through these assignments, stopping before `float _3714 =`. It replaces output assignments with RT0 `(_3707,_3703,_3713,1)` and a diagnostic RT1 `(roleRaw,sceneRaw,roleIndex,roleSlotValid)`, then uses the original wrapper under the entry name `PSMain`. Controlled signature changes are limited to TEXCOORD1…10 → TEXCOORD0…9 and moving SV_Position first in the input declaration to match original DXBC register order. The independent read-back reverses those edits and verifies all **96,199 prefix characters** exactly against the frozen source substring, plus the exact output/wrapper replacement. It does not import or run the generator.

All 20 calibration reports must have **`originalPixelShaderUnchanged=false`** and a distinct compiled program identity `44CB8495B9C30436D79B0CCBA1EB3AF85E27758E7580CB49F4C0BDD819DB70A1`. Their `pixelHlsl` is the hashed controlled source, not the original complete program. The native tool records that compiled hash but does not save a separate controlled DXBC file; this audit does not invent or claim to rehash an absent binary. The controlled HLSL/input/report identities and existing raw targets are independently re-read. Full material expected RGBA always remains the separate unchanged original PS result.

The selected synthetic shadow state deliberately constrains the upstream producer:

| Input | Controlled state and observed boundary |
| --- | --- |
| Role index | Bit pattern `uint 256` stored as float bits in CB2 row5.z selects index 0 via `log2(uint)-8`; `uint 128` selects finite invalid index −1 and source fallback 1. These are not numeric float256/128. |
| Role atlas | Actual `_CharacterShadowmapTex` **t5**, 2 × 2 raw RGBA32F. Half control R values `.25,.75,.75,.25`; blocking control all `.75`. This is not a t0 texture; “slot0” in the generator boundary denotes role index 0. |
| Receiver and jitter | Source matrix rows yield constant UV `(.5,.5)` and depth `.5`; `_CharacterShadowTexelSize.x=0` gives zero PCF jitter radius. Existing original Gather/filter executes in the active role cases. |
| Role filter | Independent threshold counts, 16 repeated gathers and the source signed smooth-filter expression reproduce roleRaw `.5` or `0`; invalid role-index control gives `1`. Diagnostic MRT agrees. |
| Scene branch | `_DirectionalShadowParams2.w=1` explicitly takes source Params2.z (`sceneRaw`); CSM/ASM/cloud resolves are not exercised. |
| Strength | Shadow CB row34.x applies once to both R/G. `.35` case yields R `.7200000286102295`, G `.824999988079071`. |
| CP1.z | Applied after resolved scene only; `.6` case yields R `.19999998807907104`, G `.5`, cast `.6800000071525574`. |

All 20 calibrated input CB values, resource bytes/dimensions/formats and sampler declarations match each corresponding original material input; all 20 synthetic VS strings are identical to that row’s oracle VS. Independent CPU stage equations use actual CB values rather than trusting declared cut fields. Their small float32 deviations are preserved, including `.2` resolving to `.19999998807907104`. These controlled states are not a restored live role-atlas/CSM/ASM/cloud production chain.

## Production `BindHairTShadow` review

The report’s test runner verifies calibration input/report hashes; requires a successful separately controlled report, `originalPixelShaderUnchanged=false`, validated signature and the same VS; compares all inline CB values with the original input; verifies actual resource hashes and same slot/type original identities; and verifies raw-target hashes/dimensions, float32 format and every component’s finiteness. The declared scene/role/cast tuple must equal raw RT0 exactly. A missing compiled-file path is permitted only as the explicit recorded-hash/hashed-HLSL case described above; typed-buffer paths are taken from the verified calibration input because its resource-report schema omits `Path`.

The entire constant raw RT0 is uploaded through the normal fixture uploader, expanded to 17 × 17 only after proving every original source texel is byte-identical. `EndfieldExternalInputs.BindNativeHairTShadowInputs` publishes it to the actual full-resolution integer-load endpoint. Opaque screen-mask validity is disabled; no opaque mask is substituted. Production reads resolved R/G, applies CP1.z to R once, and uses G directly in material gates. Twenty production observations record the calibrated input/report/pixel/raw identities and exact bound RGBA. This verifies the exercised constant endpoint values, not arbitrary asymmetric pixel addressing, XR/dynamic resolution, current-camera ownership or live allocation.

A later test-only schema guard, reviewed after this report, detects HairT presence using an actual nonempty `calibration.inputPath` rather than a nested-object non-null check, and requires explicit Hair surface and resolved-shadow calibration together. `HasVaryings` similarly requires at least one real nonempty array before applying raw-varying semantics; incomplete active arrays still fail later dimension checks. This avoids Unity JsonUtility’s empty nested-object instantiation being treated as supplied data. That later edit has a separate runner identity; it is not silently included in the frozen 09:23:06Z execution.

## Transparent raw RGBA and vertex boundary

The native source material has `_SurfaceType=1` in every row; fixture `_Surface=1` is applied from explicit hashed row mappings. `EndfieldMaterialUtility.Validate` normally assigns SrcAlpha/OneMinusSrcAlpha for transparent materials. Immediately after that call, this test verifies explicit `_SrcBlend=1`, `_DstBlend=0` declarations and restores One/Zero while retaining `_Surface=1`. Production alpha therefore follows the transparent shader branch `s.alpha`, rather than opaque 1. Shader target/read-back remain float32 Linear; no premultiplied expected color, alpha saturation, background composite or fitted correction is introduced.

The independently sampled original Base alpha × raw tint-alpha equals the expected alpha. In selected controls: baseline is `.4300000071525574`; `alpha04` and `alpha04-premul` both output `.1720000058412552`; `alpha0-premul` outputs 0 with nonzero RGB `(0.0006395005621016026,0.0005500823026522994,0.00044882416841574013)` from retained specular; `alphahdr-premul` outputs alpha `1.7200000286102295`. Premultiply changes line diffuse only and leaves native strand specular outside the factor. Successful values above 1 are part of this raw PS contract, not proof of a correctly composited framebuffer.

The principal color comparison uses a temporary VS adapter that calls `EndfieldVertex`, fixes clip Z/W to 1 and overrides raw N/T/UV/position, then calls unchanged `EndfieldFragment`. Every literal is checked against its original synthetic VS and every row has four actual raw-varying GPU returns. Exactly 17 rows additionally use the actual unmodified production vertex entry point at N `(0,0,-1)`, T `(1,0,0,1)`, UV `(.5,.5)`, position `(0,0,2)`. Only `tangent-length2`, `nonorthogonal` and `negative-hand` lack that default-input control. The source raw-varying calibrations directly expose position Z; production returns full position, but no direct original-model or palette-column producer read-back is implied.

## Complete 20-row result

The predeclared acceptance bound is `2e-5 + 2e-5*max(abs(expectedRGBA))`, evaluated in float32. It ranges from `2.0012788809253834e-5` to `5.439999949885532e-5` here. The same expected/raw/source contract and tolerance remain fixed.

| Case | Explicit exercised contract | Scene R / role G / cast | Expected alpha | Maximum RGBA error | Actual vertex control |
| --- | --- | --- | ---: | ---: | --- |
| `scene02-role05` | separate source sceneR.2/roleG.5 | `0.199999988/0.5/0.199999988` | `0.4300000071525574` | `1.4901161193847656e-08` | PASS |
| `scene0-role05` | scene R0 only | `0/0.5/0` | `0.4300000071525574` | `1.4901161193847656e-08` | PASS |
| `scene1-role05` | scene R1 only | `1/0.5/1` | `0.4300000071525574` | `2.9802322387695312e-08` | PASS |
| `scene02-role0` | active original Gather role0 | `0.199999988/0/0.199999988` | `0.4300000071525574` | `0.0` | PASS |
| `scene02-role1` | finite invalid role slot bypass1 | `0.199999988/1/0.199999988` | `0.4300000071525574` | `2.9802322387695312e-08` | PASS |
| `strength035` | both RG already directional-strengthened | `0.720000029/0.824999988/0.720000029` | `0.4300000071525574` | `5.960464477539063e-08` | PASS |
| `cast06` | CP1.z affects cast scene only | `0.199999988/0.5/0.680000007` | `0.4300000071525574` | `0.0` | PASS |
| `unit-back` | transparent facing | `0.199999988/0.5/0.199999988` | `0.4300000071525574` | `0.0` | PASS |
| `tangent-length2` | raw tangent magnitude | `0.199999988/0.5/0.199999988` | `0.4300000071525574` | `1.4901161193847656e-08` | Not exercised |
| `nonorthogonal` | raw nonunit/nonorthogonal TBN | `0.199999988/0.5/0.199999988` | `0.4300000071525574` | `1.4901161193847656e-08` | Not exercised |
| `negative-hand` | negative tangent W | `0.199999988/0.5/0.199999988` | `0.4300000071525574` | `1.4901161193847656e-08` | Not exercised |
| `alpha04` | transparent alpha unsaturated product | `0.199999988/0.5/0.199999988` | `0.1720000058412552` | `1.4901161193847656e-08` | PASS |
| `alpha04-premul` | alpha premultiplies diffuse only | `0.199999988/0.5/0.199999988` | `0.1720000058412552` | `1.862645149230957e-09` | PASS |
| `alpha0-premul` | zero diffuse alpha preserves specular | `0.199999988/0.5/0.199999988` | `0.0` | `5.820766091346741e-11` | PASS |
| `alphahdr-premul` | tinted sampled alpha above1 | `0.199999988/0.5/0.199999988` | `1.7200000286102295` | `5.960464477539063e-08` | PASS |
| `line-off` | line active numerical gate | `0.199999988/0.5/0.199999988` | `0.4300000071525574` | `1.4901161193847656e-08` | PASS |
| `line-transform` | Line ST with repeat | `0.199999988/0.5/0.199999988` | `0.4300000071525574` | `1.4901161193847656e-08` | PASS |
| `hdr-saturation` | HDR mainS/exposureXY | `0.199999988/0.5/0.199999988` | `0.4300000071525574` | `1.1920928955078125e-07` | PASS |
| `packed-b0` | P.B0 independent role gates | `0.199999988/0.5/0.199999988` | `0.4300000071525574` | `0.0` | PASS |
| `packed-b1` | P.B1 independent role gates | `0.199999988/0.5/0.199999988` | `0.4300000071525574` | `1.4901161193847656e-08` | PASS |

`hdr-saturation` is an HDR main-composition/exposure positive case. **There is no omitted-S, reordered-post-main or tinted-alpha-AO GPU mutant in HairT20.** Do not infer such a negative from its name or borrow opaque Hair/Body ordering results as a HairT result. CP8 is zero and CP12.x=1 disables default rim in all 20 inputs; this matrix does not test active HairT AutoRim/default-rim composition.

## Two infrastructure aborts retained without fabricating color failures

The earlier attempts use the same final manifest/expected contract and the same 19 production shader hashes. Each records only the first `scene02-role05` facing observation and exactly one facing EXR. Neither compiled or drew a formal production color sample (`productionDraws=0`), so neither is a production-material mismatch or a measured 0-error color comparison. Their zero-initialized actual/error/tolerance fields are incomplete observation placeholders, not results.

| Attempt | Report SHA-256 | Actual work completed | Abort reason |
| --- | --- | --- | --- |
| `20261114T091616250Z` | `525DF028D915305E9B0C913F6B7BCA572C6864F142511296C3E86A239CA3AFBE` | 1 facing draw, 0 production color draws | Calibration DXBC hash was recorded without a saved path; test adapter incorrectly attempted to hash an empty path. |
| `20261114T092055970Z` | `06E4C16BB63E72A4E07293F28C47ECE48CCEF63455F86020E5C2E0216817270F` | 1 facing draw, 0 production color draws | Typed-buffer resource report omits `Path`; test adapter incorrectly read that absent field instead of verified input binding. |

They reside beside the final report under the corresponding `NativeMaterialReplayChecks/<stamp>/native-material-replay-checks.json` paths. Both facing images independently decode to the retained facing observation and hash `79DCF1F7870BC5F393BA1E51FF41DC871B87533FF3F643B4B2C1D4154F07F427`. First/second runner identities are `783FB9309880356492C67B5971CBA9A1701B6D28CD7EA0B3304A1A2DFE5609F5` and `1C6710C4D6517BE602FA905A67A511B5EA493D310E877DA6B03472333D94AAD7`. Repairs adapt evidence-schema handling; no source expected color, threshold, production shader or native input is changed. The final completed report is the first formal HairT20 production-color comparison in this retained sequence.

## Recorded production shader snapshot

These are identities of the fixed final run, not automatic regression evidence for any later source edit.

| Shader source | SHA-256 |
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

This matrix covers the selected dry `_ALPHABLEND_ON` HairT program’s material consumer at the declared resolved-shadow cutpoints, raw TBN, alpha/line/AO and HDR controls. It does not complete Stroke-enabled native HairT, weather, Auto IV, nonzero CP8/default rim, original live role slot/matrices/PCF jitter/atlas ownership, scene CSM/ASM/cloud producers, arbitrary pixel addressing, original compressed/mipped/minified resource behavior, original model VS/skinning, actual framebuffer blending/sorting/depth/outline, or a matched original animated character-interface frame. The companion `HairTShadowInputsAudit.md` tests separate endpoint precedence/facing behavior; those counts are not silently merged into this full-PS result. Controlled consumer agreement is necessary evidence for the broader material restoration, not its final acceptance.
