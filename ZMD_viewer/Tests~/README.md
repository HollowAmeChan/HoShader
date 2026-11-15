# Local viewer and validation workspace

The sole **moved original project** is physically located at
`D:\Unity_Fork\HoShader\Tests~\ZMD_viewer\UnityProject`
(repository-relative `Tests~/ZMD_viewer/UnityProject`), with its original `.meta`
identities, Assets, ProjectSettings, cache and historical results. Open that path.

The project references the `ZMD_viewer` UPM through a local dependency and must
remain outside that package. Nesting it beneath its own package root lets Unity's
package virtual-path mapping shadow the project's physical assets. The
intermediate `ZMD_viewer/Tests~/UnityProject` location no longer exists. Do not
recreate an integration project here or at the original
`Tests~/ZMD_URP/UnityProject` location.

Only validation source in this package's `Editor` / `Runtime` is tracked here.
These are reusable test sources, not a Unity project. Project/game assets,
captures, generated motion clips, Magica Cloth SDK and build outputs are ignored.
Unity skips `Tests~` when loading the UPM.

Historical shader-oracle tooling and large research fixtures remain in repository
`Tests~/ZMD_URP`. They are not another deliverable project. Old evidence absolute paths
retain historical identities; map the project prefix to the sole external project
location above when opening files.

Migration proof lives locally in
`Tests~/ZMD_URP/Research/ViewerMigration_20261116`: 127 scene/material/controller/meta
hashes were checked before any deliberate viewer edits; no mismatch occurred. The
old top directory had an external open directory handle, so its children were moved
individually. No Assets/Packages/ProjectSettings remain at the old location.

The subsequent move out of the self-referenced package root checked 170 files
with zero hash mismatches. Its `nested-path-move-before/after.json` and
`nested-path-identity-before/after.json` retain that separate operation's evidence;
the new location resolves all six probed MonoScript classes. Current work remains
on `main`. The verified playback catalog is 24 historical-FBX-derived motions;
the separate current-build raw native export catalog still has zero playable clips.
The round's viewer/fixed-slot/archive integration is now validated: v8 Editor
integration and v13 Build, Viewer and independent rendering/MC1 regression passed.
V13 used saved Direct3D11 without an API override; nine button proofs, the 24-motion
sampling contract, current-camera capabilities and all five MC1 groups passed.
Actual interface/search images were reviewed. Environment-source binding cleanup
has separate before/after/reopen evidence; none of these results is inferred from
the migration hashes. Reports, immutable build archives, CLI entry points and
historical failures are indexed in [DeliveryValidation](../Documentation~/DeliveryValidation.md).

This completion covers the integration round, not original-game pixel parity,
all characters or continuous physics fidelity. Native VFS exports still have
zero playable clips on this rig. Inspector OnGUI and importer failure injection
were not executed. Source snapshots are `0844fd8` and `beab12b` on `main`.

Root alone runs Unity/GPU validation. Launches use the saved Windows graphics API;
no desktop/mouse automation, no project copy, no game injection or capture is needed.
