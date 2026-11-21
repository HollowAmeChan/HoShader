# Package Development Tools

## Material reconstruction qualification

From the HoShader root run `& '.\ZZZ_URP\Tools~\ValidateMaterials.ps1'` to stage the existing local inputs,
compile/build the material scene, validate 4,096 GPU arithmetic cases, and render all Standard input diagnostic views.
It also checks actual Forward/DepthNormals values and cutout depth writes through the four named production passes
using known transient fixtures. The current run has 107 render checks, six normal cases, 56 cutout cases and eight depth-order controls.
Batch 02 adds overlay, regional light response, MatCap and Face/Eye GPU cases, plus actual production
Eye vertex lookup and 185 overlay/region/ramp raster fixtures. See [LocalMaterialKernels](../Documentation~/LocalMaterialKernels.md)
for per-scope results and external-input limitations.
Batch 03 adds 8,192 Standard composition cases, 8,192 Face light/angle/color cases and 4,096 ordinary
outline geometry cases. Batch 04 adds 8,192 complete Eye color/fog/weather samples for 53,248 GPU inputs total,
45 actual Standard/Hair supplied Forward fixtures and 12 uniform upload checks. Eye native blend/cull/depth
controls also run in the production pass. See [SuppliedForwardAndEye](../Documentation~/SuppliedForwardAndEye.md).
The complete Standard consumer reports
missing input groups explicitly; these tests do not enable native scene producers. See
[MaterialComposition](../Documentation~/MaterialComposition.md).
Batch 05 adds 124 complete Eye supplied Forward fixtures and corrects the native
Front/Sss named palette pairing with independent constant-output checks. It also
checks actual default-zero Eye input/provenance state. See [EyeForward](../Documentation~/EyeForward.md).
Batch 06 adds 8,192 complete Face aggregate cases, taking the total to 61,440 GPU
samples. Shared skin classification, three-region/nose selection and actor96/112
indirect selection are qualified as supplied-value math; actual Face Forward and
native producers remain separate. See [FaceComposition](../Documentation~/FaceComposition.md).
Batch 07 qualifies the actual complete supplied Face Forward with 184 result
records / 708,527 pixels and a separate fixed-color check. See
[FaceForward](../Documentation~/FaceForward.md) for raster boundary limits and
the still unavailable native pass state/producers.
Batch 08 adds 8,192 conditional MatCap Prepare/Finish cases, taking the total to
69,632 GPU samples. This qualifies supplied table/sample arithmetic, not native
array production or actual Texture2DArray sampling. See [MatCapStage](../Documentation~/MatCapStage.md).
Batch 09 adds actual array sampling with independent sampler/LOD checks,
311 result records / 387,401 pixels, and original BC7 Texture2D versus array RGBA
checks (three resources, 61,788 pixels, fixed UV/mip0, exact). See
[MatCapArrayForward](../Documentation~/MatCapArrayForward.md). The fixture forces
local shader reimport/cache invalidation; native array/table allocation remains unqualified.
The batch temporarily uses synchronous shader compilation and records one fixed
same-pose warmup render before each existing input-scene capture. Original
textured-image assertions remain in force. Staging fails early on invalid or
duplicate authored Unity source GUIDs.
Batch 10 adds 120 asset-local MainTex/tint/Overlay result records / 538,680 pixels,
including original Face_D BC7/sRGB/12-mip/aniso5 input checks. Eye/Face can consume
the actual asset without a replacement complete-color map; Standard Overlay-on
failure and stale-qualification rejection remain explicit. See
[AssetLocalBase](../Documentation~/AssetLocalBase.md).
Batch 11 adds 8,192 native four-record vertex additional-light arithmetic cases,
taking the total to 77,824 compute samples. Both production include entrypoints,
conditional availability/domain diagnostics and sixteen independent binary
sentinels pass. See [VertexAdditionalLighting](../Documentation~/VertexAdditionalLighting.md).
Batch 12 adds actual VS record evaluation/interpolation and complete Standard/
Eye/Face Forward transport:288 result records/611,958 pixels, including18 final
color comparisons against CPU per-vertex values fed into the established UV5
consumer. Source/mask defaults and all seven saved color materials retain0.
See [VertexAdditionalForward](../Documentation~/VertexAdditionalForward.md).
Native count/record/global producers remain unqualified.
Batch 13 adds8,192 explicit Standard/Face ShadowCaster local geometry cases,
bringing the combined compute total to86,016. All27 independent binary constants
are numerically exact; conditional availability, source matrix/MAD order, two
square roots, raw direction and selected overflow domains are checked. See
[ShadowCasterGeometry](../Documentation~/ShadowCasterGeometry.md). Actual
ShadowCaster integration, native shadow producers/state and captured pixels
remain separate gates; the existing candidate pass is unchanged.
It does not add Viewer controls or a Renderer Feature. Save and close the fixed ZZZ project before the batch run.
The batch process uses D3D11 and disables optional CPU Burst compilation for that process; GPU shader evaluation remains enabled.
Reports/images stay in `D:\ZZZ_unpack\work\material-validation`.

The qualified arithmetic, source hash/parameter mapping and remaining gaps are in
[StandardSurfaceInputs](../Documentation~/StandardSurfaceInputs.md). Cross-pass producers remain deferred under
[DeferredFeatureContract](../Documentation~/DeferredFeatureContract.md).

`compare_zzz_texture_payloads.py` compares complete DDS compressed payloads from a local ZZMI `FrameAnalysis` against native exporter `.tex` payloads. It does not decode, flip, convert, or recompress pixels, and it reports JPEG/PNG inputs as unavailable for exact compressed identity.

From the HoShader repository root:

```powershell
py -3 .\ZZZ_URP\Tools~\compare_zzz_texture_payloads.py `
  --frame 'D:\ZMD_unpack\work\live_capture_20261114\xxmi-launcher-staging\portable\ZZMI\FrameAnalysis-2026-11-20-143516-照' `
  --textures 'D:\ZZZ_unpack\extracted\3.3.0\XiaoZhao\native-run-03\textures' `
  --draws 39,40,41,42,43 `
  --output 'D:\ZZZ_unpack\work\render-prep\texture-payload-comparison.json'
```

The checked report has nine exact DDS payload matches among 34 captured PS texture resources. The Body 1/2 `t5` resources have no exact match among the extracted native payloads; the report preserves that unknown. Source FrameAnalysis and native `.tex` data remain local to `D:\ZZZ_unpack`.

Package structure is described in [Architecture](../Documentation~/Architecture.md); rendering and source-mapping limits are in the [XiaoZhao contract](../Documentation~/XiaoZhaoSurfaceContract.md).

## Dedicated Unity Viewer

The permanent, single project is `Tests~/ZZZ_URP/UnityProject`, opened at
`Assets/ZZZPreview/Scenes/XiaoZhaoPreview.unity`. Run `D:\ZZZ_unpack\open_zzz_viewer.bat`
or invoke the script from the repository root:

```powershell
& '.\ZZZ_URP\Tools~\Viewer.ps1' -Action Open
```

The initial setup stages local game assets, creates the saved scene, validates the shader, and
attaches the in-Editor playback/camera panel. Enter Play Mode to pause or restart the UI clip,
scrub its time, change playback speed, orbit/zoom the camera, or reset the camera. `H` toggles
the panel and `F` restores the startup camera. Use `Setup` to rebuild, `Validate` for Editor
checks, `ValidateUI` for live Editor Play Mode interaction checks, `BuildPlayer` for a standalone build, and `AuditPlayer` for the standalone motion/render
audit. Close only this ZZZ project before batch actions; the launcher leaves other Unity projects
open.

`Player` and `AuditPlayer` rebuild the executable before launching so they cannot reuse an older Viewer binary.
