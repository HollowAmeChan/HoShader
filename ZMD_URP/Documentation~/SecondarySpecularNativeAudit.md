# Native secondary AutoRim and Face rim consumers

`Runtime/Shaders/EndfieldSecondarySpecular.hlsl` ports the selected original CP8/9 AutoRim and Face CP14/15 consumer arithmetic. It is resource-free and declares no shader globals, texture samplers or light enumerator. It is separate from punctual NPR Rim, main GGX and the existing Skin material Fresnel tint. The selected programs are decompiled release bytecode, not original authoring HLSL. Exact native-to-parameter linkage is now closed in `NativeProgramReflectionAudit.md`.

The production helper SHA256 frozen for both CPU and GPU checks is `A1EA2D9B95AD4C70C2B97DAB44ECCFA613AF4FCC6D6DB8AAE7D346A54BA7A111`. Its successful isolated GPU dispatch does not prove the main material's caller supplies these cutpoints, textures or original frame values correctly.

## Current source profile: zeros and fallback values

The input authority is `D:/ZMD_unpack/work/cp_palette_recovery/endmin_overview_source_profile.json`, prepared for the isolated project in `ProjectSettings/EndfieldIlluminationInputs.json`. This is a static source-bound candidate, not a captured game frame.

| Channel | Prepared candidate | Evidence and consequence |
| --- | --- | --- |
| CP8.rgb | `(0,0,0)` | **SourceStatic:** `charAutoRimEnable=false`, active override in `charinfo_base`. AutoRim is zero for this static source candidate independently of the fallback color, intensity, direction or width. This does not claim that every game menu/runtime frame keeps AutoRim disabled. |
| CP8.w | `1` | **ConstructorFallback**, not the base profile's inactive serialized intensity `6`. |
| CP9 | `(8.742278e-8,-1,0,.4)` | All channels are **ConstructorFallback**: direction, albedo blend and width. They are not actor Overview runtime measurements. |
| CP14.rgb | `(0,0,0)` | **ConstructorFallback** `charFaceRimEnable=false`; no active source override proves this zero. Do not label Face rim source-confirmed disabled. |
| CP14.w | `1` | **ConstructorFallback** intensity. |
| CP15 | `(0,.001,-1,0)` | **ConstructorFallback**. Selected programs consume Z for Face rim and W for AutoRim mode; X/Y have no consumer in these ten selected PS programs. |
| CP16.z | `0` | **ConstructorFallback** Face AutoRim suppression. |
| CP12.x | `1` | **SourceStatic:** `charMainLightRangeBias:endmin_overview_modifier`. A separate environment/view edge term contains `1-CP12.x` and is zero for this candidate. It is a different term from CP8/CP14. |

CP16.xy Cloth cubemap yaw and CP16.w Face main-SDF bias belong to the existing Environment/main consumers. Their presence in a source evidence array is not, by itself, proof that the integrating material uses them. Eye/Iris/Brow have no CP8/9/14/15/16 secondary consumer in the selected programs.

## Caller cutpoints

All line/register references below refer to the frozen selected source files under `D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/SymbolHLSL/`.

| Input | Original meaning |
| --- | --- |
| `cameraRight`, `cameraUp`, `cameraBackward` | Original camera rotation basis. Raw TransformVariables rows 0/1/2 store the right/up components by column; the source cross uses raw row6.xyz as camera backward. Preserve handedness and supplied values. |
| `sourcePaletteRadialDirection` | **Horizontal position difference with literal epsilon Y**, normalized as `normalize(float3(positionAbsWS.x-origin.x,2^-14,positionAbsWS.z-origin.z))`. This is not a full 3D surface-to-palette vector and not the Face Default material normal. All eight selected secondary-consuming programs use this construction. Body `_286..288`, Cloth01 `_308..310`, Face `_377..379`, Hair `_410..412`, HairT `_476..478`. |
| radial `origin` | That renderer's original palette-header/object translation XZ. The skinned path reads `_VertexSkinMatrices[base*4+3].x` and `[base*4+11].x`; non-skinned falls back to the object's translation X/Z. It is not one global Head origin shared across all renderers. Renderer identity and animated/source mapping must be retained. |
| `materialLightNormal` | Source family diffuse/light normal **after the native weather branch**: Body `_2924..2926`; Cloth01 `_2814..2816`; Face `_2244..2246` (SDF/CMM mixed); Hair `_3152..3154`; HairT `_3210..3212`. It is not automatically the separate specular or geometric normal. |
| `nativeDiffuseColor` | Energy-scaled native material color **before radiance**, already including the original material tint/weather cutpoints. Body `_2930..2932`; Cloth01 `_2820..2822`; Face `_1988..1990`; Hair `_3155,_3157,_3158`; HairT `_3213,_3215,_3216`. Body/Cloth/Face energy is `.9599999785*(1-metallic)`; Hair/HairT energy is `.9599999785`. Preserve Hair's value before later main-line diffuse modulation. |
| Body/Face native diffuse chain | The color above **already includes the existing SDFRimColor Fresnel tint**. Body685–687 `_773..775=base*mad(SDFRimColor,_762,1-_762)`, then dry/weather branches to `_2917..2919`, then energy. Face716–721 `_878..880=emotionBlendedBase*mad(SDFRimColor,_867,1-_867)`, then snow/dry branches to `_1980..1982`, then energy. Do not remove this tint or apply it twice. |
| `materialAO` | Native material AO cutpoint: Body BaseMap.A `_246`; Cloth P.B `_268`; Face material AO `_1489`; Hair P.B `_372`; HairT P.B `_438`. It is not universally the same texture channel. |
| helper parameter `screenShadowG` | This name is correct for Body/Cloth/Face/opaque Hair, which use raw original screen-shadow mask G: Body `_3098`, Cloth01 `_2974`, Face `_2137`, Hair `_3298`. **HairT is an exception:** pass original `_3703`, described below, rather than a raw screen G or main cast-shadow value. |
| Face `cmmGreen`, `cmmAlpha` | Distinct original channels CMM.G `_516` and CMM.A `_518`. Green controls suppression and dedicated Face rim; alpha belongs to Face AutoRim width/camera transition. |
| Face `cameraForwardXZ` | Original camera/reference-axis horizontal forward ratio `_597*_601`. Preserve its source reference frame; a generic NoV substitute changes the term. |
| `sourceMainDirectionSdfRedGreenSum` | Face `_2196=_2190.r+_2190.g`, from the **already sampled main-direction** SDF at893. It is not SDF.A, B, a new sample chosen by CP15, a punctual direction or a guessed single-channel threshold. |
| opaque Hair depth | Current-camera screen UV, original complete ScreenParams (including published Z/W rounding), and original diffuse normal transformed into current view XY. Sample original current-camera depth point-clamp at explicit LOD0 and linearize with its matching ZBufferParams. `fragmentLinearEyeDepth=1/gl_FragCoord.w`. The helper's depth function receives the already sampled linear depth; it does not establish resource identity. |

### HairT visibility is not the main cast-shadow cutpoint

HairT1502 `_3703=mad(_DirectionalShadowParams.x, select(_3520!=0,_3519,_3518)-1,1)` uses the preceding **CharacterShadowmapTex role-shadow atlas** branch. At1503 `_3707=mad(_DirectionalShadowParams.x,_3696-1,1)` comes from a different CSM/ASM scene-shadow route;1504 `_3713=lerp(_3707,1,CP1.z)` is the main cast-shadow value. AutoRim eligibility uses `_3703`, not `_3707` or `_3713`. A generic raw main shadow or CP1.z-adjusted castShadow is not an exact replacement. An integrating caller that has not resolved the original role-shadow input must retain that missing-resource boundary; current source CP8.rgb zero does not authorize inventing a nonzero runtime contribution.

## Exact arithmetic distinctions

- AutoRim direction uses **one cross**, `normalize(cross(cameraBackward,D))`; punctual NPR Rim uses a different double-cross construction. `D` blends original world XY `(CP9.x,CP9.y,0)` and camera right/up XY according to CP15.w. The source does not guard a parallel/zero frame; the helper does not invent a fallback.
- Body, all four Cloth and HairT use the analytic view-edge gate with thresholds `mad(width,-.60000002384,.80000001192)` and `mad(width,-.39999997616,.89999997616)` followed by the original cubic smooth. Opaque Hair uses the current-camera depth gate instead.
- Face AutoRim additionally uses the camera-forward gate, CMM.A, the width `.3`→`.4` transition and `dot(cameraBackward,R)<-.00999999978`; CP16.z then suppresses using `1-CMM.G`.
- The common product includes source eligibility, gate, CP8 RGB/intensity, saturated RdotN and `lerp(.25,nativeDiffuseColor,CP9.z)`. There is no extra CP13.w, CP0 multiplier, specular F0 or alpha-premultiply product.
- Face dedicated rim uses CP15.z threshold direction, the retained main-SDF RG sum and `1-CMM.G`. Its color is nativeDiffuseColor times CP14 RGB/intensity. It is independent of AutoRim and punctual Rim.
- The separate environment/view edge term contains `1-CP12.x`: Body `_3726` at1257, Hair `_3356` at1209 feeding `_4234`, HairT `_3759` feeding `_4576`; it must not be globally deleted merely because the current source candidate has CP12.x=1.

There is no identified independent authored “hair height darkening” field in selected Hair native entry220. Its world Y appears in weather/world-height/IV/spatial paths, while the selected dry branch at1082–1098 explicitly preserves BaseMap×BaseColor, authored ShadowColor and unity dry specular scales. Rain darkening and later snow blending are real separate branches. Do not add a vertical gradient as a substitute for a missing original material effect.

## Independent source fixtures, DXC and real GPU result

All derivation/oracle artifacts are isolated under `D:/ZMD_unpack/work/secondary_specular_validation/`. `validate_secondary.py` locates original CP8/CP14 final products and recursively interprets the original selected PS assignments. It binds explicit source material/camera/resource cutpoints; expected RGB is not produced by retyping the helper formula. It covers Body, four distinct Cloth programs, Face, Hair and HairT, with float32 caller inputs/literals and Python double intermediate algebra.

The CPU source-algebra report passed 2,816 fixtures and30,272 numeric comparisons with maximum error0 at predeclared `2e-10`. Every family has nonzero AutoRim fixtures; Face has158 nonzero dedicated-rim fixtures. There are91 explicit source-CP8-zero checks. Fourteen controls reject double-cross, wrong camera mode, wrong Face alpha/green/SDF suppression, extra color scale, removed Hair depth bias/width/aspect, missing CP8 intensity, HairT wrongly routed to opaque depth, NaN and infinity. This CPU result is not GPU evidence.

`compile_secondary.hlsl` dynamically reaches all public APIs; `run_dxc.py` passed DXC `cs_6_0 -E CSMain -WX -Ges -O3` with no diagnostics. This alone is compilation evidence.

`Tests~/ZMD_URP/Editor/EndfieldSecondarySpecularGpuChecks.cs`, entry `HoShader.ZMD.Tests.EndfieldSecondarySpecularGpuChecks.Run`, separately dispatched the actual production helper on Unity6000.3.15f1, Direct3D11, NVIDIA GeForce RTX4060, Linear color space. The independently read-back report is `Tests~/ZMD_URP/UnityProject/TestResults/SecondarySpecularGpuChecks/20261114T062950288Z/secondary-specular-gpu-checks.json`, SHA256 `B56F753F992BF611F562047B84D1D9F9198642F094FA0855D22D880E4C33AA71`.

Actual **GPU PASS**:2,816 fixtures,56,320 scalar comparisons,11,264 exact write-tag comparisons; maximum absolute error `2.343834900053743e-6` against the predeclared `1e-4` threshold.644 AutoRim and158 Face-rim fixtures are nonzero. Both untouched NaN guard vectors and the NaN/wrong-tag comparator controls pass. The runner retains timestamped failed histories, verifies frozen fixture/wrapper/helper hashes before dispatch and restores temporary Assets/compilation state afterward.

This is structured-buffer transport and source-cutpoint arithmetic coverage. It does not close main fragment integration, MPB transport, original screen-shadow/depth identity, the original runtime state, full weather upstream construction or same-state final image parity.

### Frozen GPU interface

Input is17 float4 values per fixture. `v12.w` is the **test-only caller family**:0 analytic common (including HairT),1 Face,2 opaque Hair. It is not a native material enum.

| Input vector | Components |
| --- | --- |
|0,1,2 | camera right, up, backward XYZ |
|3,4,5 | material light normal, view direction, source horizontal palette radial XYZ |
|6–10 | CP8,CP9,CP14,CP15,CP16 |
|11 | AO, original family visibility, diffuse scale diagnostic, Face camera-forward XZ |
|12 | pre-energy material RGB diagnostic, test-only family identity |
|13 | CMM.G,CMM.A, main SDF RG sum, fragment linear eye depth |
|14 | original ScreenParams |
|15 | screenUV.xy, caller-sampled linear eye depth,0 |
|16 | independent original native diffuse RGB already energy scaled,0 |

Output is6 float4 values per fixture:0 AutoRimRGB/0;1 directionXYZ/gate;2 Hair depthUV.xy/Face dedicated gate/0;3 Face dedicated RGB/0;4 nativeDiffuseRGB/0;5 exact write tags `(index,2816-index,137.25,-241.5)`. All20 numeric components in vectors0–4 are checked; all four tags are exact. Two final output vectors remain NaN guards. Input16 deliberately avoids reconstructing an unverified upstream material path inside the numeric helper test.
