# Native Cloth environment reflection cut points

`Runtime/Shaders/EndfieldEnvironment.hlsl` independently ports the selected release-build Cloth environment-reflection arithmetic. This is a source-derived module, not a claim that the original cubemap is bound or that the preview image has reached parity. It adds no texture resource, sampler, renderer feature, URP reflection fallback or exposure state.

## Selected-program inventory

The authority is the ten selected programs in `D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/SymbolHLSL/`. `D:/ZMD_unpack/work/environment_port_validation/cpu-algebra.json` records the byte SHA-256, TextureCube declaration count and `_CharMaxCubemap.SampleLevel` count of every file.

| Selected family | TextureCube declaration / sample | Environment port decision |
| --- | --- | --- |
| Cloth01/02/03/04 | One `_CharMaxCubemap` declaration and one `SampleLevel` each | Port the recovered query and reflection contribution |
| Body, Face, Hair, HairT, Iris, Brow | Zero TextureCube declarations and zero `_CharMaxCubemap` samples | Do not invent a generic URP environment-reflection term |

| Program | Rational BRDF / reflection | Cube query / energy factor | Final environment accumulation |
| --- | --- | --- | --- |
| Cloth01/03 | 1233–1248 | 1274–1276 | 1291–1293 |
| Cloth02 | 1543–1558 | 1584–1586 | 1601–1603 |
| Cloth04 | 1237–1252 | 1278–1280 | 1295–1297 |

Line references name the `.pixel.symbols.hlsl` files above, not a community fix or a different game build. All four selected programs use the same effective-F0 construction. Cloth02's longer program contains transparent/shadow-path differences, not a different environment F0 construction.

## API and caller contract

The include imports `EndfieldIllumination.hlsl` for the exact CP, resolved-environment and family-gate structs. All arithmetic uses `float`.

| API | Contract |
| --- | --- |
| `EndfieldClothEnvironmentQuery(Nenv,V,r,CP16.xy)` | Returns `direction`, `mip`. `V` points toward the camera. `CP16.xy` is already `(sinYaw,cosYaw)`, not degrees/radians. `Nenv` and `r` are the original environment cut points, with no additional normalization or roughness scaling |
| `EndfieldEvaluateEnvironmentBrdf(saturate(dot(Nenv,V)),r)` | Returns rational-fit `scale=A`, `bias=B`, `energy=A+B`. The fit keeps the source's exact float constants/bit patterns and unguarded denominators |
| `EndfieldClothEnvironmentReflectance(effectiveEnvironmentF0,brdf)` | Applies the original multiscatter correction. Effective IBL F0 differs from the direct-specular F0×RS cut point |
| `EndfieldClothEnvironmentOuterFactor(cp,environment,gates,castShadow)` | Computes the distinct ambient/reflection gate. It must not be replaced by `illumination.specularRadiance` |
| `EndfieldEvaluateClothEnvironment(cp,environment,gates,castShadow,Nenv,V,r,effectiveF0,rawCubeRGB)` | Returns the environment-only RGB contribution before final exposure. The caller separately obtains the query, samples the original cube with the original linear-clamp semantics, and passes its raw RGB |

`Nenv` is the upstream normal used by the source reflection query and `NoV`; it is retained before a later snow shading-normal modification. In the dry selected path it is the mapped normal. `r` is the source weather-interpolated environment roughness (`lerp(_2813,_2303,_2307)` in Cloth01), so no extra material roughness multiplier or generic perceptual-roughness remapping is justified. Weather producer/texture identity remains outside this isolated module.

The effective F0 cut point in all four is `lerp(F0,F0*RSsample,SpecRampIridescentMode)`. Direct specular instead consumes F0×RS. `F0=lerp(.03999999910593033*Packed.G,rawAlbedo,Packed.R)`, where raw albedo is `BaseMap.rgb*BaseColor.rgb` before diffuse energy or diffuse tint. The four source DTO materials all publish `_SpecRampIridescentMode=0`, so current dry-preview environment F0 reduces to F0 without an RS multiplier. The source RS UV is `(lerp(NDF*(alpha²+.0001),NoV²,mode),roughness*(1-metallic))` when generalizing beyond these source values. The module takes the resolved F0 explicitly and does not silently alter preceding material calculations.

The selected material keyword lists contain no clear-coat variant and the four selected pixel programs have no `_ClearCoat*` consumer; adding the package's optional artistic clear-coat lobe is not part of this source-matched path. The DTO/keywords authority is `work/dto_replay/unity_material_inputs.json` and `work/shader_inline_recovery_v1/materials_keywords.json` under the same release-build directory. A preview that supplies the dry cut points must explicitly label weather state zero until the original dynamic rain/snow producer is integrated.

## Preserved equations

For `R=reflect(-V,Nenv)`, the sample direction is `(R.z*CP16.x+R.x*CP16.y, R.y, R.z*CP16.y-R.x*CP16.x)`. No additional rotation inversion or CP16 normalization occurs. The mip is `log2(max(r,.0010000000474974513))*1.2000000476837158+5`. **Do not clamp this mip in HLSL**; the original query delegates resource-range handling to the cube sampler.

The two rational polynomials are copied from the selected source, including eight `asfloat(uint)` coefficients. With their outputs `A` and `B`, `E=A+B`, the reflection factor is `(1+effectiveF0*((1-E)/E))*(effectiveF0*A+B)`. No additional saturation, Schlick substitute, Unity BRDF lookup or denominator floor is present at this cut point.

Let `g=lerp(gates.fallback,gates.direct,castShadow)`. The environment-only scalar is `lerp(CP0.z,1,g)*clamp(environment.intensity,.5,1.5)*CP0.w`. The RGB contribution is `rawCubeRGB*reflectance*scalar*environment.shadowTint`. That tint is the resolved original shadow tint (CustomTint uses CP2.rgb), **before direct-gate whitening**. It is not the already whitened ambient tint.

This contribution does not multiply main radiance, `CP13.w`, `CP0.y` or the direct-specular `(g*.5+.5)` factor. The selected cube alpha is unused and there is no additional HDR decode in this selected sampling/accumulation section. Final `ExposureWithMiscParams.y` applies once after the overall color accumulation, not within this environment contribution.

## Independent verification

All validation sources and generated binaries live outside Unity scanning under `D:/ZMD_unpack/work/environment_port_validation/`.

| Evidence | Result |
| --- | --- |
| `validate_environment.py`, `cpu-algebra.json` | **29,848 scalar assertions PASS**: 512 seeded random inputs plus 21 grazing/backface/roughness-edge inputs per each of four original Cloth programs. Seed `20261114`, absolute threshold fixed at `1e-10`, maximum error `0`. This counts scalar comparisons, not independent GPU tests |
| Reference method | Interprets the actual package HLSL functions with float32 literals and float64 algebra. Reference recursively evaluates original source scalar assignments, original `SampleLevel` direction/mip expressions, and the original final `mad`'s isolated environment product. UInt bitcasts are decoded before float-literal handling to avoid rounding their bit patterns |
| Six deliberate mutants | All rejected: yaw handedness difference `.1273473641`; explicit mip clamp `6.9589415346`; direct-specular half-gate contamination `.2022982977`; CP0.y instead of w `.3959099159`; unwanted CP13.w `.7040908596`; omitted multiscatter correction `.0009853068`. Only temporary interpreter copies are mutated |
| `compile_environment.hlsl`, `run_dxc.py`, `dxc-compile.json` | **DXC PASS**, all five public APIs dynamically reachable; `cs_6_0`, `-WX -Ges -O3`, empty diagnostics. DXC DLL `1.9(4988-4efa3dc8)`, compiler commit `4efa3dc84` |
| `gpu-fixture-expectations.json` | Seven original-source expectation rows. GPU **not run** by this work. Prospective tolerances are fixed before dispatch: float `1e-4`, half integration `1e-3` |
| Include SHA-256 | `05937100e4a1b3f9a4e3f373f0ac5764e757a2f056a19694e7d74a90fd26c51b` |

CPU algebra does not reproduce per-operation GPU float32 rounding, cube filtering, mip selection precision, compression/import state, texture resource identity, a native Unity shader variant, or same-frame game-image parity. DXC success is a standalone compile check and does not replace the parent's sequential Unity/GPU integration validation.

## Remaining acceptance boundaries

The independent raw-resource recovery now records `T_hdri_reflection_char_01`, CAB `CAB-4616e0962ecbba74212bec5736d752e9`, PathID `-8084913603968714749`, linear BC6H 128², six faces × eight authored mips, 131,232 bytes; payload SHA-256 `898FF663C8D447456666612E55697F7AECDE13C03B19B74F9DF5B73735E2C9DF`. Its authority is `D:/ZMD_unpack/work/cp_palette_recovery/charmax_cubemap/cubemap_payloads.json`, including face/mip byte offsets and hashes. That resource recovery is separate from this arithmetic check: native import/reload, sampler behavior and actual scene/profile binding still require their own evidence. A generic skybox, reflection probe, reconstructed studio cube or nearest available environment is not evidence of that resource identity. No synthetic cube is created by this module.

Palette identity, iridescence producer closure, weather state, additional lights, auto/Face rims, post exposure, final composition and image comparison remain separate acceptance items. No Unity, Player, Build or GPU process was started for this isolated implementation or audit, and no commit was created.
