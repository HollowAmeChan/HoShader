# Supplied MatCap stage — batch 08

`ZZZMatCapStage.hlsl` assembles the verified local MatCap operations into a
value consumer. It is a step toward actual Texture2DArray sampling; this pure
entrypoint declares no texture, sampler, uniform or native table producer.

`ZZZPrepareMatCapStage` selects the four table rows, resolves masks/Hair alpha,
calculates the UV and emits a sample request. A resource-owning caller can then
sample a real array at that UV/layer. `ZZZFinishMatCapStage` accepts the sample
and its explicit availability, checks completion, and blends. The convenience
`ZZZEvaluateMatCapStage` combines those operations for supplied-sample tests.

The four five-row tables are the native refract ST, color tint,
`(layer,colorBurst,alphaBurst,uSpeed)` and
`(vSpeed,blendMode,refractionEnabled,depth)` tables. They use the already verified
reverse M.R decoder's region0..4 directly. They do not map serialized 2D slots
to runtime layers or reinterpret the unresolved legacy packed material fields.

| Reconstruction bit | Supplied group |
| --- | --- |
| 1 | Complete post-overlay color, variant/global gate state, Hair selection, native A and material mask flags |
| 2 | All four numerical tables |
| 4 | View coefficients, selected time and UV inputs |
| 8 | Actual array sample and sampler/resource contract |
| 16 | Hair view/head basis |

Group1 is always required. A default global enable0 is not evidence of a supplied
native off state. Hair additionally requires group16 because effective
transparency remains part of its output. An enabled variant/global block also
requires tables. The source gate `layer < 50` determines whether view/time and
sample groups are needed; layers50/100 explicitly skip sampling and preserve
post-overlay RGB. The inclusive global gate remains `>=.5`.

Prepare defers only the sample availability check so a real resource wrapper can
validate and sample it. Finish intersects provided sample state with the
caller's actual sample-available flag. Missing required groups take precedence
over invalid-domain diagnostics. Native qualification is independent and is
never inferred from supplied values or a successful blend.

Active negative/fractional layers and out-of-range region indices report the
reconstruction's invalid-domain32. This is a supported integral-layer contract,
not a native clamp/floor. A real array wrapper must additionally verify actual
dimensions, depth, mip count and sampler; sampled RGBA alone cannot prove them.
Missing or invalid results return diagnostic RGB and zero derived values.

The three existing source MatCap textures have compatible BC7/sRGB/mip metadata,
but the native array allocation, deduplication, layer assignment and table
packing remain unresolved. The complete supplied post-color map bypass stays
separate from this stage. Overlay's global resource producer also remains
unavailable. See [FeatureResearchBacklog](FeatureResearchBacklog.md) for the
bounded static evidence and the next actual-array validation step.

The complete D3D11 run passed 8,192 new cases (6,390 evaluated, 1,763 missing,
39 invalid), with twelve independent fixed-output sentinels. UV and final
blend maximum absolute errors are both `9.536743164e-7`; conditional masks,
Prepare/Finish state, separate/combined identity, fixed constants and diagnostic
initialization are exact. Tests cover every decoded row, dynamic off branches,
missing-before-invalid precedence and used versus unused nonfinite operands.
Qualification-mask propagation is tested with explicit synthetic masks0/31;
those contract fixtures are not native producer evidence.

All local batches total 69,632 GPU samples. Existing production Forward fixtures,
91 material integration checks and 17 Editor input checks also passed. The
process exited0 with no shader warnings and zero Renderer Features. Actual
Texture2DArray sampling is separately qualified in [batch09](MatCapArrayForward.md).
