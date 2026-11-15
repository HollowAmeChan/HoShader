# Native animated Editor preview

Current production preview: [ZMD Viewer](../../../ZMD_viewer/README.md). The evidence below belongs to this separate historical research closure.

This is the reproducible **Editor-only** source closure for the native material
preview. It is kept under `Tests~` so a Unity package consumer does not import
research components. The runtime assembly contains the Animator/frame provider,
camera contract and display host. The renderer/session assembly is Editor-only;
this is not a standalone Player renderer.

**Acceptance status, 2026-11-15:** this remains an experimental reference preview.
The unchanged-input warm-control closure completed three animated frames and its
dynamic outlines / final Bloom352 output passed separate original-program checks.
Fresh v3 and v4 projects both failed the original first-frame nonempty gate with
zero geometry coverage. The 56/66 synchronous checks passed; v4's 39 temporary
prebind/prerecord compilation checks also passed without repairing that failure.
The timing code below is retained as a measured experiment, not an accepted
cold-start fix. No continuous soak or complete GUI acceptance is claimed. Actual
images also retain visible brightness/stage-pattern differences. See the package's
[NativeAnimatedChainStatus](../../../ZMD_URP/Documentation~/Archive/2026-11/NativeAnimatedChainStatus.md) for the exact evidence boundaries.

The checked camera, material, floor, shadow, wall, visibility, DoF and bloom math
is copied from the audited sources. The current closure adds the separately
reviewed outline 50–52 stage between character PreGB and floor54. It uses current
and genuine previous Animator packets, the same palette/camera, original outline
IA/programs and independent per-material CB windows. The earlier frozen warm
closure has a strict dynamic original-DXBC audit; it must not automatically be
assigned to this changed source closure or a later fresh run.

There are no game models, clips, captured raw images, texture payloads, original
frame archives or per-user absolute resource paths in this directory. Those
belong in an external, ignored DatasetRoot. A prepared animated template is a
dataset prerequisite; this module does not unpack a game or retarget animations.

The first actual recorded stream now inventories its 56 owned Materials and 66
used passes, observes compiled state, requests synchronous compilation and restores
the immediate Editor flag. Every command stream also brackets its actual draws
with command-local synchronous compilation and paired restoration. This includes
the late-created role/receiver/post Materials and draw-time instancing variants.
`ShaderQualification` evidence is bounded to the first inventory and three
execution reports. A diagnostic failure is enforced only after the owning
session's genuine GPU barrier and snapshot releases. No shader formula, render
state, nonempty/current-floor guard or original-scene acceptance threshold is
changed; a first-use readiness hypothesis still needs a genuinely fresh run.

## Source and data contracts

* `source-manifest.json` pins every installed source/meta/asmdef and the current
  package implementation. Source provenance uses repository-relative paths.
  Exact copied sources remain byte-identical. Two DTO/contract extracts preserve
  their complete declaration slices; no legacy checker implementation is needed.
* Dataset `files` use safe paths relative to DatasetRoot, exact byte counts and
  SHA256. JSON `recipes` contain explicit `$pin` references. Installation creates
  fresh absolute FileIds and recursively repins changed JSON at the new location.
* Dataset schema v2 explicitly requires the exact prepared project's
  `ProjectSettings/ProjectSettings.asset` and a `projectConfiguration` declaring
  Linear color space. CPU preflight rejects a missing/ambiguous/Gamma setting;
  Unity entries also verify configured and active Linear color space before scene
  preparation. The existing native D3D11/reversed-Z/Linear gate remains required.
  The full already-serialized PlayerSettings file is pinned, so Unity does not
  need to expand a partial YAML settings object before exact input verification.
  The Editor-only QualitySettings projection explicitly uses an empty platform
  default map while preserving current quality and every quality-level byte.
  This matches the sole settings migration observed in the first fresh import;
  the normalized file is pinned before installation. Importers never own or
  repin prepared inputs during a rendering run. Any further drift still fails.
* The new runtime config pins all installed prepared assets, installed source,
  source/dataset manifests and current package code. It does not depend on the
  197 historical evidence inputs, old exported animation frames or old default
  Unity assemblies. Historical evidence/configuration files remain unchanged.
* The wall ShaderLab includes the real `Packages/com.hoshader.zmd-urp` production
  program. The recovered production VS is pinned with the current source closure.
* The initial grading choice is explicitly `CharInfo_Env` (`postMode=3`,
  `postEnvironment=0`). The other LUT remains an explicit candidate, not a chosen
  winner. Native-size transport is not DLSS. GUI orientation and original
  whole-scene/material parity are separate acceptance gates.
  This portable NativePreview closure qualifies only `postMode=3`
  (`NativeSizeBloom352`); CPU preflight and the installed configuration reader
  reject the other modes retained in the inherited research enum. The 56/66
  owned-material inventory applies to this explicit post chain.

## CPU preflight and isolated installation

Use Python 3.10+ and pass explicit local paths. These commands do not start Unity.
`plan` validates source/data pins and computes the exact future config hashes
without creating the project. `install` only accepts a destination that does not
exist; it never overlays an existing project.

```powershell
python Tools/native_preview.py audit-source
python Tools/native_preview.py preflight --dataset-root <DatasetRoot> --manifest <DatasetRoot>/dataset-manifest.json
python Tools/native_preview.py plan --dataset-root <DatasetRoot> --manifest <DatasetRoot>/dataset-manifest.json --project <NewIsolatedProject> --package-root <Checkout>/ZMD_URP --report <PlanReport.json>
python Tools/native_preview.py install --dataset-root <DatasetRoot> --manifest <DatasetRoot>/dataset-manifest.json --project <NewIsolatedProject> --package-root <Checkout>/ZMD_URP --report <InstallReport.json>
```

`export-candidate` prepares that external dataset from an explicitly pinned,
existing research configuration plus its prepared project and outline manifest.
It projects only the serializable fields actually consumed by this closure,
preserves all consumed values/raw resource pins, gathers prepared Unity assets
through GUID/include dependencies, and keeps all copied resources outside this
source directory. Missing inputs fail; no white/default/fake texture is made.
The export does not constitute a model license or a public asset distribution.

```powershell
python Tools/native_preview.py export-candidate --configuration <PinnedConfiguredPreview.json> --source-project <PreparedProject> --outline-manifest <OriginalOutlineManifest.json> --dataset-root <NewDatasetRoot>
```

## Unity entries

Use Unity `6000.3.15f1`, URP `17.3.0`, D3D11 and the generated project. Use the
coherent hidden runner after installation; pass a fresh log path:

```powershell
python Tools/run_hidden_preview.py --unity-editor <Unity.exe> --project <NewIsolatedProject> --action RunBatch --log <FreshLog>
```

`Tools/Preview.ps1 -Action RunBatch` and `-Action BuildScene` use this same runner.
It requests hidden Windows startup, guards all existing Unity Editor processes,
uses an exclusive serial lease and waits for the actual Editor PID. It leaves a
fresh execution receipt for rejected/failed/completed launches. An interrupted
Editor may still own the retained lease; the launcher never silently deletes a
foreign/stale lock. Process exit is separate from GPU/session/oracle acceptance.

Do not add `-quit` or `-nographics`: the asynchronous batch owns its completion and
requires a real GPU. `BuildSceneOnly` is a separate batch entry. The menu entries
under **HoShader → Endfield Native Preview** open/build the prepared scene or
start continuous manual Editor Play. Manual Play is not stopped after its first
three evidence frames. Only those initial measured frames get strict raw exports;
continued interactive Play is functional preview, not additional strict evidence.

Each measured frame exports 48 actual Global camera windows, exact outline CBs
and the full current/previous palette. Four same-command-stream snapshots retain
all five MRTs plus D32/stencil before50 and after50/51/52. The helper waits on real
readbacks and persists all 28 raw files before frame acceptance guards. The normal
post/history promotion path remains unchanged. `dynamic-outline-session-export-v1.json`
is the explicit input for the independent SO/native-raster oracle.

## Independent CPU compilation

```powershell
dotnet build Compile/NativePreview.Editor.csproj -p:UnityManagedDir=<UnityEditor>/Editor/Data/Managed/UnityEngine -p:VendorAssemblyDir=<UnityVendorAssemblyDirectory>
```

The three CPU projects compile this Runtime/Editor closure and four package
implementation source files. They explicitly reference only Unity vendor
assemblies. Neither `Assembly-CSharp.dll`, `Assembly-CSharp-Editor.dll` nor a
previous `HoShader.ZMDURP.Runtime.dll` is referenced. A successful CPU build proves
the C# closure; only a new Unity import/compiler/GPU smoke run proves the host.
