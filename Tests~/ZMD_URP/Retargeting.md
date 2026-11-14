# Native Endministrator motion transfer audit

This local test workflow uses the current original model and the user's older
animation FBX. It does not ship either asset in the UPM package. A successful
build, a nonzero vertex-travel measurement, and a small solver residual are not
visual acceptance.

## Measured import contracts

- The corrected current model declares 100 cm per FBX unit and contains metre
  coordinates. Import it with `useFileScale=true` and `bakeAxisConversion=true`.
- The supplied animation FBX contains metre-valued node positions but declares
  1 cm per unit. Its original `.meta` correctly disables file scale. Preserve
  `useFileScale=false`; enabling it makes the skeleton 100 times too small.
- The raw animation FBX and older model share the same physical binding
  reference: the independent raw-FBX/Blender audit found shared rest positions,
  after correcting the declared unit, within `4.981e-7 m`; maximum shared
  rotation difference was approximately `0.00311°`. This does **not** make
  Unity's imported animation-prefab default hierarchy a valid skin reference.
  Actual Unity `BakeMesh` found its default `cloth_01` displaced by as much as
  `113.759 mm` from the raw mesh, while the legacy and native defaults remained
  within approximately `1.4 µm` of their raw geometry.
- For every source bone present in a skin, the transfer therefore derives the
  reference world matrix from `renderer.localToWorldMatrix * inverse(bindpose)`.
  The source's 10 meshes supplied 286 distinct reference bones, with shared
  cross-mesh matrix conflict at most `5.96e-8`. The 282 references shared with
  the legacy model agreed in position to approximately `0.4 µm`. Unweighted
  source nodes without skin evidence retain the prefab world reference.
  Original prefab local TRS remains unchanged for sampling the absolute
  animation curves; replacing these locals with the skin reference would
  change the animation being transferred.
- Unity's actual imported source and native skeletons face opposite world
  directions even though both are Y-up and metre-sized. Source-rest/native-rest
  primary bone positions are related by a proper rotation close to 180° about Y.
  This is measured, not a hardcoded yaw assumption. Different FBX bone-local
  axes are also present, so copying local quaternion/position/scale curves is
  invalid even when bone names match.

## Transfer equation

`EndfieldRestDeltaRetargeter` derives rigid anatomical frames from pelvis origin,
pelvis-to-head up, and projected left-to-right clavicle right. Their cross product
defines forward. With `C = targetFrame * inverse(sourceFrame)`, the desired native
bone world matrix is:

```text
T(t) = C * S(t) * inverse(S(reference)) * inverse(C) * T(rest)
```

This is Unity's column-vector convention. It converts source skin deformation
relative to its measured binding reference and cancels the source's static local
unit scales. The native rest pose is preserved when the source is in that binding
reference; the source prefab's unrelated default pose is not forced to produce
native rest. Target local TRS is reconstructed in parent-first order. Unweighted
or otherwise unmatched native nodes retain their local relation to their parent.

The report records the source reference policy, number of recovered skin
references, cross-mesh conflict, and maximum difference between prefab-default
and binding matrices/positions. A cross-mesh reference conflict above `1e-4` or
fewer than 100 recoverable source reference bones fails the bake. As with the
motion solver checks, these are evidence checks rather than visual acceptance.

The derived matrix, anchor policy, and all matched `Bip*` rest-position residuals
are reported. Fewer than 30 validating primary bones, a maximum primary residual
above 1 mm, nonfinite/degenerate transforms, excessive local shear, or an off-grid
baked bone-position discrepancy above 5 mm fails the bake. These limits identify
invalid transfers; they are not a final appearance tolerance.

The first actual Unity diagnosis using this measured basis validated 69 primary
rest bones at RMS `7.388e-6 m`, maximum `1.146e-5 m`. At animation times 0, 0.5 and
1 second, the new native primary positions followed the transformed original
source at approximately `7.4e-6 m` RMS. The generated overview clip's thirteen
off-grid evaluations had a maximum position discrepancy of `0.394 mm` from the
source deformation equation. Geometry and presentation still require actual
rendered inspection.

## Explicit older-motion boundaries

The current model has 314 distinct weighted bones. Exact hierarchy/unique-suffix
matching finds 296 in the old animation hierarchy. Three additional influence
groups have separately audited aliases, listed below. The other 15 retain native
rest-local transforms and inherit their nearest matched native ancestor. Reports
list each such bone and ancestor. There is no guessed corrective-bone alias.

Independent vertex-weight correspondence research established three explicit
aliases. The original local curves are never copied for these bones; they use
the same complete measured-basis world rest-delta equation:

| Current bone | Proven older influence group | Evidence |
|---|---|---|
| `piaodai_back_R_0_skin_jnt` | `piaodai_back_R_0_skin_jnt1` | Same parent; all 158 weighted vertices correspond both ways; matching rest frame |
| `Bip001_L_Forearm_ty_plus` | `corrective_Elbow_L_ty_plus` | All 59 weighted vertices correspond both ways; changed bind axis requires world rest delta |
| `Bip001_R_Forearm_ty_plus` | `corrective_Elbow_R_ty_plus` | All 59 weighted vertices correspond both ways; changed bind axis requires world rest delta |

Three newly independent hair bones control vertices formerly weighted rigidly
to `Bip001_Head`. Retaining their rest-local transform under the animated head
matches the old rigid-hair motion; it does not recover current independent hair
dynamics. The remaining twelve foot, calf and wrist corrective groups lack a
proved one-to-one older influence mapping. They remain a stated boundary.

## Small diagnostic before a full build

Copy the test Editor sources into the isolated Unity project's `Assets/Editor`,
then run the batch entry point:

```text
HoShader.ZMD.Tests.EndfieldRetargetDiagnostics.Run
```

It does not change importers or regenerate the full scene. It records source,
legacy and native prefab rest transforms; original source and path-only legacy
animation at 0 seconds, 0.5 seconds and the true clip midpoint; the previous prepared native clip; and a fresh
single-clip rest-delta bake. Every pose includes actual evaluated skin bounds and
sampled world vertices. Body and `cloth_01` additionally retain complete evaluated
world vertices at each pose and complete raw world vertices at prefab rest. This
allows geometry correspondence to be established in the binding reference and
then checked through actual playback rather than comparing only bone matrices
or bounds. Output is
`TestResults/RetargetDiagnostics/world-pose-diagnostic.json` in the isolated
project. It writes the original/rest observations before attempting the bake,
so failure still leaves useful evidence.

`RunRelax` and `RunTeamIdle` run the same diagnostic for the other supplied
preview clips, in separate output directories. Their observation times include
the true clip midpoint. Passing the overview clip or the default rest pose does
not accept either of these clips. Promotion into the default original-model
directory requires all three clips to pass actual rendered inspection, including
sleeve/arm continuity. That stage gate passed on 2026-11-14 after the capture
correction described below. All three clips remain enabled for the preview.

For a numerical playback comparison, run `Tools/compare_retarget_geometry.py`
with the diagnostic JSON and `-o` followed by an isolated output JSON path
(`numpy` and `scipy` are required). It builds source/current correspondence only
from raw rest-world positions within 10 µm, holds those pairs fixed throughout
playback, and reports both absolute and deformation-delta residuals. Equal-rest
position ties use a fixed source index and expose the animated spread of the
other tied source vertices. The report includes coverage in both directions,
because changed topology or geometry must not silently count as verified.
Missing complete raw/evaluated vertex data fails closed. This utility has no
appearance acceptance threshold and cannot accept unobserved clip times.

The 2026-11-14 relax diagnostic measured the effect of changing the source
reference. At its true `5.008333683 s` midpoint, the 24,371 matched current
`cloth_01` vertices (89.27% current coverage, 87.02% source coverage) improved
from `15.318 mm` RMS / `113.760 mm` maximum with the old prefab-default reference
to `0.645 mm` RMS / `13.250 mm` maximum with the skin reference. The new median
was `1.545 µm`; the worst points were on the collar and independently proved to
have changed original FBX weights between versions. For example, one old point
used `lingzi_Rb=.53035`, `lingzi_Fb=.23625`, `Neck=.20366`, `Spine2=.02974`;
the corresponding current point used `lingzi_Rb=.39846`, `Clavicle=.29746`,
`Neck=.18836`, `Spine2=.11572`. These changed asset weights must not be rewritten
just to reduce a cross-version comparison residual. The body raw-rest geometry
coverage was only 4.91%, so its small matched residual does not verify its other
geometry.

The original source does contain the relax sleeve motion. From frame zero to
that midpoint, `xiuzi_all_R_a_ctrl_jnt` travelled `522.700 mm` on the source,
`522.701 mm` on the legacy model and `522.704 mm` on the current transfer;
`xiuko_R_a_ctrl_jnt` travelled approximately `500.684 mm` on the source and
`500.688 mm` on the current transfer. Actual evaluated source, legacy and current
body/cloth projections agree on the raised sleeve. A rendered image showing a
raised bare arm and an unmoved sleeve therefore conflicts with this CPU skin
observation. The capture/update path was then independently corrected to separate
animation sampling and rendering across Editor updates and to set
`SkinnedMeshRenderer.forceMatrixRecalculationPerRender=true`. Revised relax and
team-idle images were actually inspected: sleeves followed the arms and the
previous bare-arm separation/penetration disappeared. The same-pose CPU/GPU
discrepancy was a capture/skin-update timing defect, not missing sleeve motion in
the supplied source clip. The correction belongs in the isolated preview capture
workflow and does not change the original asset's geometry or weights.

## Promoted local model and remaining boundaries

The default current-build `endminf_uimodel_original` directory now contains one
FBX, replaced with the exact candidate bytes actually used for those inspections:
SHA256 `D43D45125EBD98B73CBD8B811E6F281640AC48C335BD8C227A6A9BD6CE588E4D`,
`3,173,072` bytes. `model_binding_promotion.json` beside it records the full paths,
byte identities, image evidence, cross-version semantic comparison and backup.
The previous FBX (`9F425709E95CF46B029D357766B51519CC61103A7082BC8B5B58C1E6F3A18B52`)
and its original export report were hash-verified into the build's
`work/model_binding_backup_20261114_115247_9F425709E95CF46B` directory before
replacement. The old `model_export_report.json` remains byte-for-byte historical;
it describes the superseded pre-binding-repair export. The promotion manifest
is the authority for the current default FBX.

The reproducible repair CLI's V2 FBX has a different byte hash (`DC364C…45F7`).
An independent Blender 5.1 semantic audit proved exact numeric equality of the
candidate and V2 hierarchy, transforms, complete mesh data and armature/weights,
with semantic hash `339E13CBEF0A7AA52474EDFD27445C272B0410DF076E300EF5A4DE6A2756D3AA`.
V2 bytes were **not** substituted for the inspected candidate. All 85 other
original-directory files, including the 39 `RawTextures` payloads, were hashed
before and after and remained unchanged; the new promotion manifest is the only
additional file.

This is geometry/binding and supplied-motion stage acceptance, not final material
parity. Fifteen weighted current bones still use the explicit ancestor-inheritance
policy above. Three of them represent newly independent hair groups, and twelve
are foot/calf/wrist corrective groups without a proved older-motion counterpart.
The current asset's independent native animation, hair dynamics and procedural
MC1/cloth simulation have not been recovered by this transfer. The original
current-versus-older collar weight changes are preserved. No small solver
residual, stable rest mesh, or successful clip render closes those stated limits.

Dense curves use direct per-segment Hermite slopes for linear interpolation and
one `AnimationUtility.SetEditorCurves` batch. Per-key tangent-mode changes and
per-curve clip postprocessing made the first prototype unnecessarily quadratic.
`ZMD_RETARGET_*` log milestones distinguish basis validation, sampling, curve
publication and off-grid playback evaluation. The preview keeps root motion
disabled; the scene's presentation pivot is independent of the animation root.
