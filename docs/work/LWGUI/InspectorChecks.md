# LWGUI · Inspector 历史验证

摘自 [LWGUI 验证入口](../../../LWGUI/Tests~/README.md)。此处的版本与结果对应当时的夹具及测试环境。外部原始报告仅保留文件名，未随包分发。

## Shadow Ramp core checks

Copy the C# fixture into a private Unity 6000.3 host Assets/Editor and the shader into Assets. Install the local LWGUI fork 1.41.1 through Client.Add. Run `ShadowRampCoreChecks.Run` with a graphics device (`-force-d3d12`), outside production. The fixture rejects projects outside the dedicated temporary host directory and creates only its unique Assets/__ShadowRampCore_* root, deleting that root on success. Failed roots are retained for diagnosis.

Current result: 76 checks, Unity exit 0. Evidence: ho-shadow-ramp-core-20261126.json and ho-shadow-ramp-core-final2-20261126.log.

Coverage: linear RGBAHalf HDR; sampling Endpoints and Centers; wrap/self-copy; Save/Discard; Undo re-bake and stable texture localID; copied assets own their own child texture; passive reads and unchanged bake stay clean; unreadable old PNG clone preserves texels and leaves original PNG/meta untouched; 2D palettes are rejected; family search roots are explicit; actual LWGUI Inspector metadata builds for both ShadowRamp and original PNG Ramp controls.

Semantic checks cover Color/Weights creation, HDR endpoints, native/raw/provider weight Clone, family Centers overridden by weight Endpoints, all four editable weight lanes and restoring the native color channel mask, plus an external provider Undo hook that re-bakes pixels while preserving the restored authoring authority flag.

External providers own their curve schema and bake. They register IShadowRampSource, and may implement IShadowRampAssignmentSource to import selected curves into a resident material owner. Core records owner/texture Undo before writes. For external Bakers that save immediately, Save/Discard denotes the current Editor-session accepted baseline; it does not promise an unsaved-on-disk transaction across reloads. Native LwguiShadowRampAsset stores both working and saved curves.

`PackedVectorChecks.cs` and `PackedVectorFixture.shader` verify the 1.41.2 independent scalar controls. Copy them into a private host's Assets/Editor and Assets respectively, then run `PackedVectorChecks.Run`. The D3D12 v3 run passed 19 checks, including actual Inspector metadata and keyboard entry, per-channel mixed state, preserving each selected material's other components, unused Z/W, Undo, unrestricted numeric entry and passive out-of-range/dirty stability. Evidence: `ho-packed-vector-checks-v3-20261126.log` and `ho-packed-vector-checks-20261126.json`. Earlier parser attempts are retained: ShaderLab accepts the 13-argument form and `Value`/`Gamma` identifiers, but rejects negative numeric attribute literals; `Neg1` identifiers solve that limitation.

`LocalizationChecks.cs` verifies fork 1.41.3 presentation in a disposable Unity host with local Cloth and Effect URP packages. Copy it to `Assets/Editor` and run `LocalizationChecks.Run`; set `HO_LOCALIZATION_REPORT` to a fresh external JSON path. It checks the default Chinese preference, both-language catalogs (including English overrides for Chinese ShaderLab source), immutable cached menu/enum contents, native rendering enum identifiers, nested shader scopes, real mixed-material Inspector drawing, actual toolbar clicks, `GUI.changed` / dirty / property / keyword / foldout preservation, and bilingual metadata search. It restores the original language preference and creates no production asset or persistent menu command.

`ShadowRampEditabilityChecks.cs` and `ShadowRampEditabilityFixture.shader` exercise the actual read-only Edit button: cancel, explicit editable-copy creation, immediate editor opening, change-event rebaking, Save/Undo/Redo, original source/preset preservation, and conservative handle reduction at both texel sampling conventions. Copy the script to a disposable host `Assets/Editor` and shader to `Assets/ShadowRampEditabilityFixture.shader`; set `HO_SHADOW_RAMP_EDITABILITY_REPORT` to a fresh external JSON file and run `ShadowRampEditabilityChecks.Run`.

## Clipboard state regression

Copy `ClipboardStateChecks.cs` and `ClipboardStateProbe.shader` to `Assets/Editor` in a disposable temporary host that installs Cloth, Hair, Skin and this LWGUI fork. Set `HO_LWGUI_CLIPBOARD_REPORT` to a fresh absolute JSON path outside Assets and run `ClipboardStateChecks.Run` through Unity CLI.

The fixture covers component transfer across different Shader layouts, compatible single-row transfer, exact integer storage, texture dimensions, texture ST copying/reset/modified detection, values-only paste, multi-material derived map flags, Undo/Redo, and new versus legacy preset ST. It creates no asset or scene files.

Unity 6000.3.15f1 integration run passed 42 assertions; report: `ho-review-fixes-20261126/clipboard-v1.json`.
