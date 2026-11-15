# Original screen-shadow and character-atlas producer contract

This audit identifies the current local game's original screen-shadow passes and their opaque Forward consumers. Its source-recovery phase establishes structure and resource contracts without starting Unity, Player, a build, the game or GPU. A later separately recorded real-GPU production-consumer regression is described below; it does not establish a rendered game frame or an implemented HoURP producer. All original bundles, shader objects, decompiled HLSL, native exports and generated source reports remain under ignored `D:/ZMD_unpack/work/source_shadow_recovery/`.

The native binary authority is GameAssembly SHA256 `66DA2B09485A86875DE1165F16847CB98446C90CD6D42637496DB59A20141BDD`. Shader/pass/resource identity is closed through the serialized D3D11 PlayerSubPrograms and ParameterBlobIndices links, not inferred from register counts or nearby names. `scripts/audit_endfield_shader_program_links.py` passes all four programs and four parameter records, with no unlinked native program and zero remaining descriptor bytes. Opaque engine-resource spans remain explicitly opaque. The manifest query used `manifest_decompressed.bin` SHA256 `CBFE6F26CD7B14BF254007ABE2B8FC7170BBFE521697340B4989C6D906D38DB7`; its own reported decoded-asset count is 327,577 and must not be confused with another manifest build/query's count.

## Exact shader identities

| Original shader | Exact bundle / object | Evidence |
| --- | --- | --- |
| `HGRP/ScreenSpaceShadowResolve` | `initial/7cf7a5d717fce342166cba9b.ab`; CAB `CAB-3c8d052dcc0f515e27922669cfbfa570`; path ID `-2059563319398876808` | Object SHA256 `2FE7C96FF19C29E30324A4C72F288F3B8337C0ABA8F36FA98113DCF6D96A60F3`; exact consumption 36,304 / 36,304 bytes. |
| `HGRP/LowResDirectionalShadow` | `initial/7d197c2ae496505c3a0a2a82.ab` | Exact consumption 11,072 / 11,072 bytes. This is an upstream producer, not a substitute for the character-atlas Resolve pass. |

| Pass index / name | Native / parameter entry | Pixel DXBC SHA256 |
| --- | --- | --- |
| 0 `ScreenSpaceShadowResolve` | 1 / 0 | `5523BA1E0B229DF37BA45FD0941112C543CF3AF20EF634854AB1911FACBABD11` |
| 1 `ScreenSpaceShadowResolve_Character` | 3 / 2 | `1F30E122A6D9C3257FDC2CC3BDC2B72EF60F7D1926138F89DBD6962C7FA24C52` |
| 2 `HDPLSScreenSpaceShadowResolve` | 5 / 4 | `885746160F746FF167DB8318731CDE19A9977A59F9B4328DC10EA809BDA1BD2B` |
| LowRes pass 0 `LowResDirectionalShadow` | 1 / 0 | `F055913506B9B2053B9828FA25E9D86588F5567D8F2FB2880244D2FD283CE656` |

## Render graph and receiver identity

Bare IL2CPP metadata identifies `ScreenSpaceShadowMaskPassConstructor.ConstructPass` at RVA `0xC15CF18`, `RenderScreenSpaceShadowResolve` at `0xC15D888`, and its render callback `<>c.<.cctor>b__17_0` at `0xC160640`. The constructor obtains `HGRenderPipelineRuntimeResources.ShaderResources.screenSpaceShadowResolvePS` at field offset `0x1F0`.

The Resolve pass data separately declares a depth attachment, copied depth texture, GBuffer0, GBuffer1, low-resolution shadow texture and output texture. The callback binds copied depth, low-resolution shadow and both GBuffers, draws material pass 0 followed by pass 1, then publishes the output as `_ScreenSpaceShadowMask`. These fields are not evidence that every pass reads every input: exact pixel descriptors below determine that distinction.

The serialized pass states partition receivers using the original depth-stencil attachment:

| Pass | Stencil reference / read mask / comparison | Other retained state |
| --- | --- | --- |
| 0 | `4 / 7 / 6` (`NotEqual`) | ZTest raw value 0, ZWrite 0, Cull 0, Blend One / Zero, full color write mask. |
| 1 Character | `4 / 7 / 3` (`Equal`) | Same depth/write/cull/blend state; computes both scene R and character G on classified receivers. |

Both passes keep stencil values. Merely drawing a character to a custom layer does not establish this original stencil identity. A native producer needs compatible current-frame stencil ownership, depth and GBuffer identity before these passes can replace an adapter.

### Exact pixel resource registers

| Program | Pixel texture registers |
| --- | --- |
| Screen pass 0 | `t0` CameraDepthTexture; `t1` CSMShadowmapTex; `t2` CloudShadowTex; `t3` LowResDirectionalShadow; `t4` ASMShadowmapTex; `t5` ContactShadow. |
| Screen pass 1 Character | `t0` CameraDepthTexture; `t1` CSMShadowmapTex; `t2` CharacterShadowmapTex; `t3` CloudShadowTex; `t4` ASMShadowmapTex; `t5` GBufferTexture0; `t6` GBufferTexture1. **No ContactShadow binding.** |
| LowRes pass 0 | `t0` CameraDepthTexture; `t1` CSMShadowmapTex; `t2` ContactShadow. |

All three above use `b0` TransformVariables, `b1` ShaderVariablesGlobal, `b2` LightDataBuffer and `b3` ShadowData. `ShadowData` is 6,320 bytes. HDPLS pass 2 uses another resource set and another output; its callback is `0xC160940`, draws pass 2 and publishes `_HDPLSScreenSpaceShadowMask`. It must not be conflated with the opaque RG mask.

## RG meaning and the two strength stages

Pass 0 ends with `R = mad(ShadowData[34].x, min(sceneShadow,1)-1,1)`, `G = 1`, `B = 0`. This is HLSL line 359–361 in the isolated file whose basename starts `5523BA1E`.

Pass 1 ends with the same R transformation, its independent role-atlas visibility in G, and B = 0. These are HLSL lines 400–402 in the file starting `1F30E122`. G is **raw character-atlas visibility**, not ContactShadow, not final main castShadow and not CP1.z adjusted. The role-atlas path uses receiver identity from GBuffer0 and a decoded normal from GBuffer1. It does not read `_DirectionalShadowParams.x` or `_CharacterShadowParams.x` to strengthen G.

The producer's strength operation does **not** authorize removing the next one. Original selected opaque Forward shaders read the mask and deliberately apply `_DirectionalShadowParams.x` again, then CP1.z. Body source lines 1123–1126 are:

```text
mask = ScreenSpaceShadowMask.Load(current integer pixel, mip 0)
rawG = mask.y
strengthened = mad(DirectionalShadowParams.x, mask.x - 1, 1)
castShadow = mad(CharacterParams1.z, 1 - strengthened, strengthened)
```

The same consumer strength/CP1.z sequence is present in Cloth01/03 lines 1107–1110, Cloth04 lines 1111 onward, Face lines 879–882 and Hair lines 1198–1201. Iris line 746 and Brow line 713 also strengthen screen R. Their symbol macro defines `_DirectionalShadowParams` as `ShadowData_raw[34]`, matching the exact producer descriptor. The current `EndfieldResolveIlluminationCastShadow` must retain this operation for a genuine original mask. An URP raw-shadow adapter remains a separately declared input path; it is not proof of original producer equivalence.

### Forward sampling is integer Load

All eight distinct selected opaque pixel programs with a screen-mask consumer use mip-zero `Load(int3(uint2(uint(gl_FragCoord.x),uint(gl_FragCoord.y)),0))`. They do not sample mask RG bilinearly at normalized UV. This requires a current-camera, full-resolution, pixel-aligned texture and correct eye/slice identity. A future HoURP adapter must establish render-scale/viewport/dynamic-resolution behavior explicitly; a validity bit alone cannot establish it.

The production native-valid branch now uses current-fragment integer mip0 `LOAD_TEXTURE2D_X`; the ordinary URP adapter remains a distinct normalized-sampling path. The final controlled regression uses an asymmetric mask in a padded allocation and an active160×160 viewport. It compares6,400 actual production fragment pixels against a separately compiled GPU shader containing the literal original `Texture2D.Load(int3(uint2(SV_Position.xy),0))`. Separate R cast and G material gates are observed, so a correct image mean cannot hide exchanged channels or scaled coordinates.

The final `TestResults/MaterialChecks/material-checks-native-normal-load-pass.json` is **PASS**, SHA256 `42D36100E990FDB3B0AC5C8115D13173298FFA67832353288A548352C1392BF1`. Production/reference maximum RGB error is `2.980232238769531e-8`; wrong vertical-origin and wrong normalized bilinear-allocation controls differ by `0.40312501788139343` and `0.32794189453125`, respectively, above their predeclared `.05` rejection threshold. Each of the three independent oracle modes performs one GPU draw and has zero nonfinite pixels. Their frozen source SHA256 is `E4B60ACA0C5916317E54DF8E115A31897789D06865A430374123F6DD42FD06C5`. The full suite passes600 assertions /153 production captures plus these3 independent GPU oracle draws; it is not600 independent formulas.

The initial CPU readback-row coordinate assumption failed and remains preserved as `TestResults/MaterialChecks/material-checks-native-load-coordinate-assumption-failed.json`, SHA256 `70DF1E557C7FA43D954462331BA336C670CD9348EA423EE7FCBF15624F96B8B3`. Its assumed literal reference differed by `0.40312501788139343`, while its flipped reference differed only by `2.980232238769531e-8`. The correction was to measure literal `SV_Position` Load with an independent GPU draw, rather than promote a CPU row-direction assumption to the source contract. This failure is not discarded or presented as evidence that the original shader flips its coordinates.

These tests close the implemented opaque consumer's tested D3D11 integer-coordinate behavior. They do not close the original mask producer, classification/ownership, current-frame atlas contents, XR/dynamic-resolution/viewport variants or the visible scene's shadow-band artifact.

## Character-atlas producer and ownership

`HGShadowManager.RenderCharacterShadows` (`0xC142A04`) and `CharacterShadowFrameSetup` (`0xC13F1CC`) produce an independent depth atlas. The source caps populated characters at 14. Fewer than five use a single row; five or more use four columns and the necessary rows. The tile resolution comes from the resolved settings; static constructor RVA `0x6BD34D0` initializes its default to 1,024, which is not proof that every menu frame uses 1,024.

`SetupCharacterShadowReceiverConstants` (`0xC144C34`) copies world-to-shadow matrices, biases, light directions and atlas transforms for the 14 populated capacity slots and publishes texel size, atlas dimensions and active count. The CB layout reserves more space than the populated count, so the metadata struct size must not be mistaken for a 15-character runtime capacity. Boxed IL2CPP field offsets include a 16-byte header; the actual ShadowData fields used in pixel HLSL are:

| ShadowData byte offset | Meaning |
| --- | --- |
| `0x800` | CharacterWorldToShadow array start. |
| `0xBC0` | CharacterShadowBiases array start. |
| `0xCB0` | CharacterShadowLightDir array start. |
| `0xDA0` | CharacterShadowAtlasParams array start. |
| `0xE90` / float4 233 | CharacterShadowTexelSize: reciprocal dimensions and dimensions. |
| `0xEA0` / float4 234 | CharacterShadowParams: strength, soft flag, active count, 0. Screen Character pass consumes active count in Z. |

The Character screen pass first reassembles a packed GBuffer0 value from rounded 10/10/10/2-bit channels, calculates `log2(float(packed)) - 8`, validates `0 <= value < activeCount`, and only then uses the corresponding character matrix/bias/light-direction/atlas transform. This establishes a concrete receiver-identity dependency. It does not yet close the upstream GBuffer writer encoding or its native ownership update. Invalid identity or an out-of-frustum role sample resolves to visibility 1; it must not sample an arbitrary character tile.

Its GBuffer1 normal is decoded from an octahedral representation. Replacing it with a geometric normal or the material's separate specular normal changes atlas bias. The selected Character screen pass uses its original 16-step GatherRed filtering with a per-pixel pattern; a generic one-tap URP main shadow does not implement it.

HairT is a separate Forward route: source lines 1502–1504 distinguish role-atlas visibility `_3703`, main CSM/ASM `_3707`, and CP1.z-adjusted main `_3713`. Both HairT material gates and AutoRim consume `_3703`, which already includes the directional-strength transform. The production HairT route now accepts `BindNativeHairTShadowInputs`: current-camera full-resolution integer-pixel RG, with R=`_3707` and G=`_3703`; it applies CP1.z to R only and never reads opaque screen RG. The prior `BindNativeSecondarySpecularInputs` remains an explicit partial-adapter path when no complete HairT resolve exists. Neither endpoint generates the original atlases. See `HairTShadowInputsAudit.md` for precedence, source lines and the separate production-fragment regression boundary.

## Current secondary caller review and remaining work

The production CP8/9/14/15 caller was inspected without executing Unity. It supplies the family diffuse normal; Face uses the main SDF/CMM mixed normal, and Hair/HairT use HN.RG diffuse normal rather than HN.BA specular normal. Its radial vector uses each renderer's `_SkinNativeReferenceFrameOrigin` plus literal epsilon Y. The isolated importer groups exact source renderer rootBone PPtrs, captures the source-rest correction once and follows the animated imported Transform. It does not replace those origins with one global Face origin. Native diffuse color is captured before radiance and before Hair's later line modulation. Face CP14 runs independently of AutoRim resource gates. Missing screen/depth/role-atlas resources keep the relevant AutoRim term disabled.

These checks do not close the renderer's weather-normal producer, captured animation deformation, native camera globals, role ownership writer, character shadow matrices/caster filtering, CSM/ASM, ContactShadow, cloud/low-resolution inputs, render-graph lifetime, actual pass enablement or same-frame image comparison. The existing URP shadow-band artifact must remain an adapter defect until measured otherwise. No new artistic shadow feature or neutral-texture substitute was introduced by this audit.

The reproducible static check is `python D:/ZMD_unpack/tools/EndfieldPunctualEvidence/audit_screen_shadow_contract.py`. Its independently read report is `D:/ZMD_unpack/work/source_shadow_recovery/source-shadow-contract.json`, SHA256 `3A360715DF77DD62BA571581B51784C2CF0AECB876A7C62496CD2EBB335D95AD`: **PASS**, four direct programs, eight distinct opaque Forward consumers, zero trailing descriptor bytes. It is intentionally a static-contract result, not a parity pass.
