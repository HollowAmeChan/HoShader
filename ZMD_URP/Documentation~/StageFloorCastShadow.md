# Floor-only directional cast shadow

`EndfieldStageShadowRendererFeature` is an optional URP17 RenderGraph adapter for
the formal `HoShader/Endfield/URP/MenuFloor` material. It renders the current
character silhouette into one dedicated depth atlas, then the floor samples that
atlas with a small PCF kernel. It does not bind URP main-light shadow textures or
the original character raw-RG shadow interface.

Add the feature to the existing renderer data and `EndfieldStageShadow` to the
actual preview camera. Set:

| Input | Meaning |
| --- | --- |
| `subject` | Current animated character root. |
| `floor` | Existing original-floor `MeshRenderer`; its first triangle supplies the receiving plane. |
| `sourceSun` | Original-source directional `Light`, used for direction only. Its `shadows` setting can remain `None`. |
| `directionToLightWS` | Alternative world-space surface-to-light direction if `sourceSun` is null. Transform source-local directions through the same `sourceToPreview` as the camera and stage. |
| `resolution` | Dedicated power-of-two atlas size, default 1024. |
| `strength`, `pcfRadius` | Explicit URP appearance-adapter controls. |

The feature collects the enabled current `SkinnedMeshRenderer` objects beneath
`subject`, reuses each formal Character material and its enabled `ShadowCaster`
pass, and draws the actual submeshes. The existing alpha-clip rule and material
culling remain in force. No material duplicates, baked animation meshes,
replacement ground planes, or blob-shadow primitives are created. The existing
renderer `shadowCastingMode` is not enabled, so generic character self-shadowing
can remain disabled.

Atlas framing comes from current caster bounds and intersections of their rays
with the real floor plane. Sampling projection follows URP's shadow transform,
including reversed Z. The current-camera graph publishes the atlas after its
depth pass; URP opaque drawing declares global texture reads. The feature clears
its own validity before and after every camera. Only MenuFloor consumes these
dedicated shader names; face, hair, body and wall color do not read the result.

For an A/B image, toggle `EndfieldStageShadow.enabled` while leaving the feature
installed. `LastExecutedCameraInstanceId`, `LastExecutedFrame`,
`LastExecutedDrawCount`, `LastMapResolution` and `LastStatus` report the actual
RenderGraph callback, rather than merely successful configuration.

This is an independent live directional shadow adapter. It does not reproduce
the game's original role atlas, ownership packing, ShadowReceiver105,
VisibilitySH contact AO, character self-shadow policy, or native filtering.
Those interfaces and their existing evidence remain separate. Actual Unity/GPU
validation belongs to the integrated preview check; CPU compilation alone is
not visual acceptance.
