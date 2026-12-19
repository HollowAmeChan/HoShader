# Ho Shadows material checks

Use a disposable Linear Unity 6000.3.15f1 project with D3D12, HoURP 17.3, the matching config package, HoUrpExtension, Skin, Environment and Cloth. Copy the C# files from this directory’s `Editor` folder into `Assets/Editor`. These test dependencies do not change the material packages’ installation requirements.

Set the output variable for each run to a new, empty, absolute directory outside `Assets`. For example, with `$project` and `$out` set in PowerShell, run

```powershell
$env:HO_SHADOWS_PILOT_OUTPUT = Join-Path $out 'materials'
New-Item -ItemType Directory -Path $env:HO_SHADOWS_PILOT_OUTPUT | Out-Null
unity run $project --editor-version 6000.3.15f1 --timeout 900 --no-tail -- -force-d3d12 -executeMethod HoShadowsMaterialChecks.Run
```

| Entry point | Output variable | Evidence |
| --- | --- | --- |
| `HoShadowsMaterialChecks.Run` | `HO_SHADOWS_PILOT_OUTPUT` | `materials-gpu.json` and `materials-d3d-fragment.json`. Skin and Environment receivers, including invalid inputs, restored lighting, cutout and synthetic RT candidates. |
| `HoShadowsMaterialBytecode.RunBatch` | `HO_SHADOWS_PILOT_OUTPUT` | Set `HO_SHADOWS_PILOT_ADDITIONAL_BYTECODE=1` and `HO_SHADOWS_PILOT_SOFT_PUNCTUAL=1` for additional light and soft shadow fragment variants. |
| `HoShadowsAdditionalMaterialChecks.Run` | `HO_SHADOWS_ADDITIONAL_MATERIAL_OUTPUT` | `additional-material-report.json`. Point and spot lights on Skin, Eye, Cloth and Environment in Forward and Forward+. |
| `HoEyeScreenShadowChecks.Run` | `HO_SHADOWS_EYE_OUTPUT` | `eye-screen-shadow.json`. Transparent Eye, depth write, anonymous receivers and directional and local light changes. |
| `EyeEarlyScreenShadowSmoke.Run` | `HO_EYE_EARLY_OUTPUT` | `report.json`. Early and regular Eye layers, coverage holes, occlusion and owner removal. |

Require a successful editor exit and `passed: true` in each report. The main fixture sets the Ho Shadows master and regular switches in a transient Volume Profile. Synthetic ray candidates isolate the receiving shader. Run the extension’s DXR checks separately for scene construction, tracing and denoising.
