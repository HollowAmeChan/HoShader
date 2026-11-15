# Native VisibilitySH: recovered producer and feature boundary

Audit date: 2026-11-15. The original `HGRP/VisibilitySH` programs used by capture `FrameAnalysis-2026-11-15-061736`, their physical constant-buffer windows, the original two visibility LUTs, the original sphere mesh, and the female administrator's ten authored capsules have been recovered. This checkpoint establishes original source and data contracts. It does not establish a completed Unity port, animated CPU equivalence, runtime state-object equivalence, captured texture-pixel equality, or original-frame visual acceptance.

This is a dedicated capsule-to-SH producer. Its four-channel output is consumed by the original material shader through a nonlinear SH/LUT decoder. Replacing it with scalar SSAO, a screen-space darkening mask, hand-tuned capsule gradients, or an approximate material multiplier would change the original rendering model and is outside this reconstruction.

## Observed draw chain

| Capture event | Original pass / operation | Inputs and output |
| --- | --- | --- |
| 68 | `HGRP/VisibilitySH`, pass index 0, native entry 1 / parameter entry 0; fullscreen `DrawInstanced(3, 1, 0, 0)` | Point-gathers four samples of the full 2560 x 1600 source depth and writes their minimum to a 1280 x 800 `D32_FLOAT_S8X24_UINT` depth view. No color target is bound. |
| 69 | `HGRP/VisibilitySH`, pass index 2, native entry 5 / parameter entry 4; `DrawIndexedInstanced(336, 10, 0, 0, 0)` | Rasterizes ten instances of the original sphere. Reads full-resolution copied `R32_FLOAT` depth, the original Log-SH LUT and `R10G10B10A2_UNORM` octahedral normals. Writes a 1280 x 800 `R16G16B16A16_FLOAT` SH target, using the event 68 depth attachment. |
| 105 | Original `CapsuleShadowCaster` material consumer | Samples the same event 69 RT resource at PS t5 as `_VisibilitySHRT`, with the same `VisibilitySHConstData` resource window at PS b5. Decodes the four SH channels with the original AB LUT and mixes `_CapsuleAoColor`. |

The event 69 RT resource is `0x0000001A15CDE160`, capture hash `4ce8bfab`. A clear occurs immediately before this draw, but the frame log exposes only the color pointer, not the clear values. Zero is a useful controlled-oracle initialization because the consumer treats zero SH as full visibility; it is not a recovered runtime clear value.

The event 68 depth resource is `0x0000001A15CDF4A0`, capture hash `bf1bf94a`. Its backing texture descriptor is `R32G8X24_TYPELESS`; the capture's bound view is `D32_FLOAT_S8X24_UINT`. The event 69 depth SRV is a separate copied full-resolution resource `0x0000001A3DEBA1A0`, hash `dee30266`.

## Original program identities

The four original DXBCs match the runtime FNV64 identifiers. Direct serialized native/pass/parameter records resolve every declared binding. The symbolized HLSL changes aliases only: reversing those aliases reproduces the decompiler's arithmetic text exactly. This textual round trip proves neither recompilation equivalence nor GPU output equivalence.

| Event / stage | Runtime FNV64 | Original DXBC SHA256 |
| --- | --- | --- |
| 68 VS | `6c04588ef885d36b` | `51C3C79975DAEA42913CBAD2AF387DEEBEDD45A823768EEF8C1FA816F6591C37` |
| 68 PS | `b9745dd00c8247fb` | `17A292FF10F509FBF387C66D53C1DBE7FC9A63BFE1642FC4C476E653AE021B11` |
| 69 VS | `26d217f599809136` | `06F767D2F01041223289ECD37CAF67A5AD2C6D436FD1523F75C08BD1F90AEBF8` |
| 69 PS | `6c443529dfeb66c7` | `3A14D4AE76E2A6AA984CD865826CD18F395824C9D06A04C4372222E48FDEF90A` |

The original event 69 DXBC input signature and captured input layout are authoritative. The decompiler's HLSL wrapper renames the position semantic and adds its own base-instance cbuffer. Those wrapper artifacts must not be mistaken for the native draw contract.

## Producer arithmetic and physical data

The sphere VS scales each source vertex by `pb.w * _SphereParams.y`, translates it by the midpoint of `pa.xyz` and `pb.xyz`, subtracts the camera origin, projects through `NonJitteredViewNoTransProj`, then removes the captured TAA jitter. It forwards the native instance index to the PS.

The PS reconstructs position from copied full-resolution depth and the original inverse-view-projection rows. `_SphereParams.zw` convert half-resolution pixel position to normalized screen coordinates. GBuffer `xy` decode to the original octahedral normal order. Each capsule contributes three float4 records: `pa`, `pb` and `dir`. The shader integrates clipped sphere contributions along the capsule using spacing `1.2 * _SphereParams.x * pa.w`. The count is `min(uint(ceil(pb.w / spacing)), 8)`, but the loop begins at 1 and continues while below that count, so it executes at most seven iterations. It samples Log-SH LUT channels `zw`, decodes them with `_GStarParams`, forms four SH coefficients, then applies distance falloff and `dir.w` strength. Preserve the original arithmetic, loop bounds, ordering, exceptional cases and storage boundaries during migration.

The original shader's `_CapsuleData` struct header is recovered directly from its unique complete raw common-CB record: byte offset 16, 128 elements, 48-byte stride, declared cbuffer extent 6160 bytes. The capture binds a padded 6400-byte window. Element `i` has `pa` at `16 + 48*i`, `pb` at `32 + 48*i` and `dir` at `48 + 48*i`. The capture prefix is float4 `[10, 0, 0, 0]`; its field name has not been recovered.

The captured buffers are windows of a shared 4 MiB pool. Reading a linked `.buf` from offset zero would bind unrelated data. The recovered files below are the exact sliced windows.

| Original block | Event 69 slots | Pool byte offset / bound bytes | Sliced-window SHA256 |
| --- | --- | --- | --- |
| `_TransformVariables` | VS b0, PS b0 | `64512 / 1536` | `AD8AC2BB8BE184975E9BB4676EDF04EE91CD7AC4C967B7E977563B5BD20DD4D3` |
| `ShaderVariablesGlobal` | VS b1 | `66048 / 3328` | `5490D6C9C17C12C269AA96A72D8115C3A89E22BCEB2DB655B4A0637FC0668197` |
| `VisibilitySHConstData` | VS b2, PS b1 | `163072 / 256` | `5901FD667FC4982675580DA8820E1AD96C147F6A8183F7628BA46B28C324540A` |
| `VisibilityCapsuleData` | VS b3, PS b2 | `124672 / 6400` | `3281C4BE74DF79BE9D01BB07A49795A9540FB2A79BFF6BC869D84101679BC5D9` |

`VisibilitySHConstData` declares 128 bytes. Its observed float4 values are `_GStarParams = (17.420700073242188, 9.554789543151855, -17.420700073242188, -9.554789543151855)`, `_ABParams = (1, 0.31518998742103577, 1, 1)`, `_FHatParams = (0.21420201659202576, 0, 1280, 800)`, and `_SphereParams = (0.800000011920929, 5, 0.0007812500116415322, 0.0012499999720603228)`. The three tile vectors at bytes 80, 96 and 112 are zero in this frame. Event 105 PS b5 uses exactly the same resource pointer, byte offset, bound extent and raw bytes as event 69's constant block.

## Original static resources and capsule provenance

The two original LUTs are 256 x 1 RGBA32, one mip, 1024-byte raw RGBA8 payloads. Extraction preserves the original payload bytes without decoding, flipping, remipping or recompressing. Their headers specify filter 1, wrap U/V/W 1, color space 0. Runtime descriptor identities and original resource PPtrs support asset linkage. Captured texture pixel payloads are unavailable, so this is not a captured-pixel equality result.

| Original asset | Path ID | Raw payload SHA256 |
| --- | --- | --- |
| `visibility_ab_lut` | `2892350180982884757` | `CA1A648D1A19434B41A9DBBE9F6AD0191C4C4E7F088341761725895748F33ED0` |
| `visibility_sh_lut` | `8323377478838034894` | `3E5D7D50ED14AB927676CB638EEBCEDFB8E02766B8E0D01164105D519D925BF3` |

The original `pSphere1`, path ID `-497958453517564970`, has 79 vertices, 336 UInt16 indices and one submesh. Its captured stream 0 is stride 16 and 1264 bytes; the captured index range is 672 bytes. All 1936 bytes equal the original asset bytes. All 237 position float components and original type-tree UInt16 indices also match independently. The asset's unused UV stream 1 is not claimed captured.

The source capsule helper is `HG.Rendering.Runtime.HGCapsuleShadowHelper` on `chr_0003_endminf_uimodel`, path ID `-894863452472025661`, CAB `CAB-8c91ca8d0a4391905bf71e63148a9c65`. Its ten capsules appear in exactly the captured order. All thirty radius/height/intensity float bit patterns agree with `pa.w`, `pb.w` and `dir.w` in the captured buffer.

| Index | Source bone | Radius | Authored height | Per-capsule intensity | Foot |
| ---: | --- | ---: | ---: | ---: | --- |
| 0 | `Bip001_R_Thigh` | 0.07 | 0.39080647 | 1 | No |
| 1 | `Bip001_L_Thigh` | 0.07 | 0.39080647 | 1 | No |
| 2 | `Bip001_R_Calf` | 0.07 | 0.4700936 | 0.75 | No |
| 3 | `Bip001_L_Calf` | 0.07 | 0.47009355 | 0.75 | No |
| 4 | `Bip001_R_UpperArm` | 0.07 | 0.44717366 | 1 | No |
| 5 | `Bip001_L_UpperArm` | 0.07 | 0.44717363 | 1 | No |
| 6 | `Bip001_R_Foot` | 0.05 | 0.22094229 | 0.75 | Yes |
| 7 | `Bip001_L_Foot` | 0.05 | 0.22094162 | 0.75 | Yes |
| 8 | `Bip001_Spine1` | 0.15 | 0.55 | 1 | No |
| 9 | `Bip001_Head` | 0.15 | 0.3 | 1 | No |

The helper also authors global intensity 2, dither alpha 1, feet size 0.04, feet base-transform offset -0.09, feet target-transform offset 0.085, radius scale 1 and height scale 1. The captured `dir.w` agrees with the per-capsule scale, not a blindly multiplied global intensity. Read-only original native exports of `FrameSetup`, local/local-to-world matrix construction and `ConstructPassVisibilitySH` are available for further CPU recovery; their existence does not yet prove the dynamic repack algorithm. The captured endpoints/directions provide a frozen-pose contract only.

## Authored state and runtime-state limit

The serialized original event 69 pass authors RGB/alpha `One One`, Add, color mask 15; `ZTest Greater`, `ZWrite Off`, `Cull Front`; stencil comparison `NotEqual`, reference 4, read mask 7, write mask 255, with all stencil operations Keep. These are original authored settings.

The capture records blend handle `0x000000199FF23F88`, raster handle `0x00000003997D2548`, depth/stencil handle `0x000000199FF24C08`, and StencilRef 4. It does not contain the actual runtime state-object creation descriptions. Likewise, original reflection names s0 `s_point_clamp_sampler` and s1 `s_linear_clamp_sampler`, while the log preserves handles rather than decoded sampler descriptions. An oracle must report its explicit controlled settings and cannot relabel them recovered runtime descriptions.

## Material versus renderer feature boundary

The independent machine-readable boundary table is [visibility-feature-boundary-v1.json](../../../../Tests~/ZMD_URP/Research/NativeVisibilitySH_20261115/visibility-feature-boundary-v1.json). It records the observed source, proposed interface, present evidence and acceptance gaps separately. The following ownership split preserves the material-only package goal without hiding renderer dependencies.

| Capability | Material-side reusable contract | Renderer / HoURP decision needed | Current evidence and remaining acceptance |
| --- | --- | --- | --- |
| Original visibility decoding | `_VisibilitySHRT`, `_ABLutTex`, `_ABParams`, `_FHatParams`, `_CapsuleAoColor` | Supply a valid linear SH texture, or explicit zero-SH fallback | Original event 105 decoder recovered. Material migration and independent numerical validation remain. |
| Copied full-resolution depth | Producer depth texture interface only | Reuse HoURP's exact compatible depth copy, or add a copy stage; preserve depth convention, projection and dimensions | Event 69 binding and descriptor recovered; game pixel payload unavailable. |
| Half-resolution depth/stencil | No material implementation | Add/reuse the event 68 four-depth-min raster stage and compatible depth/stencil attachment | Original VS/PS and descriptor recovered. Actual runtime DS state, stencil provenance and clear values remain open. |
| Octahedral normal input | Matching normal-buffer binding/encoding contract | Reuse compatible HoURP normals or emit the original GBuffer encoding | Original PS decode and R10G10B10A2 descriptor recovered; captured normal pixels unavailable. |
| Animated capsule upload | Authored capsule component/data interface | CPU bone binding, local transforms, feet handling, culling/repack and immutable per-draw CB upload | Ten original capsule parameters/order agree bitwise with the captured pose. Dynamic CPU equivalence is not yet proven. |
| Instanced sphere SH producer | Four-channel linear SH result interface | Dedicated raster pass / renderer feature with original sphere, CBs, Log-SH LUT, additive RGBA16F target and depth/stencil | Original VS/PS, sphere bytes, raw CBs and authored state recovered. Controlled original-DXBC oracle and Unity equality checks remain. |

The zero-SH fallback means full visibility in the original consumer. It is an explicit missing-feature fallback, not a completed AO implementation or an accepted visual substitute.

## Acceptance sequence and preserved limits

1. Execute unchanged original DXBC in a separate D3D11 raster oracle using the original sphere/index bytes, captured raw CB windows and original LUT. Use controlled depth/normal fixtures and explicitly declared clear, sampler, raster, blend and depth/stencil states. Validate signatures, input identity, target storage and state descriptions before comparing pixels.
2. Mechanically port the original arithmetic without fitting expected results, changing tolerances or replacing the producer. Compare every output texel/component, including raw FP16 storage, against the unchanged original oracle on fixed and adversarial controlled inputs. Compare the consumer independently.
3. Recover and audit original CPU bone/local-transform/feet/repack logic. Test multiple animation poses against original data; static capsule dimensions alone do not close this requirement.
4. Integrate the renderer feature with explicit depth and normal ownership. Verify actual Unity output against the original oracle, then verify preview camera, pose, lighting and stage presentation against available original-frame evidence.
5. Retain the open original-pixel/runtime-state limits unless new capture data closes them. A successful controlled replay alone cannot claim a complete original game-frame match.

## Frozen local evidence

The research links below are ignored local artifacts. They are not shipped original game assets in a clean UPM package checkout. The original shader/resource extraction and new independent audits run offline; this checkpoint started no Unity or game process and changed no production shader, graph, preview launcher or root checker.

| Evidence | SHA256 |
| --- | --- |
| [Captured program recovery](../../../../Tests~/ZMD_URP/Research/NativeVisibilitySH_20261115/captured-programs-v2/captured-visibility-programs.json) | `863D0B2F67626E4CA2F3771A576FF96E624685F9BBA3AE630EC46DD7EF419D4D` |
| [Original resource recovery](../../../../Tests~/ZMD_URP/Research/NativeVisibilitySH_20261115/original-resources-v1/original-visibility-resources.json) | `0D6FD36729A0DE8AFCD3FEF3A421552100CFA41359F78686A8C56F03687D725C` |
| [Independent raw data audit](../../../../Tests~/ZMD_URP/Research/NativeVisibilitySH_20261115/visibility-data-audit-v2.json) | `55FC1293E0A96137E619133F7A4A8FEC6895D2070C6FE42AD72496BB34118249` |
| Original source frame `log.txt` | `C87488A79223DE01DC635311DF40344174714399FF22A251A8855733312E7873` |
| [Link-aware frame audit](../../../../Tests~/ZMD_URP/Research/Live061736CameraLight_20261115/FrameAnalysis-2026-11-15-061736-linkaware.json) | `B187408C082C397103E692AAE237BDCB57557CE5FCD1EB049A85ABBE11171693` |

The first program-recovery attempt and first data-audit attempt failed before their acceptance checks completed. Their scripts and failure reports remain in `captured-programs-v1`, `recover_visibility_programs.failed-v1.py`, `audit_visibility_data.failed-v1.py` and `visibility-data-audit-failure-v1.json`. The successful v2 outputs are separate files; no failed baseline or expectation was overwritten.
