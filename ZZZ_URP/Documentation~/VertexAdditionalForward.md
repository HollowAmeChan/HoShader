# Four-record additional lighting in the production VS

The production Character Forward evaluates the installed local arithmetic from
[VertexAdditionalLighting](VertexAdditionalLighting.md) at each actual vertex
world position. This is an explicit numerical input path, separate from the
native record/count/global-intensity producers. It does not map Unity lights
onto an assumed native record layout or add a Renderer Feature.

## Input and source selection

`_ZZZVertexAdditionalSourceMode` defaults to0. Exact0 preserves the existing
supplied mesh UV5 RGB stream and ignores all new record masks and values.
The strict interval `.5 < sourceMode < 1.5` selects supplied four-record
evaluation. Every other nonzero mode, including `.5`, `1.5`, negative values,
NaN and infinities, fails closed with required/missing/unqualified count bit1;
it cannot fall back to UV5. This accepted interval follows the package's other
explicit-input selection conventions; the inspector exposes enum0/1.

`_ZZZVertexAdditionalProvidedMask` and `_ZZZVertexAdditionalQualifiedMask` own
count1, position2, global intensity4 and record0..3 at8/16/32/64 independently.
`_ZZZVertexAdditionalCount` retains native float count conversion, and
`_ZZZVertexAdditionalGlobalIntensity` is the raw scalar. Four sets of
`_ZZZVertexAdditionalLight{0..3}Position`, `AngularVector`, `DistanceAngular`
and `Color` are raw Vector properties with the row semantics documented in
the formula contract. All six scalar properties and sixteen vectors default
to0. The asset builder does not select this path or claim native availability.

The actual VS supplies `GetVertexPositionInputs(...).positionWS` to the
evaluator. Numerical position provision and its native source-space agreement
remain explicitly represented by bit2. An explicitly supplied count selecting
zero active records requires only count1; default unprovided count0 is missing.
No position/intensity/record bit is silently ORed into the masks.

## Transport and complete consumers

The VS evaluates each active record and ordered RGB sum before rasterization.
It then perspective-interpolates RGB in existing TEXCOORD11.xyz; its .w carries
the required input mask for diagnostics. TEXCOORD6 expands the existing fog
slot to `(fog, missing, unqualified, invalid)`. The old fog value still passes
through a half temporary and a half cast at `MixFog`. No new varying semantic
is allocated, and auxiliary depth/shadow passes do not consume the records.

Complete Standard, Eye and Face consumers read this interpolated RGB. Their
additional-light group bits are respectively16,128,128. Before aggregate
evaluation, missing or invalid upstream state clears that consumer's provided
and qualified bits. Unqualified upstream state clears its qualified bit. These
operations can only tighten the consumer masks: successful record evaluation
does not supply an absent consumer bit or upgrade an old source's provenance.
Mode0 has zero upstream failure state and keeps the prior stream contract.

Actual decisions use the original interpolated nonnegative failure values and
a strict `>0` check, with nonfinite state also failing closed. They do not round
masks, use `.5`, use a success flag's floating equality, or select only one
vertex's state with flat interpolation. A failing vertex blocks pixels where
its interpolation weight is positive; this is not a primitive-wide reduction
at exactly zero-weight edges or a native fallback equation.

`_ZZZVertexAdditionalValueDebug=1` returns requested source mode, rounded
missing mask, rounded unqualified mask and invalid128/0. Rounding is for this
display only. Its first channel intentionally retains a requested nonfinite
mode; it is not a finite validation output for that request. Debug2 returns
interpolated RGB and required mask. Debug0 is normal material evaluation.

## Qualification boundary

Supplied-input production VS transport and complete Forward qualification are
tracked separately from the pure arithmetic batch11 report. Neither qualifies
the game's native count/record selection, buffer packing, object indexing,
source-space agreement, update lifetime, global intensity production, shadow
producers, or unknown-build captured-frame pixel parity. Real installed assets
retain source mode0 and native qualification0 until that evidence exists.

## Batch 12 actual-pass qualification

The combined Unity 6000.3.15f1 / Direct3D11 run passed 288 result records and
611,958 compared pixels:96 records/203,986 pixels for each of Standard, Eye
and Face. The reference evaluates the independent batch11 scalar instruction
model once at each vertex, then models 8-bit viewport snapping and perspective
interpolation using original clip W. The final18 comparisons feed those CPU
vertex results through the already qualified legacy UV5 consumer and compare
the complete material output with source mode1. Their maximum difference is
`7.15255737304688e-7`.

Across all raster/debug results the maximum absolute error is
`4.57763671875e-5`, maximum normalized error `0.0230889563`, within the existing
`5e-4 + 3e-5*abs(reference)` raster tolerance. Integer source/consumer status
and covered zero-weight-edge status are exact. The actual interpolated binary
sentinel uses the same raster tolerance; its pre-interpolation local constants
were independently exact in the batch11 compute test.

Fixtures distinguish PS reevaluation, missing global intensity, wrong record
pairing, angular-vector normalization, changed accumulation order and post-sum
global intensity. They cover float count/mode boundaries, explicit count0
versus default unprovided0, every source missing/qualification bit, unsupported
and nonfinite source modes, unused NaNs and consumed invalid inputs. Invalid
vertex0/1/2 cases each include pixels with `0 < 128*weight < .5`; a separate
aligned shared-edge test checks actually covered pixels with zero failing
vertex weight. Successful source inputs cannot OR an absent consumer bit.

Qualification-propagation-only cases are explicitly synthetic. Normal fixture
native qualification remains0 and is restored0 after those cases. Six scalar/
sixteen vector defaults and all seven saved XiaoZhao color materials' mode0/
new provided0/new qualified0 states were read back without changing them.

The full run still totals77,824 compute samples,107 existing material
integration checks and17 Editor input checks; Feature count is0. The new
raster report is `D:\ZZZ_unpack\work\material-validation\vertex-additional-render-report.json`;
combined frozen evidence is `qualification-summary-batch12.json` alongside it.
The production pass and shader diagnostics passed. These new fixtures disable
URP fog and keep positive clip W without crossing a clip plane; fog-on GPU
behavior and generated clip vertices are not newly qualified by this batch.
