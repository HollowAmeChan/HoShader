# Endfield local preview and validation

This directory is deliberately ignored by Unity's asset scanner. Only authored test/tool source is tracked; all imported game assets, upstream references, exports, generated projects, builds and captures stay local.

Entry point: `../../ZMD_URP/Tools~/Preview.ps1`.

The isolated project is `UnityProject/`, the scene is `Assets/EndfieldPreview/EndministratorPreview.unity`, and GPU results are written under `UnityProject/TestResults/Endfield/`. `AssetsProbeProject/` is a separate scratch project used for actual FBX/curve/skin verification.

`EndfieldAssetPreparation` corrects source FBX take ranges, remaps only unique valid transform paths, writes three original clips and rejects empty/static results by sampling real bones and baked skinned vertices. It does not retarget unrelated characters or synthesize motion.

`EndfieldPreviewBuilder` creates a material-only pipeline with zero custom renderer features, assigns reconstructed materials, saves a real scene/AnimatorController and captures Forward / Forward+ / Deferred. `EndfieldPreviewControls` provides orbit, camera presets, clip switching, playback speed and scrubbing. `EndfieldPlayerBuild` and `EndfieldPlayerValidation` test the built artifact on a real graphics device, rather than treating an editor screenshot as a player test.

`EndfieldMaterialChecks` is a separate GPU regression harness. It renders controlled probes for packed P channels, raw normals, alpha clip/transparent blending, emission, additional lights, Forward+, animated head-frame SDF and shader compiler errors. Run it through `Preview.ps1 -Action MaterialChecks`; the command disables Burst only to avoid an unrelated Unity 6 editor compiler crash and writes `UnityProject/TestResults/MaterialChecks/material-checks.json`.

The user's supplied source material files are reference data, not authoritative original game shader output. The importer uses the correct `_BaseMap`, not stale `_MainTex` references to a different character. No original asset folder is modified.
