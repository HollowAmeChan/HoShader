# Material composition and ordinary outline — batch 03

Updated 2026-11-21. This batch continues the installed 3.3.0 material equations in
[LocalMaterialKernels](LocalMaterialKernels.md). It qualifies pure local consumers,
with external values supplied explicitly. It does not make the scene's native
lighting available, install a Renderer Feature, or establish unknown-build capture
pixel parity. The saved scene still labels its ordinary URP light response as a
candidate.

## Standard complete color entrypoint

`ZZZStandardComposition.hlsl` exposes `ZZZEvaluateStandardMaterial(material, sources)`.
The material struct contains the selected region's properties, decoded surface
data, post-overlay/MatCap RGB, geometry/view data and the three interpolated native
vertex controls. The source struct supplies actor light/radius/color, post-filter
shadow scalars, scene palettes, ambient/additional light, gradient, tone range and
other actor/global controls. This is a reconstruction API, not a replica of a
native cbuffer or entity-buffer layout.

The entrypoint follows the selected Standard PS3665/Hair PS3669 color chain:

1. Prepare the actor/Avatar light color and attenuation, ambient gradient and
   view/actor-position light direction.
2. Combine the main/per-object shadow results and actor controls. Mix their three
   basis values with the seven diffuse weights and interpolated actor-dependent
   vertex receiver.
3. Select the skin/other scene palette and assemble the regional shallow/shadow
   response with source color-distance adjustment.
4. Apply native non-skin albedo response after overlay/MatCap, retaining the exact
   `.5` flag boundaries and logarithmic color operations.
5. Calculate source light-tonemap ratio, local specular, direct/additional and
   actor-ambient contributions. Add `max(specular * mappedLight - 1, 0)` as a
   separate overflow term.
6. Add native emission, then decolorization, contrast and override, without a
   final upper clamp.

The skin boolean is backed by the DXBC integer AND with `1`; a decompiler display
of a bitcast integer as a tiny/zero-looking floating literal is not a false value.
MUL/ADD/MAD boundaries are retained where rounding changes source behavior.

The required source groups are explicit:

| Availability bit | Required group |
| --- | --- |
| 1 | Actor light and interpolated actor controls |
| 2 | Qualified shadow sample results and enable state |
| 4 | Scene palettes and corresponding global controls |
| 8 | Ambient/gradient/tone parameters |
| 16 | Vertex additional-light result |
| 32 | Complete post-overlay/MatCap input color |

The required mask is 63. Missing any group returns the supplied diagnostic tinted
albedo, the exact missing mask, and zero derived outputs. A zero/default value is
not evidence that a group is available. The default scene does not set these bits
or manufacture their producers. A caller must qualify the scene/build producer
before using the complete entrypoint as native shading.

The selected Standard/Hair fragments have **no fog function in o0**. Their long rim
chain feeds **o1**, not the primary o0 RGB. o1 rim, o2 motion/flags and o3 normals
are separate deferred data; adding rim/fog directly to this entrypoint would change
the qualified source equation. Their resolve remains in
[DeferredFeatureContract](DeferredFeatureContract.md).

## Face light angle and color chain

`ZZZFaceLighting.hlsl` recovers the paired VS60/PS1500 operations:

- Vertex signed angle uses entity light position relative to `_MiddlePointPosition`,
  object bases, a flattened direction, inverse object bases and the native atan2
  approximation polynomial. The API reports invalid zero-length domains separately.
- Face lighting weights use the decoded lightmap, signed angle, region smoothness,
  head/stencil/actor controls and externally resolved shadow scalars. The face ramp
  mixes with the geometric ramp, producing seven palette weights.
- Nose albedo keeps native HSV-like processing and the original selector. Its
  outline-color selection truncates the interpolated region code; this differs
  from ordinary regional color selection and is preserved intentionally.
- Prepared light color/direction, shadow scalars, palette/color-distance response,
  the second nose contribution, albedo response and final tone/ambient/additional/
  indirect/decolorization/override operations remain explicit functions.

Entity/global/head/shadow values are inputs, not recovered producers. A prepared
light direction after material-alpha interpolation need not be unit length.
Original zero-normal/log/reciprocal singularities are not silently repaired and
called native behavior. Reconstruction guards are identified as availability
behavior, separately from the valid-domain numeric equations.

`ZZZTryFaceExtraNoseLight` returns `{color, valid}`. A zero projected light returns
the supplied diagnostic color with `valid=0`; the raw helper retains the source
equation and its undefined zero-projection domain. Callers must check validity.

Face UV3 is restored from the native mesh JSON, using the same triangle/corner
identity as source colors. All 3,659 imported Face vertices retain exact uploaded
UV3 values. All four visible meshes now recover and verify source RGBA colors;
the UV-less stencil-only caster remains excluded from this color path.

## Ordinary outline and Hair state

`ZZZOutline.hlsl` recovers geometry for ordinary Standard VS24 and Face VS12:
UV1.xy defines the tangent-basis direction, inverse-transform/view normalization,
the three-part distance/thickness curve, orthographic adjustment, CharStyle and
COLOR.r width / COLOR.g view-ray depth offset. Face outline region decoding uses
truncation, whereas Face surface blue packing uses `+.5`.

This is not a generic normal extrusion or a fixed-pixel-width substitution. The
native outline fragments write four MRTs and depend on shadow/entity data and
coordinated stencil/depth. No extra forward draw or scheduler is installed.
Disabled `CharacterOutlineFXDeferred` does not disable these ordinary outline
passes. Current-position geometry tests do not qualify previous-frame history or
motion encoding.

Hair's selected pass uses `_BlendSrcFactor` / `_BlendDstFactor` and separate motion
target factors. Those names are absent from the material's saved properties and
shader-property defaults; the saved `_SrcBlend` / `_DstBlend` values are different
fields. `_ZWritePreZ=1`, `_ZTestPreZ=4` and `_Cull=2` are observed material-backed
depth/cull inputs, but blend remains runtime-dependent. Hair o0.rgb is not
premultiplied by its view-dependent alpha. The existing straight-alpha preview
remains an explicitly unqualified adaptation until the actual blend producer is
closed.

## Qualification scope

The D3D11 compute checks include production HLSL and use independent scalar
instruction references. Standard composition covers all required-bit omissions,
4,096 fully supplied aggregate cases and 4,096 unavailable cases within its 8,192
samples. Face covers 8,192 cases; outline geometry covers 4,096. The source DXBC
and parameter maps are pinned in their reports under
`D:\ZZZ_unpack\work\material-validation`.

The final combined D3D11 run exited 0. All 20,480 new cases passed:

| Scope | Maximum absolute difference |
| --- | --- |
| Standard complete supplied-input entrypoint | `1.525878906e-5` |
| Standard missing-bit masks and diagnostic/derived outputs | exact |
| Face light/angle/color helpers | `1.907348633e-6` |
| Ordinary outline geometry | `2.652406693e-6` |

The existing 24,576 GPU cases, actual Eye/overlay/region/ramp raster fixtures and
four-pass baseline also passed, for 45,056 GPU cases total. Current integration
passes 67 checks, with 17 Editor input checks and zero Renderer Features.

Independent DXBC review corrected a shared HLSL/reference transcription error in
Face bright weights: after register reuse, their second multiplier is actor byte28,
not actorMix again. The corrected run includes a distinct-value sentinel. The
review also preserved the original pi bits `0xc0490fdb` and source HSV constant
operation, rather than accepting the decompiler's shortened decimal display.
Earlier Face results before these changes are superseded.

Finite-domain limits are recorded in each report. Pure arithmetic qualification
does not qualify native resource producers, actual outline draw ordering, the
remaining Eye final-lighting chain, arbitrary material variants or full-frame
color parity. These remain separate work, with unavailable interfaces retained.
Batch 04's [actual Standard Forward and complete Eye color chain](SuppliedForwardAndEye.md)
extends this historical baseline; its supplied calculations still do not qualify native producers.
