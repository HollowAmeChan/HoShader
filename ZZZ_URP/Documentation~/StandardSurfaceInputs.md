# Standard material surface inputs — qualification 01

Updated 2026-11-21. This is the first material reconstruction step after Viewer acceptance. It qualifies the installed ZZZ 3.3.0 Standard surface-input operations, rather than a complete recovered lighting model. No Renderer Feature is added.

This file records batch 01. Subsequent overlay, local lighting/MatCap and Face/Eye work is tracked in [LocalMaterialKernels.md](LocalMaterialKernels.md); current run counts/hashes belong to their machine reports.

## Source identity

The installed source is `miHoYo/Character/NapAvatarStandard`, path ID `3888839570379262989`, raw shader SHA256 `a55186ed463702bd3ff185242166370c8b5fc932ffdb0d4f38eb7b8ddd953201`. The qualified fragment is SubShader 0 / `CharacterToonDeferred`, D3D11 SM5, high quality, `_MATCAP_ON`, Blob 3665. Its extracted DXBC SHA256 is `746cc55f9b3b2d4de72e42d12eaea862d9ba8cc7ea6c6500d1587a76c0ed5a78`.

`D:\ZZZ_unpack\work\render-prep\native-shaders-d3d11-v5` contains the private bytecode, decompiler output, original object hashes and resolved parameter maps. The selected fragment `.parameters.json` SHA256 is `f8962395c4268c15fa2b9c46abfc21bd4142ecbd19171e7425d06a5726b84b4d`. ShaderProbe now exports per-variant texture registers, common/subprogram parameters, constant-buffer bindings, sizes and named byte offsets. The native binaries/decompiled text remain outside this package.

The associated installed vertex Blob 65 explicitly normalizes the inverse-transpose normal and object-to-world tangent, computes `cross(N,T) * tangent.w * oddNegativeScale`, and sends UV0.xy plus **UV3.xy** to the fragment. The alternate channel is the fourth Unity UV channel, not UV1. The input FBX has no UV3 on Body/Weapon; its selected `_DoubleSided=0` and `_SymmetryUV=0` do not require that branch. Synthetic GPU tests cover the branch when UV3 is supplied.

The old capture's PS hash is `a24c103adbe204f1`. Its PS constant-buffer layout differs from this installed variant; captured CB4 has 1,376 bytes while the installed selected fragment addresses 170 float4 registers. **Do not read captured constants using the installed offsets below.** Diffuse and some auxiliary/weapon payload matches remain valid input evidence, but they do not prove shader-version identity. In particular captured Body t5 still does not match the installed Body M payloads.

## Resolved bindings and local formulas

| Native input | Resolved name / location | Current implementation |
| --- | --- | --- |
| PS t3 | `_MainTex`, s0 | Source texture RGB times `_Color`; shared source mip-bias parameter is exposed separately. |
| PS t4 | `_LightTex`, s0 | Saturated RG tangent normal; B diffuse bias. Imported as original linear RGB24 with eleven source mips, not a Unity normal-map conversion. |
| PS t5 | `_OtherDataTex`, s0 | Saturated R material ID, G scaled metallic, B specular mask. Original linear BC6H payload/mips are retained. |
| PS t6 | `_OtherDataTex2`, s0 | Saturated R transparency, G smoothness, B emission mask. These decoded values do not automatically turn on alpha blending or emission. |
| b4 byte 2248 / c140.z | `_BumpScale` | Source material value, 1 for the four selected Standard materials. |
| b4 byte 2252 / c140.w | `_Metallic` | Multiplier on saturated M.G; selected material value is 0. |
| b4 byte 2400 / c150.x | `_DoubleSided` | Back-facing fragments select UV3 for both diffuse and data only when value > 0.5. |
| b4 byte 2404 / c150.y | `_SymmetryUV` | Diffuse additionally selects UV3 when value > 0.5 and UV3.x > 1; data remains on the backface-selected UV. |
| b0 byte 3184 / c199.x | `_CharacterSampleTextureBias` | Sampling input exposed as `_ZZZGlobalMipBias`; set to 0 until an installed runtime producer is qualified. |

`ZZZStandardSurface.hlsl` preserves this normal operation order:

```text
xy = (saturate(light.rg) * 2 - 1.00399995) * _BumpScale
z = sqrt(1 - min(1, dot(xy, xy))) * frontFaceSign
world = normalize(B * xy.y + T * xy.x + N * z)
diffuseBias = saturate(light.b) * 2 - 1
region = uint(max(0, 4 - floor(5 * saturate(M.r))))
```

The backface sign affects reconstructed Z, rather than flipping all tangent-space components or the complete world normal. The interpolated basis is combined before final normalization. M/A sampling uses the same selected UV and sampler as the source. A.R is a data channel; the qualified opaque deferred fragment writes output alpha 1. Hair_T still uses the separately labelled preview alpha adaptation until its exact pass state is qualified.

The production Character shader uses these inputs only when `_ZZZStandardInputs=1`. The material builder enables that path for Body 1, Body 2, Hair_T and Weapon, and keeps Face/Eye/Eyebrows/HairShadow out of it. `DepthNormals` uses the same recovered normal as the color pass. The old standard `UnpackNormal` candidate remains a separate opt-in path for other material families.

The reconstruction's optional cutout policy shares diffuse UV selection, mip bias, tint alpha and optional vertex alpha across Forward, ShadowCaster, DepthOnly and DepthNormals. This fixes cross-pass holes when Standard UV3 or nonidentity ST is used. It qualifies consistency of the reconstruction's cutout policy; the selected native opaque fragment and Hair_T blend/depth state are separate questions.

## Diagnostics and tests

`_ZZZDebugView` has these material-local outputs. It does not add Viewer UI:

| Value | Output |
| --- | --- |
| 0 | Existing candidate light response with recovered normal inputs |
| 1 | Tinted diffuse input, before unresolved overlay and native lighting |
| 2 / 3 | Decoded tangent / world normal, remapped to display RGB |
| 4 | Decoded diffuse bias, remapped to [0,1] |
| 5 / 6 | M.R / reversed five-region selector (region divided by four for display) |
| 7 / 8 | Scaled metallic / specular mask |
| 9 / 10 / 11 | Transparency / smoothness / emission mask |

`ZZZStandardSurfaceChecks.Run` dispatches a compute shader that includes the production HLSL. It compares float GPU results against a separate C# instruction reference on 4,096 adversarial/random inputs. Coverage includes front/back faces, saturation and extreme normal scale, nonorthogonal interpolated bases, all five region bins, exact and adjacent 0.2/0.4/0.6/0.8/1 boundaries, flag value 0.5 and UV3.x value 1. Integer region selections must agree exactly; permitted floating absolute error is 0.00005. Reports include the native parameter-map/DXBC identity and production include SHA256. This test proves local arithmetic, not captured draw equivalence.

`ZZZMaterialSurfaceRenderChecks.Run` renders the production shader with staged native textures and fixed character/camera/light inputs. It checks four Standard roles, RGB24/BC6H formats, source mips/linear data, native `_BumpScale`, disabled unqualified MatCap, finite float render outputs, and a normal-on/off render difference. It writes every diagnostic output. Source materials are cloned and restored; scene/UI settings are not saved by this check.

The role check matches all four exact source material identities and separately requires Face/Eye/Eyebrows/HairShadow to have Standard disabled. Before the normal comparison, it requires identity diffuse ST, zero UV-routing flags/mip bias and disabled vertex color. Thus switching the Standard path off for the geometric baseline does not change diffuse sampling for these pinned materials.

`ZZZStandardPassRenderChecks.Run` directly draws the named production pass indices into a floating-point target using transient fixtures. Six front/back/UV-routing fixtures compare Forward debug 3 and raw DepthNormals against an independent scalar normal reference. Eight front/rear witness controls establish actual depth ordering for all four passes, then 56 pass/cutout cases compare written-depth masks, including UV3, nonidentity ST, mip bias, tint and vertex alpha. The test uses the original camera projection in `SetViewProjectionMatrices`; passing an already converted GPU projection reversed D3D depth twice during harness development. These tests do not qualify the oct-packed DepthNormals variant or native-game pass state.

Reports and diagnostic images are local under `D:\ZZZ_unpack\work\material-validation`. The independent numeric compute shader belongs to the test harness and is not a shipped Renderer Feature or gameplay compute pass.

The final combined D3D11 run passed all 4,096 cases: normal TS maximum absolute error `4.805624485e-7`, world-normal error `4.544854164e-7`, and zero UV/packed-channel/bias differences. The render integration passed 46 checks and produced thirteen images; native normal sampling changed 121,000 pixels against geometry-only normals. All six production normal fixtures, 56 cutout cases and eight depth-order controls passed, with zero mask mismatches and maximum normal/reference or Forward/DepthNormals difference `5.960464478e-8`. The process exited 0. A separate earlier shutdown crashed in a Burst compiler worker after writing its passing numeric report. Accepted runs use the documented `--burst-disable-compilation` process argument; this changes no project settings or HLSL execution.

## Remaining equations and next order

1. **Overlay input:** parameter reflection resolves t2 as `_CharacterOverlayTex`, b4 c140.x/y as `_UseOverlayTex`/`_OverlayTexScale`. The shader conditionally uses `max(tintedDiffuse + overlay - 0.5, 0)`. The selected Body materials set `_UseOverlayTex=1`, but the global texture producer/binding is not qualified. Consequently debug 1 is explicitly the tinted diffuse input, not a claim of final native albedo parity. An asset/global binding alone does not imply a Feature.
2. **Region light response and specular:** qualify per-region color, ramp, diffuse-bias use, view/light and specular operations from the now-resolved parameter table. Do not substitute generic metallic PBR or simply add B to N·L.
3. **MatCap:** t7 is `_MatCap2DArray` with per-region layer/transform/blend records. Retaining source keywords is evidence, not permission to pick an arbitrary serialized 2D texture. The previous direct-2D multiplier is disabled in staged materials. Qualify its asset/actor producer before enabling recovered evaluation.
4. **Face / Eye:** the Face lightmap is a separate local decoder. Eye lookup consumption is in the paired **vertex** Blob 0 at t1; the selected PS Blob 480 receives the decoded varying. The absence of `_EyeColorMap` in the PS table does not establish absence in the material. The full-stage trace, color restoration and production consumer are documented in [LocalMaterialKernels.md](LocalMaterialKernels.md).
5. **External deferred integration:** custom shadows, actor compute data, shared stencil and four-MRT resolve remain documented in `DeferredFeatureContract.md`. Only unavailable value interfaces are reserved. No independent Renderer Feature is implemented in this phase.
