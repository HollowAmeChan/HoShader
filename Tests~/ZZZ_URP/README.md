# ZZZ URP Independent Validation

This isolated project verifies the package shader and XiaoZhao (`照`) export without importing the ZMD or WUWA renderers. The accepted baseline is Unity `6000.3.15f1` with official URP `17.3.0`.

The current material input build passes 17 Editor checks and retains the earlier 78/78 live Editor Play Mode interaction baseline. Viewer interaction development is paused. It maps all eight native material slots, restores Body 2/Face partitions and native vertex colors on all four visible meshes, and uses zero Renderer Features. Screenshots and JSON reports stay under `D:\ZZZ_unpack\work\render-validation` and `work\material-validation`; the project and build are ignored by Git. The standalone Player animation/screenshot audit remains a separate command below.

This is also the permanent interactive Viewer project. Open it with `D:\ZZZ_unpack\open_zzz_viewer.bat` or `ZZZ_URP/Tools~/Viewer.ps1 -Action Open`, then enter Play Mode. The built-in control panel provides clip playback, scrubbing, speed, camera orbit/zoom, and reset.

The UI Toolkit layout follows the WUWA/ZMD viewers: a motion sidebar, central viewport, camera presets, and a bottom transport with source-frame stepping. The current list contains the single validated `UI_MainPage_01` clip. Drag the viewport to orbit, Shift-drag or middle-drag to pan, and scroll to zoom. Space plays/pauses, Left/Right step source frames, F resets, and H toggles the interface. Camera controls ignore UI pointer hits.

The scene uses a named outer `ViewerUnits` transform at 100x for local viewing units; the imported FBX and character/weapon source hierarchy are preserved. Framing uses freshly baked character geometry, excludes Weapon/HairShadow from automatic body framing, and defaults to a centered upper-body close-up. Wider upper-body, full-body, and face presets are available. The weapon retains its source visibility and pose at startup; the checkbox changes only its Renderer visibility. Weapon-specific tracks, attachment logic, and frame-to-clip correspondence remain unverified. A screenshot from another animation is not evidence for forcing its pose or visibility.

`Viewer.ps1 -Action ValidateUI` enters real Editor Play Mode and exercises the actual UI Toolkit controls, including pause/time retention, scrubbing, frame stepping, speed, looping, FOV, presets, and source preservation. It writes `viewer-interaction-report.json`. Its injected UI events do not substitute for the separate native mouse/keyboard check.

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
