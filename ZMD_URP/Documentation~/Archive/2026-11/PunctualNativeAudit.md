# Native additional-light material consumers

`Runtime/Shaders/EndfieldPunctual.hlsl` and `EndfieldPunctualDiffuse.hlsl` port the selected release-build **resolved-light to material** arithmetic for Default0, Ramp1, Spec2, Rim3 and Fog4. They do not publish an HG light buffer, enumerate lights, bind depth/shadow/cookie resources, adapt Unity light intensity or claim final preview parity. Every routine uses `float` and accepts the original material cut points explicitly.

## Source authority and the twelve Overview lights

The shader authority is the ten `M_actor_endminf_*.pixel.symbols.hlsl` files in `D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/SymbolHLSL/`. Both CPU reports record each file's byte SHA-256. These are the selected female Endministrator release programs, not community substitutes.

The source light/runtime-route DTO is `D:/ZMD_unpack/work/cp_palette_recovery/endmin_overview_lights_dto.json`, SHA-256 `4bab8293e93c4667887860d48273889265093b0e17061fb88f76884f2866ad8a`. It combines the current serialized prefab, current decrypted Lua and the current native `HGAdditionalLightData.GetLightNPRData` producer. It is **not** a sampled live frame or a full final GPU light-buffer dump. Use `lights[].NPR.packedFloat4AtSteadyGroupAlpha1`, not the serialized cached `m_lightNPRData` by itself.

| Source light name | NPR type | Producer float4 at steady Overview group alpha 1 | Native shadow configuration |
| --- | --- | --- | --- |
| FogLight_1 | 4 Fog | `(.91,.491,0,0)` | 0 |
| FogLight_1 (1) | 4 Fog | `(.45,.773,0,0)` | 0 |
| Point Light_overview | 1 Ramp | `(0,0,0,0)` | 0 |
| RimLight_2 | 3 Rim | `(.3,.4,0,0)` | 2 |
| SpecLight_1 | 2 Spec | `(0,.95,1,0)` | 0 |
| SpecLight_3 | 2 Spec | `(.6,.95,1,0)` | 0 |
| SpecLight_1 (1) | 0 Default | `(0,1,0,0)` | 0 |
| SpecLight_1 (2) | 2 Spec | `(0,.95,1,0)` | 0 |
| SpecLight_1 (3) | 0 Default | `(0,0,0,0)` | 0 |
| SpecLight_1 (4) | 0 Default | `(0,0,0,0)` | 0 |
| SpecLight_1 (5) | 0 Default | `(0,0,0,0)` | 0 |
| RimLight_2 (1) | 3 Rim | `(.569,.5,0,0)` | 2 |

This table is prefab identity order. **It does not establish final GPU evaluation order.** Four lamps named `SpecLight` are Default0, so names are not a valid type selector. The two Rim lamps have enabled native shadow configuration; replacing their resolved shadow with 1 is not closure. All twelve source cookie references are null.

`PhaseCharInfo.lua:1632–1670` activates the target page's group and calls `TweenLightGroupAlpha(0,1,duration)`. Overview initialization uses zero seconds and normal page changes use one second. The recovered producer scales both `Light.intensity` and `fogAlpha` by group alpha. Three lights follow `Head_Local` position/rotation, two follow `Bip001` position with a fixed world offset, and seven retain authored rig transforms. The DTO retains the original route, hierarchy, identity, transform/follower formulas and evidence paths. Freezing all twelve authored transforms is not an animated-source reproduction.

### NPR float4 producer contract

The native authority is `D:/ZMD_unpack/work/cp_palette_recovery/environment_decompiled/HGAdditionalLightData_GetLightNPRData.c`, image RVA `0x56c6290`, paired with `HGAdditionalLightData_UpdateLightAdditionalData.c`. The producer fields are:

| NPR type | x | y | z | w |
| --- | --- | --- | --- | --- |
| 0 Default | contrast | autoLimit boolean 0/1 | 0 | 0 |
| 1 Ramp | rampBias | rampShadowDimmer | rampSDFBias | rampSDFDramatic |
| 2 Spec | specMaxRoughness | specRoughnessBias | specMetalOnly boolean 0/1 | 0 |
| 3 Rim | rimWidth | rimAlbedoAlpha | 0 | 0 |
| 4 Fog | fogAlpha | fogFalloffFactor | fogDirectionalFalloff boolean 0/1 | fogRampBias |
| 16 | 0 | 0 | 0 | 0 |

Fog y/z also affect upstream light construction/attenuation; their absence from the final Fog material interpolation is not permission to discard them. The include expects the already resolved source direction and attenuation.

## Resolved-light input and dispatch contract

`EndfieldPunctualLight` has `direction` (surface toward the original resolved light), `color` (original resolved light RGB), `attenuation` (original final volume/range/spot/cookie product), `shadow` (original resolved punctual shadow), `specularMultiplier` (the original per-light record7.z), and `npr` (the producer float4). It intentionally does not accept URP's `Light` as an interchangeable structure. The NPR type itself remains the caller's explicit dispatch identity.

The source material dispatch is active only when `attenuation > 0.00009999999747378752`; equality is inactive. The helper preserves that strict comparison. The caller should skip inactive lights before invoking a half-vector or projected-direction query, as the source does; multiplying by zero afterward is not a substitute for skipping undefined/degenerate query inputs. Parent visibility, character-only and light-type filtering occur before this cut point and remain the caller's responsibility. No result below includes the main light's radiance, CP13.w or final scene exposure.

| Type | Body / Cloth01–04 | Face | Opaque Hair | HairT | Iris / Brow |
| --- | --- | --- | --- | --- | --- |
| Default0 | Resolved main diffuse color + unmasked native punctual specular | Same, independent Default normal and skin contrast factor | Resolved main diffuse + punctual primary-strand specular | Same | Resolved main diffuse; no punctual specular |
| Ramp1 | Native diffuse/shadow interpolation + unmasked native specular | CMM.G / retained main-direction SDF.A gate | Native diffuse/shadow + primary strand | Same | Native diffuse/shadow; no punctual specular |
| Spec2 | Roughness / metallic mask and biased native lobe | Same arithmetic, Face cut points | Primary strand, no Skin/Cloth NPR mask | Same | Zero material contribution |
| Rim3 | View-edge width gate | Camera / CMM.A gate | Offset current-camera depth gate | View-edge width gate | Zero material contribution |
| Fog4 | Ordered interpolation of current accumulated RGB | Same | Same | Same | Same |

Use `alphaPremultiply=1` for selected Body/Face. Cloth, Hair, HairT and Eye-family callers must retain their original premultiply cut point. A specular product has **no** extra alpha-premultiply factor in these original programs; diffuse products do. The helper signatures preserve this asymmetry.

## Default0 and Ramp1

These functions live in `EndfieldPunctualDiffuse.hlsl`, which includes the Spec/Rim/Fog module.

`EndfieldPunctualDefaultAutoLimitScale(castShadow)` evaluates the source `mad(1-castShadow,-.25,.75)`. `EndfieldPunctualDefaultLightColor(light,rawDefaultNoL,castShadow,skinFaceVariant)` evaluates:

```
auto = lerp(1, 1/max(autoLimitScale*max(attenuation*lightRGB),1), npr.y)
k = BodyOrFace ? .5 : .25
contrast = saturate(rawDefaultNoL+.5)*(1-k*npr.x) + k*npr.x
adjustedRGB = contrast * (auto * lightRGB)
```

The source supplies the same resolved **main material diffuse color before radiance** to both sides of Default's diffuse interpolation. Consequently, `EndfieldEvaluatePunctualDefault` does not add another NoL to that diffuse term. `saturatedSpecularNormalLight` still multiplies its specular product. Default0 does not consume punctual shadow. Face's Default `rawDefaultNoL` is taken from a distinct CMM.G-blended normal; its specular NoL uses the normal retained for punctual material lighting instead.

`EndfieldPunctualSkinClothUnmaskedSpecularColor` calls the native lobe with mask=1 and roughnessBias=0; Default/Ramp must not reinterpret npr.y as a Spec2 roughness bias. `EndfieldPunctualHairPrimarySpecularColor` composes the existing primary-strand query/sample without NoL, attenuation or light RGB. Iris/Brow supply zero for this specular color. Both unmasked helpers include the original record7.z specular multiplier.

`EndfieldPunctualRampGate` is `shadow*saturate(max(rawNoL+npr.x,-1))`. `EndfieldEvaluatePunctualRamp` interpolates from `nativeShadowColor*npr.y` to `nativeDiffuseColor`; these two colors already contain native material diffuse energy. Do not apply CP0.z again to the Ramp shadow input. The family Ramp gate replaces NoL on **both diffuse interpolation and specular multiplication**. Radiance is the raw `attenuation*lightRGB`, not Default's contrast/autolimit-modified light RGB.

Face's `EndfieldPunctualFaceRampGate` is distinct. With original `CMM.G` and the retained main-direction `_SDFLightmap.A` sample:

```
dramatic = smooth(saturate((mainDirectionSdfAlpha-npr.w)*-5))
normal = smooth(saturate((npr.z*(1-CMM.G)+clamp(rawNoL+npr.x,-1,1))
                        /(.10000000149+.89999997616*CMM.G)))
gate = max(shadow*normal, dramatic)
```

Here `smooth(t)=t*t*(3-2*t)`. The source **reuses the main-direction SDF sample**; it does not perform a new light-directed SDF lookup for each punctual light. The selected Overview Ramp light's float4 is zero, but that does not make its material contribution identically zero.

## Spec2

For Body/Cloth/Face, `EndfieldPunctualSpecMask` uses `smooth(saturate((roughness-(.05000000074505806+npr.x))*-10))`, multiplied by `lerp(1,metallic>=.5,npr.z)`. Native alpha is `max(roughness²,.0078125)` and is biased toward `.009999999776482582` by npr.y.

`EndfieldPunctualSkinClothLobe` uses `H=normalize(V+L)`, the source specular normal, and the original saturated NoV. For `a=biasedAlpha`, `NH=dot(Nspec,H)`, `d=((NH*a²-NH)*NH+1)²`, the NDF is `d!=a² ? a²/d : 1`. The preserved equality branch is intentional. The lobe is `clamp(NDF*.5/(2*NoV+a+.00009999999747378752)-.00006103515625,0,20)`.

`EndfieldEvaluatePunctualSkinClothSpec` multiplies that lobe by the roughness/metallic mask, the **already resolved main material specular-color/RS cut point**, original record7.z, original attenuation/light RGB and saturated material NoL. It does not sample a new RS based on the punctual half vector. The source computes punctual shadow upstream but **does not consume it on Spec2**. There is no CP13.w multiplier.

Hair/HairT instead call `EndfieldPunctualHairSpecQuery`. The original shifted **primary** tangent and `H=(V+L)*rsqrt(max(dot(V+L,V+L),.00006103515625))` produce `ToH`. `strand=saturate(P.G*exp2(log2(max(sqrt(1-ToH²),.00009999999747378752))*200))`; the RS UV is `(strand,nativeEdgeFade²*(ToH>0))`. The source does not saturate under this sqrt. Upstream native tangent/half-vector domains remain the caller's responsibility.

The primary strand composition is `weatherSpecScale*(.03999999910593033*P.G)*(nativeEdgeFade*(RS.rgb*strand))*AnisotropyIntensity*5*record7.z`, followed by attenuation/light RGB and saturated diffuse-normal NoL. Hair NPR2 ignores the Skin/Cloth max-roughness, bias and metalOnly parameters. It adds no secondary strand lobe and no punctual-shadow multiplier.

## Rim3 and Fog4

`EndfieldPunctualRimDirection` preserves the original double cross and unguarded normalization: `-normalize(cross(cameraBackward,cross(cameraBackward,L)))`. There is no extra normalization of the camera vector or safe fallback for degenerate inputs.

For Body/Cloth and **HairT**, `viewEdge=1-abs(dot(V,Nrim))`; low/high edges are `.80000001192-.60000002384*width` and `.89999997616-.39999997616*width`. `EndfieldPunctualBodyClothRimGate` smooths the saturated interpolation between them. Face first multiplies this narrow gate by `smooth(saturate((abs(cameraForwardXZ)-.89999997616)*9.99999809265))`; it then blends toward `max(cameraGate,dot(cameraBackward,D)<-.009999999776)*CMM.A` with `saturate(width*10-3)`. This is **CMM.A, not CMM.G**.

Only opaque Hair uses `EndfieldPunctualHairRimSampleUV` and `EndfieldPunctualHairRimDepthGate`. The source rotates its **diffuse** normal to view XY, normalizes XY, scales x by screenHeight/screenWidth, offsets screen UV by `direction*width*.006000000052154064`, and clamps against `nativeScreenParams.zw-1` and `2-nativeScreenParams.zw`. Passing the full published screenParams preserves its original z/w float rounding. Replacing these stops by fresh reciprocals is measurably different. The caller must point-clamp sample the original **current-camera** depth and linearize using that producer's ZBufferParams. The gate is `smooth(saturate((sampledLinearEyeDepth-fragmentLinearEyeDepth-.10000000149)*10))`. `fragmentLinearEyeDepth` is the original `1/gl_FragCoord.w` cut point.

`EndfieldEvaluatePunctualRim` composes `attenuation*shadow*familyGate*lightRGB*saturate(dot(Nrim,D))*lerp(.5,nativeDiffuseColor,npr.y)*alphaPremultiply`. Native diffuse color already contains material diffuse energy. The original main radiance and CP13.w are not factors here. Iris/Brow Rim contribution is zero even though their selected programs retain dead intermediate rim arithmetic.

`EndfieldApplyPunctualFog` uses the geometric normal, not a normal map or final snow normal. Its alpha is `attenuation*npr.x*lerp(1,smooth(saturate(dot(Ngeom,L)+.5)),npr.w)`. It evaluates `lerp(currentAccumulatedRGB,lightRGB,alpha)`. This is an **ordered operation on the current overall accumulated color**, not an additive fog-light sum and not a diffuse-only modulation. Main/IBL/material additions and previous punctual lights are already in the input. The original color-adjustment and final exposure stage occurs afterward.

## Representative source cut points

Register labels below refer only to the selected program named in the first column; labels are not portable across programs. Original weather cut points must be retained rather than replacing every normal with one final normal.

| Program | Native punctual light / specular normal | Main diffuse / main specular color before radiance | Additional source inputs |
| --- | --- | --- | --- |
| Body01 | `_2924..2926` / `_468..470` | `_3340..3342` / `_2945..2947` | roughness `_2920`, metallic `_2916`, NoV `_751`; V is `_175..177 * _183`; default contrast factor .5 |
| Cloth01/03 | `_2814..2816` / `_2304..2306` | `_3271..3273` / `_3355..3357` | roughness `_2813`, metallic `_2807`, NoV `_3291`, premultiply `_3378` |
| Face01 | `_2244..2246` / `_1485..1487` | `_2574..2576` / `_1997..1999` | roughness `_1983`, metallic `_1984`, NoV `_2599`; Default normal `_3080..3082`; CMM.G `_516`, CMM.A `_518`; retained SDF.A `_2195` |
| Hair01 | diffuse normal `_3152..3154` | `_3593..3595` / new primary RS query | shifted tangent `_3640..3642`, P.G `_371`, edge fade `_741`, weather scale `_2687`, premultiply `_3905`; current-camera depth Rim |
| HairT01 | diffuse normal `_3210..3212` | `_3993..3995` / new primary RS query | shifted tangent `_4040..4042`, P.G `_437`, edge fade `_809`, weather scale `_2745`, premultiply `_4305`; view-edge width Rim |
| Iris01 | material normal `_617..619`, Fog geometric `_558..560` | `_1257..1259` / zero | premultiply `_1334` |
| Brow01 | material/Fog geometric `_477..479` | `_1024..1026` / zero | premultiply `_1035` |

Cloth01's source Fog is around 1574–1579, Default around 1739–1757, Rim around 1767–1786, Spec mask around 1802–1805, native punctual lobe around 1842–1853 and final per-light composition around 1871–1873. Hair's depth Rim is around 1873–1894 and primary punctual RS query around 1942–1963. HairT's non-depth Rim is around 2180–2203. The validation parses each selected source separately, including Cloth02/04 and both Hair variants; it does not numerically validate one representative and assume the rest.

## Independent verification

All fixtures, interpreters, compiler wrappers and generated binaries remain outside Unity scanning in `D:/ZMD_unpack/work/punctual_port_validation/`. No Unity, Player, Build or GPU process was started for this independent task.

| Evidence | Result and limit |
| --- | --- |
| `validate_punctual.py`, `cpu-algebra.json` | **86,190 scalar assertions PASS**: 512 seeded random fixtures + 104 edge/Overview-DTO fixtures, seed `20261114`, predeclared absolute threshold `1e-10`, maximum error `7.982503547054876e-14`. Fog: 10 selected programs; Skin/Cloth/Face Spec: 6; Hair/HairT Spec: 2; Rim: 8 |
| `validate_punctual_diffuse.py`, `cpu-default-ramp-algebra.json` | **82,650 scalar assertions PASS**: 512 seeded random fixtures + 39 edge/Overview-DTO fixtures, all 10 selected programs, absolute threshold `1e-10`, maximum error `0`. Includes actual Default light-color shaping, unmasked specular cut points, Ramp gates and each original final per-light composition expression |
| Reference method | Interprets actual package HLSL with float32 literals and float64 algebra. Reference recursively evaluates original selected-source scalar assignments at explicitly injected native inputs. Register payload bitcast identities are preserved without inventing per-operation float32 rounding. Default's diffuse operands are also structurally asserted to use the same original main-diffuse register |
| Deliberate mutants | **21 rejected**: additive/reordered Fog; unwanted Spec shadow/CP13.w; reversed metallic mask; invented Hair metal mask/secondary lobe; missing Face CMM.A; reversed Rim direction; missing Rim shadow/depth; lost screenParams rounding; wrong Body Default contrast factor; invented Default diffuse NoL/shadow; missing autoLimit attenuation; wrong Default/Ramp roughness bias; missing Ramp shadow; extra CP0.z on Ramp shadow; wrong Face SDF/CMM channel |
| `run_dxc.py`, `dxc-compile.json` | **DXC PASS**, base module's complete API dynamically reachable, `cs_6_0 -WX -Ges -O3`, empty diagnostics |
| `run_dxc_diffuse.py`, `dxc-default-ramp-compile.json` | **DXC PASS**, Default/Ramp module's complete API dynamically reachable, same options, empty diagnostics |
| GPU expectation JSONs | Eight Spec/Rim/Fog expectation rows + seven Default/Ramp expectation rows. **GPU not run**. Prospective tolerances are fixed before dispatch: float `1e-4`, half integration `1e-3` |
| Base include SHA-256 | `c1647036448bb416ad6ce01221dfd86ab07706f346bd345132fc21a2e4f002d3` |
| Default/Ramp include SHA-256 | `31d013e4529e7c217dd804d0145f4b3cdd20cbf651f6b9bb1f3b691e609cff65` |

These counts are scalar algebra comparisons, not independent GPU/frame tests. They do not establish GPU per-operation float32 behavior, native shader variant compilation, SRP batching, texture filtering, rendered image agreement or a correct runtime binding.

## Integration and renderer-feature boundary

| Item | Material-only implementation status | Remaining evidence / renderer responsibility |
| --- | --- | --- |
| Default0, Ramp1, Spec2, Rim3, Fog4 resolved-light material consumers | Ported as independent pure arithmetic, source-validated | Parent must wire the exact family cut points and type dispatch; no silent generic URP substitute |
| Twelve source lamps, group alpha and five animated followers | Original source-route DTO recovered | Evaluate animated native-space bones and explicit export/preview coordinate adapter; verify resulting frame positions/directions |
| Native light color/intensity/specular producer | Material API preserves distinct RGB and record7.z | Recover and verify final original packing/color conversion; serialized inspector intensity or URP candela conversion is not already this value |
| Volume/range/spot/tube/fog attenuation | Explicit `attenuation` / `direction` cut points | Original native equations and packed buffer producer must close. Fog falloff y/z cannot be dropped |
| Native light enumeration and order | Source uses eight 32-bit masks, tile/z-bin intersection and ascending `firstbitlow` within each mask | Recover matching buffer publication, candidate identity, camera culling and native index order. Source prefab order alone does not close Fog composition |
| Original visibility / character-only / NPR16 gates | Caller boundary | Preserve source character-layer/material-identity filtering and source light-type gates before dispatch |
| Original punctual shadow producer and atlas | Caller boundary; Ramp/Rim accept resolved shadow | HoUrp feature bridge or new producer required. Both Overview Rim lights require real native-compatible shadow results; a constant 1 is incomplete |
| Opaque Hair current-camera offset depth | Query/gate ported, no depth bound | HoUrp current-camera depth identity, lifecycle, projection, point-clamp sample and ZBufferParams compatibility; HairT must retain its non-depth branch |
| Original cookies | No selected Overview lamp has a cookie | General cookie producer remains separate; do not claim generic-light closure beyond these source inputs |
| Main-direction Face SDF / native normals / weather | Original cut points exposed | Retain original SDF sample identity, pre/post-weather normal distinctions and weather spec scale; supplying dry state must be labeled as dry |
| Final scene image | Not accepted by this module | Sequential Unity import/variant/GPU fixture validation, integration image inspection and same-state original-frame comparison remain required |

The independent module deliberately creates no renderer feature or resource binding and does not touch the shared `EndfieldLighting.hlsl`, `EndfieldIlluminationBinding.hlsl`, importer or ShaderGUI. No commit was created by this subtask.
