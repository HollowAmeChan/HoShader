# Whole original Face pixel-program parity audit

Updated 2026-11-14. This records two fixed controlled comparisons of the unchanged selected original Face pixel program against the production UPM `ForwardLit` pass: **Face20 passes 20/20**, and **Face16 passes 16/16** with nonconstant ramp/emotion textures. Every observation has `materialType=2` (Face). These report snapshots establish the explicitly exercised consumer behavior; they are not acceptance of the complete material or final character-interface scene.

Face20 maximum absolute RGBA error is `1.1920928955078125e-7`, with maximum reported component-relative error `3.8808508406873443e-7`. Face16 maximum absolute RGBA error is `8.940696716308594e-8`, with maximum reported component-relative error `2.656842355008848e-7`. All 36 rows pass their fixed tolerance, synchronous compilation and independently rendered facing checks. The one required Face20 omitted-main-composition GPU negative control is rejected; Face16 requires no omitted-S negative control under that gate.

## Evidence identity

Face20 ran from `2026-11-14T08:25:54.4682025Z` to `2026-11-14T08:26:04.4679004Z`; Face16 ran from `2026-11-14T08:30:42.4368116Z` to `2026-11-14T08:30:43.6432391Z`. Both record Unity `6000.3.15f1`, NVIDIA GeForce RTX 4060, Direct3D11, Linear color space, `passed=true` and an empty `error`. Original programs, resources and generated outputs stay in ignored local research/test directories, outside the distributable UPM.

| Evidence | Local path | SHA-256 |
| --- | --- | --- |
| Face20 production report | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\20261114T082554477Z\native-material-replay-checks.json` | `E3F32ACFF103F4776DBF2F2A04484C9F099B9B9751E66CC5AB2DF44AE2069EFD` |
| Face20 frozen original-output manifest | `D:\ZMD_unpack\work\native_dxbc_replay\face-matrix-20261114\face-consumer-matrix-fixtures.json` | `00FF81CDD5AB2494C27F03322F47DBE5864E7FBB94D1DA46E02B7ACAAF97CFB4` |
| Face20 original generation / facing report | `D:\ZMD_unpack\work\native_dxbc_replay\face-matrix-20261114\face-matrix-results.json` | `605E0A442E5AD9A42B249C67DDFB4BAC5C93DE522BEC8078B731CA78B19927D0` |
| Face20 strict independent source/resource audit | `D:\ZMD_unpack\work\native_dxbc_replay\face-matrix-20261114\face-independent-audit-strict.json` | `BCFA429525DF2593AC8C36C07526999902BB918AD2A5CEB11AF43A1419CDF21B` |
| Face16 production report | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\20261114T083042450Z\native-material-replay-checks.json` | `35E8B42A3716E5EDA163A34EE04786FC110CE36C351BACFA10E19CBC49123BF3` |
| Face16 nonconstant original-output manifest | `D:\ZMD_unpack\work\native_dxbc_replay\face-addressing-20261114\face-addressing-consumer-fixtures.json` | `406C1D8FE1A24D4C9F1707D6CB41E20148A9D69A6CD95AFECA44CD5CDEF81E49` |
| Face16 original generation / sampling report | `D:\ZMD_unpack\work\native_dxbc_replay\face-addressing-20261114\face-addressing-results.json` | `7D5B8139CE060579157A674EEA45C3CEED4AEABA184329E671EF7B86BAFC3C33` |
| Face16 independent source/resource audit | `D:\ZMD_unpack\work\native_dxbc_replay\face-addressing-20261114\face-addressing-independent-audit.json` | `7BC8759D2A99146964E2800AFF3A5EED8C874B5165AD726D85F0BBCD5E35978A` |
| This CPU-only evidence read-back | `D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\WholeFaceBodyOrderingReadback_20261114.json` | `2778BB5E73305DF76AB542C9B74806481FD9ACAC735BEC93E150FEFC1086A579` |

Every material row uses the same complete original `M_actor_endminf_face_01` pixel DXBC (native entry 180, parameter entry 57), SHA-256 `DD03B00088D5F4A8F0165D6BE61AA1C2A0B2E6AA8A4196072B0EC0F150EEBDF0`, 52,164 bytes. The selected exact-symbol HLSL identity is `E6511504EF26C37A4A424A6A3A3A3EB9880E0DA3DA000C69D6B990BB4D013C7E`; that text supports source interpretation and is not the executed oracle. The original replay executable identity is `E847B83DC8A2C54BCAA53D4352C67CDEA2D4AB794D8F532ADB3297239BB262B4`.

All material native reports record one original draw, `originalPixelShaderUnchanged=true`, `varyingSignatureValidated=true` and `passed=true`. Expected RGB is the unchanged complete original PS hardware output. It is not a CPU implementation, a recompiled decompilation, a production formula or an image fitted by eye. The selected native keywords are `HG_ENABLE_PER_OBJECT_MV`, `HG_ENABLE_SCREEN_SPACE_SHADOW_MASK`, `SRP_INSTANCING_ON`, `_DIFF_RAMP_ON`, `_EMOTION_MAP`, `_HIGHLIGHT_MAP`, `_SDFLIGHTMAP`, `_SHADOW_LUT_TEX`; the UPM adapter enables `_EMOTION_MAP` and `_HIGHLIGHT_MAP` and explicitly binds the native consumer switches.

## Independent read-back of existing bytes

This document's read-back started no Unity, Player, D3D process or GPU test. `Tests~/ZMD_URP/Research/audit_replay_document_evidence_20261114.py` independently re-read the following pre-existing files. The script SHA-256 is `36578268ACAED36FBABC57755D15541F30B6C0263775876EF9EAF98C04C8EE87`.

| Rechecked record | Face20 | Face16 | Result |
| --- | ---: | ---: | --- |
| Manifest row input, native report and RT0 links | 20 each | 16 each | Actual SHA-256 values match both manifest and production observations |
| Original pixel DXBC | 20 references | 16 references | File hash, byte length and `DXBC` header match the original identity |
| Constant-buffer bindings | 160 | 128 | Inline values repacked as little-endian float32 reproduce recorded length and SHA-256 |
| Texture bindings | 400 | 320 | Actual files reproduce recorded length/SHA-256 and declared rowPitch × height × depth |
| Typed-buffer bindings | 60 | 48 | Actual input files reproduce recorded byte length/SHA-256 |
| Original RT0/RT1 files | 40 | 32 | Hashes match; all float components are finite |
| Original RT0 centers | 20 | 16 | Uniform 16 × 16 RGBA32F; all texels byte-identical; center matches original manifest float32 and production `expected` exactly |
| Production texture-upload records | 160 | 128 | Recorded source-file hashes match the files |
| Production EXR outputs | 61 | 48 | All are 17 × 17 uncompressed scanline FLOAT RGBA; all components finite; decoded center equals the corresponding recorded output exactly |

Face20 has 43 distinct texture path/hash identities and 24 distinct constant-buffer hashes; Face16 has 50 and 14. Each has three typed-buffer path/hash identities. Production EXRs comprise one color, one facing and one normal diagnostic per row, plus Face20's one omitted-S output. Their sorted `<filename>\t<uppercase SHA-256>\n` identity-list digests are `77B76DFCE61F93256E1119494AA22CCBFD7CCE84571A0D9C178D690DAD7BA031` (Face20) and `A5D2DD26C4BA81A6900A684F08F7960C8161BAE78795A253308BFD1833D16F2F` (Face16). These identify the local images; they are not whole-image original-versus-production difference metrics.

The two independent original-raster facing input/report/raw chains and the 12 Face16 original-sampler calibration input/report/raw chains were also re-read by hash and checked for finite output. The separate source/resource audits linked above additionally record exact reflection-alias and production-binding checks. Their original-oracle validation alone does not establish UPM equivalence; that comes only from the separately identified production comparisons.

## Controlled consumer and comparison contract

Both suites retain the same synthetic original vertex HLSL, SHA-256 `C0F69962CAFFAADBA151F4FAD51B6675A9363810979000DC34B16EDD3ABDE260`: material position `(0,0,2)`, normal `(0,0,-1)`, tangent `(1,0,0,1)`, UV `(0.5,0.5)`, fixed motion vectors and instance zero. No original model vertex program, vertex fetch, animation, skinning, varying gradient or arbitrary interpolated TBN is compared.

The shared scene is Dry, CustomTint (`CP1.y=1`), with no clustered punctual lights, no Auto IV, source fog bypass `CP12.w=1`, fixed camera-backward/view −Z, and a controlled original per-draw fallback reference frame. Face20 has CP8 zero and constant material Texture2D maps. Its CMM/SDF/Highlight/emotion/CP14 variations establish only the active output differences recorded below. Face16 deliberately supplies nonconstant `_DiffRampMap` and `_EmotionMap`; its SDF maps and other material maps remain controlled constants.

The production fixture uses the actual UPM `ForwardLit` pass through an ordinary URP forward renderer. The perspective camera is at the origin with identity rotation, 60-degree FOV and aspect 1, observing the quad at Z=2. HDR is on; post processing, anti-aliasing and dithering are off. The original target is a uniform 16 × 16 RGBA32F surface; the production target is 17 × 17 so its center is on the controlled view axis. Only center RGBA is compared for color parity. Whole targets are scanned for nonfinite values; spatial image equality is not asserted.

Each formal result is a single production-color draw, preceded by synchronous `ForwardLit` compilation and accompanied by an independent facing-oracle draw. There is no color warm-up, retry, averaging or choice of a later successful color sample. One normal-diagnostic draw per row localizes differences and never replaces the color result. Facing is independently calibrated for explicit original rasterizer `FrontCounterClockwise=false/true` and measured again in each UPM observation: all measured flags match the manifest and the oracle calibration G is exactly 0.25. The original RT1 is motion/auxiliary output, not a normal or facing oracle.

The fixed all-component pass gate is:

```text
maxAbsoluteError = max(abs(actual.rgba - expected.rgba))
tolerance = 2e-5 + 2e-5 * max(abs(expected.rgba))
pass = maxAbsoluteError <= tolerance && nonfiniteComponents == 0
```

The constants/evaluation are float32. Component-relative error is a diagnostic, not an independent pass gate. All expected alpha values are 1, so these comparisons do not establish nontrivial output-alpha or premultiplication parity.

## Face20 observations

All rows pass. `n/a` denotes an unrequired/unexecuted negative control, not an additional pass.

| Case | Facing | Maximum absolute RGBA error | Omitted-S negative error |
| --- | --- | --- | --- |
| `baseline-front` | Front | 2.980232239e-08 | n/a |
| `baseline-back` | Back | 2.980232239e-08 | n/a |
| `rim-cmm-white-back` | Back | 2.980232239e-08 | n/a |
| `rim-cmm-red-zero-back` | Back | 2.980232239e-08 | n/a |
| `rim-cmm-blue-zero-back` | Back | 2.980232239e-08 | n/a |
| `cmm-mixed-front` | Front | 5.960464478e-08 | n/a |
| `sdf-blue-low-front` | Front | 5.960464478e-08 | n/a |
| `sdf-blue-high-front` | Front | 5.960464478e-08 | n/a |
| `highlight-colored-front` | Front | 0 | n/a |
| `highlight-hdr-back` | Back | 1.192092896e-07 | 0.2177801132 |
| `emotion-index0` | Front | 2.980232239e-08 | n/a |
| `emotion-index1` | Back | 5.960464478e-08 | n/a |
| `emotion-index2` | Front | 2.980232239e-08 | n/a |
| `emotion-index3` | Back | 5.960464478e-08 | n/a |
| `emotion-blend-zero` | Front | 2.980232239e-08 | n/a |
| `emotion-alpha-zero` | Front | 2.980232239e-08 | n/a |
| `hdr-tint-exposure` | Front | 5.960464478e-08 | n/a |
| `shadow-partial-back` | Back | 2.980232239e-08 | n/a |
| `cp14-colored-back` | Back | 5.960464478e-08 | n/a |
| `backface-flip-threequarter` | Back | 2.980232239e-08 | n/a |

`highlight-hdr-back` has one additional GPU draw of a temporary exact production-shader clone whose native main-composition return is changed to identity. The result stays finite and differs from the original expected value by `0.21778011322021484`, exceeding `max(0.001,tolerance*100)`, so omission is rejected. Production source files are not mutated. This establishes sensitivity to omission for that selected bright Highlight case, not every erroneous Face composition reordering.

The original CMM R/B rim pairs, nonzero Highlight, emotion blend/alpha controls, colored CP14, native tint/exposure, screen-shadow strength and fractional back-face-flip case are represented. The first constant-map SDF-blue pair has **zero original-output difference** and therefore does not establish SDF.B AutoRim response. The constant emotion texture also does not establish 2 × 2 atlas-cell addressing. Those gaps are addressed only to the extent of the additional Face16 experiments below.

## Face16 nonconstant sampling and active pairs

The original one-mip float32 raw textures are:

| Source texture / binding | Extent | Source sampler | SHA-256 |
| --- | --- | --- | --- |
| `_DiffRampMap`, t11 | 4 × 1 | s0 linear clamp, original `SampleLevel` LOD0 | `DDBBFBD9D656C7F0AC1C12295DF22BF7F215331FF3F700202AFBA175DC2A292D` |
| `_EmotionMap`, t13 | 2 × 2 | s1 linear repeat, original `SampleBias` with zero global bias and one mip | `5E35C89DAB7D8F8F0EAFC8669CCDD7EFCBF54EE38C1D7C78042A4D9ECB2894F8` |

The production fixture uploads exact raw float32 rows into linear `RGBAFloat`, disables mip generation and keeps bilinear filtering, row order and the declared clamp/repeat wrapping. This path no longer assumes a constant material texture. The 12 independent original-D3D sampling controls establish the four ramp texel centers, two clamp endpoints, ramp midpoint interpolation, four emotion cell centers and emotion repeat in both axes. Each calibration matches its stated float32 sample exactly. These are separate compiled sampling PS programs; they are never substituted for the complete original material PS expected output.

The raw row-zero/smaller-v contract is measured by those sampling controls, without relying on image-editor top/bottom names. Fixed material UV 0.5 reaches emotion atlas UV 0.25/0.75 at exact cell centers. Every pair of the four complete-material emotion-atlas outputs differs, providing actual cell-selection sensitivity rather than four labels over one constant texture. SDF-grade cases use side-light CP11 +X, CMM.G=0 and specular=0; CP8 is zero except the named SDF.B AutoRim pair.

| Case | Facing | Maximum absolute RGBA error | Omitted-S negative error |
| --- | --- | --- | --- |
| `ramp-grade-low` | Front | 2.980232239e-08 | n/a |
| `ramp-grade-quarter` | Front | 7.450580597e-09 | n/a |
| `ramp-grade-middle` | Front | 2.980232239e-08 | n/a |
| `ramp-grade-upper` | Front | 0 | n/a |
| `ramp-grade-high` | Front | 1.490116119e-08 | n/a |
| `ramp-grade-quarter-swapped` | Front | 7.450580597e-09 | n/a |
| `ramp-green-mixed` | Front | 2.980232239e-08 | n/a |
| `ramp-green-geometry` | Front | 2.980232239e-08 | n/a |
| `emotion-atlas-index0` | Front | 2.235174179e-08 | n/a |
| `emotion-atlas-index1` | Front | 0 | n/a |
| `emotion-atlas-index2` | Front | 5.960464478e-08 | n/a |
| `emotion-atlas-index3` | Front | 8.940696716e-08 | n/a |
| `sdf-blue-autorim-low` | Front | 0 | n/a |
| `sdf-blue-autorim-high` | Front | 0 | n/a |
| `face-cp14-off` | Front | 1.490116119e-08 | n/a |
| `face-cp14-on` | Front | 5.960464478e-08 | n/a |

The following maximum RGB differences are recomputed directly from hashed original RT0 float32 centers. They distinguish active responses from a control that should remain equal.

| Original pair | Maximum absolute RGB difference |
| --- | --- |
| `ramp-grade-high` − `ramp-grade-low` | 0.13477298617362976 |
| `ramp-grade-quarter` − `ramp-grade-quarter-swapped` | 0 |
| `ramp-green-mixed` − `ramp-green-geometry` | 0.045435778796672821 |
| `sdf-blue-autorim-high` − `sdf-blue-autorim-low` | 0.24277813732624054 |
| `face-cp14-on` − `face-cp14-off` | 0.57599996030330658 |

## Preserved failures and diagnostic corrections

The original expected chain is frozen across each first-failing and later-passing production comparison: manifest hash, each row name, original input/report/pixel/RT0 hash and all expected RGBA components are unchanged. This was independently checked for 20 + 16 observations. No failing output was made to pass by editing the original expected value or relaxing tolerance.

Face20's first comparison, `NativeMaterialReplayChecks/20261114T080357328Z/native-material-replay-checks.json`, SHA-256 `ED4907B4FD7A162E327344C55E3076E6395F40F3A3C5DA978FF4B3331605F1F2`, remains a failed 17/20 result:

| First-run failing case | Maximum absolute RGBA error |
| --- | ---: |
| `rim-cmm-white-back` | 0.8160418272018433 |
| `rim-cmm-blue-zero-back` | 0.17340880632400513 |
| `hdr-tint-exposure` | 0.09876586496829987 |

The dedicated `ColorTransportProbe/20261114T082328425Z/color-transport-probe.json` records schema `endfield-color-transport-probe-v2`, SHA-256 `8949A54274D3977AFC950707F4C4859F2607B6869D1F98B030D2F2B533270EC1`, `passed=true` and ten GPU observations. For both `_BaseColor` and `_SDFRimColor`, material `SetVector`/`SetColor` and MPB `SetColor` undergo Color-property conversion in this Linear-project path; MPB `SetVector` preserves the raw intended GPU-CB float4 exactly. The test adapter therefore publishes hashed native linear float4 values through MPB `SetVector` as well as setting the material, rather than interpreting them as authored Inspector colors. For example `_SDFRimColor` `(0.15,0.55,1.8,1)` gives `(0.01960664987564087,0.2632734179496765,3.644177198410034,1)` through converted material transport, and the original float4 through MPB `SetVector` with zero raw error. Gamma-compensated material inputs have small remaining rounding errors and are not the exact raw transport selected here.

The earlier v1 probe, `ColorTransportProbe/20261114T082123353Z/color-transport-probe.json`, SHA-256 `AA697FCC01B9BFC538CB78FDE474A9D75D2C86759A2D2C317C271B816A8E87AD`, has no overall pass and returns white for its `_SDFRimColor` observations. Those observations are retained as inconclusive for that property's transport; they are not treated as a valid color-space oracle. The v2 probe uses a synchronously compiled temporary full-production shader clone and its own raw final-return branch. It measures binding transport only and cannot establish the full Face material or original runtime color-authoring pipeline. Face20's first/passing source snapshots differ in `EndfieldLighting.hlsl`; therefore these two full-suite runs are not presented as an isolated one-variable shader experiment.

Face16's first comparison, `NativeMaterialReplayChecks/20261114T082839952Z/native-material-replay-checks.json`, SHA-256 `A519D0DC0EE07ECF3A009A1DFA84EF9047FFA5F2DB42BB18956E0F42D54FCD3D`, remains a **15/16 pass, 1 fail** result. `sdf-blue-autorim-high` differs by `0.24277813732624054`, and its production color equals the low control. This was diagnosed as a fixture reference-frame adapter omission: `_SkinNativeReferenceFrameEnabled=0` correctly suppresses the production native CP8 path. It was **not** omission of CP15/CP16; all 17 character-parameter rows were already published.

The corrected fixture reads original PS CB2, requires the explicitly mapped non-skinned fallback flag mask `16` (`0x10`) in scalar `[19]` to be clear, publishes `_SkinNativeReferenceFrameX/Y/Z/Origin`, `_EndfieldIlluminationPaletteOrigin`, enables `_SkinNativeReferenceFrameEnabled`, and sets `_EndfieldIlluminationState.z=1`. This supplies the separate original PS reference frame instead of substituting the translated Unity quad object matrix. The source shader snapshots are identical between Face16's first and passing runs; the original expected/input/report/raw hashes are identical too. The correction validates this controlled frame adapter and exercised CP8 response, not the live original-model frame producer or skinning.

## Recorded production source snapshot

Face20 and Face16 record the same 19 production hashes below. These are run identities, not an assertion that later edits still match or that every family/function in the includes executed.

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
| `EndfieldLighting.hlsl` | `A099136DFB3B7D8A1AC449713FD1A3CE231426B769A1360E8A6DF33D1A99EF97` |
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

The shared runner uses `NativeMaterialChecks`; its compatibility class is still `EndfieldNativeBodyReplayChecks`. For each frozen manifest:

```powershell
& D:/Unity_Fork/HoShader/ZMD_URP/Tools~/Preview.ps1 `
  -Action NativeMaterialChecks `
  -NativeMaterialManifest D:/ZMD_unpack/work/native_dxbc_replay/face-matrix-20261114/face-consumer-matrix-fixtures.json

& D:/Unity_Fork/HoShader/ZMD_URP/Tools~/Preview.ps1 `
  -Action NativeMaterialChecks `
  -NativeMaterialManifest D:/ZMD_unpack/work/native_dxbc_replay/face-addressing-20261114/face-addressing-consumer-fixtures.json
```

These commands are reproduction instructions, not executions by this document audit. A later regression must retain its own report timestamp/source hashes; it must not overwrite these historical observations.

The results concern one selected dry Face PS variant and explicit controlled resources/CP state. Face16 adds two nonconstant texture resources and measured sample addressing; it does not establish off-center SDF mirroring, Highlight UV displacement/repeat seams, authored mip chains, minification, runtime global mip bias, compression or real-model interpolation. Auto IV, live reference-frame/skinning producers, source CP8/CP14 coverage beyond these selected inputs, punctual lighting, weather/wetness, original fog, screen-shadow generation, outlines, nontrivial output alpha/premultiplication, post composition, original game frames and the final animated character-interface preview remain separate tasks. The material/feature ledgers remain authoritative for their open status. Passing these 36 cases is evidence for these consumers, not full rendering parity or final acceptance.
