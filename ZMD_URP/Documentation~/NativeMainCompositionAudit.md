# Native main-color composition audit

Updated 2026-11-14. This audit identifies a material-stage operation omitted by the earlier independently expressed forward path. It is separate from LUT grading and does not establish final game-image parity.

## Selected original program evidence

Evidence is in the local build `20261016_66da2b09/work/shader_inline_recovery_v1/`. Original programs and decompiled text remain outside the distributable UPM. Line numbers below refer to the current `SymbolHLSL/*.pixel.symbols.hlsl` files.

| Program | Original pixel DXBC SHA-256 | Main-color operation / accumulation evidence |
| --- | --- | --- |
| `M_actor_endminf_body_01` | `08D1D1A9D4DA95D1212BFA1C076C801DBF24CEE45964A03E63F4DE92F81F117A` | 1222–1223: main RGB luminance and bounded excess; 1243: squared-excess multiplier; 1280–1282: transformed main RGB plus independent secondary/default rim, before punctual iteration |
| `M_actor_endminf_cloth_01` | `9F3E5A0EF3E820E863D2C0571CD8B6FACC3E02C3433C4EE15364C0058DA33EC2` | 1212–1213: main RGB luminance and bounded excess; 1249–1250: squared-excess multiplier; 1291–1293: cubemap plus transformed main RGB plus independent secondary/default rim |
| `M_actor_endminf_face_01` | `DD03B00088D5F4A8F0165D6BE61AA1C2A0B2E6AA8A4196072B0EC0F150EEBDF0` | 1027–1031: main RGB including authored Highlight, luminance and excess; 1050–1051: multiplier; 1089–1091: transformed main RGB plus independent CP8/CP14 terms |

Let `C` be the already lit main diffuse plus main specular, including Face Highlight. The source operation is:

```text
Y = dot(C, (0.2126729041337967, 0.7151522040367126, 0.07217500358819962))
e = clamp(Y - 0.5, 0, 0.5)
S(C) = Y + (1 + e*e) * (C - Y)
```

There is no RGB clamp, no display conversion and no extra exposure inside this operation. It leaves luminance unchanged and expands chroma only above scene-linear luminance 0.5, up to a multiplier of 1.25. Exposure is applied at the later original material output stage. This is not the optional VFX color-adjustment block.

## Implemented scope and order

`EndfieldNativeMainComposition.hlsl` independently expresses this scalar/vector operation. The current `EndfieldLighting.hlsl` native gate covers Body, Cloth, Face, Hair/HairT and Iris/Brow (`_MaterialType<4.5`); those families do not all have the same validation coverage. It freezes `S(mainDiffuse+mainAuthored)-(mainDiffuse+mainAuthored)` before optional URP additional-light adapters, then adds the separate `postMainAdditive`. Existing diffuse/specular diagnostic cut points remain untransformed. The current caller structure is:

| Family | Main input transformed by S | Separate additions after S |
| --- | --- | --- |
| Body/Cloth | Lit native main diffuse and main specular | Cloth cubemap, CP8 secondary/AutoRim and CustomTint default rim |
| Face | Lit native main diffuse/specular including authored Face Highlight | Independent CP8/CP14 terms |
| Dry Hair/HairT | Line-modulated lit diffuse × `P`, plus native two-lobe specular × CP13.w × native specular radiance | CP8 and family-specific default rim |
| Iris | Lit diffuse × `P`, plus authored MatCap × native specular radiance | Default rim and CP13.xyz authored Eye additive × `P` |
| Brow | Lit diffuse × `P`; no source MatCap/CP13 main additive | Default rim |

`P=lerp(1,baseAlpha,_NativeAlphaPremultiply)`. Hair's diffuse alone receives P; native strand specular remains outside it. Iris MatCap stays inside S, while `EndfieldIlluminationEyeAdditive` is placed in `postMainAdditive`. This preserves main composition → independent additive/rim/cubemap → native punctual accumulation → later exposure/fog. Generic emission, geometric rim, URP extra lights and external GI/rim remain explicit adapters, not original consumer parity claims. Selected Cloth04's emission follows the operation with its own alpha-premultiply factor; selected nonzero combinations are covered by the later Cloth01/Cloth04 complete-PS matrices below, not by the historical Body-only matrix.

Source main-composition cuts for the additional families are Hair lines 1354–1358/1385–1386/1418–1420, HairT 1657–1661/1682–1683/1715–1717, Iris 817–821/825–826/855–857 and Brow 767–771/779–780/805–807 in `ExactSymbolHLSL`. The source-normal and reference-frame inputs are separate required contracts. Hair now retains raw interpolated tangent length for its lobe frame; Iris/Brow native planar light dots raw palette columns, normalizes with the source FLT_MIN guard, then reprojects X/Z, without substituting an inverse transform or a local-Y epsilon.

`WholeHairDxbcParityAudit.md` records a selected opaque dry Hair47 complete-PS result and its two retained failure stages. `WholeIrisDxbcParityAudit.md` records Iris20, the separate corrected EyeFrame8 snapshot and later CP13 ordering negative. Implementing the family gate is not equivalent to proving complete HairT/Brow PS, Auto IV, weather, live vertex/skinning producers or the final animated preview scene.

## Family-specific CustomTint default rim

The selected non-Face programs contain a default/environment rim independent of CP8 AutoRim. It uses the native normal/view, world-horizontal main-light direction and color, CP12.x, and (only for Auto IV mode) original probe-direction irradiance and its luminance direction. Body/Cloth/Hair additionally use the source material-AO/screen-G minimum; Iris/Brow have no such minimum. This CustomTint term does not require a new depth producer. Face uses its separate CP14 rim.

The original CustomTint branch explicitly assigns IV-active to zero, probe RGB to `(1,1,1)`, and its luminance direction to zero: Body lines 669–680 (`_726`, `_736/738/740`, `_742/744/746`) and Cloth01 lines 662–673 (`_700`, `_708/710/712`, `_714/716/718`). The later normalization `probeRGB/max(maxRGB(probeRGB)*.5,1)` therefore remains exactly white. These are original branch constants, not a white fallback for missing Auto IV data.

`EndfieldNativeCustomTintDefaultRim` implements this resource-free branch and is called for the current non-Face families only when `CP1.y>=.5`. It adds to `postMainAdditive`, after main composition and before punctual accumulation. The reused equation requires different source cut-point arguments:

| Family | Diffuse color input | Normal input | AO / G input |
| --- | --- | --- | --- |
| Body/Cloth | Raw native material diffuse color | Native material normal | Material AO / screen G |
| Hair/HairT | Source dry `.96*albedo` | Split **diffuse** normal, distinct from HN.BA specular normal | P.B / opaque G or resolved HairT role G |
| Iris | Raw `.96*(1-metallic)*baseRGB`, before Eye highlight/scattering tint | Reconstructed Iris lighting normal | 1 / 1 |
| Brow | Raw `.96*(1-metallic)*baseRGB` | Source facing-scaled normalized geometric normal | 1 / 1 |

The default rim is not multiplied by material P. Iris/Brow use their separate world-horizontal light here, not the palette-planar ramp-light result. The generic expression below uses `C=castShadow`, `N=materialNormal`, `V=view`, and `Lh=normalize((L.x,2^-14,L.z))`; Eye's AO/G arguments make that minimum exactly one:

```text
q = dot(Lh,N)
shape = saturate(C*(.5+q-.5*q*q))
cameraLight = saturate(-dot(Lh.xz,normalize(cameraBackward.xz)))
wrap = (1-CP12.x)*(cameraLight*C+1-C)
viewGate = smooth(saturate((.3999999761581421-abs(dot(V,N)))*5.000000476837158))
darkGate = smooth(saturate((luma(nativeDiffuseColor)-.10000000149011612)*-16.66666603088379))*C+1-C
tint = (mainLightColor*mainLightIntensity-1)*C+1
rim = darkGate*min(materialAO,screenG)*viewGate*wrap*shape*tint*max(nativeDiffuseColor,.15000000596046448)
```

`smooth(t)=t*t*(3-2*t)`. The helper preserves source constants, horizontal normalization, dot products and multiplication order; it introduces no main-specular F0, CP8, CP13, cubemap, depth or inferred palette input. Source cut points are Body lines 1245–1263/1280–1282, Cloth01 1257–1269/1291–1293, Hair 1382–1401/1418–1420, HairT 1677–1699/1715–1717, Iris 822–838/855–857 and Brow 772–792/805–807.

The default rim contains an exact factor `1-CP12.x`. The current recovered source-static female Endministrator Overview input has `CP12.x=1`; therefore this term is zero in that explicit profile. The general Auto IV consumer remains incomplete: the current interface retains resolved tint/intensity, not the original directional irradiance and luminance-direction cut points required by this term. Substituting tint for those inputs would be unsupported, so no Auto IV default-rim output is manufactured.

## Validation boundary

Static call-site and source-order inspection is complete. The historical 2026-11-14 strict comparison passes 40 controlled cases of the unchanged complete original Body PS versus the production `ForwardLit` pass, with maximum absolute RGBA error `2.384185791015625e-7`. Every case passes independent facing calibration and synchronous compilation before its single formal color draw. The matrix includes source-GPU-calibrated neighbors of luminance 0.5 and 1.0; all six required GPU negative controls that omit the main-color operation are rejected. `WholeBodyDxbcParityAudit.md` retains that report/manifest, every observation, resource/raw-output read-back, tolerance and historical production snapshot.

The historical six CustomTint default-rim cases form three nonzero enabled/disabled pairs whose luminance is below 0.5. Their original limitation is preserved: that matrix alone cannot reject a post-main reorder across active S. A later seven-case comparison closes this specific gap: `NativeBodyReplayChecks/20261114T083450742Z/native-body-replay-checks.json`, SHA-256 `79CF41A02446867A394FD5DBB55288C4449F2C6559EE8F58031D44E465861F0F`, passes all seven Body rows with maximum absolute RGBA error `5.960464477539063e-8`. It uses the frozen original-output contract `body-ordering-negatives-20261114/body-ordering-consumer-negative-fixtures.json`, SHA-256 `392FD0DBE7B5E0133E6045CFC3C5CE075769338F3A891427F255DEB6C9C1D419`, whose original fields are independently checked against the source manifest and strict original audit. A temporary production clone that incorrectly evaluates `S(main+post)` is actually GPU-rendered and rejected by error `0.028101682662963867` in the active-S/nonzero-default-rim case. Two clones using tinted rather than raw base alpha for AO are actually rejected by `1.6871092319488525` and `0.6212079524993896`; all five required omitted-S controls are also rejected. Original expected outputs and fixed tolerances are unchanged. The Body audit records the separate seven-case evidence, exact mutation cut points, source snapshot and independent CPU read-back of 56 CB bindings, 105 texture bindings, 21 typed buffers, 14 raw targets and 29 existing production EXRs. The earlier CPU wrong-order projection is kept separate from the observed GPU control.

Selected Face full-PS comparisons are now recorded independently in `WholeFaceDxbcParityAudit.md`: Face20 report `NativeMaterialReplayChecks/20261114T082554477Z/native-material-replay-checks.json`, SHA-256 `E3F32ACFF103F4776DBF2F2A04484C9F099B9B9751E66CC5AB2DF44AE2069EFD`, passes 20/20 with maximum absolute RGBA error `1.1920928955078125e-7`; Face16 nonconstant-ramp/emotion report `NativeMaterialReplayChecks/20261114T083042450Z/native-material-replay-checks.json`, SHA-256 `35E8B42A3716E5EDA163A34EE04786FC110CE36C351BACFA10E19CBC49123BF3`, passes 16/16 with maximum error `8.940696716308594e-8`. Face20 rejects its one required omitted-S GPU control by `0.21778011322021484`. The separate audit preserves Face20's first three failures, ColorProbe-v2's raw color-transport boundary, and Face16's first 15/16 result and reference-frame fixture correction; every original expected/input/report/raw identity is unchanged. Face16's 12 original sampler controls and two nonconstant resources extend only the explicitly exercised addressing contract; they do not establish all Face texture/interpolation behavior.

Selected Hair and Iris full-PS evidence is now independently documented. `WholeHairDxbcParityAudit.md` records the final Hair47 `NativeMaterialReplayChecks/20261114T090329527Z/native-material-replay-checks.json`, SHA `3632014E51F63E5DE63A6C323671C15FEE61BF3CAF7E7F6A2C3BA363CCB58938`, 47/47 with maximum absolute error `1.1920928955078125e-7`, a rejected omitted-S error `0.046566009521484375`, 188 raw-varying observations and 38 actual unmodified-vertex controls. It retains the initial all-row wrong-screen-slot failures and subsequent five raw-tangent failures. Its dim default-rim pair does not independently reject Hair post-main reordering.

`WholeIrisDxbcParityAudit.md` retains first Iris20 and corrected EyeFrame8 snapshots and the later IrisOrdering20 run `NativeMaterialReplayChecks/20261114T090823787Z/native-material-replay-checks.json`, SHA `2205B530D5CD98B6474529AE5955678046C6B6047F5A6DC44FE9356E80DF2A8E`. The later 20/20 regression has maximum absolute error `4.76837158203125e-7`; a real one-draw `S(main+post)` mutant is rejected in `cp13-post-main` by `0.03397965431213379`. Its derived contract adds only a required-negative flag to unchanged original rows/expected values. EyeFrame8's six initial frame-composition failures and 8/8 corrected result remain separate; Iris20's four default-input actual vertex controls do not establish the nonidentity-frame vertex producer. CP12.x=1 disables default rim in all these Iris rows.

A dim fixture alone cannot validate composition: the earlier original controlled output `(0.36415586, 0.48572603, 0.69198084)` has luminance approximately `0.4747578448`, below activation. The selected Body ordering controls close their named CustomTint/default-rim and raw-AO gaps, not every possible post-main term or family. These controlled results do not establish original-model interpolation, live reference-frame/skinning producers, Auto IV, every Body/Face/Hair/Iris variant, remaining material families, or final game/preview-scene parity.

The original Body RT1 is motion-vector/auxiliary output: X/Y encode current-minus-previous projected motion, Z is 1 and W selects a weather classification. Its value `(0.5,0.5,1,0.4)` does not prove a surface normal or raster facing. Facing must be independently calibrated in direct-DXBC comparisons.

## Later same-snapshot family closure

The later selected Brow20, HairT20, Cloth01 24 and Cloth04 Emission10 matrices are recorded in their separate WholeBrow/WholeHairT/WholeCloth audits and the combined `WholePsSnapshotAudit.md`. The same-snapshot regression passes83 original-production-vertex rows and149 raw-varying-adapter rows. Cloth01 exposed and corrected main diffuse premultiplication only; its main specular remains outside that factor. Cloth04 exposed and corrected post-S emission premultiplication and Repeat addressing. Two independently calibrated HDR emission controls reject omitted-S mutants by `.04480975866317749`; final-color luminance is not used to infer whether the pre-emission main S was active. This extends the historical results above without changing their source snapshots or rewriting failed evidence. Cloth cubemap input is black in these original-PS matrices; nonzero IBL remains unvalidated by them.
