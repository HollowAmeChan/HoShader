# Environment URP GPU smoke

Run these probes in disposable Unity 6000.3.15f1 projects with Linear color space and URP 17.3.0. Use the registry URP package for the current native-shadow assertions in `EnvironmentGraphicsSmoke.cs`. The historical HoURP invocation of that fixture uses HoShader `a6a1699` and the matching preview packages. Install Environment URP through Package Manager, then copy the fixture into `Assets/Editor`. The script replaces the active scratch scene with its generated fixtures.

```powershell
unity run D:/Scratch/EnvironmentStock --editor-version 6000.3.15f1 --timeout 360 --log-file D:/Scratch/environment-stock.log --no-tail -- -force-d3d11 -executeMethod EnvironmentGraphicsSmoke.Run -environmentEvidence D:/Scratch/EnvironmentStockEvidence -environmentRequireHoPasses
unity run D:/Scratch/EnvironmentHo --editor-version 6000.3.15f1 --timeout 360 --log-file D:/Scratch/environment-ho.log --no-tail -- -force-d3d12 -executeMethod EnvironmentGraphicsSmoke.Run -environmentEvidence D:/Scratch/EnvironmentHoEvidence -environmentRequireHoPasses
```

Each invocation renders the same fixtures through Forward and Forward+. Expect `ENVIRONMENT_GRAPHICS_OK` and exit code zero. Evidence PNGs capture the original mesh and colored outline, width mask, Cutout, and red/blue lights with and without a red-light blocker. On stock URP the log reports measured outline pixels, unchanged DepthNormals and HoGeometryBuffer, isolated native shadow RGB and native visibility parity across Cast Scope values.

The diffuse limit fixture checks a directional light and two bright point lights. It verifies the albedo-scaled ceiling, parity with native lighting when the ceiling is high, independent direct specular and HDR emission, and single alpha multiplication in premultiplied transparency.

Add `-environmentCheckPlanar` to the graphics smoke or run `EnvironmentGraphicsSmoke.RunPlanarCompatibility` for the focused probe. Pass `-environmentEvidence` followed by an output directory. The focused probe compares Forward and Forward+, checks that only the compatibility shader binds the old capture texture, and verifies the renderer property-block switch on an opaque and a premultiplied transparent mesh. It also checks ordinary custom cubemap reflection, realtime AO, and Ho SurfaceBuffer outputs. The Ho capture camera, reflection producer, and scene rebakes need separate integration checks.

Run `python Environment_URP/Tests~/test_legacy_planar_scope.py` from the repository root to check ShaderLab pass parity, shader GUIDs, and the scope of the compatibility properties.

Add `-environmentCheckOutlineAov` to read both outline attachments and compare outside coverage to the physical geometry buffer. Add `-environmentCheckMaterialBuffers` to exercise ObjectBuffer owner and keyword layouts and SurfaceBuffer roughness, metallic, F0, HDR emission, owner, and Cutout validity.
## Meta, Lightmap and Windows Player

Copy `EnvironmentMetaSmoke.cs` into `Assets/Editor` in the Ho scratch project and run `EnvironmentMetaSmoke.Run` with a graphics device. The GPU probe compiles the Meta pass and reads opaque and cutout albedo and HDR emission.

Copy `EnvironmentLightmapSmoke.cs` into the same scratch project to generate a static scene and bake a real Lightmap with the Progressive CPU lightmapper. The fixture checks the rendered scene with the baked map, with the map unbound, with Environment indirect diffuse strength set to zero, and with a ceiling on baked diffuse.

Copy `EnvironmentPlayerBuild.cs` into `Assets/Editor` and `EnvironmentPlayerPixels.cs` under `Assets` of the stock scratch project. The fixture saves a Forward+ scene with an opaque outlined sphere, an alpha-clipped card, and a material with Full Cast Scope.

```powershell
unity run D:/Scratch/EnvironmentHo --editor-version 6000.3.15f1 --timeout 280 --log-file D:/Scratch/environment-meta.log --no-tail -- -force-d3d12 -executeMethod EnvironmentMetaSmoke.Run
unity run D:/Scratch/EnvironmentHo --editor-version 6000.3.15f1 --timeout 420 --log-file D:/Scratch/environment-lightmap.log --no-tail -- -force-d3d12 -executeMethod EnvironmentLightmapSmoke.Run -environmentEvidence D:/Scratch/EnvironmentLightmapEvidence
unity run D:/Scratch/EnvironmentStock --editor-version 6000.3.15f1 --timeout 900 --log-file D:/Scratch/environment-player-build.log --no-tail -- -nographics -executeMethod EnvironmentPlayerBuild.Run -environmentPlayerPath D:/Scratch/EnvironmentPlayer/EnvironmentPlayer.exe
$player = Start-Process -FilePath D:/Scratch/EnvironmentPlayer/EnvironmentPlayer.exe -ArgumentList @('-batchmode','-force-d3d11','-screen-width','192','-screen-height','96','-logFile','D:/Scratch/environment-player.log','-environmentPlayerEvidence','D:/Scratch/EnvironmentPlayer/fixture.ppm') -PassThru -Wait -WindowStyle Hidden
if ($player.ExitCode -ne 0) { throw "Environment Player smoke exited with $($player.ExitCode)." }
```

## Historical Ho ShadowCast atlas

This atlas-specific test and its readback shader are pinned to HoShader `a6a1699` and matching Extensions with the legacy atlas provider. Copy both files from that snapshot. The promoted package provides screen-shadow reception for opaque and cutout surfaces and keeps native reception for transparent surfaces.

Install lilToon URP Extensions alongside Environment in the disposable Ho project. Copy `EnvironmentHoShadowSmoke.cs` into `Assets/Editor`. To record shader-side coverage and native keyword values per published light index, also copy `EnvironmentHoShadowReadback.shader` under `Assets`.

```powershell
unity run D:/Scratch/EnvironmentHo --editor-version 6000.3.15f1 --timeout 340 --log-file D:/Scratch/environment-ho-shadow.log --no-tail -- -force-d3d12 -force-d3d12-debug -executeMethod EnvironmentHoShadowSmoke.Run -environmentEvidence D:/Scratch/EnvironmentHoShadowEvidence
```

The fixture renders a real point-light atlas and a four-cascade secondary-directional atlas. It compares the red light against the unaffected blue light, tests the material switch with an active atlas, and disables the feature to verify native fallback. One directional case adds a green point light to cover both atlas families in the same frame.

## Verification record

Unity `6000.3.15f1`, NVIDIA RTX 4060, 2026-11-25.

| Check | Result | Log in `D:/Temp/EnvironmentUrpValidation` |
| --- | --- | --- |
| Stock URP 17.3.0, D3D11 Editor | Forward and Forward+ passed native light isolation and Ho fallback, 4 px outline, Cutout and Ho buffer MRT checks. | `Stock-d3d11-08.log` |
| HoURP 17.3.0, D3D12 Editor | Forward and Forward+ passed the same checks with the moved package and independent cubemap and planar receivers. The green/blue channels measured `(0.50, 0.25)` for the cubemap, `(1, 1)` for planar, and `(1.50, 1.25)` with both enabled. | `Ho-d3d12-09.log` |
| Diffuse light limit, stock D3D11 and Ho D3D12 | Forward and Forward+ measured the capped linear RGB `(0.350, 0.525, 0.175)` against stock native HDR peak `451.047` and Ho peak `19.824`. Direct specular and HDR emission remained independent. Premultiplied alpha `0.25` scaled the capped RGB once. The stock probe and planar result was identical with the ceiling enabled. | `stock-diffuse-ceiling-05.log`, `ho-diffuse-ceiling-04.log` |
| Meta, D3D12 Editor | GPU readback preserved opaque linear albedo `(0.4, 0.6, 0.8)` and HDR emission `(1.5, 0.25, 0)`. Both respected the Cutout hole. | `ho-meta-d3d12-01.log` |
| Progressive CPU Lightmap, HoURP D3D12 Forward+ | Unity baked and bound a 64×64 color lightmap to an opaque static Environment quad. With realtime light disabled, the center was linear RGB `(0.960, 1.535, 1.919)` and the diffuse ceiling reduced it to `(0.375, 0.600, 0.750)`. Unbinding the map or setting Environment indirect diffuse strength to zero produced black. | `ho-lightmap-diffuse-ceiling-02.log` |
| Stock URP Win64 Mono, D3D11 Player | Build and runtime exited zero. Readback produced the opaque blue body, black Cutout hole, red kept area, and 652 green outline pixels. The serialized Ho ShadowCast keyword was enabled on the rendered opaque material. | `stock-player-build-03.log`, `stock-player-d3d11-01.log` |
| Real Ho ShadowCast producer, HoURP D3D12 Forward+ | The point atlas published 6 slices and the secondary directional atlas published 4 cascades. Point red was `0.957` unblocked, `0` native, and `0.577` with Ho. Directional red was `0.768` native and `0` with Ho. Blue and the green punctual control stayed unchanged. Disabling the feature restored native values. | `ho-shadow-producer-d3d12-06.log` |
| Native DXR visibility, HoURP D3D12 Editor | The Environment cutout hit the near caster at distance 3. Base alpha or UV offset exposed the far caster at 4, and restoring opacity returned the near hit. The fixture passed 135 checks across 15 requests. | `ho-environment-dxr-03.log` |

Player evidence is `WindowsPlayer/environment-player-d3d11.png`. Lightmap before-and-after frames are in `HoLightmap-01`. Real ShadowCast frames and native fallback controls are in `HoShadowProducer-06`. These are scratch fixtures covering an opaque directional bake. APV, Mixed Shadowmask, production scene rebakes and visuals, and the Ho planar capture producer have separate acceptance criteria.

The native DXR run used a disposable snapshot of the Extensions visibility fixture with an Environment caster and a two-texel alpha map. Its report is `.codex-research/HoRTEnvironment/ho-rt-visibility/report.json`. The run exited zero and logged four persistent allocations at shutdown without call stacks. It covers native closest-hit and occlusion queries for the fixture. Production DXR activation and GI transport have separate acceptance criteria.
