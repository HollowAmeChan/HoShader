# Ho Shadows Skin and Environment checks

The checks render 128 × 96 linear RGB with a directional light, a shadows-only caster and an opaque or clipped material. Native cases compare the existing material path with the local `_HO_SHADOWS_SCREEN_PREVIEW` variant using the real Ho Shadows renderer feature. Synthetic cases exercise point reads of main visibility, exact character group and part, depth rejection, neutral output on missing data, and character blending before material shading.

## Run the checks

1. Create a disposable Unity 6000.3.15f1 project. Add local packages for Skin URP, Environment URP, Ho URP 17.3.0, Ho URP Config 17.0.3 and lilToon URP Extensions. The two material packages do not require Extensions outside this fixture.
2. Copy `Editor/*.cs` into the test project's `Assets/Editor`. Set the `HO_SHADOWS_PILOT_OUTPUT` environment variable to an existing, empty result directory.
3. Run the project in batch mode with a graphics device and `-executeMethod HoShadowsMaterialChecks.Run`. D3D12 is the reference rendering backend. The fixture writes `materials-gpu.json`, `materials-d3d-fragment.json` and each compiled fragment variant. Set `HO_SHADOWS_PILOT_GPU_ONLY=1` for RGB checks alone.
4. Pass the result directory to `python disassemble_dxbc.py` on Windows. The script uses the system D3D shader disassembler and Unity's recorded texture register bindings. It writes `materials-d3d-disassembly.json`.

The cutout fixtures confirm a visible half and an open half. They warm the renderer after changing its material, because its first Editor frame can retain the prior material's coverage. Native equivalence allows a maximum linear RGB error of 0.006 and mean error of 0.0002. Synthetic comparisons allow a maximum error of 0.0002.

The compile matrix covers main-only fragment variants for Hard, PCF High, and a cutout with cookie, SSAO and shadowmask keywords. It checks the native main comparison instructions and the three screen-space point loads. Preview materials still use native URP additional-light sampling. The existing Ho additional-light override runs in the legacy branch.

The render cases use one directional light and an orthographic base camera. Coverage excludes additional lights, rendered baked shadowmask pixels, real character buffer production, transparent receivers, dynamic resolution, and XR. A player build that enables the preview only at runtime needs to retain its local shader variant.
