# Reproducible LUT checks

Use a disposable Unity 6000.3 / URP 17.3 project with this package installed.

1. Copy `Editor/*.cs` to the project's `Assets/Editor/`.
2. Copy `SkinLutPlayerCheck.cs` to `Assets/` (outside Editor).
3. Run Unity batchmode with `-executeMethod SkinLutValidation.Run`. It creates test-only assets and a stock URP pipeline in `Assets/SkinLutChecks` and writes GPU outputs to `TestResults/SkinLut`.
4. Run `-executeMethod SkinLutBuildValidation.Run` to generate the curve comparison scene and build a Windows development player. Windows build support must be installed.
5. Run that player with `--skin-lut-check -batchmode -force-d3d11`. The check renders into an explicit target, verifies built LUT references and rendered skin pixels, and exits with code 0/1. The test hook is inactive unless the explicit flag is present.

These scripts deliberately alter only the disposable test project's rendering configuration. The product's scene-generator menu keeps the user's existing URP configuration and prompts to save a modified scene.

The assets/Undo/persistence checks, three rendering paths, native shadows and AO grade checks are distinct from the comparison/player checks. Multiple freshly baked curve materials are checked together after actual SRP render-frame warmup; LUT dimensions are stored explicitly in UnityPerMaterial. Captures disable asynchronous placeholder compilation. Batchmode uses explicit render requests rather than relying on a Game View/screen render loop.

`Tests~` is ignored by Unity and is not automatically compiled into the product. No external shaders or research assets are used. Primitive captures validate shading mechanics, not final character-skin quality or performance.

The current first lookup is a Unity Gradient stored together with its texture inside each .mat. Checks include independent material copies, authored gradient endpoints and custom empty palette persistence. The fixed PNG lookup uses Y only for cool/warm color selection.

Specular regression also checks convex dual-lobe weights, zero-oil/sharpness/strength, local oil masking, received shadows, additional lights, distinct probe mip sampling, and normal-variance specular filtering across Forward/Forward+/Deferred.
