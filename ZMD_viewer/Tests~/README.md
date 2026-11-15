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

Root alone runs Unity/GPU validation. Launches use the saved Windows graphics API;
no desktop/mouse automation, no project copy, no game injection or capture is needed.
