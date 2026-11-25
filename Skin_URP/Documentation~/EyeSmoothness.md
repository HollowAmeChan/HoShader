# Eye smoothness input

Eye keeps a single dielectric model. `_SmoothnessMap` supplies R using its own raw UV0 scale/offset and sampler; `_SmoothnessMapScale` defaults to 1. With an assigned map, smoothness is `saturate(sample.r * multiplier)`. Without a map it remains `saturate(_Smoothness)`, whose existing default is .65. The scalar and multiplier are separate alternatives: assigning a map does not multiply by or erase the saved scalar.

`EyeShaderGUI.SyncMaterial(Material)` derives hidden `_UseSmoothnessMap` from the actual texture binding. Scripts and migration tools must call this public method after assigning/removing the map. This adds no map shader keyword or new specular model. In mixed selection, scalar and map-multiplier edits apply only to their applicable materials. The texture's T button exposes its independent tiling/offset.

Forward and Ho character capture call the same `EyeSmoothness(rawUV)` as HoSurfaceBuffer. HoSurface material R remains perceptual roughness `1-smoothness`; metallic remains 0 and F0 remains .04. Coverage/BaseMap alpha, emission and all surface-mode rules remain independent.

The RT adapter maps Eye to the same bounded separate-R path as Skin: `_SmoothnessMap` and its ST become canonical `_SmoothnessTex`, its multiplier becomes `_HoRTSmoothnessMapScale`, and `_UseSmoothnessMap` selects only flag W. The hit shader uses the map's own sampler. With no map, canonical PBR mode remains scalar. Signature hashing already includes declared texture, ST, multiplier and assigned flag.

Legacy mapping: assign the actual old smoothness texture; target ST = old MainTex ST composed with old SmoothnessTex ST; map multiplier = old smoothness scalar. Do not disable sRGB decoding or substitute a guessed scalar merely because a source atlas contains only a few file values. Packed source alpha can use the existing scalar-channel bake into R.

Focused raster check: `EyeSmoothnessChecks.Run` in an isolated Linear GPU host, with the existing SkinMigrationSurfaceChecks/SkinHoBufferReadback fixture and depth-probe files copied to Assets/Editor. It reads actual HoSurface MRT and Forward pixels, including all surface modes, independent ST, emission independence, zero multiplier and scalar fallback. RT check: `HoSpecializedMaterialValidation.Run` includes Eye own-ST/sampler/multiplier/fallback traces on a DXR host. No production assets are required.
