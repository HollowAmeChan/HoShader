# Effect URP GPU validation

Use a disposable Unity 6000.3 project with URP 17.3 and this package installed. Copy
`Editor/EffectURPValidation.cs` into that project's `Assets/Editor` and run it with a graphics device.
The runner creates and assigns a Universal Renderer and pipeline asset, then writes the demo scene
and prefab into the test project. It reopens the scene to validate the saved material assignments.
It exits the editor on completion.

```powershell
$env:HO_EFFECT_VALIDATION_OUTPUT = '<output directory>'
& '<path to Unity.exe>' -batchmode -projectPath '<test project>' -force-d3d11 `
    -executeMethod EffectURPValidation.Run -logFile '<path to editor log>'
```

`validation.txt` lists GPU and asset checks; `failure.txt` records the first failed check. The output also
includes the double outline and Cosmic Cat sample captures. Install the BIRP package alongside this one
to exercise the optional shader-switch and coexistence checks.
