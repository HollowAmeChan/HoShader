# Saved native skinning binding audit

`Tests~/ZMD_URP/Editor/EndfieldSavedSkinningBindingAudit.cs` audits the saved original-model preview scene against raw source PPtrs, an external independently generated source-axis fixture, the imported FBX rest pose and actual renderer/material-index property blocks. Its entry point is `HoShader.ZMD.Tests.EndfieldSavedSkinningBindingAudit.Run`.

The Unity run was executed serially by the integrating agent in Unity **6000.3.15f1**. This subtask did not start a Unity process. The accepted report is `Tests~/ZMD_URP/UnityProject/TestResults/SavedSkinningBindingAudit/saved-skinning-binding-audit.json`, SHA-256 `1027a3105000321efe0e60b3a34653d50ca8ded5229108450bbc1db738f86924`. It reports **PASS**, 12 renderers, 6 source reference groups, 144 sampled renderer frames and zero unsupported bindings. The fixed matrix tolerance remains **2e-4**; no tolerance was increased to obtain this result.

## An actual failure and its cause

The first independent oracle evaluated Transform curves returned by `AnimationUtility.GetEditorCurve`. Two checks failed only for `A_actor_endminf_ui_relax_sp_02`: reference-world matrix error **0.00189286470413208** and renderer/material-index MPB error **0.001889944076538086**. Those failures remain in `TestResults/SavedSkinningBindingAuditHistory/20261114-134031/` and `20261114-134549/`; the corresponding JSON SHA-256 values are `5d47e3324c1e12f1c180cef2edd849daef986dd9de623f842ecdfa089da83b3e` and `0c611d0353d5812b081054f82f92d615cbe1055df3051ef0e42993bb1a2d913d`.

Per-sample diagnostics compared local position, rotation and scale independently. Position/scale matched, while quaternion rotation differed at non-keyframe times. Removing quaternion normalization did not remove the discrepancy. This ruled out a blanket threshold problem and did not justify changing the saved binding or correction matrices.

Directly interpreting the `.anim` file's serialized **runtime** `m_RotationCurves` identified the data-layer mismatch. At relax time **1.3722833395004272 s**, the `eyeRtJoint` runtime quaternion curve gives approximately `(0.4917751, 0.5080015, -0.4917696, 0.5080084)` before normalization. Normalization gives Unity's actual sampled local quaternion `(0.4918198, 0.5080477, -0.4918143, 0.5080546)`. The editor-curve oracle instead produced approximately `(0.4923162, 0.5074715, -0.4923107, 0.5074784)` before normalization. `AnimationUtility.GetEditorCurve` exposes editor data that is not the runtime quaternion curve's authority for these serialized clips.

The independent Python discovery script and report are retained at `D:/ZMD_unpack/work/saved_binding_diagnostics/inspect_runtime_rotation.py` and `runtime-quaternion-norms.json`. They read the serialized runtime curve section without using Unity's sampled Transform output. The subsequent Unity audit reads the source runtime curves independently as described below.

## Corrected independent oracle

For each actual animation clip referenced by the saved Animator controller, the audit streams its real standalone `.anim` file and reads `m_RotationCurves`, `m_PositionCurves` and `m_ScaleCurves`. Every runtime key's time, vector value and input/output slopes is parsed using invariant-culture float conversion. Component `AnimationCurve`s are reconstructed from those source keys and evaluated at the prescribed times; local TRS and the parent-first world hierarchy are constructed independently from the FBX rest locals. Actual `clip.SampleAnimation` is used only on the actor under test.

The oracle fails closed for compressed quaternion tracks, Euler runtime tracks, weighted runtime keys, non-constant extrapolation, malformed/nonfinite values, unknown paths, incomplete tracks, mismatched runtime/editor binding sets, humanoid muscle evaluation or dynamic/nonidentity Animator RootT/RootQ metadata. The seven actual RootT/RootQ channels are explicitly checked at every key, for zero tangents, and at five times. Unsupported bindings are reported, not silently ignored.

Editor curves remain useful for verifying binding identity and recording the editor/runtime scalar difference; they no longer supply the expected Transform pose. Each clip's actual `.anim` asset path, byte SHA-256 and runtime scalar curve count are recorded in the report. No expected pose is derived from `SampleAnimation`, the publication component, a Configure result or actual GPU output.

| Clip | Runtime scalar curves | Largest editor/runtime scalar discrepancy at checked times | Maximum independent reference-world error | Maximum actual MPB error |
| --- | ---: | ---: | ---: | ---: |
| `A_actor_endminf_ui_overview_loop` | 2,519 | 9.651035070419312e-4 | 5.364418029785156e-7 | 1.132488250732422e-6 |
| `A_actor_endminf_ui_relax_sp_02` | 2,806 | 5.066275596618652e-3 | 4.172325134277344e-7 | 7.152557373046875e-7 |
| `A_actor_endminf_uiteam_idle_01` | 1,891 | 5.524605512619019e-6 | 2.980232238769531e-7 | 8.940696716308594e-7 |

Every local Transform is also diagnosed; maximum local matrix discrepancies in the corrected run are below **4.769e-7**. The original failed reference-world/MPB errors therefore were not fixed by matching only the six selected references while tolerating a generally incorrect sampled hierarchy.

The accepted clip byte identities are:

- Overview: `222B2D3EA152E4398584EFA5DC1BF190EA7337EF654B701EF24755641B6A8D24`.
- Relax: `EC0D40A7D0331D01A83470BF9B17A2D49C9284046865994320862E9451E6D888`.
- Team idle: `5DB1939224E2AF58672A5D81D6109056BE086B1E7CCDAE18B2C0634499F83A3E`.

## What the saved-scene checks establish

The audit checks all 430 isolated source nodes against the raw source report, including CAB/PathID/path identity and every stored source axis/origin value. It verifies the exact 12-renderer target set and bijective renderer/source identity, six distinct native rootBone reference groups, Hair's identified reference, saved correction matrices and source provenance. It closes the imported FBX rest/reference correction against the external raw source-axis transform before sampling, so replacing an FBX while leaving an old correction cannot remain self-consistent.

Before resetting any Transform, it compares the **entire saved hierarchy** with the builder's final Overview pose at **1.5 s**. This catches stale or malformed saved root/unanimated locals that could otherwise be repaired accidentally by the test's reset step. The accepted maximum saved-hierarchy error is **1.9073486328125e-6**.

All three real saved clips are then sampled at fractions **0, 0.137, 0.413 and 0.811**, with rest locals restored independently before each sample. The six source reference frames and all 12 actual renderer publications are checked against independently constructed expected matrices. The tests include renderer-wide MPBs and a deliberately present material-index MPB, while retaining an unrelated sentinel property. Negative controls verify nonfinite Skin correction, disabled Hair publication, nonfinite corrected origin and missing origin provenance fail closed on all effective MPBs.

The raw source-rest report SHA-256 is `1BA469A79B18F55B214C36FB980624C4EF60F40A36D85A9E83453DCC4C057B82`; the independent source-axis fixture SHA-256 is `7CC9412CE743E5EDA31D3436420DB3430D9F9414522E20EFB5FA2ECCA2A45A87`. The source-rest report is evidence of the recovered native producer/rest hierarchy, not a sampled live game frame.

## Explicit limits

This audit calls each publication component's `Apply` method explicitly. It does not prove Animator-controller transition/playback over time, render-camera event scheduling, shader variant execution, GPU resource identity, native light publication or order, final screenshot agreement, weather variants or material parity. It saves no scene. The report's PASS closes the stated saved binding/property-block contract; it is not final preview acceptance.
