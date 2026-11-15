# Whole original Cloth pixel-program parity audit

Updated 2026-11-14. **Cloth01 native666: 24/24 controlled whole-PS cases PASS** after repairing a real diffuse-alpha-premultiplication omission. The first valid material run passed 21/24; only the three premultiplied-alpha rows failed, maximum absolute RGBA error `.15029115974903107`. With the same original expected values, inputs, manifest, runner and tolerances, the corrected run passes all 24, maximum absolute error `5.960464477539063e-8` and maximum component-relative error `2.3336052379363537e-7`.

**Cloth04 native667 emission: a separately audited 10/10 controlled whole-PS subset also PASS**, maximum absolute error `1.1920928955078125e-7`. The initial report's five failures divide into three actual shader defects and two false legacy negative-test requirements. Original expected pixels and tolerances are unchanged. See the Cloth04 sections below; this result has the same explicit material-consumer and black-cube boundary.

The principal comparison uses an isolated raw-varying vertex adapter and unchanged production `EndfieldFragment`. Nineteen default-input cases additionally execute the actual unmodified production vertex entry point, all PASS after the repair, maximum error `2.384185791015625e-7`. This is selected dry material-consumer evidence, with a deliberately black original cubemap boundary. It does not establish nonzero IBL, original model VS/skinning, original live-frame inputs or final animated character-interface scene fidelity.

## Cloth01 evidence and retained chronology

The two valid production reports record Unity `6000.3.15f1`, NVIDIA GeForce RTX 4060, Direct3D11 and Linear color space. Both use the same runner source SHA-256 `FB5A753E89C0B736D56DBE1A37CACCE4A27BAC7A3E2AEFC6BC843A6F8B6D4A08`. Only one of their nineteen production shader-source identities changes: `EndfieldIlluminationBinding.hlsl`.

| Evidence | Local path | SHA-256 |
| --- | --- | --- |
| Preflight adapter/schema guard, no production color draw | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\20261114T092740721Z\native-material-replay-checks.json` | `31713F1171F7EDFD3445768DCD3A6EAF93DA7F76BADA3E89E2E81B2FD822DCEB` |
| First valid production material run, 21/24 | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\20261114T093007495Z\native-material-replay-checks.json` | `62C155B864C7F2A63606B4C924FFD4578110448CE5DF2ADB6D5DD166A22CDDEC` |
| Corrected production run, 24/24 | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\20261114T093219591Z\native-material-replay-checks.json` | `CDD94E2F2B52E1DD28F103ABD464DCD7A12BA897F45C1B04854C61B746ACE1F7` |
| Frozen original-output manifest | `D:\ZMD_unpack\work\native_dxbc_replay\cloth01-matrix-20261114-v1\cloth-consumer-matrix-fixtures.json` | `AAB2F36544C2E57C61790E66A3D1B9B1716DE97B1079A9227DF69F2ADE6DACAD` |
| Original generation/calibration report | `D:\ZMD_unpack\work\native_dxbc_replay\cloth01-matrix-20261114-v1\cloth-matrix-results.json` | `6C423E1DA00AE4A46BD54258F323CD9B0888DD20984CFBE87DD38FBF2E64C128` |
| CPU-only document evidence read-back | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\WholeClothEvidenceReadback_20261114.json` | `1FA48980E95B7E87515C81A23184AE25B95A4F51A1437F695DD5BCFE089A0F3F` |
| CPU-only audit script | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\audit_cloth_document_evidence_20261114.py` | `DB8E127690DAF49C0860CC711E41EB1C0CFD3FF9E1C588F7A887F81C2CE4B38B` |

The earliest `09:27:40` attempt retains a `HairT resolved shadow belongs only to Hair` test guard error caused by the optional test-schema adapter, one facing-oracle draw and **zero formal production-color draws**. Its sole EXR is `baseline-facing.exr`, independently decoded. It is retained tool/precondition evidence and is **not** counted as a production material-rendering failure.

The first valid run is the `09:30:07` report and executes all 24 formal production-color draws. The `09:32:19` corrected run also executes all 24. Row names, every original input/report/PS/RT0 hash, expected RGBA, tolerance and all raw-varying read-backs are identical across those two runs. No expected color is regenerated or fitted to the repair.

Original program: `M_actor_endminf_cloth_01`, HGRP/CharacterNPR, native entry **666**, parameter entry **113**, selected ForwardLit LOD600. The complete original PS is 65,100 bytes, SHA-256 `9F3E5A0EF3E820E863D2C0571CD8B6FACC3E02C3433C4EE15364C0058DA33EC2`. The exact-symbol decompiled interpretation is `4E4F022EFF57BA670BA7F5F7B11561DD428EEAF2AD61FF4A636E1B88DFB0C0DC`; that source is not the executed oracle. Exact serialized native/pass/parameter linkage identifies this selected program without asserting which variant executed in a particular original live frame.

Native keywords are `HG_ENABLE_PER_OBJECT_MV`, `HG_ENABLE_SCREEN_SPACE_SHADOW_MASK`, `SRP_INSTANCING_ON`, `_DIFF_RAMP_ON`, `_METALLICSPECGLOSSMAP`, `_NORMALMAP`, `_SPEC_RAMP_ON`. Original emission, nonzero iridescence and clearcoat are outside this Cloth01 fixture. The explicit original samplers are s0 LinearClamp, s1 LinearRepeat, s2 ComparisonClampLessEqual. Original-runner executable SHA-256 is `10AD0791576773ED9C3F3AB2F9AA875E8ECC2F48FC76C15458AF33CEA765851A`; its complete managed/dependency closure is additionally hashed, rather than relying on the EXE alone. Unpack tool/source documentation is narrowly committed in `1b57d73`.

## Independent CPU read-back

The audit starts no Unity, Player, D3D or original replay process and does not edit production or test-runner code. It checks actual file bytes, original raw targets, retained production EXRs, exact literal varying assignments, original input/expected hash chains, per-row production mappings and shader-source identities.

| Original evidence rechecked once | Count / result |
| --- | --- |
| Complete unchanged original material PS draws | 24, two MRTs each; 49,152 finite components |
| Separate raw N/T/UV/position/facing controls | 7, three MRTs each; 21,504 finite components |
| Separate sampling controls | 8; 8,192 finite components; independent CPU bilinear/addressing error at most `2.9802322387695312e-8` |
| Separate unbound-cube controls | 3 directions/mips; 3,072 components exactly zero |
| Total original/calibration raw targets | 80; 81,920 finite components, all declared uniform |
| Actual uploaded CB bindings | 336, inline little-endian float32 bytes/length/SHA checked |
| Texture bindings | 756, file SHA/byte length/rowPitch × height × depth checked |
| Typed-buffer bindings | 126, actual file bytes/SHA checked |

Each of the two valid production runs has 187 independently decoded uncompressed FLOAT RGBA EXRs: 24 each production/facing/normal, 96 raw-varying and 19 unmodified-vertex outputs. All 216,172 components per run are finite; each decoded center equals its report field. The sorted filename/hash identity-list SHA-256 is `5A5F62E61D513CFAB94D9022A55E78B0AA71261EA502FE67B2063890C82E1F48` before repair and `4E26E22D4CE7796461D72160835940B2C0A0D051B600C91129FB0149C01C5E3D` after repair. Format is UTF-8 `<filename>\t<uppercase SHA-256>\n`, sorted by filename with trailing newline; these are file-identity digests, not full-frame spatial error metrics. Each run's 144 production source-texture upload records are also rehashed.

The original fullscreen VS emits declared constant raw fragment inputs. The isolated production vertex adapter calls the production vertex stage, fixes clip Z/W to 1 and overrides raw N/T/UV/world position before dispatching the unchanged production fragment source. Each of the four values is independently read back on GPU. The default inputs additionally use the unmodified production vertex entry point. Nondefault raw/nonunit input results must not be reinterpreted as original model-VS or real mesh/skinning validation.

Each row synchronously compiles before its one formal color draw, has one separate raster-facing draw, and scans targets for nonfinite values. Original outputs are uniform 16 × 16 RGBA32F; the production comparison measures center RGBA of 17 × 17 targets. Error and tolerance are re-evaluated using float32 rounding, under the unchanged all-component gate `2e-5 + 2e-5 * max(abs(expected.rgba))`. This does not claim arbitrary pixel-by-pixel scene equality.

## Active resources and material mapping

| Original resource/field | Production fixture |
| --- | --- |
| Cloth selected family | `_MaterialType=1`, opaque `_Surface=0` |
| t16 BaseMap, s1 linear repeat | `_BaseMap` |
| t17 MetallicGlossMap, s1 linear repeat | `_PackedMap`; packed R/G/B/A independently exercised |
| t18 BumpMap, s1 linear repeat | `_BumpMap`, original R×A / G reconstruction, normal encoding 1 |
| t11 DiffRampMap, s0 linear clamp | `_DiffRampMap`, UseDiffRamp=1 |
| t12 SpecRampMap, s0 linear clamp | `_SpecRampMap`, UseSpecRamp=1, native RS gain 1 |
| BaseColor | Raw GPU-linear float32 MPB vector, with no extra sRGB conversion |
| BumpScale, BackFaceNormalFlip, ShadowColorBrightness/Saturation | Exact same-name reflected scalar bindings |
| AlphaPremultiply | `_NativeAlphaPremultiply` |
| Optional artistic additions / absent selected inputs | Broad/aniso compatibility strengths, ClearCoat and SkinLUT all 0 |

All five active texture families are synthetic, nonconstant, single-mip RGBA32F. Raw row order, bilinear filtering and original Repeat/Clamp addressing are explicit. The material's exact compiled aliases are copied from the source DTO; packed-map R/A consumers are not replaced by unrelated fallback material scalars. Four separate channel-zero rows make every packed channel observable. Normal-flat, normal-scale, nonunit tangent, skew basis and negative-handedness rows retain the selected original normal/TBN behavior. These controls do not establish authored compression, mip/derivative/minification or the live global bias.

The selected original declares `_CharMaxCubemap` t19. Every native input **deliberately leaves t19 unbound**, and three independent cube-only GPU programs sample declared directions/mips and observe exact `(0,0,0,0)`. The native environment contribution is multiplicative with cube RGB, so its contribution is zero in this experiment. The production runner explicitly disables `_EndfieldCharacterCubemapValid`, representing the same zero-environment boundary. This is not a recovery or validation of nonzero character-cubemap/IBL content, sampling or runtime producer. Weather/IV/punctual/fog producers are also outside these dry CustomTint fixtures.

## Real alpha-premultiplication defect and correction

Original source lines 1205 and 1208–1211 distinguish diffuse from specular:

```text
premultiply = lerp(1, sampledTintedBaseAlpha, AlphaPremultiply)
main = diffuseRadiance * diffuseColor * premultiply
     + specularTerm * CP13.w
main = brightnessDependentMainSaturation(main)
```

The original diffuse term is multiplied by `_3378`; the specular addend is outside that factor. The factor uses tinted sample alpha without saturation. Native `alphahdr-premul` actually samples tinted alpha `1.719999998807907`, so its above-one coverage is observable rather than merely setting an unused large material value.

Before repair, the generic Cloth branch of `EndfieldIlluminationBinding.hlsl` omitted this diffuse premultiply. The corrected branch adds only:

```hlsl
result.diffuse *= lerp(1.0,s.alpha,_NativeAlphaPremultiply);
```

The independent specular assignment remains outside that factor. Across the valid before/after runs the only changed production-source identity is that binding file, from `822090DE516F5220A84ECBA1AF4FB63E60DE37EB1E8B8B9BE93C5B3747656FCB` to `F9AF1016B3E50D581C5206213581F7A5282938456AA085AFC79B1F75FB013F50`.

| Failed original-alpha case | Before maximum absolute RGBA error | Corrected |
| --- | ---: | --- |
| `alpha04-premul` | `.12444107979536057` | PASS |
| `alpha0-premul` | `.15029115974903107` | PASS |
| `alphahdr-premul` | `.1114320158958435` | PASS |

The zero-alpha original expected RGB remains `(.039731960743665695,.02799760363996029,.05250765010714531)`: diffuse is removed while specular remains. Premultiply-off `alpha04` is bit-identical to baseline, confirming opaque tint alpha alone is not an RGB AO gate. The repaired run retains these same original values. The three failing unmodified-production-vertex checks also become passing checks, rather than leaving the fix supported only through the temporary raw adapter.

## Cloth01 case coverage and limits

The complete 24-case list is baseline, offcenter, repeat, back, tangent-length2, nonorthogonal, negative-hand, packed-r0/g0/b0/a0, normal-flat, normal-scale-quarter, screen-r0/r1/g0/g1, hdr-saturation, cp12-custom0/custom1, alpha04, alpha04-premul, alpha0-premul and alphahdr-premul. All pass after repair. Representative original maximum RGB differences are:

| Controlled original pair | Maximum absolute RGB difference |
| --- | ---: |
| Off-center UV vs baseline | `.034516841173172` |
| Raw tangent length 2 vs baseline | `.029855728149414062` |
| Packed R/G/B/A zero vs baseline | `.04160235822200775` / `.0052684396505355835` / `.11899527907371521` / `.04592679440975189` |
| Scene shadow R0 vs R1 | `.23605168610811234` |
| Role/AO shadow G0 vs G1 | `.14359155297279358` |
| Custom-light CP12.y0 vs y1 | `.06156507134437561` |
| Premultiplied alpha04 vs alpha04 | `.12444107979536057` |

Offcenter and repeat outputs are bit-identical because UVs differ by whole Repeat periods. This is a useful addressing invariant, not an inactive resource. Other declared comparisons remain active. Despite the `hdr-saturation` case name, the final exposed expected color does **not** cross this runner's automatic omitted-S-negative threshold; the run records **zero required GPU mutation negatives**. No omitted-S or specular-premultiplication mutation rejection is claimed from this Cloth01 report.

This section establishes controlled selected Cloth01 material-consumer parity and a source-corrected diffuse alpha defect. Original live mesh/skinning/raw varying producers, nonzero IBL, authored mips/compression, other native variants, real secondary/punctual/IV/weather/fog inputs, actual scene light/shadow producers and original same-frame animated preview fidelity remain separate validation. Further selected Cloth variants require their own bytecode and input evidence rather than inheritance of this pass result. The separately recovered Cloth04 emission evidence follows.

## Cloth04 emission: independent original and production evidence

This extension selects `M_actor_endminf_cloth_04`, HGRP/CharacterNPR ForwardLit LOD600, native entry **667**, parameter entry **114**. Its complete unchanged original PS is 65,252 bytes, SHA-256 `374C588943F910C24E7884C5265BF9969D2E85786C7B30B0F005C3F83F9CDC8A`; exact-symbol source SHA-256 is `C99613BD8BDA27BB205DABA474EC16000BC99767E12502EE7AAB8C8ADCAC788C`. Serialized linkage, native input signature, all copied material fields and original resource names are independently rechecked. Original keywords additionally enable `_EMISSION`; the executed color oracle remains the original DXBC, not recompiled decompiler output. Original tooling/documentation is narrowly committed in `0fbbd60`.

| Cloth04 evidence | Local path | SHA-256 |
| --- | --- | --- |
| Frozen v1 complete-original-output manifest | `D:\ZMD_unpack\work\native_dxbc_replay\cloth04-emission-20261114-v1\cloth04-emission-consumer-fixtures.json` | `2E221C24DB5F35E0E43C2B223417B13B9F35CAD1C895111926E8477904710CF0` |
| Original emission generation report | `D:\ZMD_unpack\work\native_dxbc_replay\cloth04-emission-20261114-v1\cloth04-emission-results.json` | `3A654E919F41984CC63336D7F5907C296084998E786424054D9BF30957A79E78` |
| v2 consumer manifest, same original ten colors plus measured main-S requirements | `D:\ZMD_unpack\work\native_dxbc_replay\cloth04-emission-20261114-v2\cloth04-emission-consumer-fixtures.json` | `FCF1531FC8EFDA6C4934110EDCA8FA0A612C07208588AC85CF46B32314A44AFB` |
| Controlled source-main calibration report | `D:\ZMD_unpack\work\native_dxbc_replay\cloth04-emission-20261114-v2\cloth04-main-saturation-results.json` | `4C581103769EA199A350AE05E94946E95948F25B984A0CD4697676462FCBCDDF` |
| First production attempt, 5/10 overall | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\20261114T093302671Z\native-material-replay-checks.json` | `F09F6CFB3F2A78AB968B6086DB36CA99AE6C3B3F09B8037138A18D1ADB7453CD` |
| Corrected production report; only `emission10--*` ten-row subset audited here | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\20261114T094142716Z\native-material-replay-checks.json` | `6D1565D6E11BDCB47CDC75143F85B9C898ABF65804DD408BC2621E860E6AD52E` |
| CPU-only Cloth04 document audit | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\audit_cloth04_document_evidence_20261114.py` | `5796039046A2E1049A79C59B5C11EF131BEDD8BA5E549FC5CE2D752D17887C4E` |
| CPU-only Cloth04 evidence read-back | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\WholeCloth04EvidenceReadback_20261114.json` | `3B2B717ACA42957B2D01201DC659B58C2A79F19235F5ED122C7798DFDE573D26` |

Both production runs record Unity `6000.3.15f1`, RTX 4060, D3D11 and Linear. The corrected combined report contains 149 rows; this Cloth04 audit validates **only its ten `emission10--*` rows** and their prefixed EXRs, not the other 139 rows. Its immutable snapshot identifies the v2 manifest above, and each prefixed row is exactly the corresponding original v2 row after removing only the prefix. Every original input/report/PS/RT0 SHA, expected color, tolerance and raw-varying value remains identical to the initial ten-row production attempt. The runner did change, from `C362604492B397F7E6052024B49BF26A48CB688B9D18E8EB904AF09BA29B393E` to `2B54E4E7F5098BA501C91F35C3C49DF725775A8F9C7C8F6B5C7D324846328FB4`, to handle post-main emission negative requirements accurately. This is therefore not falsely described as a same-runner experiment.

## Cloth04 source behavior, resource mapping and actual corrections

The original aliases preserve the same opaque Cloth P/N/RD/RS fields and add authored EmissionBrightness `3` and raw EmissionColor `(1,.8947368264198303,0,1)`. Base/P/N remain t16/17/18 with Repeat, DiffRamp t11 and SpecRamp t12 with Clamp. EmissionMap is **t19 with s1 LinearRepeat**. CharMaxCubemap moves from Cloth01 t19 to **t20**, deliberately unbound and independently sampled as exact black; LightCookie moves to21 and IntegratedLightScattering to22. The CPU audit checks name-to-slot migration from this source, not inherited numeric assumptions. Nonzero IBL remains unvalidated.

Original source line336 samples emission with `SampleBias(s_linear_repeat_sampler,uv,bias)`. Lines1294–1296 add it outside the main brightness-dependent S transform, with the same tinted-base-alpha premultiply factor as diffuse; final exposure follows at1967–1969:

```text
premultiply = lerp(1, sampledBase.a * BaseColor.a, AlphaPremultiply)
main = S(diffuse * premultiply + independentSpecular)
postMainEmission = sampledEmission.rgb * EmissionColor.rgb * EmissionBrightness * premultiply
finalColor = (main + postMainEmission + other post-main terms) * exposureY
```

Only the indicated dry, zero-other-term fixture is compared here. Three single-field original on/off pairs independently measure emitted RGB and agree with CPU bilinear Repeat, raw material values, sampled tinted alpha and exposure:

| Original controlled pair | Measured original RGB increment | CPU formula maximum error |
| --- | --- | ---: |
| authored emission minus brightness0 | `(.9750000238,.9394737035,0)` | `1.4901161193847656e-8` |
| alpha.4 + premultiply, emission minus brightness0 | `(.1677000038,.1615894921,0)` | `1.4837321538063719e-8` |
| HDR main with exposureY.35, emission minus brightness0 | `(.3412499428,.3288158178,0)` | `5.453824991619172e-8` |

The original sampled Base alpha is `.43`; tinted alpha.4 therefore gives factor `.172`, not `.4`. Original brightness0 Cloth04 is bit-identical to the Cloth01 baseline RT0. Repeat and authored outputs are bit-identical, as are alpha0-premultiply emission-on/off outputs; nonzero independent specular remains at alpha0.

The actual production repairs are scoped to two source files:

| Production source | Before SHA-256 | Corrected SHA-256 |
| --- | --- | --- |
| `EndfieldInput.hlsl` | `920A173F0212BBB7C82D63794C3234ECA8FCBC795988CE512CE478A4FD5BAF90` | `8A4B03271628A219CA11D5DC3DD604B35CAA4FE675C445E9B881A2E806A8CC25` |
| `EndfieldLighting.hlsl` | `2EA728454C46CE924FD87F22FBACFD915EAB88F4CCF72A954E8D351F8D41BDD6` | `82DB1B2CA38E2C8F1F9551F44DDC520A181583AFF56C8007A87BCC67D1BF504B` |

The sampler alias now uses `#define sampler_EmissionMap sampler_BaseMap`. The native opaque Cloth branch multiplies only emission by `lerp(1.0h,s.alpha,_NativeAlphaPremultiply)`; emission stays after main S and before exposure, while specular stays independent. The other seventeen source identities are unchanged between these two reports. The CPU audit additionally rehashes the two current production files against the corrected report.

| Initial failed row | Initial maximum absolute RGBA error | Classification | Corrected |
| --- | ---: | --- | --- |
| `emission-authored` | `0` | false legacy final-color-based S-negative requirement | PASS |
| `emission-color` | `2.9802322387695312e-8` | false legacy final-color-based S-negative requirement | PASS |
| `alpha04-emission` | `.8073000907897949` | actual missing emission premultiply | PASS |
| `emission-repeat` | `.6749999523162842` | actual wrong emission addressing | PASS |
| `alpha0-emission` | `.9750000238418579` | actual missing emission premultiply | PASS |

The first attempt's `emission-repeat` omitted-S mutant was also reported as rejected, but its wrong Repeat color already differed by `.6749999523`. That does not isolate an S omission and is not retained as a valid S-rejection claim. The corrected ten cases all pass: maximum absolute RGBA `1.1920928955078125e-7`, maximum relative error `1.4082608856824663e-7`. Nine default-input cases additionally pass actual unmodified-production-vertex checks, maximum error `2.384185791015625e-7`; the nondefault Repeat UV case has no such check.

## Cloth04 main-S negatives and CPU evidence limits

Bright emission is added **after** main S. Final pixel brightness cannot establish whether the main S branch is active. The v2 extension therefore adds two fields per row, `sourceMainSaturation` and `requireOmittedSaturationNegative`, while preserving every original v1 input, report and expected pixel. It uses ten controlled source-prefix programs that stop immediately before `float _3667 =`, output original mainRGB/luminance and S/exposure/premultiply/omitted-S error, and leave the original preceding equations intact. The audit independently reconstructs the allowed truncation, output replacement, entry rename, decompiler TEXCOORD correction and SV_Position declaration move. It also verifies calibration inputs equal their full-original inputs except for pixel program, label and output location, plus all CB/resource hashes and raw targets. These programs are explicitly **calibration**, not substitutes for complete original DXBC color draws.

The requirement uses the unchanged strict rule `measured original GPU omitted error > max(.001,(2e-5 + 2e-5 * max(abs(original expected RGBA))) * 100)`, independently recomputed from source-main read-back, without case-name or final-emission heuristics:

| Original rows | Original mainY / S | Measured original omitted-S error | Required / corrected GPU result |
| --- | --- | ---: | --- |
| eight non-HDR rows | Y `.1580887288`, `.0539043583` or `.0322621986`; S `1` | `0` | false; no negative draw is required |
| `hdr-emission` and `hdr-emission-off` | Y `1.8107550144`; S `1.25` | `.04480976984` | true; both actual GPU mutants rejected at `.04480975866317749` against `.004` |

The corrected report runs and rejects exactly two required S mutants. There is no claim of a direct emission-before-S mutation test; the full original HDR on/off output pairs and independent source formula check the observed ordering instead. The eight inactive-main rows are correctly not forced to reject an effect that is mathematically zero.

The standalone CPU audit starts no Unity/Player/D3D process and imports no executing audit module. It independently reads **30 original/calibration programs, 64 uniform raw targets and 65,536 finite components**: original ten complete PS ×2 MRT =20,480; new emission sampling controls2 =2,048; new Cube20 control1 =1,024; source-main controls10 ×2 MRT =20,480; and seven explicitly reused raw-frame controls ×3 MRT =21,504. Reused controls are not described as newly generated emission evidence. All 240 CB, 563 texture and 90 typed-buffer binding hashes/byte lengths are checked; sampler CPU maximum error is `1.4901161193847656e-8`.

Initial retained production evidence has82 EXRs /94,792 finite components; the corrected ten-row subset has81 /93,636. These include ten production, facing and normal outputs,40 raw-varying outputs, nine unmodified-vertex outputs and respectively three legacy or two calibrated-negative outputs. Every center equals its report field and every component is finite. Sorted filename/hash identity-list SHA-256 values are `C3E0BA34A9BFDB36B98A3759F5ED3C8494FA7C0B98A0FFD70AD172B9EAE6626A` and `66DF3B85D033D1DEE148828B168BAA4D7E34D6D1711491DC3E6A07BC39F76CD1`, using the same identity-list format as Cloth01. Source upload records omit case labels: the CPU audit rehashes60 matching source records in the initial run and175 in the combined final run, but the latter includes shared Cloth24 paths and is **not** presented as an emission-only upload count.

As for Cloth01, full-original16² uniform output versus production17² center comparison is controlled material evidence, not a full-frame spatial metric. Original game model VS/skinning, live raw-varying/lighting/shadow producers, nonzero cubemap/IBL, authored texture compression/mips/global bias, weather/IV/punctual/fog, untested material variants and original same-frame animated character-interface preview fidelity remain outside these passes. No final visual acceptance follows from 24/24 plus10/10 alone.
