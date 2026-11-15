# Whole original Brow pixel-program parity audit

Updated 2026-11-14. **Brow20 v2 passes 20/20 controlled whole-PS cases**, with maximum absolute RGBA error `7.450580596923828e-9` and maximum reported component-relative error `1.5647562179310626e-7`. Nineteen rows are exactly equal at the measured float32 center; `alpha-premultiply` has the single nonzero error. Two actual GPU omitted-main-saturation controls are rejected by `0.07733464241027832` each.

This result compares the complete unchanged selected original opaque Brow pixel DXBC against the normal production `EndfieldFragment`, reached through an isolated raw-varying vertex adapter. All rows use material type 4 and `_EyeNative=0`. This run has **zero unmodified-production-vertex controls**, because its UV inputs are not the runner's default `.5,.5` contract. It does not establish the original model VS/skinning, live runtime input producers, all Brow variants or final animated character-interface scene fidelity.

## Fixed evidence identities

The production run records Unity `6000.3.15f1`, NVIDIA GeForce RTX 4060, Direct3D11 and Linear color space. Execution is `2026-11-14T09:11:35.0501663Z` through `09:11:47.5233462Z`; `passed=true`, `error` empty. Original assets, bytecode, synthetic binary resources and test EXRs remain in ignored local directories outside the UPM distribution.

| Evidence | Local path | SHA-256 |
| --- | --- | --- |
| Brow20 production report | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\20261114T091135065Z\native-material-replay-checks.json` | `AA4DCFBE6E95A9273741AAE5DC42DDBA0365FD2F0E894832E17704FA33A7E93E` |
| Frozen original-output manifest | `D:\ZMD_unpack\work\native_dxbc_replay\brow-matrix-20261114-v2\brow-consumer-matrix-fixtures.json` | `EE02E36DAA73C549331A601AA7C485EF1A8FDAB900FE41C82D3D2F1A313F3264` |
| Original generation/facing/raw-frame report | `D:\ZMD_unpack\work\native_dxbc_replay\brow-matrix-20261114-v2\brow-matrix-results.json` | `801A61725B20328E86F535157EB40DA1FBFAD103970C2A96418E0F09A63318B5` |
| Earlier independent original-byte/source-cut read-back | `D:\ZMD_unpack\work\native_dxbc_replay\brow-matrix-20261114-v2\brow-independent-readback.json` | `F6EB31230087853CA9F81354D2F1FD023972D41BF3C19DB8172FCE985FD5CE89` |
| Current CPU-only document evidence read-back | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\WholeBrowEvidenceReadback_20261114.json` | `26BAFE0DDDAC913B1CFB0EDCB6F25055BE153D744ACB599722BB91B7B462E822` |
| CPU-only audit script | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\audit_brow_document_evidence_20261114.py` | `4D242F143E71A41DB0ADA9AFE4267F3B554760AA7810DA7115D0C42334CF2A8C` |

The selected program is `M_actor_endminf_brow_01`, HGRP/CharacterNPR_Eye, native entry **34**, parameter entry **8**, ForwardLit pass 0, LOD 600. Original PS SHA-256 is `E8091BBE7DF2362A5DAA409FE40C79229714A4997CD9D4E8ED10992556B350C6`, length 36,964 bytes. The exact-symbol decompiled interpretation has SHA-256 `C8F2DC320A6C751EBEE23D015FFA4586B60C3B6335DBD958B0C95330B4530CFE`; that text is not the executed original material oracle. Exact serialized native/pass/parameter associations and conflict-free alias/field evidence are hashed and rechecked. They identify this selected program without proving a particular original live frame selected it.

Native keywords are `HG_ENABLE_PER_OBJECT_MV`, `HG_ENABLE_SCREEN_SPACE_SHADOW_MASK`, `SRP_INSTANCING_ON`, `_DIFF_RAMP_ON` and `_SHADOW_LUT_TEX`. `_MATCAP_ON` and `_EYE_HIGHLIGHT` are absent. The original replay executable SHA-256 is `E847B83DC8A2C54BCAA53D4352C67CDEA2D4AB794D8F532ADB3297239BB262B4`; generation and audit additionally hash its complete managed/dependency file closure before and after execution. Each original native report records one draw, unchanged original pixel program and validated varying signature.

The reproducible generator is `D:\ZMD_unpack\tools\EndfieldNativeShaderReplay\prepare_brow_replay.py`, SHA-256 `49CCDC5E4DCA8D6AA44387C2D53626098004A3F5240231CEA3DFE7C1095816DC`, committed narrowly in the unpack repository as `efef84d`. No original assets or generated binary outputs were committed. The retained v1 run has valid original pixels but mislabeled main-saturation source-line metadata; v2 corrects those line numbers. All forty original MRT hashes are identical between v1 and v2.

## Independent read-back and input boundary

The document audit starts no Unity, Player, D3D or original replay process. It re-reads actual files, repacks inline CB values as little-endian float32, decodes every retained raw target and production EXR, and re-evaluates selected assignments from the frozen original exact-symbol source.

| Check | Original material | Independent original calibration | Production |
| --- | ---: | ---: | ---: |
| Programs / formal color draws | 20 original PS | 9 separate seven-MRT controls | 20 |
| CB bindings rehashed | 160 | 72 | Hashed original inputs linked by each observation |
| Texture bindings rehashed | 260 | 117 | 80 source-upload records rehashed |
| Typed-buffer bindings rehashed | 60 | 27 | Original input identities retained |
| Native raw target files | 40 | 63 | — |
| Finite native target components | 40,960 | 64,512 | — |
| Raw-varying read-backs | Raw VS literals retained | Exact N/T/UV/position/facing/flip/palette observation | 80, all exact, error 0 |
| Retained production EXRs | — | — | 142, all decoded and finite |

The 142 uncompressed FLOAT RGBA EXRs comprise twenty each production/facing/normal output, eighty raw-varying outputs, and two omitted-S outputs. Each is 17 × 17; all 164,152 components are finite, and every decoded center equals its corresponding production-report field. Their sorted filename/hash identity-list SHA-256 is `2D78F45514D4585CF5A7F60172EAE7A55AEE8225B404E04E3027388E5E9B1776`. Digest format is UTF-8 `<filename>\t<uppercase SHA-256>\n`, sorted by filename with a trailing newline. This is a file-identity digest, not a full-image original-versus-production spatial error measurement.

The original fullscreen VS emits each row's explicit constant raw N/T, UV and position. The isolated production adapter calls `EndfieldVertex`, fixes clip Z/W to 1, overrides those four values, and reaches unchanged production `EndfieldFragment` in normal mode. The four independent production GPU read-backs verify the values actually reaching the fragment adapter; original seven-MRT controls separately observe three raw reference columns, N/facing, tangent, UV/position XY and position Z/material flip/facing factor/per-draw flag. They are calibration programs and are never substituted for the original material expected color.

The original outputs are uniform 16 × 16 RGBA32F; the production comparison measures the center of 17 × 17 targets. Every row synchronously compiles before its one formal color draw and independently measures actual raster facing. All production targets are scanned for nonfinite values. Color parity is **center RGBA**, under the unchanged gate `2e-5 + 2e-5 * max(abs(expected.rgba))`; this is not a claim of full-image spatial identity. Error, relative error and tolerance were independently recomputed using float32 operation rounding.

## Exact Brow bindings and source contracts

CB6 contains ten float4 values; CB2 contains 4,086. The selected non-skinned fallback has CB2 raw4.w mask `0x10` clear. Raw CB2 columns 0–2 and row 3 origin are transported through the existing native reference-frame MPBs, independently from the fullscreen object's matrix.

| Original field/resource | Production fixture |
| --- | --- |
| Eye family, opaque Brow variant | `_MaterialType=4`, `_EyeNative=0`, `_Surface=0` |
| CB6 raw6 `_BaseColor` | Raw GPU-linear float32 `_BaseColor` through MPB.SetVector |
| raw0.z `_Metallic` | `_Metallic` |
| raw1.y `_BackFaceNormalFlip` | `_BackFaceNormalFlip` |
| raw1.z `_AlphaPremultiply` | `_NativeAlphaPremultiply` |
| t14 `_BaseMap`, s1 linear repeat | `_BaseMap` |
| t11 `_DiffRampMap`, s0 linear clamp mip0 | `_DiffRampMap`, `_UseDiffRamp=1` |
| t12 `_ShadowLutTex`, s0 linear clamp mip0 | `_SkinShadowLUT`, `_SkinLutStrength=1`, layout/flip 0 |
| Source fixed shadow shaping constants | brightness `.65`, saturation `1.2` |
| Absent Iris/specular geometry | Parallax, Matcap/Highlight/Scattering strengths, bump and specular strengths 0 |

The serialized DTO contains shadow brightness `.55` and saturation `1.4`, but those fields are absent from this selected program's material aliases and are not its compiled consumers. The `.65`/`1.2` constants in source lines 731–742 must not be replaced by those unused serialized values. Original material properties are copied only where exact reflection supplies a consumer. Fixture colors are declared raw GPU-CB values, separate from the serialized Color importer's inspector-space contract; the production MPB transport prevents an additional sRGB conversion.

Base is nonconstant 4 × 4, RD nonconstant 4 × 1, and the color LUT is a nonconstant 32³ lookup stored as a 1024 × 32 strip. All are single-mip RGBA32F with raw row order, no gamma decode and no generated mips. LUT addressing first converts/clamps tinted linear Base RGB to sRGB, then interpolates adjacent blue slices with linear-clamp sampling. Alternate-LUT and alternate-RD cases change the real resource file in both original and production bindings. Production uploads preserve these dimensions; the constant screen mask is explicitly expanded from 16 × 16 to the 17 × 17 test allocation for integer `Load` addressing.

Original source lines 346–350 normalize the raw interpolated normal **once**, then multiply by `front ? 1 : 2*BackFaceNormalFlip-1`. No normalization follows that multiplication. Fractional back-face values `.25` and `.75` therefore preserve normal magnitude `.5`. The selected Brow lighting does not consume the tangent; changing tangent length, direction and W is an invariant control rather than evidence of a tangent lobe.

Lines 703–719 use the raw reference columns without inverse-matrix conversion:

```text
local = (dot(L,X), dot(L,Y), dot(L,Z))
local *= rsqrt(max(dot(local,local), FLT_MIN))
projected = X*local.x + Z*local.z
planarLight = projected * rsqrt(max(dot(projected,projected), FLT_MIN))
rampU = clamp(dot(normalAfterFacing,planarLight) + CP11.w*CP12.x,-1,1)*.5+.5
```

There is no fabricated local-Y epsilon. Reprojected world Y is retained for tilted/skewed columns. Identity plus vertical light yields zero planar light and ramp U `.5`. Independent evaluation from actual per-row CB values reproduces normal/facing, local light, planar light and ramp U for all twenty rows, maximum absolute difference `1.1102230246251565e-16`; this CPU cut validation is separate from the full original GPU color oracle.

Source lines 770/779/805–807 apply the excess-square main-color saturation after alpha premultiplication. The default rim follows that saturation, then optional VFX color adjustment, exposure Y and fog. VFX adjustment is disabled in every fixture; CustomTint is enabled, default rim is disabled, fog is bypassed, and clustered punctual lights are zero.

**Selected Brow native34 has no CP13 / ShaderVariablesGlobal raw123 read.** Its HDR `cp13-nonconsumer` pair is bit-identical to `hdr-main` in both original and production. This variant must not receive the Iris CP13 post-main additive. No actual CP13-reordering negative is claimed for Brow, because the selected original has no such consumer.

## Observations and active controls

| Cases | Maximum absolute RGBA error |
| --- | ---: |
| `unit-front`, `unit-back` | 0 |
| `back-flip-quarter`, `back-flip-threequarter` | 0 |
| `raw-nonunit`, `raw-back-quarter`, `tangent-nonconsumer` | 0 |
| `tintalpha-zero` | 0 |
| `alpha-premultiply` | `7.450580596923828e-9` |
| `hdr-main`, `cp13-nonconsumer`, `hdr-exposure` | 0 |
| `partial-shadow` | 0 |
| `palette-identity`, `palette-tilt-z40`, `palette-skew` | 0 |
| `palette-identity-vertical`, `palette-skew-vertical` | 0 |
| `lut-alternate`, `ramp-alternate` | 0 |

The raw nonunit case uses N `(.25,.15,-1.5)`, T `(1.7,.3,.4,1)`, UV `(1.32,-.33)` and position `(.45,-.2,2.3)`, each frozen to float32. The separate tangent control uses `(-2.3,.7,1.1,-.4)`. Fourteen original output comparisons are active above `1e-5`; representative maximum RGB differences are:

| Original output comparison | Maximum absolute RGB difference |
| --- | ---: |
| Front vs back | `.1347966194152832` |
| Back flip `.25` vs back flip 0 | `.02180984616279602` |
| Back flip `.75` vs front | `.025074869394302368` |
| Alpha-premultiplied vs baseline | `.3528617173433304` |
| Tilted palette vs identity | `.008385196328163147` |
| Skew palette vs identity | `.018061205744743347` |
| Vertical light with skew vs identity | `.015360981225967407` |
| Alternate nonconstant LUT vs baseline | `.012336790561676025` |
| Alternate nonconstant RD vs baseline | `.07229909300804138` |

Four controls are bit-identical in original and production: changed tangent, changed tinted alpha with opaque premultiply 0, changed CP13, and an explicitly repeated identity reference frame. Thus the fixture distinguishes source nonconsumers from active parameters rather than demanding every parameter change produce a difference.

`hdr-main` and `cp13-nonconsumer` each require a real GPU negative clone that changes the unique `EndfieldNativeMainComposition` return to identity. Both remain finite and are rejected by `.07733464241027832`, above `max(.001,tolerance*100)`. These are omitted-S negatives, not CP13-ordering, normal-renormalization or palette-inverse mutations.

## Production source snapshot and remaining work

All nineteen current production shader source files matched the production report's recorded hashes at this CPU audit. Key identities are:

| Source | SHA-256 |
| --- | --- |
| EndfieldCharacter.shader | `C43044E59603C23F407D9AB855C0A59D0CBA08AFBF8F88FEFE588767690B7361` |
| EndfieldEye.hlsl | `0C9EB43A22A7C1605FBBD544E51D895CB6520C85C30E082E4782BFE4BB7E3DD6` |
| EndfieldInput.hlsl | `920A173F0212BBB7C82D63794C3234ECA8FCBC795988CE512CE478A4FD5BAF90` |
| EndfieldIlluminationBinding.hlsl | `822090DE516F5220A84ECBA1AF4FB63E60DE37EB1E8B8B9BE93C5B3747656FCB` |
| EndfieldLighting.hlsl | `2EA728454C46CE924FD87F22FBACFD915EAB88F4CCF72A954E8D351F8D41BDD6` |
| EndfieldNativeNormalCore.hlsl | `495F631AF4F75C0A4EE1B6BA99ADE5F846DDD99F89E8766F26B4D91819834BFA` |
| EndfieldNativeMainComposition.hlsl | `3289A4FFC17EE842B1BF29F44F5F7EB826539A13C29EB861AF49CB2F2D261983` |

The report records test-runner source SHA-256 `825BC4BF79552F077FEB7A86AF71106DCB723A93525EF7AD2E691AF09F4199E4`. Subsequent independent HairT test work changed the current runner source to `783FB9309880356492C67B5971CBA9A1701B6D28CD7EA0B3304A1A2DFE5609F5`; that later identity is recorded separately in the CPU read-back and is not substituted for the historical execution's identity. The Brow audit itself changes no production shader or runner.

The original expected values are complete unchanged-DXBC GPU outputs. They are not a CPU transcription of the UPM formulas, a recompiled decompilation or fitted screenshot colors. This is a controlled selected-consumer parity result, not final visual acceptance. Still separate are real model VS/skinning and animated raw frames, authored compression/mips/derivatives and global bias, original runtime CP/lighting/shadow producers, Auto IV/punctual/weather/fog/VFX states, other Brow variants, and original same-frame complete scene comparison.
