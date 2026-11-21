# Complete supplied Face color — batch 06

Updated 2026-11-21. `ZZZFaceComposition.hlsl` assembles the installed Face
VS60/PS1500 local operations into `ZZZEvaluateFaceMaterial(material, sources)`.
This is a pure value consumer. Its actual Face Forward binding remains separate
work; no Renderer Feature, MRT resource producer or Viewer interaction is added.

## One shared skin decision

The native strict predicate is `regionCode > 0.850000024 && vertexAlpha < 0.5`.
Both values come from interpolated VS outputs. Region code is decoded from the
low two bits of each vertex's packed blue **before** interpolation; it is not a
flat material ID or a code decoded from interpolated blue. Vertex alpha is
independent of material Color alpha and MainTex alpha.

That one boolean selects the six skin/post scene tints, the albedo-response
pass-through, and actor indirect RGB from native bytes 96/112. The corrected
Front/Sss named pairing from [batch 05](EyeForward.md) applies to both palettes.

Three-region smoothness/shallow/shadow selection uses the original untruncated
float: below .6 selects suffix3, below .8 selects suffix2, otherwise unsuffixed.
The nose outline-color selection separately truncates the code first. Native
codes .3/.5/.7/.9 therefore select OutlineColor3 at that stage. Combining these
two different selectors would change the source result.

## Full Target0 sequence

The entrypoint consumes complete tinted post-overlay RGB and original diffuse
alpha, routed/decoded Face lightmap, signed angle, receiver, raw interpolated
normal, interpolated VS camera-minus-position and world position. It preserves
these distinctions through the calculation:

1. Normalize geometric N. Normalize the interpolated VS view with the source
   minimum-positive-float clamp for nose operations; compute a separate
   camera-minus-world-position direction/distance for actor lighting.
2. Calculate the first nose factor/albedo with original MainTex alpha, three HDR
   outline colors, supplied head rows and native nose displacement properties.
3. Prepare actor/Avatar light, material Color alpha interpolation and gradient.
   Preserve the resulting nonunit direction. Start shadows at exactly `(1,1)`;
   run the actor/receiver shadow mixer only when the original main-shadow state
   is on, using explicitly supplied post-filter values.
4. Calculate seven weights, choose the three-region material and skin/post
   palette, and apply distance-color fade and native light normalization.
5. Add the second nose contribution using supplied head rows 1/2, the original
   lightmap B, modified shadow and **unsuffixed** shallow color.
6. Calculate the albedo response with raw and normalized N, preserve the shared
   skin pass-through, and choose actor skin/other indirect RGB. Black canvas
   substitutes the source `.05` indirect value only when explicitly supplied on.
7. Apply native tonemap/direct/additional/indirect composition, decolorization,
   contrast and override. Target0 alpha is always 1, irrespective of the three
   input alphas. This selected Face program has no later fog, weather,
   specular/emission or MatCap stage.

The result additionally exposes Target1's local auxiliary scalar, normalized
normal Target3 and decisive intermediate fields for verification. Target2 is
not exposed: native motion history/flags and deferred attachments are outside
this RGB consumer, and no neutral history is fabricated.

## Availability and supported domains

| Bit | Explicit complete input group |
| --- | --- |
| 1 | Post-overlay RGB, diffuse alpha and native material values |
| 2 | Routed/decoded mesh surface and geometry/view fields |
| 4 | Actor/Avatar/Entity values |
| 8 | Three head rows |
| 16 | Shadow state and post-filter values |
| 32 | Six skin and six post tints |
| 64 | Ambient, actor96/112, gradient and black-canvas state |
| 128 | Interpolated native vertex additional-light result |
| 256 | Native tonemap and stencil-receiver state |

Required mask is 511. Missing groups return their exact mask before source-domain
evaluation. Invalid supported domains use separate bit 512. Both return the
explicit diagnostic RGB with alpha1 and zero derived fields; the diagnostic
normal target is `(.5,.5,.5,1)`. Even a late invalid result commits no partial
intermediates as if they were a completed native calculation.

The supported domain requires nonzero geometric normal, camera/actor light
distances, actor radius, tonemap range and the second nose's projected light.
Zero interpolated nose-view delta follows the source clamped normalization and
is supported. Nonnegative zero/black color channels are retained with positive
power exponents. Negative log inputs and active singular tone denominators
report invalid. The selected float nearest the ramp's mathematical 2/3
singularity remains explicitly unqualified; no replacement smoothness or
epsilon is introduced. Tests also cover the adjacent finite values.

These reconstruction bits describe supplied values, not original GPU flags or
the `_NapEntityGPUData` ABI. Actor/head/global/shadow/overlay producers, their
spaces and lifetime remain unavailable until independently verified. The future
Face material binding must retain default-zero native qualification, declare
the original HDR OutlineColor properties and preserve the two nose-displacement
properties. A successful numeric consumer does not qualify those producers or
unknown-build captured-frame pixel parity.

## Numeric qualification

The combined D3D11 run exited 0 with no shader warnings. The production aggregate
passed 8,192 cases, taking all local batches to 61,440 GPU samples. Existing
Standard/Eye production raster fixtures, 83 material integration checks and
17 Editor input checks also passed; Renderer Features remain 0.

| Output / decision | Maximum absolute difference |
| --- | --- |
| Target0 RGB and constant alpha1 | `4.172325134e-7` |
| Complete lighting, including extra nose | `1.788139344e-6` |
| Seven weights | `2.741813660e-6` |
| Shared skin/region, missing/domain masks | exact |
| Zero-channel and black albedo | exact |
| Independent palette constants | `5.662441254e-7` |

Directed cases include every missing group, invalid domains, strict skin and
material-region boundaries, separate nose/light views, original diffuse alpha0,
both adjacent finite ramp values, and independent override/contrast expectations.
The remaining cases use independently supplied material/source values. The
actual Face Forward pass and native producer qualification remain separate.
