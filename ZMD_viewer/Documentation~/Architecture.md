# Viewer / Shader responsibility boundary

`ZMD_URP` owns all materials, texture slots, HLSL and native renderer integration.
`ZMD_viewer` owns inspection interaction, character/motion descriptors, playback and
optional local asset preparation. Runtime UI does not apply exposure corrections or
write material parameters to conceal mismatches.

The two old scene adapters (`EndfieldPreviewControls`, `EndfieldSourceOverviewCamera`)
have moved into the viewer Runtime assembly with their existing MonoScript GUIDs.
Their namespace is retained to preserve existing validation and serialized references.
The new UI disables the old IMGUI panel and owns input shortcuts. It uses the same
Animator/controller and the same current camera, leaving the original feature chain intact.

## Actor registration

A definition is asset metadata; a viewer actor is a scene binding. Add an independently
prepared character root, Animator, controller states and camera adapter, then register
its matching definition. All material and render-feature contracts must already have
been checked for that actor. This avoids pretending that a character ID can resolve
arbitrary game data or that Endministrator's captured lighting constants are generic.

Only motions whose binding status begins with `verified` and whose Animator state exists
can be played. Additive layers remain excluded until a proper layered state graph is
implemented. Original game Animator/Timeline, equipment VFX and procedural LookAt are
not synthesized by the motion list.

## Isolated integration

The optional historical rest-delta adapter is loaded by explicit reflection in the local
Editor importer; absence is reported, never silently replaced with incompatible curves.
Raw ACL/Unity YAML extraction remains in `D:/ZMD_unpack`; the package supplies a wrapper
and provenance catalog, not a fork of the VFS decoder.

The sole preserved local project is physically located at
`D:\Unity_Fork\HoShader\Tests~\ZMD_viewer\UnityProject`
(repository-relative `Tests~/ZMD_viewer/UnityProject`) and references both packages
directly. It must remain outside the UPM roots: placing the project beneath the
same `ZMD_viewer` package that it resolves as a local dependency lets Unity's
package virtual-path mapping shadow the project's physical assets. The former
package-local `ZMD_viewer/Tests~/UnityProject` location has been removed.
Reusable validation sources remain in package `ZMD_viewer/Tests~/Editor` and
`Runtime`; they do not constitute another project. Existing shader research
scripts use the sole external project path. They are not copied into the
distributable viewer Runtime.
Source stage prefab inheritance is unpacked explicitly only for the old secondary stage,
preserving original mesh/material overrides and render-feature references.

## Verification scope

Validate migration hashes, material/baseline-clip preservation, script GUIDs and the
saved scene dependency closure. Then test the ordinary graphics API, all added motions,
UI seek/pause/frame stepping/filtering, same-frame features, MC1 and a Windows Player.
Runtime UI layers are rendered by UI Toolkit to a separate validation target and
composited with the current camera for image QA; no desktop screenshot is required.
That composite is a UI inspection artifact, not an original-game pixel-parity claim.
