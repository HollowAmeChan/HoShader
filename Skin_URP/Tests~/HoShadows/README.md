# Ho Shadows Skin and Environment checks

The current Eye early and late probes use the HoURP screen-shadow ABI and derive routing from authored surface state. `HoShadowsMaterialChecks`, `HoShadowsMaterialBytecode`, and `HoShadowsAdditionalMaterialChecks` below describe the preview baseline. Copy those three same-build comparison fixtures from HoShader `a6a1699` and use matching HoURP and Extensions preview versions. Compare the promoted material in separate stock URP and managed HoURP test projects.

The checks render 128 × 96 linear RGB with a directional light, a shadows-only caster and an opaque or clipped material. Native cases compare the existing material path with the local `_HO_SHADOWS_SCREEN_PREVIEW` variant using the real Ho Shadows renderer feature. Synthetic cases exercise point reads of main visibility, exact character group and part, depth rejection, neutral output on missing data, and character blending before material shading.

## Run the checks

1. Create a disposable Unity 6000.3.15f1 project. Add local packages for Skin URP, Environment URP, Ho URP 17.3.0, Ho URP Config 17.0.3 and lilToon URP Extensions. The two material packages do not require Extensions outside this fixture.
2. Copy `Editor/*.cs` into the test project's `Assets/Editor`. Set the `HO_SHADOWS_PILOT_OUTPUT` environment variable to an existing, empty result directory.
3. Run the project in batch mode with a graphics device and `-executeMethod HoShadowsMaterialChecks.Run`. D3D12 is the reference rendering backend. The fixture writes `materials-gpu.json`, `materials-d3d-fragment.json` and each compiled fragment variant. Set `HO_SHADOWS_PILOT_GPU_ONLY=1` for RGB checks alone.
4. Pass the result directory to `python disassemble_dxbc.py` on Windows. The script uses the system D3D shader disassembler and Unity's recorded texture register bindings. It writes `materials-d3d-disassembly.json`.

The cutout fixtures confirm a visible half and an open half. They warm the renderer after changing its material, because its first Editor frame can retain the prior material's coverage. Native equivalence allows a maximum linear RGB error of 0.006 and mean error of 0.0002. Synthetic comparisons allow a maximum error of 0.0002.

The default compile matrix covers main-only fragment variants for Hard, PCF High, and a cutout with cookie, SSAO and shadowmask keywords. It checks native comparison instructions and screen-space point loads. Set `HO_SHADOWS_PILOT_ADDITIONAL_BYTECODE=1` and call `HoShadowsMaterialBytecode.RunBatch` for the additional-light matrix. It compares Skin and Environment hard-shadow fragments. `HO_SHADOWS_PILOT_SOFT_PUNCTUAL=1` adds the Forward+ PCF High variants. The legacy atlas variants can take several minutes to compile from a cold cache.

Set `HO_SHADOWS_PILOT_STRESS_BYTECODE=1` to compile the managed Skin variant with Forward+, alpha clip, face SDF, Tension, Cookies, SSAO, reflection atlas and shadowmask together. The DXBC analyzer reports the sampler count and checks that neither native atlas is sampled in the fragment.

The render cases use one directional light and an orthographic base camera. Coverage excludes additional lights, rendered baked shadowmask pixels, real character buffer production, transparent receivers, dynamic resolution, and XR. A player build that enables the preview only at runtime needs to retain its local shader variant.

`HoShadowsAdditionalMaterialChecks.Run` renders Skin, Eye, Cloth and Environment in both Forward modes with a red Point and a blue Spot. Install Cloth in the same disposable project, set `HO_SHADOWS_ADDITIONAL_MATERIAL_OUTPUT`, and optionally use `HO_SHADOWS_ADDITIONAL_MATERIAL_FILTER` with comma-separated shader name fragments. The tests compare legacy native lighting, preview Main, preview Full, and off→on light shadow states.

`HoEyeScreenShadowChecks.Run` renders actual transparent Eye Main and Full using private receiver surfaces. Set `HO_SHADOWS_EYE_OUTPUT` to a fresh directory. The fixture records directional and punctual results, the effect of ZWrite and the return to the unshadowed image when a light stops casting. It also reads the coverage and owner fields of an unregistered receiver while testing native Point and Spot separately. The readback converts the 16-bit fields to exact 32-bit float values before transfer to the CPU.

`EyeEarlyScreenShadowSmoke.Run` covers transparent Eye in the opaque draw queue. Set `HO_EYE_EARLY_OUTPUT` to a fresh directory and launch with `-force-d3d11`. The Forward+ fixture renders a queue-2000 Eye with depth write, a queue-2500 Eye behind it and an opaque occluder. It checks the coverage-R hole, ignores base-map A for coverage, removes the front receiver's owner and disables the early resolve. Compiled fragment bindings verify independent early and regular transparent inputs.

Set `HO_SHADOWS_PILOT_GPU_ONLY=1` and `HO_SHADOWS_PILOT_RT_ONLY=1` to test only shader-side RT consumption. Skin and Environment must replace main visibility in Full if the candidate matches, ignore it in Main, and fall back with an invalid identity, depth or validity flag. This fixture supplies deterministic RT candidates. The Extensions RayTraced fixture separately verifies actual DXR production and publication.
