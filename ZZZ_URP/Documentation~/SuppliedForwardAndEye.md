# Supplied Standard Forward and Eye color chain — batch 04

Updated 2026-11-21. This batch connects the qualified Standard composition to the
production Forward pass and recovers Eye's complete explicit-input color chain.
The later [Eye Forward batch](EyeForward.md) corrects the native named Front/Sss
palette pairing; this batch's historical Face/Eye numeric agreement did not
independently qualify that pairing.
It continues [MaterialComposition](MaterialComposition.md), preserving separate
states for supplied values and verified native producers. No Renderer Feature,
camera resource producer or Viewer interaction is added.

## Production Standard consumer

`ZZZStandardMaterialBindings.hlsl` maps existing native material properties and
explicit source vectors to `ZZZEvaluateStandardMaterial`. Geometry, camera position
and native D/N/M/A decoding come from the production vertex/fragment path. The
shader owns one `UnityPerMaterial` cbuffer shared by all passes; the binding include
declares no duplicate uniforms or resources.

`_ZZZStandardValueMode=1` selects the supplied-value calculation. Its result returns
before the candidate URP light and fog code. Mode 0 retains the existing labelled
candidate. The builder resets mode, source masks and post-color availability to 0
for every staged material.

| State | Meaning |
| --- | --- |
| `_ZZZStandardProvidedMask` | Explicit values supplied for actor, shadow, palette, ambient, additional and complete base-color groups; required mask 63 |
| `_ZZZStandardQualifiedMask` | Native producers independently qualified for the actual scene/build; remains 0 |
| `_ZZZStandardValueDebug=1` | Float output `(missingSupplied, unqualifiedNative, evaluatedSupplied, 1)` |
| `_ZZZStandardValueDebug=2..5` | Actual selected shallow, specular, emission and override property values |

Complete supplied values may evaluate while `unqualifiedNative` remains 63. They
are a controlled calculation, not captured-frame or native-scene parity. Any
missing supplied group returns tinted diagnostic color and prevents composition.
Absent source evidence is not replaced by URP main-light, SH, a constant actor
record or a neutral atlas.

The complete post-overlay/MatCap RGB is supplied separately as the linear
`_ZZZStandardPostColorMap`, sampled using the selected native diffuse UV and mip
bias. `_ZZZStandardPostColorAvailable` must be explicitly set for this source;
otherwise group 32 is removed even from a broadly supplied mask. Thus the current
pre-MatCap diffuse input cannot silently stand in for unresolved overlay/array
producers. This texture is a reconstruction input, not an original game resource
binding or an automatically generated producer.

Native controls are decoded in VS and interpolated as floats:
`J=1-actor13*COLOR.a`, the blue-bit-selected alpha weight and blue bit 5. Additional
light is supplied through a reconstruction-specific UV5 stream and interpolated
from vertices; it is not recomputed in PS. UV5 here is a binding choice, not a claim
about the native stream layout. Default meshes do not qualify this source group.

Hair uses the same supplied RGB chain and its qualified view-dependent A.R alpha.
The extra head basis has separate supplied/qualified switches and status bit 64.
Missing head values return a diagnostic result. View direction is explicitly
`normalize(cameraPosition-P)` in float, including orthographic cameras; URP's
orthographic forward-vector helper would give a different result. Hair RGB stays
straight. Native Hair blend-factor production and MRT/depth scheduling remain
unresolved, so these supplied values do not replace its labelled preview state.

## Material value upload

Native Shader property types and flags are part of the input contract. `_Color`,
`_ShallowColor*` and `_ShadowColor*` are ordinary Color properties. Unity's Linear
project uploads their RGB in linear space. `_SpecularColor*`, `_EmissionColor*`
and `_OverrideColor` carry the source HDR flag and upload their stored values
directly. `_DecolorizationContrast` is a Vector. No pre-conversion is added in the
builder.

Production debug readback proves these two Color paths separately. Independent
CPU raster references use the observed type-specific upload; applying `.linear`
to HDR data would amplify its high values and give the wrong native material
inputs. `_SkinMatId` is a native Float property with an integer-enum drawer; the
target performs numeric integer conversion. Bitcasting the target float as an int
would change values such as 5 into an unrelated bit pattern.

## Eye complete explicit-input color

`ZZZEyeLighting.hlsl` exposes `ZZZEvaluateEyeMaterial` with its own material/source
structs. It consumes the already decoded/interpolated vertex LUT, original diffuse
alpha and post-overlay tinted RGB; the LUT is applied exactly once. Eye reuses
only instruction-matched Face operations, with no nose recoloring, no skin palette,
one local material region and no stencil override.

The complete sequence is local light preparation and shadow scalars, seven Face
weights, single-region palette response, non-skin albedo response, tone/ambient/
additional/indirect light, material decolorization/contrast/override, native scene
fog, conditional weather saturation, then final premultiplication by retained
diffuse-alpha times lookup-alpha. Fog uses sixteen explicit selected-program rows;
no global producer is installed. Its light color alpha is the native main-light
color alpha, distinct from Avatar main-light alpha.

Required input groups are base color 1, vertex lookup 2, routed Face-surface values
4, actor 8, shadow 16, palette 32, ambient 64, additional 128, fog 256 and final
globals 512. Required mask is 1023. Missing bits stop the chain before source-domain
checks and return a premultiplied diagnostic color. Invalid supplied domains use
separate bit 1024. Every return fixes Target1/2 to zero and Target3 to
`(.5,.5,.5,1)`, matching the selected Eye program. These auxiliary constants do not
make an unavailable result native-qualified.

The production scene currently uses the recovered vertex LUT and selected blend/
depth state with candidate lighting. The new complete Eye value entrypoint is
numerically qualified independently; its full shader binding and actual native
source producers remain separate work. It does not silently replace the scene's
candidate with neutral globals.

## Verification boundaries

The Standard raster checks draw the actual production Forward pass and compare
its complete supplied-value RGB against an independent scalar composition oracle.
Cases distinguish decoding blue after interpolation, replacing J by a constant,
dropping vertex additional light and prematurely premultiplying Hair. They cover
all five regions, skin/other selection, orthographic/perspective cameras, HDR
emission/specular overflow, every missing supplied bit and unavailable complete
post-color. Native qualification properties stay 0 in every fixture.

Eye production fixtures additionally exercise actual RGB blend factors 1/10 and
separate alpha factors 8/1, alpha 0/.25/.5/1, HDR backgrounds, culling and fixed
ZWrite Off. This qualifies the selected state and reconstruction's final
premultiplied output; candidate-light fixtures do not prove full native Eye lighting.

Eye numeric compute includes production HLSL and an independent scalar reference
over 8,192 cases, including every missing bit, invalid domains and all fog layers.
Zero RGB channels and all-black diffuse/lookup are valid with strictly positive
power exponents. Eight directed cases require exact zero albedo, and isolated
black cases preserve alpha while producing exact black RGB. Negative bases are
rejected; zero-base/zero-exponent behavior remains unqualified and is not repaired
with an epsilon.
Independent DXBC review verified actor-register reuse, the fog/weather sequence,
premultiplication and fixed MRT constants. FXC's large-struct multi-return warning
was isolated through compiler reduction and removed by an internal void/out body
plus a public single-return wrapper, without suppressing warnings or changing
source equations. A sampled passing result alone was not used to dismiss it.

The combined D3D11 run exited 0 with no shader warnings. All 53,248 GPU samples,
75 material integration checks and 17 Editor input checks passed, with zero
Renderer Features. Batch 04 adds these actual-pass results:

| Scope | Result |
| --- | --- |
| Standard/Hair supplied Forward | 45 fixtures, 179,450 compared pixels; maximum absolute difference `4.749298096e-4`, maximum normalized error `0.3391` (limit 1) |
| Material uniform upload | 12 checks, 49,152 pixels, exact |
| Eye lookup/blend/cull/depth | 79 fixtures; 64 native blend cases plus the existing lookup and state controls |
| Eye complete numeric chain | 8,192 samples; maximum absolute difference `1.579523087e-6`, no non-finite values |

The Forward raster tolerance is `0.001 + 0.00003 * abs(reference)` per channel;
it covers interpolation/rasterization and is separate from the compute tolerances.
Both native producer qualification masks remain zero throughout these fixtures.

Reports and logs remain under `D:\ZZZ_unpack\work\material-validation`. Original
shader bytecode/decompiler text, game assets and private research stay outside the
package. Default scene source groups remain unavailable until their actual
producers, spaces, layouts and lifetime are qualified.
