# Shadow Ramp core checks

Copy the C# fixture into a private Unity 6000.3 host Assets/Editor and the shader into Assets. Install the local LWGUI fork 1.41.1 through Client.Add. Run `ShadowRampCoreChecks.Run` with a graphics device (`-force-d3d12`), outside production. The fixture rejects projects outside D:/Temp and creates only its unique Assets/__ShadowRampCore_* root, deleting that root on success. Failed roots are retained for diagnosis.

Current result: 76 checks, Unity exit 0. Evidence: D:/Temp/ho-shadow-ramp-core-20261126.json and ho-shadow-ramp-core-final2-20261126.log.

Coverage: linear RGBAHalf HDR; sampling Endpoints and Centers; wrap/self-copy; Save/Discard; Undo re-bake and stable texture localID; copied assets own their own child texture; passive reads and unchanged bake stay clean; unreadable old PNG clone preserves texels and leaves original PNG/meta untouched; 2D palettes are rejected; family search roots are explicit; actual LWGUI Inspector metadata builds for both ShadowRamp and original PNG Ramp controls.

Semantic checks cover Color/Weights creation, HDR endpoints, native/raw/provider weight Clone, family Centers overridden by weight Endpoints, all four editable weight lanes and restoring the native color channel mask, plus an external provider Undo hook that re-bakes pixels while preserving the restored authoring authority flag.

External providers own their curve schema and bake. They register IShadowRampSource, and may implement IShadowRampAssignmentSource to import selected curves into a resident material owner. Core records owner/texture Undo before writes. For external Bakers that save immediately, Save/Discard denotes the current Editor-session accepted baseline; it does not promise an unsaved-on-disk transaction across reloads. Native LwguiShadowRampAsset stores both working and saved curves.
