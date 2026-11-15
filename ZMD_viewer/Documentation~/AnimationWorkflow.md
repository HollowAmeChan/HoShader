# Original motion extraction and viewer playback

The viewer keeps motion acquisition separate from validated playback. A nonempty
`.anim` or a successful ACL decode does not prove that a clip can drive the
currently exported FBX skeleton. Only motions with a `verified` binding status
are included in `EndfieldCharacterDefinition.motions`.

## Current Endministrator sources

| Source | Role | Provenance and boundary |
|---|---|---|
| User-supplied `ENDMINF/Anim/chr_0003_endminf_uimodel.fbx` | 26 original takes, including 2 additive layers | Exact original game build is unknown. Preserve the FBX and its measured `useFileScale=false` import contract. |
| Existing `PreparedOriginal` clips | Three previously validated baseline motions | Overview loop, relax special 02, team idle 01. Importing the viewer preserves their assets and GUIDs without rebaking. |
| Current VFS build `20261016_66da2b09` | Original current-build raw animation expansion | Discovered using the unpack workspace's current-build hit report and hierarchy closure. These are retained as source evidence until their original-rest-to-FBX bind conversion is verified. |

The historical FBX contains UI overview, equipment, weapon, skill, upgrade,
relax, and four team idle takes. `happy_loop_additive` and
`idle_loop_additive` are layers, not complete standalone poses, and are excluded
from standalone playback. Transition clips remain selectable single-shot
motions; their original UI state-machine sequencing is not fabricated.

The current verified derived catalog contains **24 playable motions**: the three
preserved baseline clips plus 21 newly derived historical-FBX clips. The two
additive layers are excluded. This is separate from current-build native
extraction, whose **playable count remains zero**; neither the 28 completed raw
exports nor the 562 interrupted-batch files have passed the required current-rig
binding checks. The integration round subsequently passed the v13 Player/UI
sampling and control checks, indexed in [DeliveryValidation](DeliveryValidation.md).
That result remains separate from native VFS playability, exhaustive per-frame
visual parity and continuous physics fidelity. Source integration is on `main`.

## One-project Unity import

Run in the sole local viewer project at
`D:\Unity_Fork\HoShader\Tests~\ZMD_viewer\UnityProject`
(repository-relative `Tests~/ZMD_viewer/UnityProject`), Unity `6000.3.15f1`:

```text
-executeMethod HoShader.ZMD.Viewer.Editor.EndfieldMotionImporter.ImportAll
```

The importer is also available from
`HoShader > Endfield Viewer > Import original Endministrator motions`.
The project references both UPM roots from outside those packages. Do not nest
the project inside its own `ZMD_viewer` package: Unity's package virtual-path
mapping can shadow that nested project's physical assets. The former
`ZMD_viewer/Tests~/UnityProject` location has been removed. Reusable validation
source remains in package `ZMD_viewer/Tests~/Editor` and `Runtime`; this does not
create another Unity project. Package-local raw motion research still uses
the separate ignored `Tests~\RawMotions~` output safelist described below.
The importer writes:

- `Assets/EndfieldPreview/Viewer/Endministrator.asset`: data-driven character and
  motion definitions consumed by the viewer.
- `Assets/EndfieldPreview/Viewer/Motions/*.anim`: additional verified derived
  motions. These are local game-derived assets and remain Git-ignored.
- `TestResults/ViewerAnimations/motion-catalog.json`: source SHA256, all accepted,
  rejected and excluded takes, per-clip retarget audit, curve counts, evaluated
  motion and bounds measurements.

The package locates the existing verified local `EndfieldRestDeltaRetargeter`
adapter through reflection. The production UPM has no dependency on the local
test assembly or proprietary source assets. Missing adapters fail clearly;
copying incompatible local bone curves is never an implicit fallback.

The existing adapter transfers the measured physical-world bind delta:

```text
T(t) = C * S(t) * inverse(S(reference)) * inverse(C) * T(rest)
```

`C` comes from anatomical rest frames, not an assumed yaw. The source reference
uses cross-mesh-verified skin bindposes, not the source prefab's unrelated
default pose. The adapter validates primary rest correspondence, local TRS
reconstruction, world positions, and 13 off-grid evaluations of the baked clip.
It restores both rigs in `finally`, so one take cannot leave a pose that becomes
the next take's rest reference.

The 60 Hz source takes can require a denser bake after nonlinear rest-frame
conversion. Only an off-grid interpolation precision failure triggers a retry
at 120 Hz and, if required, 240 Hz. A temporary source clip changes sampling
metadata only; original keys and source assets remain intact. Every retry keeps
the same 5 mm validation threshold. Unit, hierarchy, shear, and other failures
are rejected rather than retried with relaxed tolerances. Actual bake rate and
retry count are recorded per accepted motion.

The importer additionally checks every output binding path and target component,
finite key values, seven evaluated skinned poses, nonzero vertex movement, and
metre-space body bounds. Generated clips remain transient while the entire
candidate batch is validated. No generated clip is copied into an existing asset
or published as a new asset, and neither the character profile nor the animation
controller is updated, until the batch has no rejected candidate and meets the
existing minimum of 12 validated standalone motions. Accepted batches then
extend the existing controller; baseline states and default motion remain intact.

If validation rejects any candidate, the importer returns before those publication
writes and preserves the existing clip assets, character profile, controller and
successful `TestResults/ViewerAnimations/motion-catalog.json`. The rejected
attempt is written separately to
`TestResults/ViewerAnimations/Rejected/motion-catalog-<UTC timestamp>.json`, with
`candidateClipCount`, individual failure reasons and
`publicationStatus=rejected-batch-existing-profile-controller-clips-and-successful-catalog-preserved`.
It does not replace the successful cache catalog or promote partial candidates
to the playable profile. Successful publication continues to archive the prior
successful catalog under `TestResults/ViewerAnimations/History`.

This pre-publication rejection guard was reviewed statically on 2026-11-16.
An injected-failure execution has **not** yet been run, and this review did not
rebake or rerun the motion importer. The existing 24-motion evidence therefore
remains the earlier actual binding/deformation validation, rather than a claimed
new failure-path or post-guard import pass. The guard is not a claim of rollback
for an interruption after asset publication has started.

After the first import, derived clips can reuse verified output only when
source and target FBX SHA256, both importer `.meta` hashes, both local adapter
source hashes, viewer importer source hash, Unity version, and output `.anim`
SHA256 all match the previous report. Cache hits still run exact binding and
seven-pose skinned validation. An adapter change invalidates the cache. Earlier
reports are retained under `TestResults/ViewerAnimations/History`.

The old and new rigs differ in some secondary/corrective bones. Existing
independently proved aliases remain in the retarget adapter. Unmatched current
deform bones retain their local rest under a matched ancestor. This explicit
fidelity boundary applies to motion transfer; MC1 remains a separate live
secondary-physics layer. The importer does not claim to restore original
LookAt, IK, Timeline scheduling, attachments, or facial animation absent from
the selected take.

## Reusing the unpack workspace

`Tools~/Extract-Motions.ps1` wraps the existing version-aware tools in
`D:\ZMD_unpack`; it does not introduce a second VFS parser or ACL decoder.
Pass a build-matched hit report, the current VFS root, and the corresponding
original hierarchy closure:

```powershell
& .\ZMD_viewer\Tools~\Extract-Motions.ps1 `
  -UnpackRoot 'D:\ZMD_unpack' `
  -BuildRoot 'D:\ZMD_unpack\output\endfield\builds\20261016_66da2b09' `
  -HitReport 'D:\ZMD_unpack\output\endfield\builds\20261016_66da2b09\work\endminf_all_string_hits.json' `
  -CharacterToken 'endminf' `
  -VfsRoot 'E:\Arknights Endfield bilibili\games\Endfield Game\Endfield_Data\StreamingAssets\VFS' `
  -HierarchyClosure 'D:\ZMD_unpack\output\endfield\builds\20261016_66da2b09\endminf_uimodel_closure'
```

The workflow is:

1. `map_character_animation_bundles.py` maps build-specific VFS string hits to
   logical Bundle records. Referencing an animation name does not itself prove
   that the Bundle owns the clip.
2. `extract_vfs_files.py --all-groups --require-all` reads only the requested
   logical records, applies the actual version-specific VFS decoder, and checks
   every decrypted MD5. Missing requested Bundles fail the operation.
3. `export_endfield_character.ps1` loads the animation candidates and the
   hierarchy closure into the existing cross-Bundle exporter. ACL and semantic
   path resolution use that workspace's verified parser. `A_fx_*` and `P_*`
   EffectAnimation records are excluded from character motions.
4. `catalog_extracted_motions.py` streams every actual exported YAML, records
   SHA256, curves, key/value counts, duration, source CAB/Bundle/PathID, unresolved
   path hashes and nonfinite values. It records `playable=false` for all raw
   outputs, including structurally valid ones.
5. A character-specific, verified bind-space adapter and Unity skinned playback
   validation must promote a source clip before it can enter the viewer's
   playable profile. Do not retarget a new character using Endministrator's
   bone aliases or assume Generic clips are ordinary Humanoid muscle clips.

Each invocation uses a fresh output directory and preserves historical evidence.
The wrapper normalizes the absolute output path and permits only a new child
directory under `D:\ZMD_unpack\work`, `D:\ZMD_unpack\output`, or this package's
ignored `Tests~\RawMotions~` research directory. This safelist is independent of
the configurable tool/build roots. It rejects production UPM/source/documentation
paths, dot-segment escapes and existing symlink/junction ancestors before any
output directory is created. The exact safelist roots themselves are not run
directories; choose a new named child for each export.
Large raw clips are streamed during catalog auditing rather than read as a
single in-memory character library.

`-ClipExcludeRegex` is passed to the existing exporter. For the current female
Endministrator's menu, relaxation and team motions, the verified selection is
`^(?!A_actor_endminf_(?:ui_|uiteam_|relax_))`. This is a selection boundary;
it is not a claim that every name containing `endminf` belongs to this one rig.
The broad token also matches NPC, unmasked, dialogue and constraint assets.

## Current-build extraction evidence, 2026-11-16

The first broad native export was interrupted by a deliberate goal pause.
Its 562 files (23,039,610,933 bytes) are preserved without overwriting them;
no terminal exporter report existed. Their mere presence is not recorded as a
successful completed export.

The existing `EndfieldAnimationGraph` was rebuilt from the current unpack
workspace and run with both the 776 discovered candidate Bundles and the
original 79-Bundle UI model closure. De-duplication leaves **839 Bundles**,
32,403 original AnimationClip objects, and **1,469 selected source identities**
after three effect records are excluded. Its graph still has 11 unresolved
references; this is retained rather than described as a fully resolved game
state machine. Source identities use CAB plus PathID, not clip name alone.

A fresh exact UI/relax/team export then completed through the existing
`EndfieldAnimationExporter`: **28 selected, 28 exported, zero failed**, totaling
2,134,114,214 bytes. It preserves the interrupted broad output separately.
The terminal report is local at:

```text
D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/animations/viewer_endminf_ui_complete_20261116/export_report.json
```

The source graph and interrupted-output audit live at:

```text
D:/ZMD_unpack/work/viewer_endminf_20261116/animation_graph_full_closure.json
D:/ZMD_unpack/work/viewer_endminf_20261116/interrupted-source-catalog-v2.json
```

The full preserved batch has now been audited: all **562** files map to exact
source identities, with **zero unmapped outputs**. Of the 1,469 source records,
**907 have not been extracted**, **513 present clips retain unresolved path or
property hashes**, and **49 present clips pass structural extraction checks
but still require original-rest and Unity binding validation**. None are
playable. Eighty present clips have unresolved path hashes and 500 have
unresolved property hashes; these groups overlap.

The v2 audit retains the predecessor full-stream hashes and curve/key/path
measurements. It verifies unchanged payload lengths and rereads the terminal
event blocks, accepting the **185 clips with complete nonempty original event
records**. It preserves the v1 report and its SHA256, records the normalization
provenance, and does not rewrite raw clips or imply that the interrupted
export finished.

The catalog tool supports a completed terminal exporter report, or a distinct
`--source-graph ... --extracted-directory ...` mode for interrupted output.
That second mode records **`interrupted-export-inventory-only`**, all selected
source identities, present versus missing raw files, per-file structural/hash
audit, and `playableClipCount=0`. It never manufactures an exporter terminal
report: `terminalExportAccountingAvailable=false` and `failedClipCount=null`
make the unknown exporter failure count explicit. Both modes check source
YAML names, finite values, curve/key/value
counts, original property/path resolution and the pinned converter's final
event block (either `m_Events: []` or complete seven-field event records);
an incomplete file is rejected. Source graph/report
SHA256 values are kept with the catalog.

The 28 raw current-build clips also remain **unplayable** here until their
unresolved paths and original-rest conversion have independently passed the
same Unity deformation checks. Their completed audit is retained beside the
terminal report as `motion-catalog-v2.json`: **20** have unresolved path hashes,
**27** have unresolved property hashes, and the union rejects all **28**.
Seventeen preserve complete nonempty original event records. The viewer's
playable historical-FBX takes
and current-build native extraction are different evidence sets.

## Schemas and long-term extension

Both source and derived catalogs identify `zmd-viewer-motion-catalog-v1`.
Derived reports use `playableClipCount` and a `motions` list with verified
binding status; source catalogs deliberately have `playableClipCount=0`.
Original path IDs are stored as decimal strings to retain full signed 64-bit
precision across JSON/JavaScript consumers. Raw source catalog IDs combine
CAB asset file plus PathID; `sourceName` and `displayName` retain the original
clip name without incorrectly treating duplicate names as one asset.
Categories are metadata for
navigation, not a substitute for original Animator/Timeline state graphs.

For each new character maintain a version-pinned source profile, original
model/hierarchy closure, source and target rest evidence, clip catalog,
attachment classification, and independent playback measurements. The shared
viewer consumes character definitions, while `ZMD_URP` remains the single
material/shader implementation.
