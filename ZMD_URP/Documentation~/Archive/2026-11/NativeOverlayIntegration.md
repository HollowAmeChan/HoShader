# Character Overlay integration

`EndfieldCharacterOverlayRendererFeature` executes the eye-white, iris and hair/visor shadow-card Overlay on the existing Character materials. It does not introduce a second character material chain. The formal local setup is `HoShader.ZMD.Tests.EndfieldOverlaySetup.Configure(Camera, Transform, UniversalRendererData)`; it configures the active scene and marks changed objects dirty, without saving the scene or exiting Unity.

## Current material contract

| Original material | Gray as alpha | Stencil reference | PreDepth | Normal-metadata test |
| --- | ---: | ---: | --- | --- |
| `M_eyewhiteshadow_common_01` | 1 | 4 | Off | Disabled by the selected eye variant |
| `M_eyeshadow_common_03` | 1 | 20 | Off | Disabled by the selected eye variant |
| `M_hairshadow_common_03` | 0 | 4 | On | Hair metadata W exactly 1 sets alpha to zero |

The original eyeshadow mesh has 34 vertices, 30 triangles and one submesh, but its original renderer has two material slots. The local FBX lost the second slot. Setup restores both source materials to that existing mesh, preserving the original final-submesh reuse. The shadow-card material stays on the original `cloth_05` geometry (40 vertices, 39 triangles). Its visibility follows the visor controls. No helper mesh is fabricated.

The dedicated passes use the original `Cull Back`, `ZTest LEqual` and stencil `Equal`, read mask 20, with stencil writes disabled. The color pass uses **RGB Zero/SrcColor and alpha One/One**, multiplying the current HDR color by its fragment factor. It is not alpha-over composition. PreDepth writes depth, with color writes disabled. Ordinary Forward, Depth, Normals, Outline and ShadowCaster passes are disabled only on the three helper materials.

BaseMap ST is applied once in the vertex stage. The selected eye materials use the original R channel as alpha; the hair card's empty BaseMap retains the shader's authored white default. Source tint alpha is used twice, as in the original program. VFX color adjustment retains both its color interpolation and attenuation terms. The source view-X light offset is applied before projection; it is not a face-fragment threshold.

## Live camera inputs

The camera requires both `EndfieldCharacterReceiver` and `EndfieldCharacterOverlay`, together with their renderer features. `subject` identifies the current actor. `visualEnabled` is the runtime Overlay switch. Execution counts and camera/frame stamps are exposed on the Overlay component and feature.

The receiver writes current Unity-skinned opaque geometry into independent owner, geometric oct-normal/metadata, raw depth and depth-stencil attachments. Iris pixels receive stencil 20; other participating opaque character pixels receive stencil 4. Hair metadata W is exactly 1. These attachments do not replace URP camera color or depth.

Overlay executes before ordinary transparent color, in material-queue order (eyes 2900, card 2910). It rerasterizes the opaque receivers into a **private** depth-stencil attachment before its own PreDepth/color sequence. PreDepth therefore cannot change the shared receiver product used by other features. This is the declared local scheduling adapter; original full-frame pass scheduling has not been independently established.

The Overlay shader additionally compares the actual opaque camera depth against the actor receiver depth. A nearer foreground opaque surface rejects the Overlay even when the actor-only stencil still identifies the hidden actor. The comparison uses a small explicit linear-depth tolerance. A direct temporary-foreground-occluder control remains a separate acceptance check; the existing preview stage has no foreground occluder.

## Original fog and punctual inputs

`SetFogContract` imports original global rows 71–87 and a rigid source-to-preview map. All atmosphere, two-layer exponential and volumetric fog-alpha branches are retained in `EndfieldOverlayFog.hlsl`. CP12.w remains a real source input; setup does not force the bypass branch. Source-space camera position and direction are rebuilt for the current camera. Active volumetric fog requires its real 3D integrated-scattering texture, imported into RenderGraph with a declared read dependency. Missing active scattering input rejects publication. A graph default is bound only for an unreachable volumetric branch.

The current captured menu globals explicitly disable the atmosphere/exponential/volumetric contribution; this is imported from the captured constants rather than approximated by changing CP12. The source directional light X is imported separately for the small Overlay view offset.

Punctual suppression consumes the current publisher's decoded records and only NPR type 4 contributes. It uses the original geometry attenuation, eligibility and accumulation. This is an explicit sorted-list adapter with the publisher's 32-light limit; it does not pretend to reproduce the original native XY/Z bin producers. Original game assets, captured buffers and extracted textures are not bundled in the UPM.

## Verification and limits

The current implementation is restricted to the tested D3D11 reversed-Z, non-MSAA, non-XR, full-viewport base Game camera path. The selected materials have dither disabled; setup rejects an enabled source dither variant. The vertex path uses live Unity skinning and the current camera projection, not the original packed-palette vertex program or an invented TAA producer.

The Unity 6000.3.15f1 formal-scene v5/v6 checks executed the normal three Overlay draws, one PreDepth draw and one iris-stencil draw, including scene reload. With the visor and its shadow card hidden, two eye Overlay draws remain and PreDepth is zero. The v6 eye A/B changed 1,397 pixels, confined to the two eyes; nose, mouth, hair, clothing and background were unchanged. Both original eye textures and the missing second material slot are present.

The complete fog-alpha block is reversibly identical to the original native10 block after adapting symbols, resource syntax and explicit camera/frame inputs (7,221 non-whitespace characters; normalized source SHA-256 `F5E66ECA6F4EBDBA8C85B9AD4962E9A31D33503A76D6F611F26322B0A070A2BB`). This establishes retained arithmetic, not GPU parity by itself.

The v8 check additionally placed a temporary opaque foreground quad over the eye area. Overlay enabled/disabled images were pixel-identical, confirming rejection by actual scene depth. The quad was destroyed before scene save; it is not part of the preview stage.

The frozen original Overlay oracle remains in the local unpack workspace: 38 raw original-DXBC cases, 24 fixed-state cases and nine negative-state controls. Those original outputs have not been regenerated or relaxed. Production-core comparison against that frozen oracle and full original-game image acceptance remain separate checks. The local scene A/B result must not be described as complete original-frame parity.

The new v11-capabilities Player run also executed the normal three Overlay draws,
one PreDepth and one iris draw on the current camera/current frame; its Overlay
toggle changed 126 pixels at the natural animation end pose. The original five
MC1 groups remained initialized and runtimeErrors was empty.
