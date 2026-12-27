# Effect URP GPU validation

## Body, outline and MatCap additional lights

Copy `Editor/EffectAdditionalLightChecks.cs` into `Assets/Editor` of a disposable
`D:/Temp/` Unity 6000.3 / URP 17.3 host. Set `HO_EFFECT_ADDITIONAL_REPORT` to a fresh
absolute JSON path outside Assets and run `EffectAdditionalLightChecks.Run` with a
D3D11 or D3D12 graphics device. It creates only temporary scene objects and materials.

The real-camera HDR checks compare the three production paths under Forward
per-pixel, Forward per-vertex and Forward+ lighting. Positive light-on controls cover
point/spot lights and the Forward+ additional-directional loop. Negative controls
cover independent lighting flags, body-flag isolation, additional strength,
saturation, HDR peak limits, range, rendering layers (pixel/Forward+) and spot
cookies. Per-light band checks verify that MatCap can receive a front additional
light while the absent main light's band is dark, and that outline/MatCap keep
their independent shadow controls. Multiple-light controls verify group limits
and a single Multiply blend after summation. Pixel/Forward+ native-atlas controls
use a shadows-only occluder and independently disable cast reception; the fixture
clears the optional Ho surface-receiver classification only for those controls.
Nine explicit fragment variants cover native/Ho body reception and native outlines
with five layers, cookies, light layers and additional shadows. Run
`EffectPassRegressionChecks` alongside this fixture to cover all 24 existing MatCap
blends and pass compilation.

## Screen shadow receiver

In separate isolated Unity 6000.3.15f1 stock URP and HoURP projects, copy `Editor/EffectScreenShadowChecks.cs`
to `Assets/Editor`. Set `HO_EFFECT_SCREEN_SHADOW_OUTPUT` to a fresh directory and run
`EffectScreenShadowChecks.Run` in batch mode with a D3D12 device. Install Extensions in the HoURP project.
The fixture reads the installed ABI, checks native and screen bindings, and compares directional Hard and
PCF shadows, cutout coverage, transparent fallback and Spot shadow scope. The result directory contains
`effect-screen-shadow.json` and D3D fragment binaries.

The fixture uses `EffectMaterialUtility.SyncScreenShadowSurface` to classify opaque and cutout bodies with
depth write, opaque blending and an opaque queue. Outline and transparent surfaces use native reception.
For its native image control it clears the classification keyword on its temporary material and checks
that resynchronizing preserves render queue and depth write.

## Historical preview baseline

The local-keyword preview fixture lives at HoShader `a6a1699` and needs the matching HoURP and Extensions preview packages.
On Unity 6000.3.15f1 D3D12, the screen and legacy paths differed by at most 0.000482 for
opaque Hard, 0.002675 for both opaque and cutout PCF High, and 0.000052 for a native Spot.
Cutout retained the same 4,452 visible pixels. Transparent fallback and Spot Main versus a missing
punctual atlas matched exactly. With main and additional shadows both enabled, the managed fragment had zero
shadow comparison instructions. The legacy fragment had 16 main and 16 additional comparisons.

## Render-pass regressions

Copy `Editor/EffectPassRegressionChecks.cs` to a disposable `D:/Temp/` Unity 6000.3 / URP 17.3 host with both Effect packages installed. Set `HO_EFFECT_PASS_REPORT` to a fresh absolute JSON path outside Assets and invoke `EffectPassRegressionChecks.Run` with a D3D11 or D3D12 graphics device. It saves no assets or scenes.

The fixture draws the production passes to verify premultiplied/additive fog coverage in both pipelines, all 24 MatCap blends with black/white masks and independent mask ST, perspective/orthographic Ho eye depth, and visible/Ho Decal Front Only outline coverage. The outline depth control includes extrusion and depth bias. It also compiles every pass with one and five layers, including the new URP motion pass. Actual frame-history velocity is covered by the shared material motion regression.

Use a disposable Unity 6000.3 project with URP 17.3 and this package installed. Copy
`Tests~/Editor/EffectURPValidation.cs` into that project's `Assets/Editor` and run it with a graphics device.
The runner creates and assigns a Universal Renderer and pipeline asset, runs the GPU checks in a temporary
scene, and exits the editor on completion. It does not save scenes or demo assets.

```powershell
$env:HO_EFFECT_VALIDATION_OUTPUT = '<output directory>'
& '<path to Unity.exe>' -batchmode -projectPath '<test project>' -force-d3d11 `
    -executeMethod EffectURPValidation.Run -logFile '<path to editor log>'
```

`validation.txt` lists completed GPU and shader checks; `failure.txt` records the first failed check.
Install the BIRP package alongside this one to exercise the optional shader-switch and coexistence checks.

## Optional production GD integration

Install `HoUrpExtension` into a disposable HoURP 17.3 project and copy
`Editor/EffectURPGeometryDataValidation.cs` to `Assets/Editor`. Run
`-executeMethod EffectURPGeometryDataValidation.Run`. Override its output directory with
`HO_EFFECT_GD_VALIDATION_OUTPUT` if needed. This separate fixture deliberately uses the real
`HoGeometryDataOutlineCorrection`, registry and `HoGeometryDataRendererFeature` rather than
mocking the published buffers. Do not copy it into a project without the GD producer package.

It compares rendered GD direction/thickness with RGBA reference images, covers mirrored transforms,
tangent handedness, raw alpha/zero-width deletion, material submeshes, Forward+, instancing, skinned
meshes and invalid/missing/disabled bindings. The ordinary fixture also checks that selecting GD
without the optional producer installed falls back to mesh normals and unmodified width.
