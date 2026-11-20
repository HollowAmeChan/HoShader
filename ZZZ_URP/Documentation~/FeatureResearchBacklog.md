# Feature Research Backlog

Updated: 2026-11-21. Scope: installed ZZZ 3.3.0 XiaoZhao shader/material objects and the existing `FrameAnalysis-2026-11-20-143516-照`. The capture build is unknown. Installed shader formulas, captured resource bindings, and reconstructed Unity behavior are separate evidence sets.

The current priority is exact local material operations in ordinary URP passes. Do not add a Renderer Feature for an effect that can be implemented from proven per-material/per-object inputs. Camera-wide producers, ordered shared attachments, and coordinated stencil consumers remain deferred. Their reserved boundary is documented in [DeferredFeatureContract.md](DeferredFeatureContract.md).

## What is already established

- Source material slots and native texture import metadata are preserved. Body 2 and Face submesh partitions were restored by one-to-one source triangle identity.
- The forward shader now uses qualified installed Standard UV, normal and M/A input operations, with ordinary `ShadowCaster`, `DepthOnly`, and `DepthNormals` passes and zero Renderer Features. Its thresholded N·L, SH and standard URP shadow receiver remain candidates. The old direct 2D MatCap candidate is disabled in staged materials. Qualification details are in [StandardSurfaceInputs.md](StandardSurfaceInputs.md).
- Installed `NapAvatarStandard` high-quality `_MATCAP_ON` fragment Blob 3665 is a four-target `CharacterToonDeferred` surface program. It contains two comparison-sampler shadow paths and structured-buffer read instructions; these compiled consumers are stronger evidence than property names, but their runtime enable branches still need input verification.
- Capture draw 38 writes buffer resource `0x0000021824BBEFA0` (`7dfb0292`, 8,192-byte dump). Draw 39 binds the same resource at VS `t0` and PS `t1`; later character draws reuse it. This proves a compute-to-character dependency, but not the buffer record semantics or a required Unity Renderer Feature.
- Capture draw 39 binds four distinct MRT resources and a shared depth/stencil resource. Draw 63 reads all four MRT resources as PS SRVs. An ordered offscreen producer/consumer chain is proven; its resolve math and all attachment channel meanings are not yet recovered.

These installed/captured shader versions are not bytecode-matched. The installed selected Standard program declares a 209-vector `cb0` and 170-vector `cb4`; draw 39 dumps 3,392-byte `cb0` and 1,376-byte `cb4`. Do not reuse installed register offsets as captured offsets. Capture PS `t0` is dumped as `R8G8B8A8_UNORM_SRGB`, while installed Blob 3665 declares `t0` as a comparison-sampled `Texture2DArray`. A shared slot number does not establish the same resource meaning.

## Next material items without a Feature

1. **Qualified first batch:** installed Standard UV routing, RG normal/TBN, diffuse bias, five-region ID and M/A channel operations. Original linear/sRGB formats and mips are retained. The observed normal uses `-1.00399995`; Unity `UnpackNormal` remains a separate candidate. Final diffuse/specular, overlay, metallic and emission evaluation still require independent qualification.
2. **Reflection exported:** v5 resolves selected-program texture/CB names and offsets. `_LightTex.B` participates later in lighting; it is not direct albedo multiplication. `_OtherDataTex.R` selects five regions; G/B feed source metallic/specular operations. `_OtherDataTex2` R/G/B names transparency/smoothness/emission mask, but selected deferred output alpha is fixed to 1. Next, qualify the region light-response formulas using these resolved parameters.
3. **Face surface exported:** v5 includes `FaceToonDeferred` Blob 1500 and vertex Blob 60, separately from `FaceOutlineDeferred`. Face `_LightTex` metadata names R face-light-angle mapping, G lighting function, B outline size. The equation and head/light basis still need decoding and tests.
4. **Eye surface exported:** v5 includes `CharacterOpaqueEye` Blob 480. Its selected texture table does not contain `_EyeColorMap`; the saved material binding alone is insufficient to activate a lookup. Recover executed variants/coordinates before adding lookup math. A material lookup texture does not imply a screen-space Feature.
5. Resolve MatCap array layer, table transforms, time input and blend modes. The local sampling/blend formula can remain in a fragment include. An asset/CPU table producer does not require a Renderer Feature; a verified dynamic producer can be integrated separately.
6. Determine Hair_T's selected pass/variant and actual blend/depth state. Its saved `_RENDERTYPE_HAIR` keyword and queue 2100 do not prove straight-alpha blending. The current preview blend remains a named adaptation.

Exact capture payload matches validate D textures at draws 39–43, Weapon M/A, and Body A inputs. Body draws 40/41 PS `t5` have no exact local source `.tex` match. Keep those two capture-to-installed-material bindings unresolved; texture dimensions and format alone are insufficient.

## Deferred integration queue

| Item | Proven evidence | Required before implementation |
| --- | --- | --- |
| Character MRT resolve | Capture draw 39 writes four attachments; draw 63 reads the same resource identities. Installed Standard emits four `SV_Target`s. | Recover each attachment's channels, encoding, sample/format and resolve shader. Prove depth handling, intermediate draws, reader output and camera ordering. Reserve a contract; do not send source MRT values into stock URP GBuffer by assumption. |
| Main/per-object shadow receiver inputs | Installed Standard contains `SampleCmpLevelZero` on `t0` and `t8` with transforms, cascade selection and filters. Source pass names include main-light/per-object resources. | Resolve exact selected-program resource/name mapping, branch activation and the producer, matrix, bias, atlas layout and comparison state. Match the captured version separately. Standard URP main-light shadows remain an explicitly different fallback. |
| Entity lighting/actor data | Capture compute 38 writes the 8,192-byte buffer consumed by character VS/PS. Installed Standard `t1` reads 32-float structured records. | Recover compute inputs, record layout, actor indexing, counts, lifetime and update cadence. Prove whether CPU/asset data is sufficient before requesting a compute/camera Feature. No captured-to-installed layout identity is asserted. |
| HairShadow and face stencil coordination | Installed `NapStencilShadowCaster` has actual stencil state; Face outline has a separate stencil state. Captured character draws change stencil refs 128/144/132/148. | Map installed passes to actual draws, recover runtime state overrides and all readers/writers, depth population and attachment lifetime. The serialized caster has write mask 0; its name alone does not prove that it writes a live shadow mask. |
| Normal outline and FX outline | Installed ordinary passes are `CharacterOutlineDeferred` / `FaceOutlineDeferred`. Many source Materials disable `CharacterOutlineFXDeferred`, a different name. | Do not treat the disabled FX pass as disabling the ordinary outline. Match shader/geometry/state for draws 47–50/57 and inspect output contribution. A proven local geometry expansion may stay an ordinary material pass; camera/depth/stencil coordination remains deferred. |
| Temporal/motion output | Installed Standard computes `o2.xy` from current/previous projected values and motion parameters. Capture attachments are consumed later. | Recover encoding, non-jittered/previous matrices, camera cuts, deformation history and actual consumer before enabling a temporal producer. Do not label a generic auxiliary target as stock URP motion vectors. |
| Screen/refraction/overlay and post processing | Related source properties exist, but the selected material snapshots do not prove active screen/refraction consumers. MRT readers alone do not identify Bloom, exposure or tonemapping. | Identify an executed shader sample, concrete input, producer and contribution. Keep default-disabled until resource identity and ordering are closed; do not fabricate a screen effect from names. |

## Outline and stencil naming correction

`CharacterOutlineFXDeferred`, `CharacterHairOutlineFXDeferred`, `CharOutlineDepthOnly`, `CharacterOutlineDeferred`, and `FaceOutlineDeferred` are distinct names. Body 1, Body 2, Face, Eye, Eyebrows, Hair_T and Weapon save `CharacterOutlineFXDeferred` in their disabled lists. `MAT_HairShadow` instead lists `CharacterOutlineDeferred`. Neither fact disables every possible outline path.

The v4 installed-state report records `FaceOutlineDeferred` stencil ref/read/write as 144/144/128 with front pass operation 2. `StencilShadowCaster` records ref/read/write 0/128/0, front comparison 8/pass 0, back comparison 3/pass 2. These are serialized numeric observations. Zero write mask and possible runtime overrides prevent claiming a completed stencil writer/receiver chain. Capture stencil refs differ between draws even when the shader hash is shared, which is direct evidence that material serialization alone cannot stand in for runtime pipeline state.

## Acceptance rule

For each integration, record writer and reader draw identities, resource identity/subresource, native and view formats, resolution/sample count, color/depth convention, space/UV transform, sampler, ordering, clear behavior, and lifetime. Use resource pointers/views plus hashes within the capture: draw 39 `o2` and `o3` share hash `fa8a2f2e` but are different resources.

A local equation may be qualified against source arithmetic with synthetic inputs and no Renderer Feature. That does not qualify its missing external producer. An unavailable external input must remain marked unavailable; a neutral fallback is useful for material work but is not an exact lighting result. Keep fixed-input numerical tests, captured resource correspondence, and full-frame image comparisons as separate gates.

Local provenance: `D:\ZZZ_unpack\work\render-prep\native-shaders-d3d11-v4\native-shader-probe.json`, `source-surface-formulas.md`, `texture-payload-comparison.json`, and the source FrameAnalysis `log.txt`. Decompiled bytecode/text and original assets stay outside the UPM package.
