# Endfield character extraction contract

This is the required source path for a new ZMD viewer actor. The contract is
build locked so a later game update cannot silently reuse an older model or
animation closure.

## Source selection

1. Fingerprint the installed game and record the build ID and manifest hash.
2. Query the manifest asset paths for the exact `.../prefabs/uimodels/chr_*_uimodel.prefab` entry.
3. Use that entry's bundle as the model seed. Do not use `P_widget_*`, postmodel,
   decoitem, effect, or GooBlender roots as the body source.
4. Resolve the full transitive manifest dependency closure. The extracted
   directory must contain the closure report and zero missing bundles.
5. Export with the exact root name and PathID. A name-only match is not enough.

## Model gate

The exporter report and `model_contract_audit.json` must show:

- one matching and one viable root;
- the profile root name and PathID selected;
- nonzero meshes, vertices, faces, and bone bindings;
- every skinned renderer has `resolved_bone_count == bone_pointer_count`;
- the required Humanoid sidecar is present when the profile requests it;
- material and texture reports point into the same build-locked workspace.

Only after this gate may the FBX enter Unity. The Unity importer must preserve
the source hierarchy and use the generated material properties; it must not
repair missing bones by assigning a different Avatar or by substituting a
widget model.

## Animation gate

Collect character-token clips from the animation/hierarchy closure, then exclude
`A_fx_*` and `P_*` effect clips from body actions. Run the path audit and reject
unknown transform paths and non-finite values. Publish an action only after it
has a valid Animator state and a pose-change check on the exact exported root.
IK, LookAt, MC1, Timeline, effect prefabs, and root-motion policies remain
separate contracts until their source evidence is available.

## Workspace layout

Each character workspace contains `source/` (profile, manifest, bundles),
`assets/model/` (FBX, textures, material properties, Blender validation),
`assets/animations/`, and `reports/`. Unity test assets remain under the single
ignored `Tests~/ZMD_viewer/UnityProject`; do not create a second test project.

The canonical Laevatain example is
`D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/character_workspaces/laevatain_v1`.

## Unity staging

Do not copy an arbitrary FBX into a viewer folder. Stage a workspace only after
its contract audit passes:

```powershell
& ZMD_viewer/Tools~/Stage-CharacterWorkspace.ps1 `
  -WorkspacePath D:/ZMD_unpack/output/endfield/builds/<build>/character_workspaces/<name> `
  -UnityProjectPath Tests~/ZMD_viewer/UnityProject `
  -DestinationName <actor-folder> `
  -MotionManifestPath ZMD_viewer/Documentation~/<curated-motion-manifest>.json
```

The staging command copies the audited FBX, material properties, textures,
selected finite motion clips, `workspace.json` and `model_contract_audit.json`
into the single ignored Unity test project. `-PlanOnly` checks the inputs and
reports paths before writing. Staging preserves matching files and Unity meta
files. A differing destination file needs explicit review before replacement.

For the shared formal actor importer, the workspace includes a passing strict
bind-rest FBX report, original mesh streams, renderer slot order and activation
states, and the original GPU texture payload and resource-settings manifests.
For older workspaces, supply `-StrictModelPath`, `-StrictModelReportPath`,
`-RendererSlotsPath`, `-NativeMeshStreamsPath` and `-OriginalTexturesPath` as
needed. The importer verifies source geometry against FBX triangle corners,
restores all authored material slots and checks original texture bytes after
Unity saves them. Register the actor only after formal import passes, then
verify playback and rendering from the reopened scene.

Before staging, run the source-side read-only gate from `D:/ZMD_unpack`:

```powershell
.\endfield.ps1 validate -Character <id> -Workspace <workspace>
```

This writes `reports/workspace_validation.json` and must report `passed=true`.
It is evidence that the model contract, material/texture closure, and animation
export belong to one build-locked workspace; it does not claim HGRP pixel parity.

## Viewer acceptance

- Record the build and prefab identity, renderer path, mesh identity, and material
  slot together in the existing actor report. Track capture build identifiers
  separately. A different build can reuse a mesh name with a different stream or
  bind table, as observed with two Yvonne clothing meshes.
- Open the saved scene. Select the actor and reset the camera via the Viewer.
  Verify a frontal view, then render the default action and sample the reported
  action at the visible failure time. Keep the camera and pose fixed when changing
  one render state or feature for comparison.
- Record what is present in the active camera's depth attachment before a color
  pass that requires depth equality. Check whether auxiliary compositing materials
  are drawn by their intended pass. A successful import or a nonempty GPU image
  only verifies its own check.
