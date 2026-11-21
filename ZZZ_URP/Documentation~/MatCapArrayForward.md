# Supplied Texture2DArray MatCap Forward — batch 09

This production path joins the [MatCap value stage](MatCapStage.md) to a real
typed Texture2DArray. It evaluates the verified UV/masks, samples the array with
its own sampler at implicit LOD, finishes the blend, and sends its actual RGB to
the complete Standard composition. No array allocator, original layer mapping,
native parameter packer, Renderer Feature or Viewer interaction is implemented.

## Compatible upstream selection

`_ZZZMatCapValueMode=0` preserves the existing complete post-color input map.
Mode1 selects the supplied MatCap stage. Its `_ZZZMatCapPostOverlayMap` is
complete tinted post-overlay RGB **before MatCap**, with a separate explicit
availability flag. It is different from `_ZZZStandardPostColorMap`, which
bypasses the entire upstream stage with an already complete color. Unsupported
nonzero modes remain unavailable. All new modes, masks and availability flags
default0, and the builder restores those defaults.

The binding reads twenty explicit float4 rows: five each of refract ST, tint,
layer/color/alpha/U, and V/blend/refraction/depth. Rows use the verified reverse
M.R region directly. Numeric vectors have no implicit Color conversion. Variant,
global enable, both times and time selection are explicitly supplied; the
current same-space Unity view matrix supplies the three view-normal XY
coefficients. Hair reuses the explicit head bases and their separate supplied /
native-qualified switches.

The actual array is declared once in the root shader, with its own
`sampler_ZZZMatCapArray`. An active request queries its width, height, depth and
mip count and checks explicit resource/sampler availability and layer range.
Missing resource/sampler or actual layer depth clears sample bit8. A valid
Prepare request is sampled once with `.Sample` semantics: no diffuse sampler,
diffuse mip bias, forced LOD0 or flattened 2D substitute participates. Array
sampler/filter/wrap metadata remain part of the supplied contract.

Finish receives whether a sample was actually performed. If a missing
pre-sample group prevented sampling, sample bit8 is also unavailable. This is
distinct from a pure supplied-RGBA test where a sample may already be explicitly
provided. Source-disabled global/variant/layer gates need no sample and preserve
the complete post-overlay color.

An already invalid Prepare domain is different: when the actual array contract
is available, Finish preserves invalid32 without executing that invalid sample.
It must not turn an invalid layer/UV into a claim that a producer was missing.
Actual missing array/sampler state retains its missing-bit priority.

## Completion and native provenance

The stage's provided and qualified masks remain independent. A complete stage
can supply Standard's complete-base calculation while remaining native
unqualified. `ZZZBindMatCapStageToStandardBase` clears Standard provided bit32 on
stage failure and clears qualified bit32 unless every actually required stage
group is qualified. It never sets a caller's missing provided bit merely because
the stage completed. A broad Standard63 cannot conceal an incomplete stage.

The complete supplied Standard path also bypasses generic candidate alpha clip;
the selected native opaque/Hair material result has its own alpha behavior.
Candidate mode0 keeps its existing cutout behavior. Hair retains straight RGB
and its verified view-dependent alpha; native Hair pass blend scheduling remains
unqualified.

| MatCap debug | Actual production-path output |
| --- | --- |
| 0 | Full Standard result after the stage |
| 1 | Required, missing supplied, unqualified native, invalid domain |
| 2 | Stage color and effective transparency |
| 3 | UV, selected layer, MatCap mask |
| 4 | Emission mask, evaluated, sample required, applied |
| 5 | Actual sampled RGBA, zero when no sample ran |
| 6 | Prepared post-overlay RGB and ready state |

## Validation scope

Transient fixtures use a real array with unequal layers and mips plus independent
scalar table/mask/UV/blend and sampling references. They exercise all five rows,
three blend modes, gate and mask boundaries, both time inputs, raw-UV0
refraction, Hair view/head inputs, conditional missing groups, local resource /
sampler rejection and depth range. Separate sampled-output witnesses distinguish
using the diffuse sampler and forcing LOD0. Full Standard fixtures compare the
computed stage against an independently supplied complete post-color route.

The three original BC7/sRGB MatCap textures also fit a compatible array. Their
compressed payloads and nine-mip metadata are checked, then each mip is copied
without resampling or regeneration. That verifies an asset-backed **supplied**
array test; its arbitrary layer order does not reconstruct the game's allocator
or establish native binding lifetime. Directly compared CPU bytes and actual GPU
sampling are reported separately.

The BC7 fixture establishes source/asset compressed identity, copied CPU payload
identity, array metadata and successful GPU sampling. It also compares each
original Texture2D RGBA sample through the existing Face debug2 diagnostic to
the array's actual debug5 sample: constant UV `(.5,.5)`, mip0 and matched sampler /
sRGB state. Each of the three resources passes 20,596 pixels, all four channels
exact (61,788 total). This is not a CPU BC7 decode or an arbitrary-UV/mip claim.
Nontrivial UV, sampler and implicit-LOD numeric checks use separate float arrays;
neither scope is presented as a native scene pixel comparison.

The final combined D3D11 run passed all 69,632 GPU samples, 99 material
integration checks and 17 Editor input checks, exited0 with no shader warnings,
and retained zero Renderer Features. The array stage has 311 scalar/raster
result records / 387,401 pixels, plus the BC7 comparison scope above. Its maximum
absolute difference is `2.384185791e-7`, normalized `0.000463` (limit1), under
the unchanged `0.0005 + 0.00003 * abs(reference)` tolerance.

An affine minification fixture independently predicts LOD3, distinguishes forced
mip0 on 865 pixels and matches the unequal-mip array sample exactly. A separate
fixture distinguishes using the diffuse sampler on 449 pixels. Six complete
Standard comparisons verify stage RGB consumption and candidate clip/tint
isolation. Hair, all conditional groups and explicit invalid-domain cases also
pass. These tests qualify supplied resource consumption, not native allocation.

The fixture synchronously imports the relevant local-package includes/shader
and clears that shader's cached data before rendering. This prevents a source
hash update from being mistaken for execution of an already cached old variant.
The batch runner disables asynchronous shader compilation for its call and
restores the previous value afterward. The existing scene-input capture performs
one fixed unrecorded initialization render at the same pose/camera/target before
each recorded capture, reported as `warmupRenderRequests=1`. This resolves the
observed cold first-request silhouette without relaxing the textured-image
assertion, changing framing or adding a retry-until-pass loop.

Staging now validates authored Unity metadata GUIDs before copying inputs. Two
malformed include GUIDs were corrected; all 74 source/package GUIDs are valid
and unique in the checked source set.

Native producer recovery, cross-build capture identity, sample-frequency MSAA,
deferred attachments/resolve and final captured-frame parity remain unavailable.
