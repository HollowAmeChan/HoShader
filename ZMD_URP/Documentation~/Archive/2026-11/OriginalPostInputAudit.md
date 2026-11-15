# Original CharInfo post-processing input audit

Audit date: 2026-11-14. This document records the original source-bound input contract for the complete `LutBuilder2D` shader and the graded `UberPost` route. It does not claim that the current package implements the original post-processing, that a game frame was captured, or that final visual parity is accepted. No Unity Editor or game was started by this audit. Original assets, DXBC, decompiled HLSL/C and generated data remain in the ignored unpack workspace.

The binary gate is GameAssembly SHA256 `66DA2B09485A86875DE1165F16847CB98446C90CD6D42637496DB59A20141BDD` and UnityPlayer SHA256 `6091AE830689C83BA88FC861D78D027392796FEBA2E6382755F22D52FD3C2893`.

The frozen machine-readable input closure is:

```text
D:/ZMD_unpack/work/charinfo_post_recovery/charinfo-original-post-input-closure.json
SHA256 11759133FA65BBB0EE93EC765B79AE3E4967BC6A5FFD2EAE11506B16BD1AD233
```

It contains both full source phase configs, native scalar getter results, all 18 pixel constant-buffer slots per candidate, eight original curve definitions and their 128 red-channel samples/FP16 bytes, the source LUT target, original shader identities, vertex orientation, both exposure contracts and Uber resource bindings. Its embedded evidence list hashes the source reports and decompiled producers. The generator is `D:/ZMD_unpack/work/charinfo_post_recovery/build_charinfo_post_input_closure.py`; rerunning it regenerates the timestamp and therefore a different closure file hash.

## Exact original shader routes

Native program and parameter identity is decoded from the same serialized pass/player-slot/row, rather than guessed from keywords or register counts. The post audit links 480/480 D3D11 native records and 317 parameter records with zero unlinked records or keyword mismatches. The variable engine-resource span remains explicitly opaque; supported descriptor sections are consumed exactly.

| Route | Pass / native / parameter entry | Pixel DXBC SHA256 |
| --- | --- | --- |
| `HGRP/PostProcessing/LutBuilder2D`, `TONEMAPPING_ACES_MODIFIED` | 0 / 2 / 0 | `BD2E9F585CE82616768C50934102969CF82966EEA6826E15DAA2A5CA2BD521EE` |
| `HGRP/PostProcessing/UberPost`, `BLOOM,VIGNETTE` | 0 / 352 / 64 | `AB47BE6896022308B646557F6AC329DD1D6AB9750E3DDDE0A4497091EC6B7F49` |
| Same main Uber pass, deliberately Bloom-disabled `VIGNETTE` control | 0 / 304 / 16 | `66AAC75E9C301C392F8E44C432A0008CDC79AC1167F9D669E4EECF81406B3055` |

`UberPost_CompositeUI` is another pass: native730/parameter724. It does not sample the internal grading LUT. It must not be substituted for the graded main pass merely because it also has Bloom and Vignette keywords.

Original sources and links are isolated under:

```text
D:/ZMD_unpack/work/charinfo_post_recovery/post-program-links.json
D:/ZMD_unpack/work/charinfo_post_recovery/post-inline-shaders/ExactSymbolHLSL/
D:/ZMD_unpack/work/charinfo_post_recovery/post-inline-shaders/HGRP_PostProcessing_LutBuilder2D/
D:/ZMD_unpack/work/charinfo_post_recovery/post-inline-shaders/HGRP_PostProcessing_UberPost/
```

The exact-symbol HLSL files preserve all decompiled arithmetic assignments textually; the annotation script verifies a reverse substitution back to the original decompiler output. This proves annotation preservation, not that recompiling decompiled HLSL reproduces every original DXBC GPU rounding choice. Actual unmodified DXBC replay is the independent oracle for that question.

## Source-authored LUT target is recovered

The original settings bundle `initial/5d0494d1db10d3ab6b83c8ef.ab` contains `assets/beyond/initialassets/settings/commonsettings.ini`. `[PostProcess]` sets `LutSize = 32` and `LutFormat = 48`, where format48 is `R16G16B16A16_SFloat`. Thus the authored 2D target is **1024 by 32, RGBA16F, non-sRGB**.

This is stronger than a constructor guess. All nine exact TextAsset payloads in that bundle were exported and scanned. `HGRenderPipelineSettings.ini` unconditionally includes `CommonSettings.ini`; platform/tier files contain no redefinition of either key. The original settings factories call `Refresh(false)`, so the table lookup is material. Native metadata resolves the actual `PostProcess` feature and `LutSize`/`LutFormat` strings. `settings_audit/settings-audit.json` records source lines, raw payload hashes and native proof locations; its frozen SHA256 is `FFD5E9CCB0404001238021634F62F8BEB2F96277A99E0E1D00572A27C9CC1178`.

The runtime also exposes arbitrary setting override APIs. Their live state was not sampled. LUT32/FP16 is the recovered authored target for explicitly named source candidates, rather than an asserted allocation from an observed game frame.

## Two grading phase candidates remain explicit

`PrepareColorGrading` RVA `0xBFC3DE4` reads `HGEnvironmentManager.GetInterpolatedPhase(camera) + 0xCC0`. Reading only the older Unity Volume components misses this actual producer input. Applying female Endministrator Overview `CharLightVolumeData` changes character lighting; it does not independently select a new grading phase.

| Candidate | Phase PathID | Material grading difference |
| --- | ---: | --- |
| `CharInfo_Env` | 1201129019072041203 | Color adjustments disabled: saturation multiplier1; SMH neutral. |
| `Env_Migrated_CharInfo_Volume` | -7342101454368319894 | Saturation8 -> multiplier1.08; SMH shadow weight `-0.10526314` -> RGB about0.8947369. |

Both source `HGEnvironmentVolume` components are enabled, global/type0, priority600 and blend None, and all serialized ancestors are active. The original register preserves arrival order for equals; None blending copies from the later entry. `VFXPlayableMonoBase.OnEnable` reaches `EnvironmentVolumeBase.OnPlay` and registration, but the original callback order and runtime toggles were not captured. Object listing order, PathID and transform hierarchy are not sufficient to designate a winner. Both candidates therefore remain separately named in the closure and any reference render.

Both phases use tonemap enum5, `TONEMAPPING_ACES_MODIFIED`, post exposure EV0, neutral WB/filter/mixers/LGG/split and disabled curves. The migrated candidate enables its SMH values; its tiny negative midtone alpha rounds back to RGB1 in the source-derived binary32 operation sequence.

## Full LutBuilder constant and curve contract

The pixel shader uses `b0`, `_ColorGradingCB`, through byte287. Authored partial reflection reserves416 bytes. The two leading float4 slots have no declared parameter and no read in this pixel program; their original padding bytes remain unknown. They are not asserted to be original zeros. Trailing bytes288–415 are also unused by this PS.

| Slot / byte offset | Original name | Both source candidates unless specified |
| --- | --- | --- |
| c0 / 0 | unnamed, unread | Unknown original padding. |
| c1 / 16 | unnamed, unread | Unknown original padding. |
| c2 / 32 | `_Lut_Params` | `(32,0.5/1024,0.5/32,32/31)` with native float32 divisions. |
| c3 / 48 | `_ColorBalance` | Native WB helper approximately `(1.0000004,0.9999993,1.0000035,0)`; exact binary32 values in closure. |
| c4 / 64 | `_ColorFilter` | `(1,1,1,1)`. |
| c5–7 / 80–112 | `_ChannelMixerRed/Green/Blue` | Identity RGB rows, w0. |
| c8 / 128 | `_HueSatCon` | `(0,1,1,0)` or migrated `(0,1.08,1,0)`, exact float32 values in closure. |
| c9 / 144 | `_Lift` | All RGB `-1.4901161193847656e-8`, w0. |
| c10 / 160 | `_Gamma` | All RGB `1.0000001192092896`, w0. |
| c11 / 176 | `_Gain` | All RGB `0.9999999403953552`, w0. |
| c12 / 192 | `_Shadows` | RGB1 or migrated about0.8947369; w0. |
| c13 / 208 | `_Midtones` | `(1,1,1,0)`. |
| c14 / 224 | `_Highlights` | `(1,1,1,0)`. |
| c15 / 240 | `_ShaHiLimits` | `(0,0.3,0.55,1)`, stored float32. |
| c16 / 256 | `_SplitShadows` | `(0.5,0.5,0.5,0)`. |
| c17 / 272 | `_SplitHighlights` | `(0.5,0.5,0.5,0)`. |

The nominally neutral LGG values above are intentional source-derived results, not an editor normalization defect. Native producer code uses luma coefficients `(0.2126729041337967,0.7151522040367126,0.07217500358819962)` and per-stage operations. Replacing the resulting offsets and reciprocals with idealized0/1 loses those source arithmetic choices. Scalar getters, the filter getter, WB and pow were successfully called in the exact native binary. The full SMH/LGG/split producers were not successfully invoked: their class initialization requires unavailable AnimationCurve engine internal calls. Their closure values are explicitly separate source-derived binary32 CPU algebra with exact gamma endpoints0/1; they are not mislabeled native execution results or GPU/FMA equivalence.

The LUT shader must run in full. Its front and middle include WB, working-space conversions, contrast, filter, split toning, channel mixing, SMH, LGG, hue, saturation and the eight curves before the modified ACES tail. Porting only the final ACES expression does not reproduce the original grading.

| Pixel texture register | Resource | Original default curve |
| --- | --- | --- |
| t0–3 | `_CurveMaster`, `_CurveRed`, `_CurveGreen`, `_CurveBlue` | Two keys `(0,0)` and `(1,1)`, both in/out slopes1, no weights, non-looping. |
| t4–5 | `_CurveHueVsHue`, `_CurveHueVsSat` | Empty, zeroValue0.5, looping. |
| t6–7 | `_CurveSatVsSat`, `_CurveLumVsSat` | Empty, zeroValue0.5, non-looping. |

Disabled curves select `HGColorCurve.defaultConfig`; the native default constructor agrees with the serialized defaults in both phase candidates. Each texture is128 by1. `TextureCurve.GetTexture` evaluates **`i/128`, i=0..127**, rather than `i/127`, and writes only red into a zero-initialized Color array. The first four curves therefore store R=`i/128`, the other four R=0.5, and G/B/A start at0. All these red values are exactly representable in FP16. Textures have no mipmaps, Bilinear filtering, Clamp wrap and use `sampler_LinearClamp` at s0. The original support check selects GraphicsFormat45 `R16_SFloat`, then5 `R8_UNorm`, then8 `R8G8B8A8_UNorm`; lower-format engine quantization is not silently treated as FP16 data. Main/master and RGB lookup code includes the original `0.5/128` texel-center offsets.

The original fullscreen LUT vertex program is SHA256 `51C3C79975DAEA42913CBAD2AF387DEEBEDD45A823768EEF8C1FA816F6591C37`. It generates a three-vertex fullscreen triangle from `SV_VertexID`, clip position `(2*x-1,2*y-1,1,1)` and UV `(x,1-y)`. With a top-left 2D target, pixel-center UV is `((px+0.5)/1024,(py+0.5)/32)`. The encoded LogC lattice at texel `(px,py)` is `((px mod32)/31,py/31,floor(px/32)/31)`. Retain this order, the pixel-center subtraction and the complete inverse-LogC code. Transposing channels or using endpoint UVs is a different input.

## Uber352 source parameters and two exposures

The main graded pixel route binds t0 `_InputTexture`, t1 `_BloomTexture`, t2 `_LogLut2D`, and s0 `sampler_LinearClamp`. The optional deliberately Bloom-disabled native304 control instead binds t0 input and **t1 LUT**. Its binding layout must not be copied from352.

| Buffer / slot | Input | Source value or required runtime contract |
| --- | --- | --- |
| PS b0 c0 | `_ScreenSize` | Actual target pixel width/height in xy for dither; zw unread. |
| PS b0 c27 | `_ExposureWithMiscParams` | x is the global scene exposure input. It remains a live input, independently labeled from post exposure. |
| PS b1 c1 | `_VignetteParams1` | `(0.5,0.5,0,0)`. |
| PS b1 c2 | `_VignetteParams2` | Float32 `(0.3*3,0.41*5,(1-0.94)*6+0.94,0)`. |
| PS b1 c4 | `_VignetteColor` | `(0.06666667,0.067174576,0.07450981,1)` stored float32; no additional gamma conversion in this producer. |
| PS b1 c7 | `_Lut_Params` | `(1/1024,1/32,31,1)` for source N32 and post EV0. |
| PS b1 c9 | `_BloomParams` | x=`pow(2,0.45)-1`=`0.36604023` from original native pow; z0 from source blendMode0. y/w are unread in this variant. |
| PS b1 c10 | `_BloomThreshold` | `linear=Unity.Mathf.GammaToLinearSpace(0.75)`; `knee=linear*0.5+1e-5`; `(linear,linear-knee,knee+knee,0.25/knee)`, float32. |
| PS b1 c11 | `_BloomTint` | Source white divided by the precise float32 luma sum -> all components`0.9999998807907104`. |
| PS b1 c26 | `_SplitScreenZoomParams0` | `(1,0,-0.5,-1)` inactive-split native raw constant. w must remain negative. |
| PS b1 c27–28 | `_SplitScreenZoomParams1/2` | Both `(1,1,0,0)`, inactive-split native raw constant. |

The exact non-endpoint engine `GammaToLinearSpace(0.75)` result was not obtained by the bare metadata probe. The producer contract is recovered; an implementation should execute that Unity API rather than invent a number and label it native-verified. Under the source vignette's zero blink and rounded flags, the syntactic `_ExposureWithMiscParams.z` reads multiply zero. y/w are unread in this PS. The required effective dynamic exposure component is x.

The original Uber vertex program is SHA256 `A8C084C37EBA0ECC78F26D984A2B8C658F8D743002048C84431807D9DEE0CE4E`. Its own VS b0 is the32-byte `_PerPassConstants`, with `_HGFlipX` at byte4 and `_HGFlipY` at byte8. It multiplies clip x/y by `1-2*flip`. These are VS bindings, distinct from the PS b0 globals. A controlled local replay can explicitly choose0/0 after a known orientation check; that is not a captured live flip setting.

The global exposure `_ExposureWithMiscParams.x` multiplies scene HDR **before** Bloom/Vignette. Post exposure `_Lut_Params.w=pow(2,postEV)` is applied **after** those effects, immediately before the LogC LUT lookup. Source postEV0 establishes w1; it does not independently establish the global exposure as1. The Uber output then performs its own piecewise linear-to-sRGB encoding and ordered dither. A capture path must preserve that output and avoid another automatic or manual gamma encoding; the existing generic PNG capture's `Color.gamma` conversion cannot simply be reused on already encoded Uber output.

## Isolated reference and remaining boundaries

The minimal reference path uses the complete original LUT pixel program and its original VS to render both explicitly named LUT32/FP16 candidates, then the original graded main Uber route. It can run entirely as an isolated offscreen capture; it does not require a new package Renderer Feature. For a Unity comparison, scene HDR input must be captured with the temporary capture camera's stock URP post-processing disabled so that a second grading route is not baked into the input. Restore the camera state afterward.

The independent oracle should execute unmodified original DXBC, with a declared viewport, formats, sampler and input payload hashes, rather than use the same recompiled decompiled expression as both expected and actual. Orientation/checker controls, an asymmetric HDR RGB lattice, representative skin/cloth colors, both phase candidates, curve/half-texel mutations, exposure separation and the inactive-split center-line guard make useful independent controls. The original LUT textures are small enough to read back every texel.

Bloom is an explicit boundary. The original compute programs and native dispatch order have been recovered separately: Prefilter KMain, per-mip Blur **KDownsample**, Upsample KMain. High/Medium upsample use the HIGH_QUALITY kernel and Low uses LOW_QUALITY; resolved global settings select the actual path/quality, rather than just the old Volume quality field. A zero Bloom texture while leaving native352 strength0.366 enabled is **not** equivalent to disabling Bloom: the shader also changes the base scene contribution. Any initial grading comparison with Bloom deliberately disabled must use a separately labeled native304 control or an explicit strength0 controlled352 input. It cannot be presented as the original source-authored Bloom frame.

The remaining required observations for an original full-frame claim are the actual equal-priority environment winner, live global exposure, render dimensions/orientation/output encoding and the real source Bloom chain output. Arbitrary live setting overrides remain uncaptured despite the authored LUT target being known. Material/shadow/lighting input equivalence and animated scene parity are independent requirements. This audit alone closes neither those requirements nor final visual acceptance.

## Reproduce the input audits

```powershell
python D:/ZMD_unpack/work/charinfo_post_recovery/settings_audit/audit_settings.py
python D:/ZMD_unpack/work/charinfo_post_recovery/build_charinfo_post_input_closure.py
python D:/ZMD_unpack/scripts/audit_endfield_shader_program_links.py D:/ZMD_unpack/work/charinfo_post_recovery/post-inline-shaders --out D:/ZMD_unpack/work/charinfo_post_recovery/post-program-links.json
```

Recorded closure checks pass: two candidates,18 slots each, eight curves with128 samples each, exact R16 half representation for all red samples, original native scalar/WB/pow probe without a gamma shim, and direct shader association. `gpuValidation`, `liveFrameValidation` and `visualAcceptance` intentionally remain false in this static input closure. Later raw-DXBC replay reports should be separate evidence rather than retroactively changing what this input audit proved.

## Follow-up: two captured live post bindings — 2026-11-15

[LivePostBindings.md](LivePostBindings.md) records a separate offline audit of the existing `FrameAnalysis-2026-11-15-014558` and `FrameAnalysis-2026-11-15-014649` captures. For these two frames only, actual bound bytes/descriptors now establish Uber352, global exposure 1, render dimensions 2560×1600, VS flips 0/0, the UNORM output format, exact Bloom threshold and the 17-dispatch native HIGH_QUALITY Bloom graph. The earlier source-only statements and frozen input closure above remain historical evidence; these frame-specific observations are not generalized into a runtime profile.

The [ignored complete binding contract](../../../../Tests~/ZMD_URP/Research/LivePostBindingAudit_20261115/live-post-bindings.json) has SHA256 `848961F5D4EB9D766C241AF2F8A0AEE00D4C7EC99384B0AF3889CE38D30803CD`; physical CB file/offset/hash/full bytes are separate from source candidate settings. No recovered LutBuilder2D PS action or builder `_HueSatCon`/SMH binding was observed. Actual HDR/Bloom/LUT/output texture pixels are absent. The active grading winner and original-frame numerical/visual parity therefore remain open. This follow-up did not launch a game, Unity or a new GPU replay.
