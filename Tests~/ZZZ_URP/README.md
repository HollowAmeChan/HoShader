# ZZZ URP Independent Validation

This isolated project verifies the package shader and XiaoZhao (`照`) export without importing the ZMD or WUWA renderers. The accepted baseline is Unity `6000.3.15f1` with official URP `17.3.0`.

The current local run passed 14/14 Editor checks and the standalone Windows Player animation and screenshot audit. It maps all eight native material slots, restores Body 2 and Face source submesh partitions, and uses zero Renderer Features. The fixed screenshots and JSON reports stay under `D:\ZZZ_unpack\work\render-validation`; the project and build are ignored by Git.

## Reproduce

Run these commands from the HoShader repository root in PowerShell. Game export inputs must exist at `D:\ZZZ_unpack\extracted\3.3.0\XiaoZhao\native-run-03`.

```powershell
& '.\Tests~\ZZZ_URP\Editor\Stage-XiaoZhaoInputs.ps1'

& 'C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe' `
  -batchmode -quit `
  -projectPath 'D:\Unity_Fork\HoShader\Tests~\ZZZ_URP\UnityProject' `
  -executeMethod HoShader.ZZZPreview.ZZZCharacterPreviewBuilder.BuildAndValidate `
  -logFile 'D:\ZZZ_unpack\work\render-validation\unity-editor-validation.log'

& 'C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe' `
  -batchmode -quit `
  -projectPath 'D:\Unity_Fork\HoShader\Tests~\ZZZ_URP\UnityProject' `
  -executeMethod HoShader.ZZZPreview.ZZZCharacterPreviewBuilder.BuildPlayerAudit `
  -logFile 'D:\ZZZ_unpack\work\render-validation\unity-player-build.log'

& '.\Tests~\ZZZ_URP\UnityProject\Build\XiaoZhaoPreview.exe' `
  -zzzValidate `
  -zzzReport 'D:\ZZZ_unpack\work\render-validation' `
  -screen-width 1280 -screen-height 800 -screen-fullscreen 0
```

`unity-editor-report.json` records the resolved URP source, source FBX and manifest hashes, mesh/slot mapping, screenshot hashes, animation sample signatures and every Editor check. The Player writes `unity-player-report.json` and `xiao-zhao-player.png`; it exits nonzero when controller/avatar, shader, feature count, mesh or bone motion, or screenshot-content checks fail.

## Tracked Sources

`Editor/Stage-XiaoZhaoInputs.ps1`, `Editor/Source~/ZZZCharacterPreviewBuilder.cs`, and `Runtime~/XiaoZhaoPlayerAudit.cs` are reproducible harness sources. Extracted FBX, textures, materials, generated Unity assets, reports, screenshots, and Player build output remain local and are not committed. `ProjectTemplate~/Packages/manifest.json` pins the local UPM package and official URP dependency.

The visual output is a feature-free candidate formula, not recovered game shader parity. Remaining unknowns are listed in [`XiaoZhaoSurfaceContract.md`](../../ZZZ_URP/Documentation~/XiaoZhaoSurfaceContract.md) and [`FeatureResearchBacklog.md`](../../ZZZ_URP/Documentation~/FeatureResearchBacklog.md).
