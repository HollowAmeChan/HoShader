# Installed ShadowCaster local vertex equations

The selected installed ZZZ 3.3.0 Standard and Face ShadowCaster programs have a
short explicit-input geometry chain. This local evaluator does not replace the
existing URP candidate pass, establish a native shadow producer, or add a
Renderer Feature. A real-pass binding requires its own later validation gate.

## Pinned source and exact order

The selected Standard pass00 VS blob0 is DXBC SHA256
`9101eaf258d7813afe9b12788e1c3142722bafc81e5533f91ce007c9a0b475dd`;
Face pass00 VS blob0 is
`03c0567974d46664f34032aae1245beba57e27a6301d052a50af7222d16fcb4b`.
Their selected PS16/PS8 hashes are respectively
`c3d175165f2aa4b656ddfd3c5e05987a6a8cefd8e3522a3e4b98ab2b9b80ccc6`
and `60f132d9ed98b2962d730e13b72d2dc819c175f30109f39e85f46f429744709d`.
Both selected fragments return constant zero to SV_Target0 without texture
sampling or clip. They do not output SV_Depth; this is not zero raster depth.
This is not a statement about uninspected variants or native draw scheduling.

Object-to-world and view-projection each consume coefficient columns in the
source order: y MUL, x MAD, z MAD, translation ADD. Object-to-world consumes
only xyz of each column and positionOS; its unused w values are not operands.
View-projection consumes all four components. The evaluator does not replace
these sequences with a generic matrix multiply or transpose by row naming.

Only `shadowPancaking == 1.0` exactly enables the material offset/bias branch.
Standard multiplies blue by 255, truncates to uint, tests bit128, then computes
`max(bitFloat, shadowZOffsetWholeMesh)`. It first multiplies raw light direction
by shadowZOffset and then MADs the negative offset times this selector into
world position. Face has no blue/whole-mesh selector and instead uses one
MAD of negative shadowZOffset times raw direction plus world position. That
Face MAD must not be split into the Standard MUL-then-MAD chain. Both then MAD
raw direction times shadowBiasX into the result. No normal bias, direction
normalization or punctual-light branch exists in these selected instructions.

From this post-pancake position, compute camera-minus-position, its dot product
and **two square roots**. Multiply raw light direction by that fourth root of
squared distance, then MAD its negative with the native float `.01` into
position. Finally MAD negative perObjectOffsetWS times perObjectCasting into
position, transform by the source VP sequence and set clip z with
`min(clip.w, clip.z)` in the native operand order. There is no tiny clamp or
perspective divide. Zero camera distance and finite zero direction are valid;
clip W may be zero or negative in the pure arithmetic contract.

Qualification is numerical, not bitwise for the sign of equal min/max zero
operands. The source keeps native operand order, but FXC can exchange these
operands during optimization. No extra tie-sign rule is invented for that case.

## Supplied-value and diagnostic contract

The independent groups are control1, object2, direction/camera4, projection8,
per-object16, pancake branch32, Standard blue64 and Standard whole-mesh128.
All-group mask is 255; invalid-domain256 is separate. Base required mask is 31.
Only a provided control with supported family Standard0/Face1 and exact
pancaking1 adds branch32; Standard also adds blue64/whole-mesh128. Branch32
groups material shadowZOffset with global shadowBiasX; an asset value for the
former alone does not close the latter's producer or qualify that group. An
unprovided control cannot establish those conditional dependencies from its
stored values. Required/missing/unqualified masks are computed before missing
input rejection. A supplied input is not a qualified native producer.

The supported reconstruction domain rejects unsupported families, nonfinite
pancaking controls, consumed nonfinite operands and nonfinite derived stages.
This finite-domain guard is reconstruction diagnostic behavior, not a source
fallback branch. Standard blue conversion is checked on the actual rounded
float product `blue*255`: it must be finite and `0 <= product < 2^32`.
Blue is not restricted to the artistic interval 0..1 and no +.5 is inserted.
Blue-zero neighbor probes include subnormal operands. The D3D11 scalar
reference explicitly models signed-zero flushing for that blue multiply's
operands/result; this is not a general bitwise denormal-emulation claim.
Unused object-column w and inactive branch/Face-only-unused values may be
nonfinite. Selector0, direction0 or perObjectCasting0 do not authorize skipping
instructions or active input validation.

Results expose original, post-pancake, distance-shifted and final world
positions, clip position, fourth-root distance and Standard selector, plus
required/missing/unqualified/invalid/completion state. On failure all derived
values remain 0. Independent native qualification never prevents a valid
supplied calculation and is never promoted by its success.

Native shadow draw selection, atlas/cascade layouts, light/camera/offset
production, runtime material overrides, receiver comparison/filtering and
unknown-build capture pixels remain unqualified. The existing candidate
ShadowCaster cutout/bias policy remains separate.

## Batch 13 numerical qualification

Unity 6000.3.15f1 / Direct3D11 passed 8,192 cases through both production
entrypoints: 4,810 evaluated, 3,059 missing and 323 invalid. An independent scalar
instruction model and closed-form conditional mask planner are checked
separately; neither calls production HLSL. All 256 blue codes, 525 conversion
boundary/domain cases, 3,152 conditional-mask cases, 44 qualification cases,
264 active nonfinite cases, 268 unused nonfinite cases and 17 selected-overflow
cases are included. Twenty-seven independently specified binary constant
witnesses are numerically exact, including Face's fused−1 versus Standard's
rounded0 cancellation, matrix order, fourth root, raw direction/whole-mesh,
per-object signed casting and min/clipped z with zero/negative W.

Object transform and pancake/selector outputs, masks/state, failed derived
initialization and return/out equality matched exactly. The maximum
distance-shift/fourth-root error is `9.5367431640625e-7`; the maximum final
position/projection error is `1.9073486328125e-6`. Maximum normalized error is
`0.0116872199` against predeclared `3e-5 + 3e-5*abs(reference)` limits. Equal
min/max signed-zero results are compared numerically; their tie sign bits are
outside this qualification.

The combined suite passed with 86,016 compute samples, 107 existing material
integration checks and 17 Editor input checks, plus all previously qualified
actual Forward fixtures including batch12's 288 records/611,958 pixels. The
Editor exited 0 with no shader diagnostics and zero Renderer Features. The
source Character shader is unchanged by this pure-kernel batch. Local reports
are `D:\ZZZ_unpack\work\material-validation\shadow-caster-geometry-gpu-report.json`
and frozen `qualification-summary-batch13.json` alongside it. The next gate is
an explicitly enabled actual ShadowCaster pass binding and real depth-target
tests; no native producer, draw state or complete scene shadow is qualified here.
