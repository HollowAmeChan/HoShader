# HairT shadow cutpoints and Hair front/back factor

This audit covers two production caller defects found while reviewing the selected original Hair/HairT pixel programs. It does not recover a new shadow producer or claim same-state game-frame parity. Original binaries, decompiled programs and generated images remain in ignored local workspaces.

## Original stage authority

The frozen selected programs are under `D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/SymbolHLSL/`:

| Program | SHA256 |
| --- | --- |
| `M_actor_endminf_hairt_01.pixel.symbols.hlsl` | `8DB5C803DF1F0403106B5E17FACD37E39D55FE41895A09BAA65D3DE28AC065F9` |
| `M_actor_endminf_hair_01.pixel.symbols.hlsl` | `756F60F612A2832C779D90B0C12527068C3A6CBF807057AAB5D61551F983986F` |

These are release-bytecode decompilations, not the original authoring HLSL. Their exact native-program/parameter linkage is recorded separately in `NativeProgramReflectionAudit.md`.

HairT does not consume the opaque `_ScreenSpaceShadowMask`. Source lines1502–1504 produce three distinct values:

| Cutpoint | Meaning | Strength / CP1.z stage |
| --- | --- | --- |
| `_3703` | CharacterShadowmapTex role-atlas visibility after its original receiver/filter branch | `1 + DirectionalShadowParams.x * (roleRaw - 1)`; no CP1.z |
| `_3707` | CSM/ASM scene visibility after its original resolve | `1 + DirectionalShadowParams.x * (sceneResolvedRaw - 1)`; before CP1.z |
| `_3713` | Main cast-shadow visibility | `lerp(_3707,1,CP1.z)` |

At1524–1527 HairT uses `_3703` for `direct=min(rampAlpha,min(P.B,_3703))` and `fallback=viewRampAlpha*(P.B*_3703)`. Its separate AutoRim eligibility also uses `_3703`. Therefore opaque raw screen G cannot be reused for HairT gates, and main scene R cannot substitute for role visibility. The complete original atlas/filter/ownership/CSM/ASM producer is still missing from the UPM package.

## Production input and precedence

`EndfieldExternalInputs.BindNativeHairTShadowInputs` publishes `_EndfieldHairTShadowInputs` and its current-camera validity flag. It accepts an explicitly resolved **full-resolution, integer-pixel-aligned RG texture**:

| Channel | Required value | Material operation |
| --- | --- | --- |
| R | Original `_3707`, already directional-strengthened | Apply `lerp(R,1,CP1.z)` once |
| G | Original `_3703`, already directional-strengthened | Consume directly in HairT material gates and AutoRim |

The consumer uses mip-zero `LOAD_TEXTURE2D_X` at current fragment integer pixel. The caller owns eye/slice, viewport, allocation, resolution, receiver and frame identity. A valid flag does not establish these identities. Do not bind opaque RG, a raw shadow atlas, ContactShadow, CP1.z-adjusted scene visibility or one neutral texture as if it were an original resolve.

HairT binding precedence is:

1. A valid complete HairT resolve supplies both channels above. It takes precedence over the legacy independent role input.
2. Without it, valid `BindNativeSecondarySpecularInputs` supplies the same strengthened `_3703` role cutpoint, sampled with the endpoint's normalized-screen-UV contract. Scene visibility remains the declared URP scene-shadow adapter. This is a partial adapter.
3. With neither producer, the URP scene-shadow adapter remains and role visibility is1. Original-role-dependent AutoRim remains disabled. This is missing producer state, not native equivalence.

Opaque Hair retains its separate original screen-mask route: screen R receives the opaque consumer's directional-strength transform and CP1.z; G stays raw character-atlas visibility. A bound HairT resolve does not affect that route. `EndfieldExternalInputs.Clear` invalidates the HairT resolve every camera along with the other external resources.

## Native Hair/HairT front/back factor

Hair source404–413 and HairT418 onward select `front ? 1 : (2*BackFaceNormalFlip-1)`. This factor multiplies the already normalized diffuse normal; no normalization follows it. The split HN.BA specular normal does not receive this factor.

The production `EndfieldNativeHairSetup` caller now preserves the authored back-face value rather than forcing every back face to-1. For a source diffuse normal `(0,0,-1)`, back-face Flip=.25 gives `(0,0,.5)` and Flip=.75 gives `(0,0,-.5)`. These intermediate legal values distinguish the recovered expression from a hard-coded flip. The separate specular path is unchanged.

## Isolated production-fragment regression

`Tests~/ZMD_URP/Editor/EndfieldHairTShadowGpuChecks.cs`, entry `HoShader.ZMD.Tests.EndfieldHairTShadowGpuChecks.Run`, prepares the actual production `ForwardLit` pass synchronously before each first draw. It uses an empty scene, zero renderer features, a65×65 ARGBFloat target and synthetic current-camera full-resolution masks. Every capture makes exactly one render request and records compilation, finite values, inputs and an EXR.

The16 assertions cover: full-color HairT independence from opaque RG; independently calculated scene/role/direct/fallback gates; CP1.z only on scene visibility; no repeated directional strength; complete-resolve precedence; the explicitly partial legacy adapter; opaque Hair's separate raw-G route; Hair and HairT front/back Flip=.25/.75 diffuse-normal controls; and per-camera clearing. The predeclared maximum absolute component tolerance is `2e-6`, with exact zero for validity clearing. The expected gate values use independent CPU double arithmetic, not the production helper's result.

The actual **GPU PASS** report is `Tests~/ZMD_URP/UnityProject/TestResults/HairTShadowGpuChecks/20261114T075336790Z/hairt-shadow-gpu-checks.json`, SHA256 `417C331AB4C7311758C60D76DDE5D17F28E9C02EB6A002346F1E2FCF0391E6BD`. It was independently read back after execution on Unity6000.3.15f1 / Direct3D11 / NVIDIA GeForce RTX4060 / Linear, with zero renderer features. All16 assertions pass across16 production draws; every draw was compiled before its first capture, submitted one render request and had zero nonfinite components. Maximum absolute component error is `5.960464477539063e-8` against the predeclared `2e-6` tolerance. All six Hair/HairT front/back factor assertions have exactly zero error. The runner source and its copied UnityProject source both hash to `89FFD328E9CAE618FBB7B4C1565272BF94E7447263DBFD7997B9A43FC090FF4B`.

This is a separate production-fragment result; it is not added into MaterialChecks'600 assertions/153 captures or any compute-fixture total. It establishes these tested HairT stage/isolation/precedence and Hair/HairT face-factor cases only. Synthetic constant masks do not establish an asymmetric pixel-addressing oracle for this new HairT endpoint, original producer contents, dynamic-resolution/XR correctness or complete final image parity.
