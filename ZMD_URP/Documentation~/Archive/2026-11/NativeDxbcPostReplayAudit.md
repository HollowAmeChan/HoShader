# Original DXBC post replay audit — 2026-11-14

This records **real D3D11 GPU execution of the unchanged original complete LutBuilder2D and original UberPost native304 programs**, with two explicitly named grading candidates and two local UPM scene inputs. It is a controlled offscreen reference, not an original game frame, an original-material scene render, a final parity pass, or an integrated production post-processing feature.

The aggregate run is PASS on NVIDIA GeForce RTX 4060, D3D11 feature level 11.0, from `2026-11-14T07:38:02.071505Z` to `2026-11-14T07:38:05.999685Z`. It executes four orientation controls and four scene candidates. Bloom is deliberately disabled through the original separate native304 variant; global exposure is a controlled 1.0, not a captured live value. Neither equal-priority source environment candidate is declared the winner.

No original bytecode, curves, scene pixels, LUTs or output images are included in this package or this document. The absolute paths below identify ignored local evidence. In this audit, “current UPM scene” means the scene snapshot rendered for these frozen input files; a later material/code edit requires a new capture and replay rather than inheriting these image hashes.

## Frozen evidence and executable identity

The upstream narrative also contains separate Body-PS experiments. This document scopes its conclusions to post-processing; those Body results are not added to the post count.

| Local evidence | SHA256 |
| --- | --- |
| `D:/ZMD_unpack/docs/NativeDxbcReplayEvidence_20261114.md` | `B05592FAF3B0CE2BD1EAAF65517F6B6189399669FC2836E7E8AE9CEA4DB42AB6` |
| `D:/ZMD_unpack/work/native_dxbc_replay/uber304-results.json` | `D56E3A946EB9C1257BFC1758F090C1E72198DC9222BBA81BF45E0F29D52AA9FE` |
| `D:/ZMD_unpack/work/native_dxbc_replay/uber304-experiments.json` | `7FDE573E2243E8656E12AEB7E021FFBE66C6423F677C1E38A617F2A496B296BA` |
| `D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/bin/Release/net10.0-windows/EndfieldNativeShaderReplay.exe` | `E847B83DC8A2C54BCAA53D4352C67CDEA2D4AB794D8F532ADB3297239BB262B4` |
| `D:/ZMD_unpack/work/charinfo_post_recovery/charinfo-original-post-input-closure.json` | `11759133FA65BBB0EE93EC765B79AE3E4967BC6A5FFD2EAE11506B16BD1AD233` |
| `D:/Unity_Fork/HoShader/Tests~/ZMD_URP/UnityProject/TestResults/NativePostInput/linear-inputs.json` | `872E7A7E022CB44A359EC286919EE241C390FBDE941D20D33863B21C868112A9` |

The executable gives the recovered original bytes directly to D3D11 shader creation. Original PS/VS are not recompiled from their decompiled HLSL. The replay input declares all CBs, resources, formats, viewport and sampler state; culling is disabled and no game depth/stencil state is implied. Each target is cleared to NaN before one fullscreen-triangle draw, copied to staging and checked across every output component. Finite coverage is an execution/transport check, not equivalence against another material implementation.

## Complete original shader identities

| Route | Stage | Local original DXBC | Bytes | SHA256 |
| --- | --- | --- | ---: | --- |
| LutBuilder2D native2, TONEMAPPING_ACES_MODIFIED | PS | `D:/ZMD_unpack/work/charinfo_post_recovery/post-inline-shaders/HGRP_PostProcessing_LutBuilder2D/BD2E9F585CE82616768C50934102969CF82966EEA6826E15DAA2A5CA2BD521EE.dxbc` | 7580 | `BD2E9F585CE82616768C50934102969CF82966EEA6826E15DAA2A5CA2BD521EE` |
| LutBuilder2D native2, TONEMAPPING_ACES_MODIFIED | VS | `D:/ZMD_unpack/work/charinfo_post_recovery/post-inline-shaders/HGRP_PostProcessing_LutBuilder2D/51C3C79975DAEA42913CBAD2AF387DEEBEDD45A823768EEF8C1FA816F6591C37.dxbc` | 496 | `51C3C79975DAEA42913CBAD2AF387DEEBEDD45A823768EEF8C1FA816F6591C37` |
| Main UberPost native304, VIGNETTE / Bloom disabled | PS | `D:/ZMD_unpack/work/charinfo_post_recovery/post-inline-shaders/HGRP_PostProcessing_UberPost/66AAC75E9C301C392F8E44C432A0008CDC79AC1167F9D669E4EECF81406B3055.dxbc` | 3052 | `66AAC75E9C301C392F8E44C432A0008CDC79AC1167F9D669E4EECF81406B3055` |
| Main UberPost native304, VIGNETTE / Bloom disabled | VS | `D:/ZMD_unpack/work/charinfo_post_recovery/post-inline-shaders/HGRP_PostProcessing_UberPost/A8C084C37EBA0ECC78F26D984A2B8C658F8D743002048C84431807D9DEE0CE4E.dxbc` | 608 | `A8C084C37EBA0ECC78F26D984A2B8C658F8D743002048C84431807D9DEE0CE4E` |

The original Uber VS/PS varying signature is validated by register, semantic/index, type and mask. Native304 is the original deliberately Bloom-disabled main graded route; it is not the enabled-Bloom native352 route with a black Bloom texture, and it is not the separate CompositeUI pass. Original shader association and resource slots are documented in `OriginalPostInputAudit.md`.

## Original LutBuilder execution and candidates

Both candidates use the original complete LUT shader, original VS, eight source 128×1 R16 curve textures and the recovered authored 1024×32 RGBA16F non-sRGB target. Each candidate performs one actual GPU draw, reads all 32,768 texels / 131,072 RGBA components, and reports zero nonfinite components. Unread c0/c1 are explicitly local zero padding; they are not claimed to be captured native CB bytes. The 18 source slots and source curves are identified by the frozen input closure.

| Source candidate | Local declared input / SHA256 | Local replay report / SHA256 | Original GPU LUT pixels / SHA256 |
| --- | --- | --- | --- |
| `CharInfo_Env` | `D:/ZMD_unpack/work/native_dxbc_replay/lut-CharInfo_Env.json`<br>`A533BBAAD0224F5C2D50E90339BAD892398ED39027AEF4812D28E68FE0DB3FD2` | `D:/ZMD_unpack/work/native_dxbc_replay/lut-CharInfo_Env/replay-report.json`<br>`5B86B08218EC669E895796DDEE8C298D820ADB1A054E0DBBB749FC79C29AE7C0` | `D:/ZMD_unpack/work/native_dxbc_replay/lut-CharInfo_Env/rt0.raw`<br>`47F9B87D1BA7367B3F8EEA5BFBA81B325CD9BE16B447DB4E958592F9D2B9D47E` |
| `Env_Migrated_CharInfo_Volume` | `D:/ZMD_unpack/work/native_dxbc_replay/lut-Env_Migrated_CharInfo_Volume.json`<br>`F224491EAD582966F66CE723B072BD73E494A8D2D56189643E6F6724865C064D` | `D:/ZMD_unpack/work/native_dxbc_replay/lut-Env_Migrated_CharInfo_Volume/replay-report.json`<br>`13C1877A404A94BA4F5A87D4DFC199039952352E8A3AC4D1F1FE535F583DE67D` | `D:/ZMD_unpack/work/native_dxbc_replay/lut-Env_Migrated_CharInfo_Volume/rt0.raw`<br>`764FDF43CEEDF714B119D454B4674104D6E05A23609C12C567A2EDC4AD2B07B0` |

Of 98,304 RGB components, 76,538 differ between the two LUTs; maximum absolute difference is 0.5244140625. This measures the two candidate LUTs, not a game error or evidence of which phase wins. Priority 600 registration/interpolation/live overrides remain unobserved.

## Linear scene input proof

The source-input report records Unity 6000.3.15f1 / Direct3D11 / RTX 4060 / Linear, PASS, two inputs and zero nonfinite components. Both inputs record `urpPostProcessing=false`. The capture code explicitly disables stock URP post, AA and dithering; enables HDR; uses a linear ARGBFloat render target and a linear RGBAFloat Texture2D; and writes `GetRawTextureData<byte>()` directly. The raw replay input is written before the separate `*-ungraded-display.png` inspection copy receives its explicit `.gamma` conversion. That display PNG is not consumed by the native replay.

| Proof implementation | SHA256 |
| --- | --- |
| `D:/Unity_Fork/HoShader/Tests~/ZMD_URP/Editor/EndfieldNativePostCapture.cs` | `0A408AB699B0A8582B3D7E848DDE7DD3AB4B91A4E9CAA25FDBBD26D6BEC2E97F` |
| `D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/prepare_uber_replay.py` | `662ECCE69B4177FF08A0EB97F6826BC1CD0C3AA2E5B6AABCC88131A405E9FE0A` |
| `D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/run_uber_replay.py` | `ACFD065D98AD13A95EE61A87F4DB3636634F4060EAC5CF46522191FD1D926147` |

Animators are disabled and the saved Overview pose is used. The Overview rest view is 1920×1080, 20° vertical FOV, visor visible. The 1000×1000 portrait is an inspection view at 30.957275390625° with the optional visor disabled; it is not asserted to be another original game camera. Both contain current UPM materials, source-static illumination and the URP shadow adapter, not original game material/shadow output.

| Input | Local untouched Unity RGBA32F / SHA256 | Local D3D top-left RGBA32F / SHA256 |
| --- | --- | --- |
| 1920×1080 | `D:/Unity_Fork/HoShader/Tests~/ZMD_URP/UnityProject/TestResults/NativePostInput/source-overview-rest.rgba32f`<br>`4948D05334C7592A78A682E9512A1FA63DBC43D6C40D722B4763431C00673EAF` | `D:/ZMD_unpack/work/native_dxbc_replay/source-overview-rest-top-left.rgba32f`<br>`A59FF1D611FF8DB513143657E54FFDD425E73907052B1C1AC1ECF0BACBD20A6E` |
| 1000×1000 | `D:/Unity_Fork/HoShader/Tests~/ZMD_URP/UnityProject/TestResults/NativePostInput/portrait-without-visor.rgba32f`<br>`B74E8B403795A970579437365A1BB18F5C0BF2EB661B218D6D787E414E9C735F` | `D:/ZMD_unpack/work/native_dxbc_replay/portrait-without-visor-top-left.rgba32f`<br>`3E9EC93CBF431BB01897881F2104788A6FED987E2ACB989A7627EB2AB4E32C2C` |

The documented normalization is an explicit reversal of whole 16-byte-per-pixel rows from Unity raw storage into D3D top-left storage. An independent byte check for both frozen inputs reproduced the normalized files exactly: there is no component conversion, exposure multiplication, tone map or gamma operation in that normalization. The Uber replay report binds this exact normalized R32G32B32A32_Float image at t0 and the exact original GPU R16G16B16A16_Float candidate LUT at t1. The linear-input evidence establishes this controlled capture path, not equality to an uncaptured game scene.

## Four-corner orientation and alpha controls

A 96×64 asymmetric RGB image carries four exactly representable alpha tags 0.125/0.375/0.625/0.875. All four original VS flip combinations are actually executed. At top-left, top-right, bottom-left and bottom-right quadrant centers, the unchanged original Uber preserves alpha exactly and the four RGB quadrants remain distinct. The runner requires exact alpha equality before executing scene candidates. Vignette is explicitly disabled for these orientation controls only; scene candidates use the recovered source vignette values.

| Original VS flips | Expected and observed quadrant alpha, TL/TR/BL/BR | Exact alpha / distinct RGB |
| --- | --- | --- |
| `[0, 0]` | `[0.125, 0.375, 0.625, 0.875]` | PASS / PASS |
| `[1, 0]` | `[0.375, 0.125, 0.875, 0.625]` | PASS / PASS |
| `[0, 1]` | `[0.625, 0.875, 0.125, 0.375]` | PASS / PASS |
| `[1, 1]` | `[0.875, 0.625, 0.375, 0.125]` | PASS / PASS |

These controls establish the selected flips 0/0 after the explicit row normalization. They do not infer direction from an expected tone-mapped RGB color or simply assume that CPU and GPU row origins agree. Every control has zero nonfinite components. For each full local directory below, the column names identify its exact `replay-report.json`, `rt0.raw` and `encoded-output.png` files.

| Local orientation directory | replay-report.json SHA256 | rt0.raw SHA256 | encoded-output.png SHA256 |
| --- | --- | --- | --- |
| `D:/ZMD_unpack/work/native_dxbc_replay/orientation-f00/` | `925DE163B8C673C10CDB5615C1CC23B548681D46152B9E3D8E476FF256759BB5` | `8B4A19191859DC8D8DF3D39BCDC662955E08CD06DF2EE86527F5128025D37854` | `8619402F910DBE04FE03EC922140D57F539CE37ECD3381DF5FEBBB157EEA666E` |
| `D:/ZMD_unpack/work/native_dxbc_replay/orientation-f10/` | `EE81447797237997F48D626F41F02912A65ED861AE0FEB6813BEA8F230D9C956` | `2E9B52D97E88D511DC3C358903C3834867A81F957DD0BE9568E8472BED5E194A` | `259418571442F8F7A83CC38C2B1F701A05EAE2122DA3CAB12BF72CCE032F177F` |
| `D:/ZMD_unpack/work/native_dxbc_replay/orientation-f01/` | `10A913AF6559DE85AC0C1DA400FC68874D4A0AE7A3D7E0EF050A45821293E79E` | `7DF4E40925D5FBC7603DC5F782DE13CA6025386DE2AB2B2C76CF67C584575107` | `16B09B9466B3B8CC5412B0345C234460AACCD1F7F32E1EAA2E6A43FF21678109` |
| `D:/ZMD_unpack/work/native_dxbc_replay/orientation-f11/` | `74836DC63940094D5FAD143571572212328A54D9205D01DA59679811E38655BD` | `B6D7F561F2F44A48FA7F8646AA8C8970D48905BA8DA48B64811760B0B7E5AFD6` | `BFB0CA8D4951448EF64C18B0712A5F640DE33C9C58DF3B7324A31E13944DD281` |

## Two views × two candidate outputs

All four scene replays use the complete original unchanged Uber304 PS/VS and the actual original-LutBuilder output. Each performs one GPU draw; all output components are finite. The output is RGBA32F, so small negative or above-one values from the original ordered dither are retained in raw output. The original Uber already performs linear-to-sRGB encoding and ordered dither. PNG writing does only clip-to [0,1], `rint(x*255)` and UNorm8 storage: there is **no second gamma conversion**.

For each full local directory below, the three columns identify its exact `replay-report.json`, `rt0.raw` and `encoded-output.png` files. These files remain ignored local artifacts and are not copied into the UPM.

| Local scene-output directory | replay-report.json SHA256 | rt0.raw SHA256 | encoded-output.png SHA256 |
| --- | --- | --- | --- |
| `D:/ZMD_unpack/work/native_dxbc_replay/uber304-source-overview-rest-CharInfo_Env/` | `27A3BFD9E060DA5A06ADC0D16CFFA3C4F8A46A51D8405B2CFF8CCE01670FBE89` | `363EC39E991702AAEC0945DC4C944B0D1E8619497E0DB06AC7F3B4D7E8BA47F7` | `86BA6CA35A2DE0EC09C1B725E38D2D63B56645F0ADE2958CC04740CEC87ED180` |
| `D:/ZMD_unpack/work/native_dxbc_replay/uber304-source-overview-rest-Env_Migrated_CharInfo_Volume/` | `2E4D7864F8F9039640A820A2DD99F1DE32DAA59DBF85357F452FC6CBDDEABD34` | `2165B942F5BAF75E49BBECAD791D1FDC4F01D2F7ACD991C3887F78293AF03DEE` | `F2EBE31F2D5B5675DAD9110B57C04695FBA825F98A0CDA6D9FAC46DF9E5CAAE2` |
| `D:/ZMD_unpack/work/native_dxbc_replay/uber304-portrait-without-visor-CharInfo_Env/` | `4EA40C99FE80AE6DD6B06B15BB5CF2C231712DD53317A8863856C9AF736D6248` | `4D74D77F019190DA7A03BF4679CE99D27403BB4A75022B390C0DD941E6D42CC0` | `46A3358E74E4603C79AAD966579C02F8EBFC10C3AAE263F440C4C64B7D2211F3` |
| `D:/ZMD_unpack/work/native_dxbc_replay/uber304-portrait-without-visor-Env_Migrated_CharInfo_Volume/` | `A3EA16C215A152514A19333D9A5C1FA18BF7715116293A38A08B7A8778FA25D0` | `D917A41EBEFE055FE7BB7E3C333AF0823C9A03E1BBD2E5BFBF2029040FC524B9` | `7C34AA55EC582A9799B305CE5E075BD1778EACD1599880783CC10C81E6881A43` |

| Same input, candidate comparison | Mean absolute encoded-float RGB difference | Maximum absolute difference |
| --- | ---: | ---: |
| `uber304-portrait-without-visor` | `0.008015584200620651` | `0.2907293140888214` |
| `uber304-source-overview-rest` | `0.003333392320200801` | `0.3129555881023407` |

These are candidate-to-candidate differences on the same current-scene input, not UPM-versus-game error. A visually preferred candidate, finite output or a small mean difference does not resolve the environment winner.

## Acceptance boundary

The closed evidence is direct execution of the complete original LUT and Bloom-disabled Uber programs, exact original shader/resource identities, source-authored N32/FP16 LUT construction, two scene inputs × two explicitly retained source candidates, independent four-flip alpha/RGB orientation controls, and a linear-input/single-output-encoding path.

Still open are the real equal-priority environment winner, live global exposure, original source Bloom chain output and resolved settings, same-frame original material/shadow/pose input equivalence, animation across complete frames, and actual package production-post integration. This run deliberately sets global exposure 1 and uses original native304. It cannot be described as the source-authored enabled-Bloom frame, an original game screenshot, full material parity or a production feature already connected to the preview. The package's ordinary preview post remains its separately labeled adapter.

The report `fullOriginalShaderExecution=true` is compatible with `originalGameFrame=false`, `originalMaterialImage=false`, `bloomDisabled=true` and `liveEnvironmentWinnerObserved=false`; all are retained in the aggregate result. This document records existing results and does not claim a new GPU run during documentation.

## Reproduction

The executable/source contracts and required local assets are documented at the exact local tool README below. No original program is copied into this document. A real D3D11 hardware device is required; the tool does not silently choose WARP/CPU. Reruns replace timestamped reports and therefore change report hashes; preserve frozen evidence before rerunning and compare the separately hashed pixel outputs.

| Local tool README | SHA256 at this audit |
| --- | --- |
| `D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/README.md` | `5BFF42F942E096B7DCBC3DFDEF31CF7C4B299C46B5A30CF5F393DB4C7B8DB76A` |

After preparing the local source input closure and frozen linear scene inputs, the documented post-only sequence is:

```powershell
dotnet build D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/EndfieldNativeShaderReplay.csproj -c Release
python D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/prepare_post_replay.py
& D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/bin/Release/net10.0-windows/EndfieldNativeShaderReplay.exe D:/ZMD_unpack/work/native_dxbc_replay/lut-CharInfo_Env.json
& D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/bin/Release/net10.0-windows/EndfieldNativeShaderReplay.exe D:/ZMD_unpack/work/native_dxbc_replay/lut-Env_Migrated_CharInfo_Volume.json
python D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/prepare_uber_replay.py
python D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/run_uber_replay.py
```

The source closure SHA is intentionally frozen by the preparation tools. Do not regenerate it and silently substitute different source bytes to make an old recorded hash pass. New scene captures, phases, exposure/Bloom conditions or shader changes require separately named evidence and a new stated acceptance boundary.

## Follow-up: captured native352 bindings, not a new replay — 2026-11-15

The later [live post binding audit](LivePostBindings.md) identifies the actual native352 BLOOM+VIGNETTE route in the existing `FrameAnalysis-2026-11-15-014558` and `FrameAnalysis-2026-11-15-014649` captures, together with captured exposure 1, dimensions/VS flips/output format, exact post CB inputs and the 17-dispatch original Bloom graph. These observations apply only to those two frames. They do not relabel the native304 results above: their exposure remains a controlled input, Bloom remains disabled, and their original replay hashes and acceptance boundary are unchanged.

The [ignored complete binding contract](../../../../Tests~/ZMD_URP/Research/LivePostBindingAudit_20261115/live-post-bindings.json), SHA256 `848961F5D4EB9D766C241AF2F8A0AEE00D4C7EC99384B0AF3889CE38D30803CD`, preserves actual physical CB bytes/offsets and each observed Bloom resource link for a separately named future 352/Bloom replay. The active LUT winner and HDR/Bloom/LUT/output pixels remain missing; no builder action with bound grading CB was observed. This is binding evidence, not successful 352 execution, production integration or original-frame visual parity. No new GPU run was performed by this follow-up.
