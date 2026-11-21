# Complete supplied Face Forward — batch 07

Updated 2026-11-21. The production Character Forward pass consumes the
[complete Face aggregate](FaceComposition.md) through
`ZZZFaceMaterialBindings.hlsl`. It preserves the independent native-producer
qualification boundary. Viewer interaction and Renderer Feature work remain
paused/deferred respectively.

## Explicit Face binding

Face has independent `_ZZZFaceValueMode`, `_ZZZFaceProvidedMask` and
`_ZZZFaceQualifiedMask` controls, all default0. Required groups use the Face
aggregate mask511, with invalid-domain512. Numerical actor/Avatar, palette,
shadow, gradient and ambient values reuse existing Standard-prefixed properties;
their mask meanings and original cbuffer layouts are not shared. Source head
rows, middle position and stencil-receiver state have explicit Face properties.

The family selector requires Face/Eye surface inputs with Eye disabled. Mode0
retains the candidate. A nonzero unsupported mode enters the unavailable
diagnostic path, rather than evaluating a partial calculation. Supplied mode1
returns before generic vertex tint, normal mapping, alpha clip, MatCap, URP
lighting or fog.

`_ZZZFaceSurfaceAvailable` defaults0 and explicitly guards complete native mesh
routing/lightmap inputs. It and the VS angle validity must be valid before
effective surface bit2 can stay set. This prevents a broad uploaded provided
mask from hiding a detected local missing input. The shader does not infer
availability from its default LightTex or mesh channel contents.

The shared `_ZZZStandardPostColorMap` is complete **tinted post-overlay RGB
before nose operations** for Face. Its alpha is ignored; original MainTex alpha
is sampled separately. Without its explicit availability flag, effective base
bit1 is cleared. This is an explicitly supplied complete calculation stage,
not a recovered overlay producer or a guessed color replacement.

The five newly declared native material properties retain source metadata:
`_OutlineColor{,2,3}` are HDR Color, and `_NoseLineHoriDisp` /
`_NoseLineLkDnDisp` use their native ranges/defaults. Ordinary shallow/shadow
Colors use Unity's Linear upload; HDR outline/override values remain raw. The
builder's native property import fills them by their original names, without
pre-conversion. Supplied mode, masks and surface availability remain0 in every
saved material.

## Vertex and fragment ordering

The VS computes the object/middle light angle and chooses mirrored U and UV3
fallback before interpolation. It decodes packed vertex blue's low2 region code
and bit16 before interpolation, preserving bit16 as 0/16. The source receiver is
`1-actor52`; vertex alpha stays separate for strict skin classification.
It emits camera-minus-world-position for the nose view, and the explicitly
supplied UV5 additional-light stream remains interpolated vertex RGB.

The fragment samples raw UV0 diffuse/alpha and two original LightTex coordinates.
It preserves raw interpolated N, VS view delta, region code and vertex alpha for
the aggregate. Three-region selection, nose outline truncation and shared strict
skin selection therefore keep their separate source meanings. The result's
Target0 is returned directly with alpha1; generic candidate color operations
cannot alter that result afterward.

| Face debug | Actual supplied-path value |
| --- | --- |
| 0 | Final Target0 |
| 1 | Missing supplied, unqualified native, evaluated supplied, kernel missing/domain |
| 2 | Complete pre-nose RGB and original diffuse alpha |
| 3 | Decoded lightmap threshold, lighting, blend and receiver |
| 4 | Signed angle, selected U, fallback and interpolated bit16 |
| 5 | Interpolated region code, vertex alpha, selected region and shared skin bool |
| 6 | Nose factor |
| 7 | Albedo response |
| 8 | Complete lighting including extra nose |
| 9 | Local auxiliary Target1 |

Only Target0 is attached to the Forward color output. Pure debug values expose
the local equations without allocating native MRT resources. The source Face
passes still have unresolved runtime blend/stencil/half-resolution scheduling;
raw One/Zero fixtures qualify the supplied consumer before blending. They do
not qualify native Face pass state. Eye's separately recovered blend/depth state
remains independently tested.

## Validation boundary

The dedicated Unity project's transient fixtures exercise the actual production
Forward pass against the independent complete Face scalar reference. They
separate source formulas, raster precision, native material upload and actual
producer provenance. Synthetic complete values can evaluate with qualification0;
the GPU status readback must still report all native groups unqualified.

Native actor/head/middle/global/shadow/overlay/additional producers, sample-frequency
MSAA, stencil draw ordering, native MRT resolve and capture/build matching remain
unqualified. No successful supplied fixture claims the original scene or the
unknown-build captured frame is pixel-identical.

The final combined D3D11 run exited0 with no shader warnings. All 61,440 GPU
samples, 91 material integration checks and 17 Editor input checks passed, with
zero Renderer Features. Face adds 184 raster result records / 708,527 compared
pixels, including 28 source-mask, eight domain and sixty alpha-role cases.
The separate source-derived Front/Sss fixture checks 20,596 pixels with exact
zero red/green and minimum blue `0.4000683`.

Maximum absolute raster difference is `4.352927208e-4`, normalized `0.8374`
(limit1), under `0.0005 + 0.00003 * abs(reference)`. The largest residual occurs
in decoded texture readback; the same finite filter-precision boundary as Eye is
recorded. Native qualification stays0 and is verified by actual GPU status.

For nominal vertex alpha `.5`, the raster interpolator produced values from
`.4999999404` to `.5`; neighboring input floats also have overlapping readback
ranges. Boundary-only fixtures first compare the continuous region/alpha readback
to the CPU interpolation, then independently recompute the strict native boolean
from those actual values and check discrete region/skin exactly. Complete RGB
uses the observed boundary values. Other fixtures retain the independent CPU
geometry reference. Exact floating boundary behavior remains separately checked
by the compute batch; raster neighbor values are not claimed distinguishable.
