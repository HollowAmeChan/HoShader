# Complete supplied Eye Forward — batch 05

Updated 2026-11-21. This extends [batch 04](SuppliedForwardAndEye.md) by
connecting the complete Eye color entrypoint to the actual production Forward
pass. Supplied values and qualified native producers remain separate. No
Renderer Feature, new camera resource producer or Viewer interaction is added.

## Correct named palette pairing

Independent direct DXBC register review found that the Face/Eye geometric weight
labels do not follow the native tint names. Face PS1500 selects FrontTint into
r15 and SssTint into r16, then multiplies FrontTint by r10.x and SssTint by r0.w.
Those weights are named `weights.sss` and `weights.front` respectively in the
reconstruction. Eye PS480 has the same pairing: FrontTint at cb0[6] multiplies
r6.z, and SssTint at cb0[7] multiplies r2.z.

`ZZZFacePaletteLighting` now preserves the native named inputs and uses
`FrontTint * weights.sss + SssTint * weights.front`. Earlier Face/Eye scalar
references duplicated the reverse pairing, so their passing numeric results did
not qualify this named binding. Batch 05 supersedes those results for this stage;
other independently tested formulas are unchanged. A direct red/blue palette
check has fixed expected outputs independent of the complete scalar composition.
Eye additionally has two fixed-lighting checks and an actual-pass color check.

## Eye value binding

`ZZZEyeMaterialBindings.hlsl` declares no uniforms/resources. The root shader
owns one material cbuffer shared by all passes. Eye owns these controls:

| Property | Meaning |
| --- | --- |
| `_ZZZEyeValueMode` | 0 candidate; 1 complete supplied calculation |
| `_ZZZEyeProvidedMask` | Ten Eye input groups; required mask 1023 |
| `_ZZZEyeQualifiedMask` | Independent native producer evidence; default 0 |
| `_ZZZEyeLookupAvailable` | Explicit native vertex lookup/ID availability; default 0 |
| `_ZZZEyeValueDebug` | 0 Target0; 1 status; 2 lookup; 3 post-color; 4 lightmap; 5 routing; 6 straight color |

Status is `(missingSupplied, unqualifiedNative, evaluatedSupplied, kernelMissing)`.
The kernel uses separate invalid-domain bit 1024. Missing supplied groups stop
evaluation before source domains are used. An unsupported nonzero mode enters
the diagnostic path with all groups unavailable. Mode 0 retains candidate
lighting. The builder resets Eye mode, both masks and lookup availability to 0.

Eye reuses existing Standard-prefixed *numerical* source vectors, with its own
mask meanings. In particular actor byte28 supplies both actor16W and actor28;
actor32/52, Avatar color, palette, ambient and shadow values are individually
mapped. Material values use the unsuffixed single-region properties. Neither
Standard's five-region selection nor its specular/emission/MatCap stage runs.

New value vectors are the original middle-point position, a separate fog-light
direction/alpha, and sixteen raw selected-program fog rows 171 through 186.
Fog rows are assigned directly with no matrix transpose. Weather saturation is
separate. Fog main-light alpha is the native MainLightColor alpha, distinct from
AvatarMainLightColor alpha; no URP main light is substituted.

## Geometry, resources and ordering

The VS computes the signed light angle from actor/middle position and object
bases, then selects the mirrored U and UV3 fallback. It decodes blue bit16 and
loads the Eye LUT using the vertex's integer COLOR.r ID. Decoded lookup RGB is
multiplied by 2, alpha stays raw, and the values are then interpolated. Additional
light uses the existing explicitly supplied UV5 stream. These are value inputs,
not recovered native vertex-semantic or producer claims.

The explicit lookup flag and actual 16 by 16 texture extent must both be valid;
otherwise effective lookup bit 2 is cleared even with uploaded provided mask
1023. Invalid angle/basis clears surface bit 4. Ordinary perspective
interpolation is currently used; selected native sample-frequency MSAA behavior
requires separate evidence and validation.

For Eye, `_ZZZStandardPostColorMap` means complete **tinted post-overlay RGB
before lookup**. Its explicit availability flag is required, otherwise base bit
1 is cleared. The map's alpha is ignored; alpha comes from the original MainTex.
The shared name does not imply a Standard MatCap stage. Supplying this complete
stage lets controlled values test the consumer without inventing an overlay
producer. It does not qualify that native producer.

The Eye branch runs before generic normal mapping, vertex tint, alpha clip, URP
lighting and fog. It sends separate post-color and interpolated LUT to the
complete entrypoint, so lookup and tint are applied once. It returns final
premultiplied Target0 directly after native fog and weather saturation. The
forward output uses only Target0; MRT allocation and deferred resolve remain
outside this implementation.

The selected native state uses RGB factors One/OneMinusSrcAlpha (1/10), separate
alpha factors OneMinusDstAlpha/One (8/1), Cull Back and ZWrite Off. Auxiliary
ShadowCaster/DepthOnly/DepthNormals passes remain disabled by the builder and
also reject Eye fragments if manually enabled. Raw diagnostic fixtures use
One/Zero factors solely to read shader output before blending.

## Qualification

The actual production Forward fixtures compare against the independent scalar
Eye composition/fog/weather reference, with perspective/orthographic cameras,
rotation/nonuniform scale, varying lookup IDs/blue routing/additional light,
fractional alpha and all missing groups. Independent alternatives distinguish
lookup reloading/repetition, wrong fog alpha, incorrect per-pixel actor angle
and dropped additional light.

Angle is uniform within a draw in this selected native path. A no-MSAA raster
image cannot distinguish moving an algebraically identical uniform sign
decision from VS to PS. That source-order fact comes from instruction review;
the tests only claim to distinguish operations whose results actually differ.

The production-pass batch has 124 fixtures and 477,592 compared pixels, including
24 separate-alpha blend cases and 32 missing-source/status cases. Maximum
absolute difference is `4.352927208e-4`; normalized error is `0.8374` (limit 1)
under `0.0005 + 0.00003 * abs(reference)`. A separate 3,853-pixel red/blue check
has exact zero red/green and minimum blue `0.38274`. The isolated fog-alpha
fixture distinguishes the incorrect Avatar alpha on 3,851 pixels.

The scalar raster reference models D3D11 viewport vertex snapping at eight
subpixel bits. Raw routing error fell from `1.63e-4` to `3.82e-6`, and the affected
straight-color error fell from `1.58e-3` to `1.70e-5`. Texture filtering uses an
eight-bit fractional model; exact adjacent filter-bucket choice remains a
measured hardware residual within the stated tolerance. It is not claimed as
bit-exact filtering. No production equation or acceptance threshold was changed
to address these raster-reference differences.

The corrected Face numeric batch also checks 8,192 direct palette pairings
against fixed red/blue outputs, all exact. Eye has two fixed complete-lighting
expectations, with maximum error `5.67e-7`. These checks supersede the earlier
reverse named-palette pairing qualification.

All native qualification masks stay 0. Original game files, DXBC text and
machine reports remain local under `D:\ZZZ_unpack\work`. Actual producer spaces,
lifetime, native capture/build matching and full-frame parity remain unresolved.
