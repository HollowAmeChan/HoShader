# Material Inspector and shadow contracts

Copy required fixtures into `Assets/Editor` of a private Unity 6000.3 project under `D:/Temp/`. The complete host uses the local Ho URP fork, its Extensions and all eight material packages. Run with a graphics device; production projects are refused. Reports must use fresh external paths.

## Current checks

- ThreeBandAdapterChecks.Run: set HO_THREE_BAND_ADAPTER_REPORT to a fresh external path. Uses a real Forward renderer with point lights and neutral AO/IBL to verify that ThreeBand vertex additional lights do not acquire direct specular (Cloth/Environment) or Cloth backlight. Per-pixel positive controls prove those lobes are active; light-on/off controls prove additional lighting exists. Environment backlight remains main-light-only: both additional modes stay unchanged and a separate directional positive control proves its keyword works. Reports central-patch HDR deltas and PNGs; no source-formula-only assertions.
- `ThreeBandShadowChecks.Run`: set `HO_THREE_BAND_REPORT` and `HO_THREE_BAND_PROPERTIES` (the latter points to `docs/material-platform/shadow-response-contract.json`). Checks nine material shaders, all 28 original defaults, removed advanced inputs, real three-band pixels, unassigned and authored colour textures, additional lights, independent cast reception and Native mode isolation. Saves PNG evidence. See `docs/material-platform/15-three-band-shadow.md` for implementation and distribution rules.
- `LwguiInspectorContracts.Run`: set `HO_LWGUI_CONTRACTS_MODE=LWGUI` or `Fallback` and `HO_LWGUI_CONTRACTS_OUTPUT`. Checks thirteen shader Inspectors: property routes, hidden inline companions, group ownership, mixed selection, passive serialization/dirty stability, validation and Undo. Install the local LWGUI fork for LWGUI mode; remove it for native fallback mode. Structural route checks do not claim visual acceptance of every field.
- `SkinShadowRampContracts.Run`: set `HO_SKIN_RAMP_OUTPUT`. Exercises Commercial Skin Native scalar curves, edit/save/discard/Undo, foreign-copy fidelity and multi-selection while preserving texture localIDs.
- `Skin_URP_Commercial/Tests~/ThreeBandNativeLifecycleChecks.Run`: set `HO_SKIN_NATIVE_LIFECYCLE_REPORT`. ThreeBand mode must not create unused Native curve/palette assets; switching modes must preserve existing authored Native assets.
- `PackedVectorPackageChecks.Run`: checks the 47 LWGUI PackedVector bindings, row heights, mixed Inspectors and passive data preservation. The standalone drawer's numeric input and Undo checks live in `LWGUI/Tests~/PackedVectorChecks.cs`.
- `NativePackedChannelContracts.Run`: covers ZMD/ZZZ without LWGUI, including mixed values, independent writes, numeric input and Undo/Redo.
- `LWGUI/Tests~/LocalizationChecks.Run`: set `HO_LOCALIZATION_REPORT`. Checks default Chinese, English overrides, actual language-button input, enum identities, metadata search and mixed-material preservation.

The retired imported-weight response and its marker/persistence fixtures were removed with that runtime. Git history and external reports retain prior evidence; they are not tests of the restored three-band implementation. Native Skin and Commercial curve support remains in use.

## Static and distribution checks

Release CI runs `check_material_contracts.py`, `check_localization.py`, `check_three_band_contracts.py` and `Tools~/ShaderLibrary/sync.py --check`, plus their regression tests. Uniform names, original defaults, portable math, local include paths and mirror bytes are checked together. Material packages remain independently installable.

## Rendering integration regressions

- `HairLightingIntegrationChecks.Run`: set `HO_HAIR_LIGHTING_REPORT`. Real camera positive/negative controls for Hair main diffuse/specular/additional rendering layers, main/spot cookies, fog, and Cloth/Hair MatCap Add/Multiply masks including independent ST and white fallback.
- `OutlineRuntimeChecks.Run`: set `HO_OUTLINE_RUNTIME_REPORT`. Four families retain callable visible/Ho outline passes after disabled-state synchronization; material/MPB enable, zero width and disabled controls compare actual sphere pixels and both Ho MRT attachments. Includes visible fog checks.

- `MaterialComponentSwitchChecks.Run`: copy `LegacyEmissionNoFlag.shader` and set `HO_MATERIAL_COMPONENT_REPORT`. Camera controls cover component masters, missing/custom/fallback/override Cubemaps, valid black local probes and Forward+ for Cloth/Skin/Eye/Environment/Commercial. Missing-flag legacy RTGI emission remains compatible. Probe fixtures refresh Unity's cached probe state between cases.
- `CastScopeChecks.Run`: set `HO_CAST_SCOPE_REPORT`. Real Character/Spot Ho atlases verify Main/Full reception in Cloth/Environment/Skin/Eye, Forward and Forward+, missing-source fallback, and receive-strength application exactly once.
- `MaterialMathChecks.Run`: copy `MaterialMathChecks.compute` to `Assets/` and set `HO_MATERIAL_MATH_REPORT`. GPU GGX is compared with an independent FP64 D*G2*F reference; AO source modes, neutral component factors, metal F0, normal variance and outline units are also checked.
- `MaterialVariantChecks.Run`: set `HO_MATERIAL_VARIANT_REPORT`. Stress alpha clip, tension, SDF, engine shadows/cookies/SSAO and reflection-probe combinations across classic and clustered renderers; catches sampler-budget failures missed by default materials.

Tests run on Unity 6000.3.15f1 with a D3D12 device. Compile-only checks do not replace camera pixel controls or manual visual acceptance. New component flags are uniforms; engine cookies, light layers and shadow mixing retain URP variants.
