# Native punctual packing and attenuation

`Runtime/Shaders/EndfieldPunctualAttenuation.hlsl` implements the current female Endministrator selected programs' raw HG light geometry and attenuation. It is an independent resource-free include. The consumer modules are `EndfieldPunctual.hlsl` and `EndfieldPunctualDiffuse.hlsl`; the new include neither changes their bindings nor substitutes a URP `Light` for the native records.

This is source-algebra closure at the documented cut points, **not** final scene or native light-publisher parity. The current configured source-color producer is now recovered separately in `PunctualColorNativeAudit.md`; the static native ordering/cap algorithm and settled CharInfo camera-mask route are recovered in `PunctualOrderingNativeAudit.md`. Animated follower state, actual native visibility/index arrays, runtime publication cap, cookies and shadows remain separate producer contracts.

## Authority

The ten selected `M_actor_endminf_*.pixel.symbols.hlsl` programs in `D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/SymbolHLSL/` are the consumer authority. Every file's SHA-256 is recorded in `D:/ZMD_unpack/work/punctual_attenuation_validation/cpu-attenuation-algebra.json`.

Native producer authority is current `GameAssembly.dll`, SHA-256 `66da2b09485a86875de1165f16847cb98446c90cd6d42637496db59a20141bdd`:

| Native method / evidence | RVA | Role |
| --- | --- | --- |
| `LightCulling_PrepareCPUData` | `0xc12f5e0` | Writes the six-header/eight-record light buffer |
| `LightPacking_Direction` | `0xc059fb0` | L1 folded direction encoding |
| `LightPacking_Half2x16` | `0xc05a108` | First argument in low half; second in high half |
| `LightExtensions.GetLightFalloff` | `0xc1318ec` | Camera-distance fade applied to published RGB |
| `UnityEngine.Color.op_Multiply(Color,float)` | `0x503d1f0` | Scalar multiply of all RGBA components |
| Color/Vector4 implicit copy | `0x52db0b0` | Identity component copy; no gamma conversion |
| `HGAdditionalLightData.GetLightNPRData` | `0x56c6290` | NPR enum and float4 producer |

Native C evidence is under `D:/ZMD_unpack/work/cp_palette_recovery/environment_decompiled/`; additional exports and direct read-only PE Capstone listings are under `D:/ZMD_unpack/work/punctual_attenuation_validation/native/`. Ghidra was run with `-readOnly -noanalysis`; its log ends with discarded changes. No game, Unity Editor, Player, Build or GPU work was run for this audit.

## Eight-record data contract

For native light index `i`, record `r` is `_LightDataBuffer_raw[6 + 8*i + r]`. Preserve the distinction between numeric float conversion and raw integer bits.

| Record | xyz / xy | w | Conversion |
| --- | --- | --- | --- |
| 0 | Final published RGB | packed type: normal Spot0, normal Point1, shadow-only Spot2, shadow-only Point3 | Type is numeric float; Point is **not** Unity enum 2 |
| 1 | Source-world light position | `1 / range` | Numeric float |
| 2 Spot | Encoded forward in xy; z=`cos(outerAngle*pi/360)` | `1 / (cos(innerAngle*pi/360)-cos(outerAngle*pi/360))` | Numeric float |
| 2 Point | Encoded axis in xy; z=source `length` | Packed point-shadow face slots | Face slots are raw bits; do not float-convert them |
| 3 | x=Spot shadow index or Point face-slot payload; y=volumetric scattering intensity; z=character-only 0/1 | NPR type enum | NPR type is **`asfloat(uintType)`**, read with `asuint` |
| 4 | Native NPR float4 | Fourth NPR component | Numeric parameters |
| 5 | Six OBB inverse-transform components, paired into xyz | OBB flag bit0; override-shadow flag bit1 | Half pairs are raw bits; flags are numeric float |
| 6 | Remaining six OBB components, paired into xyz | source falloff exponent | Half pairs are raw bits |
| 7 | x=OBB falloff threshold; y=soft source radius; z=specular intensity | cookie atlas index | Cookie index is a signed numeric float; negative means no cookie |

The OBB half-pair ordering is row0=`record5.x low/high, record5.y low/high`; row1=`record5.z low/high, record6.x low/high`; row2=`record6.y low/high, record6.z low/high`. The shader multiplies these rows by `float4(surfacePosition-lightPosition,1)` and takes the maximum absolute row result.

Do not repurpose volumetric intensity, soft radius, override-shadow flags or shadow payload as attenuation parameters. Their other native consumers are not implemented by this include.

## Geometry API and exact gates

`EndfieldEncodePunctualAxis(forwardWS)` ports the native L1 encoder. Its input is original `VisibleLight.localToWorldMatrix` column 2, with no negation. `EndfieldDecodePunctualAxis(encoded)` reconstructs the axis using the source `2^-11` Z magnitude floor, then normalizes in the original YZX dot order. The source axis points along the light's authored forward. A Spot surface-to-light vector is compared to **minus** this axis.

`EndfieldResolvePunctualGeometry(raw, positionWS, characterReceiver, resolvedCookie)` returns `direction`, `axis`, `volume`, and `attenuation`. `characterReceiver` is the original material `_CharacterParams12.z`, not an inferred Unity layer. `resolvedCookie` is the original sampled cookie scalar or 1 for a no-cookie light. The source disables cookie sampling for tubes, which the wrapper retains.

The operation order is:

1. If OBB flag bit0 is set, evaluate the half-precision OBB transform. With threshold `t`, `q=(box-(.5+.5*t))/(.5-.5*t)` and `volume=(1-saturate(q))²`.
2. Reject `volume < .0010000000474974513` before any unguarded direction math.
3. Reject packed types outside `[0,4)`, shadow-only values `>=1.5`, NPR16, or `characterReceiver + record3.z < .5`.
4. Decode axis and set Fog effective exponent to `max(2*npr.y,.10000000149011612)`; all other types keep source `record6.w`.
5. Start with `delta=lightPosition-surfacePosition`. For Spot Fog4 with `npr.z>.5`, replace delta with its projection onto the source light axis. This affects **distance and direction**, not just Fog's final alpha.
6. Normalize the projected delta without adding a distance floor. A Point with positive source length takes the original tube endpoint and projected-direction path; the selected twelve source lamps have length -1.
7. For negative effective exponent, use `(1/(d²+1)) * max(1-(d²/range²)²,0)²`. For a tube the source substitutes its tube attenuation for the inverse-square term. For nonnegative exponent use `exp2(exponent*log2(1-min(dot(delta/range,delta/range),1))) * tubeAttenuation`.
8. Spot cone attenuation is `saturate((dot(L,-axis)-cosOuter)*inverseCosineGap)²`; Point cone attenuation is 1. Multiply `volume * (cookie * (spot * distance))` in source order.

The result intentionally retains attenuation below the material dispatch threshold. **The caller must skip `attenuation <= .00009999999747378752` before invoking material half-vector/rim queries**, using the existing `EndfieldPunctualActiveAttenuation` contract. The new wrapper's zero `direction`/`axis` on rejected lights is a sentinel for this skip, not a shading direction.

The source has unguarded normalization for coincident surface/light positions and collinear tube directions. Its exponent branch has no artificial `log2` floor; exponent zero at/outside the range can produce NaN. The port preserves these behaviors. Authoritative native fixtures do not authorize replacing them with generic URP safety behavior.

All math is also exposed as narrow leaf APIs: `EndfieldPunctualOBBRow0/1/2`, `EndfieldPunctualVolumeAttenuation`, `EndfieldPunctualEffectiveFalloff`, `EndfieldPunctualProjectedDelta`, `EndfieldPunctualTubeDirection`, `EndfieldPunctualTubeAttenuation`, `EndfieldPunctualInverseSquareRange`, `EndfieldPunctualExponentRange`, `EndfieldPunctualSpotAttenuation`, and `EndfieldPunctualMaterialEligible`.

## RGB, intensity, and Fog weight

The original punctual producer reads the `VisibleLight` entry's already resolved final RGBA (struct offsets +4 to +16), not `Light.m_Color` directly. Capstone confirms the SSE scalar parameter omitted from Ghidra's C:

- `0xc12fd92`: call `GetLightFalloff`; `0xc12fd97`: copy its result into scalar argument `xmm2`.
- `0xc12fdc9`: multiply `VisibleLight.finalColor` by that fade.
- `0xc12fdd9`: read shared `flickerScale`; `0xc12fdde`: copy to `xmm2`.
- `0xc12fdf1`: multiply again; `0xc12fe0c`: component-preserving float4 copy.

Consequently `EndfieldPunctualPublishRGB(visibleFinalRGB,cameraDistanceFade,flickerScale)` is `(visibleFinalRGB*cameraDistanceFade)*flickerScale`. **This path does not call `Color.linear`.** A `Color.linear` call elsewhere in the same method belongs to a directional/header path and must not be moved onto punctual RGB.

`GetLightFalloff` operates on a squared distance supplied alongside the selected index array. If culling-distance use is enabled and `falloffDistance² < d² < cullingDistance²`, it returns `(cullingDistance²-d²)/(cullingDistance²-falloffDistance²)`. Otherwise, if far-distance-show is enabled and `showDistance² < d² < showFalloffDistance²`, it returns `(d²-showDistance²)/(showFalloffDistance²-showDistance²)`. Otherwise it returns 1. These are strict inequalities; candidate rejection outside these bands is an upstream culling contract, not implied by this fade method.

The original `Light.m_Color` plus intensity to `VisibleLight.finalColor` engine conversion is now recovered in `PunctualColorNativeAudit.md`, with current serialized build flags and original-machine-code pure-function validation. It is `GammaToLinear(serializedColor)*intensity` for the twelve configured source lights in Linear space, and must not be applied again to `VisibleLight.finalColor`. Live active-space state, animated followers and the native runtime publisher/order remain outside that source-static result.

Fog y determines its effective geometric falloff exponent above. Fog x remains the material blend alpha, and Fog w remains its normal-direction blend bias. The producer's page/group-alpha route scales light intensity and Fog x separately; multiplying both by group alpha a second time in the shader is incorrect. Fog consumes the current accumulated total RGB in sequence; its material implementation remains `EndfieldApplyPunctualFog`.

## The twelve authored Overview lamps

Identity authority remains `D:/ZMD_unpack/work/cp_palette_recovery/endmin_overview_lights_dto.json` (SHA-256 `4bab8293e93c4667887860d48273889265093b0e17061fb88f76884f2866ad8a`). Additional original Light fields were cross-checked against `endmin_charinfo_scene.parsed.json`; the derived geometry-only contract is `D:/ZMD_unpack/work/punctual_attenuation_validation/source-light-geometry-contract.json`.

All twelve original records have `m_LinearLightLength=-1`, `m_SoftSourceRadius=0`, `m_CullingBoxFalloffThreshold=.8`, no cookie, no OBB, no shadow-only flag, no culling-distance fade, no far-distance-show fade, no color temperature, and no light animation. Thus their geometry path requires no tube/OBB/cookie approximation. The two Fog lamps replace source falloff -1 with .982 and 1.546 respectively. Other source lamps retain -1. These decimals follow the DTO values; actual publication should retain the source float values.

For integration, publish numeric Spot0/Point1, original transform-derived position and encoded forward, `1/range`, native Spot cone cosines, bitcast NPR enum, native NPR float4, falloff exponent, and specular intensity. Set no-cookie resolved sample to 1. Continue to use original follower transforms on animated source bones. A geometry test's local-space synthetic sample points are validation fixtures, not live follower transforms or a final GPU record dump.

## Light sequence boundary

The pixel shader evaluates eight 32-bit words. Each word intersects tile and Z-bin masks and extracts/clears `firstbitlow` until empty. Therefore accepted lights are visited in ascending **native light-buffer index**, after mask intersection. The tile scale is 1/32 in both screen axes; Z selection uses native `_InvZBinSlice`/`_NumZBinSlice` and native bin offsets. There is no source sort by NPR type or light name in this material loop.

`PrepareCPUData` writes sequential native index `uVar31` from its paired selected index/distance arrays into the buffer. The recovered static route first performs native visibility/distance selection, limits the managed input to 256, sorts by priority descending then camera-distance square ascending, and caps publication by the runtime `punctualLightMaxCount` setting. All twelve authored priorities are zero. The comparator has no identity tie-break. See `PunctualOrderingNativeAudit.md` for original machine-code validation, independent sorting-position versus publication-position fields, native cap boundaries and the settled CharInfo camera mask. The actual live candidate/index arrays, current runtime cap, tie permutation and per-pixel bin masks remain unsampled. Prefab identity order is **not** that index array. Because Fog4 is ordered interpolation, testing or publishing the twelve lamps in prefab order cannot establish original accumulation parity. The include deliberately does not enumerate or reorder lamps.

## Validation and limits

Evidence lives only in `D:/ZMD_unpack/work/punctual_attenuation_validation/`:

| Check | Result |
| --- | --- |
| Actual package HLSL leaf expressions vs selected scalar source expressions | **130,560 scalar assertions PASS** |
| Fixtures per selected program | 512 deterministic random + 12 original light DTO + 20 boundary = 544 |
| Selected programs | All ten Body, Cloth01–04, Face, Hair, HairT, Iris, Brow |
| Maximum absolute difference | `5.551115123125783e-16`, tolerance `1e-10` |
| Mutants | 8/8 rejected: axis floor, Fog exponent/projection, cone square, range quartic, inverse bias, OBB square, tube endpoint |
| DXC | `cs_6_0 -WX -Ges -O3`, all API functions dynamically reachable, PASS, empty diagnostics |
| GPU fixtures prepared | 20 query/leaf expected rows; declared float absolute tolerance `1e-4`, half integration `1e-3` |
| GPU execution / Unity import / Player / Build | **NOT RUN** |

CPU checks interpret float32 literals with float64 algebra; they do not emulate rounding after every GPU operation. The original scalar program, rather than a second copy of the port, supplies the reference direction, range, cone, OBB and attenuation expressions. Native encoder and RGB cut-point formulas are separately checked. The compound wrapper control flow is compiled but not CPU-interpreted; its native branch composition is exercised by the leaf composition test. The separate color audit covers the source-static final-color producer. Shader resources, live frame publication, shadow sampling, binning, native light ordering and final rendered images remain outside these attenuation validation results.
