# Deferred external rendering contract

Updated: 2026-11-21. This file reserves boundaries for later research. It does not implement a Renderer Feature, claim a recovered native attachment layout, or authorize a guessed camera/depth/stencil pipeline. The no-Feature material path remains independently usable.

## Evidence identities and version boundary

Installed-source evidence is ZZZ 3.3.0, `miHoYo/Character/NapAvatarStandard`, path ID `3888839570379262989`, raw SHA256 `a55186ed463702bd3ff185242166370c8b5fc932ffdb0d4f38eb7b8ddd953201`, selected high-quality `_MATCAP_ON` fragment Blob 3665. It contains comparison sampling of `t0`/`t8`, a structured `t1`, a MatCap array `t7`, and four MRT outputs.

Capture evidence is `FrameAnalysis-2026-11-20-143516-照`, build unknown. Draws 39–41 use PS hash `a24c103adbe204f1`; Face candidates use `3969ce67a7c8092e`. Tested installed shader hash conventions did not match these captured hashes. Therefore installed cbuffer/resource offsets are not the captured layout. Runtime state may also override serialized pass state.

The following proven capture edges use same-frame resource identity, rather than a semantic guess:

| Writer | Resource identity in capture | Reader | What it proves |
| --- | --- | --- | --- |
| Dispatch 38, CS `2fca446aa62a4f29`, UAV 0 | `0x0000021824BBEFA0`, hash `7dfb0292`, 8,192-byte dump | Draw 39 VS `t0` and PS `t1`; later character draws reuse it | A compute result is an input to the character. Record fields, purpose, actor indexing and captured/installed layout equivalence are unresolved. |
| Character draw 39 MRT 0 | `0x00000220AC2CABE0`, hash `3fd1933a` | Draw 63 PS `t2` | An ordered offscreen attachment is consumed by a later full-screen draw. |
| Character draw 39 MRT 1 | `0x00000220AC2C6F60`, hash `7bf51a89` | Draw 63 PS `t3` | Same as above, for a second attachment. |
| Character draw 39 MRT 2 | `0x00000220AC2CBC60`, hash `fa8a2f2e` | Draw 63 PS `t4` | Auxiliary attachment identity is distinct from MRT 3 despite the same hash. |
| Character draw 39 MRT 3 | `0x00000220AC2CD7E0`, hash `fa8a2f2e` | Draw 63 PS `t0`; also an earlier reader at draw 58 | Auxiliary attachment participates in an intermediate reader chain. Its channel semantics remain unresolved. |
| Draw 58 `CopyResource`, source is draw 39 depth | `0x00000220AC2CA660` copied to `0x00000220AC2CCCE0`, both hash `2ff03e76` | Draw 58 PS `t0` and draw 63 PS `t1` read the copy | The shared character depth is copied before later SRV reads. The pixel formula, depth convention and precise view contract remain unresolved. |

Draw 63 is a three-vertex draw with VS `c85e3fc3d2f75d34` / PS `f1f227ccc44b3309`. This is a consumer candidate, not yet a decoded final lighting/tonemapping contract. Resource hashes may collide or be descriptor-derived; never merge MRT 2/3 by hash. The depth copy edge is proven separately by the draw 58 API log; no depth semantic is inferred from hash identity alone.

## Current material-facing interface

The reserved HLSL value boundary is `ZZZExternalLightingInputs`: `uint availableMask`, `float shadowVisibility`, `float3 indirectDiffuse`, and `float3 additionalLight`. `ZZZCreateUnavailableExternalLighting` returns mask 0, visibility 1, and zero color terms. This is the reconstruction's interface, not a recovered native struct or cbuffer layout.

Availability bits in the shared HLSL include are shadow visibility=1, indirect diffuse=2, and additional light=4. They distinguish valid producer output from a convenient fallback. Consumers must test the relevant bit before treating a field as producer-backed. Do not set a bit merely because a default texture or constant was bound.

`shadowVisibility` is a future resolved scalar [0,1], not a native atlas and not an assertion that the source's two shadow paths reduce to one interchangeable term. Its neutral unavailable value is 1. `indirectDiffuse` and `additionalLight` are linear RGB material-facing contributions, with zero as their unavailable values; their exact units, pre-exposure/albedo convention, and consumer operation must be qualified before the corresponding availability bits can be set. They are not inferred native field names.

Do not add raw texture/array declarations, resource slot numbers, stencil bits, or previous-frame matrices to this shared interface until their layout and consumer formula are verified. MatCap asset tables can have a separate per-material/per-object contract and need not become camera resources. Normal, region, roughness/metallic, face lightmap and lookup operations remain material-local where supported by evidence.

## Future producer records

Every external producer record must include these fields before implementation:

| Field | Required contents |
| --- | --- |
| Identity | Install/capture version, shader/program identity, writer and reader draw/event, texture/buffer view and underlying resource/subresource. |
| Format | Native resource and SRV/RTV/DSV/UAV view formats, size, mip/layer/cube dimension, sample count, buffer byte length/stride, signedness, normalization and precision. |
| Space and values | World/view/object/clip space; linear/sRGB; pre/post exposure; depth/reversed-Z range; normal/tangent basis; exact channel packing and invalid sentinel. |
| Coordinates | Screen/pixel/normalized UV convention, origin, scale/bias, atlas rect, array layer, projection matrices, jitter, sampler/filter/wrap/comparison and mip bias. |
| Ordering | RenderGraph inputs/outputs, required depth population, writer/reader order, resource barriers, clear/load/store behavior, stencil read/write operations and masks. |
| Lifetime | Camera ownership, actor ownership/index, allocation/reuse, update cadence, frame/camera cut/reset, resize/MSAA/XR handling and previous-frame invalidation. |
| Validation | Source bytes/hash, decoded inputs, reference arithmetic, fixed-case output, per-channel errors, executed branch evidence, producer-disable A/B, and full-frame scope. |

No producer is implemented in this phase. Future integration must use official URP extension points and public APIs; keep zero-Feature regression coverage for the independent material path.

## Known contracts still incomplete

### Four-target character outputs and resolve

Captured draw 39 dump names identify these view formats: MRT 0 `R16G16B16A16_FLOAT`; MRT 1 `R8G8B8A8_UNORM_SRGB`; MRT 2 and 3 `R10G10B10A2_UNORM`. These are captured observations only, not a proposed stock URP GBuffer layout. Dimensions, sample count, render-scale behavior and load/store rules must still be extracted. JPG previews cannot qualify the exact numeric contents.

Installed Blob 3665 writes `o0.rgb`, bounded auxiliary `o1`, packed flags/motion-like `o2`, and remapped normal-like `o3`. It fixes `o0.a` and `o3.a` to 1. Its `o2.xy` uses current/previous projected values under a motion parameter. These local formulas can be tested independently, but the complete resolve and temporal semantics cannot be replaced with a forward color guess and called exact.

### Shadow and actor data

Installed Blob 3665 uses comparison `Texture2DArray t0` (`_MainLightShadowmapTexture`), comparison `Texture2D t8` (`_PerObjectShadowAtlas`), cascade/atlas transforms and multi-tap filters. These names are now resolved by v5 selected-program metadata. The captured draw 39 PS `t0` dump is instead `R8G8B8A8_UNORM_SRGB` and `t8` is `R16_UNORM`; neither slot is automatically the installed selected resource. Trace actual writers and selected shader code before naming the captured inputs.

The installed `StructuredBuffer t1` is named `_NapEntityGPUData`, declared as 32-float records and read for lighting-related terms. The captured compute-to-VS/PS buffer edge is real, but captured/native record equivalence, field meanings and update lifetime are unresolved. Reserving a value interface is sufficient now; no compute imitation is justified.

### Vertex additional-light record production

The installed Standard/Face/Eye VS consumes a float count at UnityNapCB byte32
and at most four four-float4 records at bytes144..399. The selected Standard/Face
global intensity is at byte3188; Eye uses byte3172. The count conversion and
distance/angular/RGB arithmetic are separately documented in
[VertexAdditionalLighting](VertexAdditionalLighting.md), and the explicit
production VS value binding is described in
[VertexAdditionalForward](VertexAdditionalForward.md). These offsets apply to
the pinned installed programs only, not to the unknown-build captured layout.

Native record creation, selected-light ordering, world/source-space agreement,
object association, count updates, lifetime and global-intensity producer are
still unavailable. Existing UV5 RGB and supplied four-record test values do
not close those gaps. The new binding defaults to mode0 and all new provided/
qualified masks default to0; a default count0 is never evidence that the source
selected its no-light branch. A successful supplied record calculation must
not upgrade the complete material's native additional-light qualification.

This is an unresolved producer contract, not a conclusion that production
necessarily requires a Renderer Feature. A future independently qualified
asset/CPU producer may supply these local values without a Feature. Shared
camera/buffer scheduling still needs its own evidence before implementation.

### Face and hair stencil

Installed `FaceOutlineDeferred` has fixed ref/read/write 144/144/128 and front pass operation 2. The old value-only export showed `NapStencilShadowCaster` ref/read/write 0/128/0, but v6 state-name reflection proves its reference and write mask are property references `_StencilShadowStencilRef` / `_StencilShadowStencil`. Their serialized numeric zero is not a fixed disabled writer. Read mask 128 and front comparison/pass 8/0 are fixed; back comparison/pass 3/2 are also recorded. Capture draws 39, 42, 43, 44, 47, 51 and 52 use stencil refs 128, 144, 128, 144, 144, 132 and 148. Runtime property values, masks and matching passes still need qualification; neither the pass name nor a placeholder numeric field establishes the executed writer.

Standard/Face surface passes similarly reference `_ZWritePreZ` / `_ZTestPreZ` and named blend/stencil properties. Eye instead has fixed ZWrite 0, ZTest 4 and Cull 2 with material-named separate blend factors. v6 `native-shader-probe.json` SHA256 is `0e6402fa3dbf1e2d9a36555d8ebfd7c5a756d8529523f7cea4c56634c12af765`; parameter maps remain identical to v5. Future state analysis must inspect both `value` and `name`.

`CharacterOutlineFXDeferred` is not `CharacterOutlineDeferred`, and neither is `FaceOutlineDeferred`. Disabled FX pass names in selected materials do not eliminate ordinary outline paths. Local geometry expansion can stay in a material pass if its actual draw and math are proven; shared depth/stencil/order consumers require the deferred contract.

## Qualification sequence

1. Close installed selected-program parameter reflection and write deterministic numeric tests of local operations using synthetic inputs. Preserve operation order and branch conditions; publish error tolerances and precision limits.
2. Close capture shader/version identity or explicitly keep capture and installed-source qualification separate. Validate resource pointer/view identity, buffer offsets and textures independently of matching names.
3. Follow the writer-to-reader edges through every intermediate copy/resolve using underlying resource/subresource, not only hash. Record a complete channel and coordinate contract.
4. Prove sampler, blend, depth/stencil and ordering using executed state. Serialized state and material keyword values are useful evidence, not substitutes for runtime state.
5. Qualify each producer with fixed-input outputs and a controlled enable/disable comparison before setting an availability bit. A neutral fallback must continue to report that the producer is unavailable.
6. Only then schedule the independent Feature project. Full-frame parity also needs camera/pose/material version alignment and the actual final color chain; local material tests do not establish animation or post-process parity.

Local provenance stays under `D:\ZZZ_unpack\work\render-prep` and the original FrameAnalysis folder. This document contains observations and contracts only; original resources and decompiled shader text are excluded from the UPM package.
