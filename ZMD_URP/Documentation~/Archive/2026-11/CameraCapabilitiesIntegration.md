# Current-camera foot AO and depth of field

The formal preview can install both capabilities through
`HoShader.ZMDURP.Universal.Editor.EndfieldCameraCapabilitiesSetup.Configure(camera, subject, rendererData, volumeProfile)`.
The caller remains responsible for saving the scene and assets and for image validation.
The method does not start Unity, render, save, or exit. It imports verified local
source bytes into `Assets/EndfieldLocal/CameraCapabilities`, outside the UPM.

## Foot contact AO

`EndfieldGroundContactOcclusionRendererFeature` executes after opaque rendering.
It uses the current camera's actual opaque depth, ten capsule records rebuilt from
the animated subject's current bone transforms, the original Log-SH LUT, the
unchanged recovered event69 capsule pixel shader, and the recovered event105
AB nonlinear reconstruction and CapsuleAoColor. The existing directional floor
shadow remains independent. The receiver excludes the original directional term.

The adapter has a deliberately narrow consuming domain: the existing planar
`HoShader/Endfield/URP/MenuFloor` mesh. Its vertex path matches that shader's
`TransformObjectToWorld` followed by `TransformWorldToHClip`; `ZTest Equal` and
the current camera's depth attachment restrict the multiply to visible floor.
The normal input is the actual plane normal encoded in the original octahedral
xz/y order into R10. It is not a scene normal buffer. The integrator executes
one fullscreen triangle per capsule instead of the original sphere hull and
stencil optimization; its original distance gate limits contributions. These
adaptations preserve the recovered integrator arithmetic but do not establish
original hull/stencil coverage or whole-scene equivalence.

The component exposes the source-local-to-imported-bone matrix. The current
imported FBX uses the verified `diag(-1, 1, -1)` local basis correction. Authored
radius, height and intensity are retained. The setup disables URP SSAO to avoid
double darkening. Runtime draw counts are diagnostics, not evidence of a visible
foot contribution; actual enabled/disabled captures must show that contribution.

On resize/profile/LUT changes, old per-camera resources are retained until an SRP
end-context completion marker has finished on the GPU. A one-pixel asynchronous
depth readback supplies this completion signal; it does not feed the effect.
There is no fixed-frame release delay or dependency on validation ReadPixels.
A failed/unsupported completion request retains resources and reports the error.

## Native depth of field

`EndfieldCameraNativeDepthOfFieldRendererFeature` runs the existing original
107–117 graph, all eleven compute stages, after transparent-cloth depth completion
and before normal URP postprocessing. The current HDR color and current raw depth
are its input. The dry menu explicitly shares the same current depth for water.

The exact source 160-byte profile remains an imported asset. Runtime copies change
the reset flag and current screen dimensions. The optional, explicit menu focus
adapter changes only the far start and end distances to protect the subject's
current bounds; original optical kernel and radius values remain intact. Configure
enables this adapter with 0.25 m sharp padding and an 11 m transition. Disable
`adaptFarRangeToSubject` on the camera component to use the captured focus range.

The validated graph requires full dimensions divisible by 64. The optional,
explicit size adapter rounds upward to those dimensions and resamples back to
the camera size. This is not original-resolution pixel parity. Configure enables
the adapter for ordinary menu preview resolutions.

The original temporal reset branch is selected on every frame. Neutral motion
and zero history textures satisfy the graph's existing required bindings only;
they are not game motion or genuine adjacent-frame history. No temporal parity
is claimed. URP Gaussian DoF and its old automatic range driver are disabled so
the scene has one active DoF chain.

## Current validation

The original `Tests~/ZMD_URP/UnityProject` was rendered on Unity 6000.3.15f1,
D3D11 RenderGraph. `TestResults/FormalCapabilities-20261116-v8` contains the
same-pose AO/DoF toggles, head/feet/background crops, scene-save/reopen proof,
and full diagnostics. The foot comparison shows a soft contact contribution;
the background comparison shows blur while the character and transparent cloth
retain readable detail. Ten live capsules, one floor receiver and all eleven
DoF stages executed. All ten protected main character material files retained
their SHA-256 hashes; the saved/reopened image is pixel-identical.

Destroyed cameras are pruned by object identity. Replacement state construction
must succeed before the old state can retire. GPU completion markers cover the
whole old state, including constant buffers and copy materials. Outside an SRP
context, retirement queues against already submitted GPU work without requiring
another frame. Editor shutdown/reload flushes explicitly queued markers. The
v8 reload report retained one AO and one DoF state, zero failed retirements;
the former 34-allocation persistent leak warning no longer appeared at exit.

Use `Tools~/Preview.ps1 -Action Capabilities` for the single original project.
The new `PlayerValidation-20261116-v11-capabilities` run also passed: the original
motion played naturally for 4.212225 seconds; the AO and DoF toggles changed
40,031 and 569,113 actual Player pixels. Current-camera/current-frame execution
was required. All five existing MC1 groups initialized. These integration
results do not establish original-game pixel or temporal parity.

## Ordinary editor startup correction

The original project now persists D3D11 in PlayerSettings instead of relying on
an acceptance-only command-line override. A previously ordinary Hub launch used
D3D12 and correctly rejected the D3D11-only chain, which exposed a delivery gap.
The local `EndfieldPreviewGraphicsSetup` configures the original project's API,
reports a required restart without closing unsaved work, and records actual
ordinary Game-camera execution. Scene View is not this actor-specific camera.

`OrdinaryStartup-20261116-v9` passed with graphicsApi=Direct3D11 and
`graphicsApiOverride=false`, reading the user's saved scene without changing it.
The 1280x896 image is pixel-identical to v8. Odd Game View sizes now use a
ceil-half SH viewport with its matching actual texel size; full depth, inverse
projection and floor receiver coordinates remain unchanged. The 1279x899 test
uses SH640x450 and shows an actual AO toggle contribution. The ordinary 4K
interactive Game camera subsequently reported every new capability current.
The rebuilt v12 Player also passed without an API override.
