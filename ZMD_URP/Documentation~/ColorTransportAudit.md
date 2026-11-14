# Captured material color transport audit

Date: 2026-11-15. Scope: the isolated preview's saved-material import and GPU uniform transport. This is not a full character-image or material-shading parity result.

## Finding and fix

A real D3D11 readback disproved the suspected second linearization of the three iris HDR colors. In the tested Linear project, the target shader's `[HDR] Color` properties upload the saved RGB values unchanged. The ordinary `Color` property `_SDFRimColor` converts saved RGB to linear, preserving alpha.

The three existing iris values already equal their captured PS b6 values, including MatCap alpha. Changing them would introduce a defect. The actual mismatches were the preview import of these source shader/field pairs:

| Source shader | Source/target field | Saved-before GPU | Captured GPU value | Maximum absolute error before |
| --- | --- | --- | --- | ---: |
| `HGRP/CharacterNPR_Hair` | `_AnisotropyColor2` | `(0.25, 0.2149999887, 0.1749999970, 1)` | `(0.0508760884, 0.0379723124, 0.0258428734, 1)` | 0.1991239190 |
| `HGRP/CharacterNPR` | `_EmissionColor` | `(1, 0.8947368264, 0, 1)` | `(1, 0.7770375013, 0, 1)` | 0.1176993251 |

`Tests~/ZMD_URP/Editor/EndfieldOriginalMaterials.cs` now applies `Color.linear` exactly once for these two source shader/field pairs, only when the active project color space is Linear and the destination is an HDR Color property. Alpha is preserved. The conversion is made from the immutable serialized source input during `Apply`, so repeating import does not re-linearize the previous destination value.

No production ShaderLab property or HLSL math was changed. The Eye-family `_EyeHighLightColor`, `_EyeScatteringColor` and `_MatcapColor` mappings remain unchanged. Ordinary `_SDFRimColor` continues to use Unity's ordinary Color transport.

The `unity_resource_settings.json` material records contain render queue, instancing, GI, tags and disabled passes, but **no original ShaderLab property flags**. Consequently this is an explicit capture-backed contract limited to the observed source shader/field pairs, not a generic inference from source HDR flags. The nontrivial emission sample was Cloth04; Hair supplied the nontrivial secondary anisotropy sample. Other source families and Gamma-project behavior were not validated or generalized.

Each converted field receives an import audit note stating the conversion, the preserved alpha, the source shader/field limitation and the absence of source property flags.

## Real GPU method

`Tests~/ZMD_URP/Editor/EndfieldMaterialColorGpuReadback.cs` generates a temporary probe shader that:

1. Copies the complete production `Properties` block verbatim and verifies all property names, types and flags against the production shader.
2. Includes the unchanged production `EndfieldInput.hlsl`, including its `UnityPerMaterial` CBUFFER declarations.
3. Returns `_EyeHighlightColor`, `_EyeScatteringColor`, `_EyeMatcapColor`, `_SDFRimColor`, `_AnisotropyColor2` and `_EmissionColor` in six pixel columns, without lighting, textures, fog or postprocessing.

The test uses `Material.CopyPropertiesFromMaterial` on four real saved materials: Iris, Body, Hair and Cloth04. It then creates four independent material assets through the real `EndfieldOriginalMaterials.Apply` importer and probes those fresh assets in a second phase. It does not simulate the fix by manually setting colors.

The single probe pass is compiled synchronously once before the first draw. Each material is drawn exactly once with a single `DrawProcedural` triangle; there is no warmup. The eight draws target a 6×2 `R32G32B32A32_SFloat` render texture with `sRGB=false`, followed by `RGBAFloat` linear readback. The report records serialized values, `GetColor`, `GetVector`, copied material values, GPU values, captured values, errors, flags, source hashes and raw GPU readback hashes.

Observed execution environment:

- Unity `6000.3.15f1`.
- NVIDIA GeForce RTX 4060.
- Direct3D11, `Direct3D 11.0 [level 11.1]`.
- Active color space `Linear`.
- Absolute comparison tolerance `2e-5`.

## Results

The authoritative before/fresh-after result is in the ignored isolated project:

`Tests~/ZMD_URP/UnityProject/TestResults/MaterialColorGpuReadback/20261114T184258491Z/material-color-gpu-readback.json`

| Phase | Draws | Uniform observations | Observations linked to captured fields | Linked fields matching capture | Transport validation | Captured inputs match |
| --- | ---: | ---: | ---: | ---: | --- | --- |
| `saved-before` | 4 | 24 | 6 | 4/6 | true | false |
| `fresh-import-after` | 4 | 24 | 6 | 6/6 | true | true |

Each of the six linked field observations retains both existing game-frame references. The 24 observations per phase are six fields across four materials; fields without a corresponding original selected-program alias are explicitly not counted as captured matches.

All six fresh linked fields match both captured frames with **maximum absolute error 0**:

| Real material | Field | Fresh GPU RGBA |
| --- | --- | --- |
| Iris | `_EyeHighlightColor` | `(2.2485995293, 1.8228976727, 1.5920084715, 1)` |
| Iris | `_EyeScatteringColor` | `(0.8274509907, 0.9098039269, 0.6588235497, 1)` |
| Iris | `_EyeMatcapColor` | `(0.2337353379, 0.3922500610, 0.7417948842, 0.5490196347)` |
| Body | `_SDFRimColor` | `(0.5394796133, 0.2663556635, 0.1746473908, 1)` |
| Hair | `_AnisotropyColor2` | `(0.0508760884, 0.0379723124, 0.0258428734, 1)` |
| Cloth04 | `_EmissionColor` | `(1, 0.7770375013, 0, 1)` |

The report deliberately separates `transportValidationPassed=true` from the overall `capturedInputsMatch=false`: the latter includes the preserved defective before phase. `freshImportedInputsMatch=true` identifies the corrected fresh fixtures. No ambiguous overall `passed` flag is used in the current report schema.

The before/fresh-after probe did not rewrite existing scene `.mat` assets. New fixtures were retained under `Assets/__EndfieldMaterialColorFresh` inside the ignored project, and each probed asset's before/after hash is recorded. The subsequent preview rebuild and its separate GPU verification are recorded below.

## Generated preview after the fix

The real isolated preview was rebuilt with the corrected importer. Its previous generated scene/material assets were retained under `TestResults/CapturedColorPreview-20261115-024420/generated-preview-before`, outside `Assets`. New scene evidence and 22 images are under `TestResults/CapturedColorPreview-20261115-024420/after`.

The run retains the actual Endfield menu stage and all three supplied motion clips. Forward, Forward+ and Deferred graphics checks passed with zero custom Renderer Features and no error-pink/nonfinite image observations. The three prepared clips have measured maximum skinned-vertex motion of approximately `.19920 m`, `.68145 m` and `.08938 m`; these establish working motion, not equivalence to an animated captured game frame.

The newly generated, saved scene materials were then loaded by a separate Unity process and run through the same GPU probe at:

`TestResults/MaterialColorGpuReadback/generated-scene-after-20261115-024636/material-color-gpu-readback.json`

Both its saved-material phase and its independent fresh-import phase match all six captured-linked fields, with maximum absolute error **0**. It records `transportValidationPassed=true`, `capturedInputsMatch=true` and `freshImportedInputsMatch=true`, with 48 observations and eight draws. This verifies the fix reached the actual generated materials; it does not replace the earlier frozen before/fresh-after evidence.

| Additional evidence | SHA256 |
| --- | --- |
| Regenerated scene material GPU report | `76F47078EC80FD4B042778F1C8043572E26BA4939102295F33492A6758E9A40F` |
| New preview `validation.txt` | `BCDC1C060E6932FE8EB976522AA95D746D93F89C3E2E4663E38671DAA50447A2` |
| New portrait `02-forward-portrait.png` | `C205217155A75B99A34EFDB900DBED3439CC7BD7CCC3ECA7BC13D94D045F82D9` |
| New source-rest view `10-source-overview-rest.png` | `A86D3CD408D3693CBB1859CF01A116CEA2A03A61A1B39734AF8970535C120651` |

Visual inspection of the portrait and source-rest view still shows a prominent face shadow stripe defect. The original HairT secondary material is still not independently instantiated in this generated scene, and native screen/depth/shadow input closure remains open. The preview therefore remains a working research scene, **not** a complete rendering-restoration acceptance result. The images are not presented as a controlled before/after pixel comparison.

## Frozen evidence

| Item | SHA256 |
| --- | --- |
| Authoritative v3 GPU result JSON | `59524E17316E9968D3DC971CAEC9DD17E66E9698C2A451C484E3057112FD3479` |
| `EndfieldCharacter.shader` used by probe | `C43044E59603C23F407D9AB855C0A59D0CBA08AFBF8F88FEFE588767690B7361` |
| `EndfieldInput.hlsl` used by probe | `8A4B03271628A219CA11D5DC3DD604B35CAA4FE675C445E9B881A2E806A8CC25` |
| Production Properties block, UTF-8 bytes | `17AD1B10EB429C46C754544BCF6D21CBE93B7F46A35595828571D31DA843269A` |
| Generated probe shader text | `057CF697ACF9127D97854CB7957483DCCA9C576377082277F6F89CCED1C2C695` |
| Fixed importer used by real fresh import | `EFDE599DE438EF030508759CF6029EFC112C6B15CBC01BF457F28EF8B304CAFE` |
| Frozen captured semantic JSON (`character-cb-semantics-20261115-final`) | `8CC3F3F594149B1FFCFE54E8237367901B6646FACC7FC3983DBD1A15DB04BC12` |

The semantic JSON is stored at `D:/ZMD_unpack/work/live_capture_20261114/character-cb-semantics-20261115-final/character-cb-semantics.json`; its entries retain PS b6 window hashes, registers, aliases and draw events. The probe's ordinary raw GPU files and generated shader text are retained beside its result JSON.

Historical first and second probe runs are preserved at `20261114T183742953Z` and `20261114T183902862Z`. The first run's raw measurements are valid, but its initial assertion incorrectly expected every Color to linearize; its false result was not hidden or overwritten. The second run corrected the transport expectation. The v3 before/fresh-after report supersedes their result-flag conventions and preserves the original saved-material defects explicitly.

## Reproduce

Copy the maintained probe and importer from `Tests~/ZMD_URP/Editor` into the ignored project's `Assets/Editor`, then launch Unity in hidden batch mode with D3D11. Supply a new output directory; the tool rejects existing result directories.

Required Unity arguments:

```text
-batchmode -force-d3d11
-projectPath D:/Unity_Fork/HoShader/Tests~/ZMD_URP/UnityProject
-executeMethod HoShader.ZMD.Tests.EndfieldMaterialColorGpuReadback.Run
-endfieldColorSemantics D:/ZMD_unpack/work/live_capture_20261114/character-cb-semantics-20261115-final/character-cb-semantics.json
-endfieldColorReadbackOutput <new isolated result directory>
-logFile <new isolated log path>
```

Do not use `-nographics`: this check requires the real graphics device. In Windows PowerShell use `Start-Process -WindowStyle Hidden` so the isolated editor does not take focus from the game. This test never operates on the game process or triggers a game capture.
