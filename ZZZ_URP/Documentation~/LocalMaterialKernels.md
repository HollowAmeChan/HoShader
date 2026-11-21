# Local material reconstruction — batch 02

Updated 2026-11-21. Viewer interaction work remains paused. This batch continues
the [Standard surface qualification](StandardSurfaceInputs.md) with installed-source
local lighting, overlay, MatCap and Face/Eye operations. Full native lighting,
runtime actor/global producers and captured-frame pixel parity remain incomplete.
No Renderer Feature is implemented.

This is the historical batch 02 scope. Current complete supplied consumers and
the corrected named Face/Eye palette pairing are described by
[Eye Forward](EyeForward.md) and [Face composition](FaceComposition.md).

## Program identities

Evidence lives privately under `D:\ZZZ_unpack\work\render-prep\native-shaders-d3d11-v5`.
The package contains independent implementations and contracts; original assets,
DXBC and decompiler text stay outside the package.

| Installed 3.3.0 program | Blob | DXBC SHA256 |
| --- | --- | --- |
| Standard CharacterToonDeferred PS / MatCap | 3665 | `746cc55f9b3b2d4de72e42d12eaea862d9ba8cc7ea6c6500d1587a76c0ed5a78` |
| Standard PS / MatCap + Hair | 3669 | `0d1eb23e4422e55bd66e52b1a2c373b383740fadde882eb69937d4550f172b82` |
| Face FaceToonDeferred PS | 1500 | `19fb654a71207f0e464e3e24d9b10a3695962feb06f1d88b1918c9c0a0f1cbc5` |
| Face VS | 60 | `b5d50f9126c5ff5ac79f0a47f9eb357cdd60655c373a8950400bff761b23f0dc` |
| Eye CharacterOpaqueEye PS | 480 | `d46cc965e64327043d47073204c13e5ea74f22965c1fad71cb45846148e21634` |
| Eye VS | 0 | `8ee10b98fb593715d31656b69d36f9f20ce145563d4c5de39ee87a83c08135b3` |

The unknown-build ZZMI capture has different shader constant-buffer layouts.
None of these installed offsets may be used as captured offsets.

ShaderProbe v6 additionally exports each state value's property name. Its report
SHA256 is `0e6402fa3dbf1e2d9a36555d8ebfd7c5a756d8529523f7cea4c56634c12af765`;
all 26 program parameter maps are byte-identical to v5. A serialized numeric zero
with a property name is a property reference, not a fixed zero blend/depth/stencil
state. Standard and Face PreZ/blend fields remain distinct from Eye's fixed depth
state and named blend factors.

## Overlay and availability

`ZZZBaseColor.hlsl` implements source RGB tint and optional
`max(tintedDiffuse + overlay - 0.5, 0)`, without an upper clamp. Overlay uses scaled
**raw UV0**, even when Standard diffuse routing selects UV3. The source uses the
diffuse sampler and global mip bias for both inputs. Alpha is independent of this
overlay equation.

`_UseOverlayTex` and `_OverlayTexScale` retain source material values. The texture
consumer `_CharacterOverlayTex` is guarded by `_ZZZOverlayAvailable`, which the
builder explicitly sets to zero. A requested but unavailable input returns the
tinted diagnostic input with `ZZZ_BASE_COLOR_MISSING_OVERLAY`; it does not silently
bind a neutral texture and claim completion. A supplied synthetic texture can test
the consumer, but does not qualify the native texture producer.

## Standard region and light-response kernels

`ZZZStandardLighting.hlsl` contains explicit-input operations, without global
resource declarations:

- Five-region property selection follows the existing reversed M.R region index.
  Slot 0 is the unsuffixed property; slots 1–4 are suffixes 2–5.
- Native vertex blue bit 5 selects zero or COLOR.a as a shading control. This is
  decoded per vertex and then interpolated. Decoding interpolated blue would
  introduce different branches and is not equivalent to the source.
- The corrected N·L and decoded B bias produce `q = 2*bias + correctedNdotL`.
  The diffuse ramp returns seven piecewise linear basis weights, with native
  constants and instruction ordering. It does not use the preview smoothsteps.
- Regional shallow/shadow color adjustment retains the source per-component
  epsilon `6.10351562e-5`, mean factor `.333330005` and distance factor `.437249988`.
- Local specular retains metallic reflectance, roughness, regional range, shape,
  softness, toon factor and model size. Shape exactly `.5` skips mask remapping
  while selecting the alternate specular response, as dictated by two distinct
  source comparisons.

Native light direction is built from actor position, view direction and `_Color.a`.
Scene palettes, actor values, shadows and ambient terms are not interchangeable
with ordinary URP inputs. `_ZZZLightingDebug` exercises the recovered kernels with
an explicitly controlled URP light; default light response remains the labelled
candidate until native composition and input producers are qualified.

| Debug | Controlled output |
| --- | --- |
| 1 | q remapped for display |
| 2 / 3 / 4 | W0–2 / W3–5 / W6 |
| 5 / 6 | Selected native shallow / shadow RGB, before distance and scene composition |
| 7 / 8 | Local specular RGB / metallic reflectance |
| 9 | Missing-overlay bit in red |

The exact source has unguarded singularities at ramp smoothness `2/3`, zero
half-vector length and certain signed color means. Tests state their finite domain;
the implementation does not invent guards that change the recovered equations.

## MatCap

`ZZZMatCap.hlsl` recovers native gate, emission/MatCap mask split, view-normal UV,
optional UV0 refraction, time offset, Hair view-dependent transparency and three
blend operations. It preserves strict `.5`/`1.5` blend boundaries and the mask
discontinuity just above `.2`. No array, sampler or table producer is installed.

Native tables use five records each for refraction ST, tint, layer/color-burst/
alpha-burst/U-speed, and V-speed/blend/refraction/depth. Sampling requires global
enable >= `.5` and layer < `50`. All four selected Standard materials serialize
the array as null and all author-facing layer IDs as `100`, despite some non-null
2D MatCap bindings. That does not establish runtime array order or layer IDs.
The old 2D preview multiplier remains disabled. The local blend can be tested with
a supplied sample without qualifying array construction.

## Face and Eye

`ZZZFaceEyeSurface.hlsl` contains per-vertex blue-bit/three-region decoding, signed
lightmap UV/fallback selection, strict selected-G interval `.4 < G < .95`, Face
nose selector and normalized geometric normals. Selected Face/Eye fragments do
not flip normals on backfaces. Signed light angle, actor/head matrices and the
final Face light response remain explicit unqualified inputs.

**Eye LUT is consumed by the vertex shader.** Eye VS t1 is `_EyeColorMap`:
`code = uint(255*COLOR.r)`, coordinates `(code & 15, 15 - (code >> 4))`, integer
Load at mip 0, RGB multiplied by 2, alpha unchanged. The decoded value is
interpolated before the PS multiplies post-overlay RGB and original MainTex alpha.
There is no `+.5` or saturation in red quantization. The PS texture list alone
cannot establish that this lookup is inactive.

The exact Eye material enables this production vertex consumer using the native
linear 16x16 RGBA32 payload. `_Color.a` remains a lighting parameter and does not
multiply MainTex alpha. The selected Eye pass emits premultiplied final RGB. Its
named factors resolve to RGB source/destination `1/10` and separate alpha `8/1`;
ZWrite is fixed off and Cull fixed back in that pass, even though the material
also saves `_ZWrite=1`. These pass-specific facts do not qualify remaining Eye
lighting or final deferred compositing.

The selected Eye subshader contains its color pass and RTX metadata, without the
common shader's ShadowCaster/DepthOnly/DepthNormals passes. The builder disables
those three candidate auxiliary passes specifically on Eye, so a later URP depth
prepass does not silently introduce an extra Eye depth writer.

FBX import did not retain all native color values. The builder restores Body 2
and Face colors from the original mesh JSON using matched triangle identity and
per-corner position/UV keys. This disambiguates seven Face vertex-key collisions
with distinct colors. Conflicts fail the build. Uploaded RGBA values, Eye red
codes and rounded blue fields are checked, with source hashes in the Editor
report. Geometry, skinning and animation streams are preserved.

## Verification and remaining work

`ValidateMaterials.ps1` stages the fixed local inputs and checks fresh reports for
each batch. Compute tests include production HLSL and compare against independent
scalar references. Production raster fixtures cover overlay routing, vertex Eye
LUT loading/interpolation and the existing four-pass normal/cutout baseline.
Results are stored under `D:\ZZZ_unpack\work\material-validation`; only completed
passing runs qualify a batch.

The final combined D3D11 run exited 0, with zero Renderer Features:

| Check | Cases / outputs | Maximum absolute difference |
| --- | --- | --- |
| Overlay and availability | 4,096 | `4.768371582e-7` |
| Standard local light kernels | 8,192 | ramp `2.145767212e-6`; specular response `3.051757813e-5`; HDR RGB `1.525878906e-5` |
| MatCap local operations | 4,096 | UV `1.907348633e-6`; blend `2.384185791e-7` |
| Face/Eye local operations | 4,096 | geometric normal `2.384185791e-7`; lookup/channel/bit results exact |
| Eye production vertex LUT | 7 fixtures, 485,884 pixels, 1,024 quantization inputs | `1.692771912e-5` |
| Production overlay/region/ramp | 185 fixtures, 497,536 pixels | `2.384185791e-7` |

The existing Standard surface baseline still passes 4,096 cases. Its integration
now passes 66 checks and writes 22 images, including the nine controlled local
kernel views. The six production normal fixtures, 56 cutout fixtures and eight
depth controls also pass. These counts represent separate scopes, not full native
lighting acceptance.

Near the ramp's native singularity, preserving MUL, ADD and MAD boundaries matters.
The qualified HLSL uses precise intermediates and explicit MAD; the independent
scalar reference models native MAD rounding. This fixed an initial discrepancy
without increasing the error limit. Raster references also account for ShaderLab
Color properties being uploaded in the linear domain; Eye additionally has a white
tint control, rather than attributing color-space differences to lookup decoding.

Body 2 restores 29,879 color components over 9,557 referenced imported vertices;
Face restores 9,193 components over 3,659 vertices. Triangle/corner assignments
have zero conflicts, uploaded RGBA is exact, and Eye lookup-code mismatches are
zero. Source JSON/FBX hashes and these counts are in `unity-editor-report.json`.

Remaining material work includes full Standard palette/shadow/light composition,
native albedo transforms, Face light response and vertex angle production, full
Eye lighting, Hair pass state and ordinary outline math. External shadow atlases,
actor data, shared stencil and MRT resolve stay in
[DeferredFeatureContract.md](DeferredFeatureContract.md). A pure kernel test does
not make its external producer available or prove full-frame parity.
